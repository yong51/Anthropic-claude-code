import { Pool, PoolConfig } from 'pg';

/**
 * Builds a pg Pool from environment variables. Centralizing this in one
 * place means the wallet service, its migration script, and its tests all
 * connect the same way — no config drift between them.
 *
 * Expected env vars (with sensible local-dev defaults):
 *   PGHOST, PGPORT, PGUSER, PGPASSWORD, PGDATABASE
 */
export function createPool(overrides: Partial<PoolConfig> = {}): Pool {
  return new Pool({
    host: process.env.PGHOST ?? 'localhost',
    port: Number(process.env.PGPORT ?? 5432),
    user: process.env.PGUSER ?? 'postgres',
    password: process.env.PGPASSWORD ?? 'postgres',
    database: process.env.PGDATABASE ?? 'estimation',
    ...overrides,
  });
}
