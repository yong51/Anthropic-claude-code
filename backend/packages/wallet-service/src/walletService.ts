import { Pool, PoolClient } from 'pg';

export class InsufficientBalanceError extends Error {}
export class WalletServiceError extends Error {}

export interface WalletTransactionRecord {
  id: string;
  playerId: string;
  type: 'purchase' | 'reward' | 'spend' | 'refund';
  coinDelta: number;
  reference: string | null;
  balanceAfter: number;
  createdAt: Date;
}

/**
 * All coin balance mutations go through this class. It is the ONLY code
 * path in the whole backend allowed to write to `wallets` or
 * `wallet_transactions` — the game server, collectibles service, etc.
 * all call into this service rather than writing to those tables
 * directly. That single choke point is what keeps the ledger consistent.
 */
export class WalletService {
  constructor(private readonly pool: Pool) {}

  /** Ensures a wallet row exists for a player (idempotent). */
  async ensureWallet(playerId: string): Promise<void> {
    await this.pool.query(
      `INSERT INTO wallets (player_id, coin_balance)
       VALUES ($1, 0)
       ON CONFLICT (player_id) DO NOTHING`,
      [playerId]
    );
  }

  async getBalance(playerId: string): Promise<number> {
    const result = await this.pool.query<{ coin_balance: string }>(
      `SELECT coin_balance FROM wallets WHERE player_id = $1`,
      [playerId]
    );
    if (result.rowCount === 0) return 0;
    return Number(result.rows[0].coin_balance);
  }

  /**
   * Credits (or debits, with a negative amount) a player's wallet
   * atomically: locks the wallet row, computes the new balance, writes
   * both the updated balance AND an immutable ledger row in one
   * transaction. Throws InsufficientBalanceError if a debit would take
   * the balance negative (the `wallets.coin_balance >= 0` DB constraint
   * is the last line of defense, but we check first for a clean error).
   */
  async applyTransaction(params: {
    playerId: string;
    type: WalletTransactionRecord['type'];
    coinDelta: number;
    reference?: string;
  }): Promise<WalletTransactionRecord> {
    const client = await this.pool.connect();
    try {
      await client.query('BEGIN');
      const record = await this.applyTransactionWithinTx(client, params);
      await client.query('COMMIT');
      return record;
    } catch (err) {
      await client.query('ROLLBACK');
      throw err;
    } finally {
      client.release();
    }
  }

  /**
   * Same as applyTransaction, but runs within an ALREADY-OPEN transaction
   * on a client the caller controls. Use this when a wallet mutation must
   * be part of a larger atomic operation (e.g., "credit coins AND grant a
   * collectible in one all-or-nothing transaction").
   */
  async applyTransactionWithinTx(
    client: PoolClient,
    params: {
      playerId: string;
      type: WalletTransactionRecord['type'];
      coinDelta: number;
      reference?: string;
    }
  ): Promise<WalletTransactionRecord> {
    const { playerId, type, coinDelta, reference } = params;

    await client.query(
      `INSERT INTO wallets (player_id, coin_balance) VALUES ($1, 0) ON CONFLICT (player_id) DO NOTHING`,
      [playerId]
    );

    const lockResult = await client.query<{ coin_balance: string }>(
      `SELECT coin_balance FROM wallets WHERE player_id = $1 FOR UPDATE`,
      [playerId]
    );

    const currentBalance = Number(lockResult.rows[0].coin_balance);
    const newBalance = currentBalance + coinDelta;

    if (newBalance < 0) {
      throw new InsufficientBalanceError(
        `Player ${playerId} has ${currentBalance} coins, cannot apply delta of ${coinDelta}`
      );
    }

    await client.query(`UPDATE wallets SET coin_balance = $1, updated_at = now() WHERE player_id = $2`, [
      newBalance,
      playerId,
    ]);

    const insertResult = await client.query<{
      id: string;
      player_id: string;
      type: WalletTransactionRecord['type'];
      coin_delta: string;
      reference: string | null;
      balance_after: string;
      created_at: Date;
    }>(
      `INSERT INTO wallet_transactions (player_id, type, coin_delta, reference, balance_after)
       VALUES ($1, $2, $3, $4, $5)
       RETURNING id, player_id, type, coin_delta, reference, balance_after, created_at`,
      [playerId, type, coinDelta, reference ?? null, newBalance]
    );

    const row = insertResult.rows[0];
    return {
      id: row.id,
      playerId: row.player_id,
      type: row.type,
      coinDelta: Number(row.coin_delta),
      reference: row.reference,
      balanceAfter: Number(row.balance_after),
      createdAt: row.created_at,
    };
  }

  /** Convenience wrapper for spending coins (e.g., buying a cosmetic). */
  async spend(playerId: string, amount: number, reference?: string): Promise<WalletTransactionRecord> {
    if (amount <= 0) {
      throw new WalletServiceError(`Spend amount must be positive, got ${amount}`);
    }
    return this.applyTransaction({ playerId, type: 'spend', coinDelta: -amount, reference });
  }

  async getTransactionHistory(playerId: string, limit = 50): Promise<WalletTransactionRecord[]> {
    const result = await this.pool.query(
      `SELECT id, player_id, type, coin_delta, reference, balance_after, created_at
       FROM wallet_transactions
       WHERE player_id = $1
       ORDER BY created_at DESC
       LIMIT $2`,
      [playerId, limit]
    );
    return result.rows.map((row) => ({
      id: row.id,
      playerId: row.player_id,
      type: row.type,
      coinDelta: Number(row.coin_delta),
      reference: row.reference,
      balanceAfter: Number(row.balance_after),
      createdAt: row.created_at,
    }));
  }
}
