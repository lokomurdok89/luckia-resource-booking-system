import assert from 'node:assert/strict';
import { execFileSync } from 'node:child_process';
import { randomBytes, randomUUID } from 'node:crypto';
import { setTimeout as delay } from 'node:timers/promises';

const env = {
  ...process.env,
  DB_PORT: '55435', AMQP_PORT: '55675', MANAGEMENT_PORT: '15675',
  API_PORT: '5090', WEB_PORT: '4210', JAEGER_PORT: '16687',
  OTEL_EXPORTER_OTLP_ENDPOINT: 'http://jaeger:4317'
};
env.E2E_BASE_URL = 'http://127.0.0.1:' + env.WEB_PORT;
const api = 'http://127.0.0.1:' + env.API_PORT;
const compose = (...args) => execFileSync('docker', ['compose', '-p', 'luckia-e2e', ...args],
  { env, stdio: 'inherit' });

async function waitFor(url, ready, description) {
  const deadline = Date.now() + 90_000;
  while (Date.now() < deadline) {
    const response = await fetch(url, { signal: AbortSignal.timeout(6000) }).catch(() => null);
    if (response?.ok && ready(await response.json())) return;
    await delay(500);
  }
  throw new Error('Timeout waiting for ' + description);
}

async function verifyTrace() {
  const traceId = randomBytes(16).toString('hex');
  const parentId = randomBytes(8).toString('hex');
  const start = Date.now() + 3_600_000;
  const created = await fetch(api + '/api/bookings', {
    method: 'POST', headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({
      resourceId: 'Trace-' + randomUUID(), customer: { name: 'Demo', email: 'demo@example.org' },
      start: new Date(start), end: new Date(start + 3_600_000)
    })
  });
  assert.equal(created.status, 201);
  const { id } = await created.json();
  const confirmed = await fetch(api + '/api/bookings/' + id + '/confirm', {
    method: 'POST', headers: { traceparent: '00-' + traceId + '-' + parentId + '-01' }
  });
  assert.equal(confirmed.status, 200);

  const url = 'http://127.0.0.1:' + env.JAEGER_PORT + '/api/traces/' + traceId;
  await waitFor(url, ({ data }) => {
    const trace = data?.find(item => item.traceID === traceId);
    if (!trace) return false;
    const child = (parent, service, kind) => trace.spans.find(span =>
      trace.processes[span.processID].serviceName === service &&
      span.tags.some(tag => tag.key === 'span.kind' && tag.value === kind) &&
      span.references.some(ref => ref.refType === 'CHILD_OF' && ref.spanID === parent));
    const server = child(parentId, 'bookings-api', 'server');
    const publish = server && child(server.spanID, 'bookings-api', 'producer');
    return publish && child(publish.spanID, 'bookings-worker', 'consumer');
  }, 'connected server, producer and consumer spans in Jaeger: ' + traceId);
  console.log('Verified trace %s: bookings-api → RabbitMQ → bookings-worker', traceId);
}

try {
  compose('up', '-d', '--build', '--wait', '--wait-timeout', '180');
  await waitFor(api + '/health', body => body.status === 'Healthy', 'PostgreSQL and RabbitMQ');
  execFileSync(process.execPath, ['node_modules/@playwright/test/cli.js', 'test'],
    { cwd: 'web', env, stdio: 'inherit' });
  await verifyTrace();
} finally {
  compose('stop');
}
