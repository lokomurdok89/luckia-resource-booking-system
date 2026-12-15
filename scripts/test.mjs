import { spawnSync } from 'node:child_process';
import { loadEnvFile } from 'node:process';

loadEnvFile();
const env = { ...process.env, DB_PORT: '55433', AMQP_PORT: '55673', MANAGEMENT_PORT: '15673' };
function run(command, ...args) {
  const result = spawnSync(command, args, { env, stdio: 'inherit' });
  if (result.error) throw result.error;
  if (result.status !== 0) process.exit(result.status ?? 1);
}

run('docker', 'compose', '-p', 'luckia-tests', 'up', '-d', '--wait', '--wait-timeout', '150', 'postgres', 'rabbitmq');
env.ConnectionStrings__Bookings = `Host=127.0.0.1;Port=${env.DB_PORT};Database=bookings;Username=bookings;Password=${env.POSTGRES_PASSWORD}`;
env.ConnectionStrings__RabbitMq = `amqp://bookings:${env.RABBITMQ_PASSWORD}@127.0.0.1:${env.AMQP_PORT}/`;
run('dotnet', 'test', 'Bookings.sln', ...process.argv.slice(2));
