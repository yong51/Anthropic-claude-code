import { test, before, beforeEach, after } from 'node:test';
import assert from 'node:assert/strict';
import { Pool } from 'pg';
import { createPool } from '../src/db';
import { WalletService, InsufficientBalanceError } from '../src/walletService';

let pool: Pool;
let wallet: WalletService;
let testPlayerId: string;

before(async () => {
  pool = createPool({ database: process.env.PGDATABASE ?? 'estimation_test' });
  wallet = new WalletService(pool);
});

after(async () => {
  await pool.end();
});

beforeEach(async () => {
  // Clean slate for every test — truncate in FK-safe order.
  await pool.query('TRUNCATE wallet_transactions, purchase_receipts, wallets, players CASCADE');
  const result = await pool.query<{ id: string }>('INSERT INTO players DEFAULT VALUES RETURNING id');
  testPlayerId = result.rows[0].id;
});

test('WalletService: a new player has a zero balance', async () => {
  const balance = await wallet.getBalance(testPlayerId);
  assert.equal(balance, 0);
});

test('WalletService: applyTransaction credits coins and returns the correct balance_after', async () => {
  const tx = await wallet.applyTransaction({
    playerId: testPlayerId,
    type: 'reward',
    coinDelta: 500,
    reference: 'test-reward',
  });

  assert.equal(tx.coinDelta, 500);
  assert.equal(tx.balanceAfter, 500);

  const balance = await wallet.getBalance(testPlayerId);
  assert.equal(balance, 500);
});

test('WalletService: multiple transactions accumulate correctly', async () => {
  await wallet.applyTransaction({ playerId: testPlayerId, type: 'reward', coinDelta: 1000 });
  await wallet.applyTransaction({ playerId: testPlayerId, type: 'purchase', coinDelta: 5000 });
  await wallet.applyTransaction({ playerId: testPlayerId, type: 'spend', coinDelta: -2000 });

  const balance = await wallet.getBalance(testPlayerId);
  assert.equal(balance, 4000);
});

test('WalletService: spend() throws InsufficientBalanceError rather than allowing a negative balance', async () => {
  await wallet.applyTransaction({ playerId: testPlayerId, type: 'reward', coinDelta: 100 });

  await assert.rejects(() => wallet.spend(testPlayerId, 500), InsufficientBalanceError);

  // Balance must be unchanged after the rejected spend.
  const balance = await wallet.getBalance(testPlayerId);
  assert.equal(balance, 100);
});

test('WalletService: spend() rejects non-positive amounts', async () => {
  await assert.rejects(() => wallet.spend(testPlayerId, 0));
  await assert.rejects(() => wallet.spend(testPlayerId, -50));
});

test('WalletService: getTransactionHistory returns transactions newest-first', async () => {
  await wallet.applyTransaction({ playerId: testPlayerId, type: 'reward', coinDelta: 100, reference: 'first' });
  await wallet.applyTransaction({ playerId: testPlayerId, type: 'reward', coinDelta: 200, reference: 'second' });

  const history = await wallet.getTransactionHistory(testPlayerId);
  assert.equal(history.length, 2);
  assert.equal(history[0].reference, 'second'); // most recent first
  assert.equal(history[1].reference, 'first');
});

test('WalletService: concurrent applyTransaction calls do not corrupt the balance (race condition safety)', async () => {
  // Fire 20 concurrent +10 credits at the same player. Without the row
  // lock (FOR UPDATE) in applyTransactionWithinTx, this classic race
  // condition would very likely lose some updates under real concurrency.
  const concurrentCredits = Array.from({ length: 20 }, () =>
    wallet.applyTransaction({ playerId: testPlayerId, type: 'reward', coinDelta: 10 })
  );

  await Promise.all(concurrentCredits);

  const balance = await wallet.getBalance(testPlayerId);
  assert.equal(balance, 200, 'all 20 concurrent +10 credits must be reflected with none lost');

  const history = await wallet.getTransactionHistory(testPlayerId, 100);
  assert.equal(history.length, 20, 'every concurrent transaction must have its own ledger row');
});
