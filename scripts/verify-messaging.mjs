// Destructive to availability only in this dedicated Compose project, never the demo.
import assert from 'node:assert/strict';
import { execFileSync } from 'node:child_process';
import { randomUUID } from 'node:crypto';
import { loadEnvFile } from 'node:process';
import { setTimeout as delay } from 'node:timers/promises';

loadEnvFile();
const env = {
  ...process.env, DB_PORT: '55434', AMQP_PORT: '55674', MANAGEMENT_PORT: '15674', API_PORT: '5082',
  OTEL_EXPORTER_OTLP_ENDPOINT: '' // This isolated failure test does not start Jaeger.
};
const compose = (...args) => execFileSync('docker', ['compose', '-p', 'luckia-resilience', ...args],
  { env, encoding: 'utf8', timeout: 300_000, stdio: ['ignore', 'pipe', 'inherit'] }).trim();
// The GitHub runner supports health waits on up, but not on start.
const restoreService = service => compose('up', '-d', '--no-deps', '--no-recreate',
  '--wait', '--wait-timeout', '150', service);
const sql = query => compose('exec', '-T', 'postgres', 'psql', '-U', 'bookings', '-Atc', query);
const api = 'http://127.0.0.1:5082';
const correlation = randomUUID();
const auth = Buffer.from('bookings:' + env.RABBITMQ_PASSWORD).toString('base64');

async function waitFor(label, check) {
  const start = Date.now();
  while (Date.now() - start < 90_000) {
    if (await check()) {
      console.log(label, Date.now() - start, 'ms');
      return;
    }
    await delay(500);
  }
  throw new Error('Timeout: ' + label);
}

async function publish(payload) {
  const response = await fetch('http://127.0.0.1:15674/api/exchanges/%2F/bookings.events/publish', {
    method: 'POST',
    // Do not reuse a management socket left idle while rabbitmqctl polls the queues.
    headers: { Authorization: 'Basic ' + auth, 'Content-Type': 'application/json', Connection: 'close' },
    body: JSON.stringify({
      properties: { content_type: 'application/json', correlation_id: correlation },
      routing_key: 'booking.confirmed.v1', payload, payload_encoding: 'string'
    }),
    signal: AbortSignal.timeout(5000)
  });
  assert.equal(response.status, 200);
  assert.equal((await response.json()).routed, true);
}

async function post(path, body, status) {
  const response = await fetch(api + '/api/bookings' + path, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json', 'X-Correlation-Id': correlation },
    body: JSON.stringify(body),
    signal: AbortSignal.timeout(10_000)
  });
  assert.equal(response.status, status);
  return response.json();
}

compose('up', '-d', '--build', '--wait', '--wait-timeout', '180', 'postgres', 'rabbitmq', 'api', 'worker');
const healthy = async () => fetch(api + '/health', { signal: AbortSignal.timeout(6000) })
  .then(response => response.ok).catch(() => false);
await waitFor('API healthy', healthy);
const booking = await post('', {
  resourceId: 'Resilience-' + correlation,
  customer: { name: 'Demo', email: 'demo@example.org' },
  start: new Date(Date.now() + 3600000), end: new Date(Date.now() + 7200000)
}, 201);
const outbox = `from outbox_messages where correlation_id = '${correlation}'`;
try {
  compose('stop', 'rabbitmq');
  const result = await post('/' + booking.id + '/confirm', undefined, 200);
  assert.equal(result.status, 'Confirmed');
  assert.equal(sql('select count(*) ' + outbox + ' and processed_at_utc is null'), '1');
  console.log('CA10: HTTP 200, 1 pending');
} finally {
  restoreService('rabbitmq');
}
await waitFor('CA10: published and persisted', () => sql(
  `select count(*) from notifications.messages where correlation_id = '${correlation}'
    and event_id in (select event_id ${outbox} and processed_at_utc is not null)`) === '1');
const payload = sql('select payload ' + outbox);
const { eventId } = JSON.parse(payload);
assert.match(eventId, /^[a-f0-9-]{36}$/i);
await publish(payload);
await waitFor('CA11: duplicate consumed', () => compose('logs', 'worker').split('\n')
  .some(line => line.includes(eventId) && /duplic/i.test(line)));
assert.equal(sql(`select count(*) from notifications.messages where event_id = '${eventId}'`), '1');
console.log('CA11: 1 notification');
const deadLetters = () => Number(compose('exec', '-T', 'rabbitmq', 'rabbitmqctl', '-q',
  'list_queues', 'name', 'messages_ready').match(/bookings\.notifications\.dlq\s+(\d+)/)?.[1]);
const before = deadLetters();
assert.ok(Number.isInteger(before));
await publish('invalid-json');
await waitFor('Invalid payload sent to DLQ', () => deadLetters() === before + 1);
const incompleteId = randomUUID();
await publish(JSON.stringify({ eventId: incompleteId, bookingId: booking.id, correlationId: correlation }));
await waitFor('Incomplete V1 sent to DLQ', () => deadLetters() === before + 2);
assert.equal(sql(`select count(*) from notifications.messages where event_id = '${incompleteId}'`), '0');

// A valid message must take the retry path, unlike invalid JSON.
const retryId = randomUUID();
try {
  compose('stop', 'postgres');
  await publish(JSON.stringify({ ...JSON.parse(payload), eventId: retryId }));
  await waitFor('Persistence failure sent to DLQ', () => deadLetters() === before + 3);
  const failures = compose('logs', 'worker').split('\n')
    .filter(line => line.includes(retryId) && line.includes('attempt'));
  assert.equal(failures.length, 3);
  console.log('Worker: 3 attempts, no infinite requeue');
} finally {
  restoreService('postgres');
}
await waitFor('API recovered', healthy);
