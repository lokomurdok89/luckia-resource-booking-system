import { randomBytes } from 'node:crypto';
import { writeFileSync } from 'node:fs';

const password = () => randomBytes(24).toString('hex');
try {
  writeFileSync('.env', `POSTGRES_PASSWORD=${password()}\nRABBITMQ_PASSWORD=${password()}\n`,
    { flag: 'wx', mode: 0o600 });
} catch (error) {
  if (error.code !== 'EEXIST') throw error;
}
