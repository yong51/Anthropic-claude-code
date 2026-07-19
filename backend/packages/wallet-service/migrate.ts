import * as fs from 'fs';
import * as path from 'path';
import { createPool } from './src/db';

async function runMigrations(): Promise<void> {
  const pool = createPool();
  const migrationsDir = path.join(__dirname, '..', 'migrations');
  const files = fs.readdirSync(migrationsDir).filter((f) => f.endsWith('.sql')).sort();

  for (const file of files) {
    const sql = fs.readFileSync(path.join(migrationsDir, file), 'utf-8');
    // eslint-disable-next-line no-console
    console.log(`Applying migration: ${file}`);
    await pool.query(sql);
  }

  await pool.end();
  // eslint-disable-next-line no-console
  console.log(`Applied ${files.length} migration(s) successfully.`);
}

runMigrations().catch((err) => {
  // eslint-disable-next-line no-console
  console.error('Migration failed:', err);
  process.exit(1);
});
