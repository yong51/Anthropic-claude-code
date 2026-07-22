import { test, before, beforeEach, after } from 'node:test';
import assert from 'node:assert/strict';
import { Pool } from 'pg';
import { createPool } from '../src/db';
import { WalletService } from '../src/walletService';
import { PurchaseService, PurchaseError, MockReceiptValidator } from '../src/purchaseService';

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
  await pool.query('TRUNCATE wallet_transactions, purchase_receipts, wallets, players CASCADE');
  const result = await pool.query<{ id: string }>('INSERT INTO players DEFAULT VALUES RETURNING id');
  testPlayerId = result.rows[0].id;
});

test('PurchaseService: a valid receipt credits the correct coin amount', async () => {
  const purchases = new PurchaseService(pool, wallet, new MockReceiptValidator());

  const result = await purchases.processPurchase({
    provider: 'mock',
    receiptId: 'receipt-001',
    playerId: testPlayerId,
    productId: 'coins_10000',
  });

  assert.equal(result.status, 'credited');
  assert.equal(result.coinAmount, 10000);

  const balance = await wallet.getBalance(testPlayerId);
  assert.equal(balance, 10000);
});

test('PurchaseService: an invalid receipt is rejected and credits nothing', async () => {
  const validator = new MockReceiptValidator(new Set(['bad-receipt']));
  const purchases = new PurchaseService(pool, wallet, validator);

  await assert.rejects(
    () =>
      purchases.processPurchase({
        provider: 'mock',
        receiptId: 'bad-receipt',
        playerId: testPlayerId,
        productId: 'coins_10000',
      }),
    PurchaseError
  );

  const balance = await wallet.getBalance(testPlayerId);
  assert.equal(balance, 0);
});

test('PurchaseService: an unknown productId fails validation even with a legitimate-looking receipt', async () => {
  const purchases = new PurchaseService(pool, wallet, new MockReceiptValidator());

  await assert.rejects(() =>
    purchases.processPurchase({
      provider: 'mock',
      receiptId: 'receipt-002',
      playerId: testPlayerId,
      productId: 'coins_999999999', // not in the trusted catalog
    })
  );
});

test('PurchaseService: submitting the SAME receipt twice only credits coins once (idempotency)', async () => {
  const purchases = new PurchaseService(pool, wallet, new MockReceiptValidator());

  const first = await purchases.processPurchase({
    provider: 'mock',
    receiptId: 'receipt-repeat',
    playerId: testPlayerId,
    productId: 'coins_22500',
  });
  assert.equal(first.status, 'credited');

  // Simulate a client retry or a webhook redelivery of the exact same receipt.
  const second = await purchases.processPurchase({
    provider: 'mock',
    receiptId: 'receipt-repeat',
    playerId: testPlayerId,
    productId: 'coins_22500',
  });
  assert.equal(second.status, 'already_processed');
  assert.equal(second.coinAmount, 22500);

  // Critically: the balance must reflect ONE credit, not two.
  const balance = await wallet.getBalance(testPlayerId);
  assert.equal(balance, 22500);
});

test('PurchaseService: the same receiptId from a DIFFERENT provider is treated as a distinct receipt', async () => {
  const purchases = new PurchaseService(pool, wallet, new MockReceiptValidator());

  await purchases.processPurchase({
    provider: 'mock',
    receiptId: 'shared-id-123',
    playerId: testPlayerId,
    productId: 'coins_10000',
  });

  // Different provider, same receiptId string — should NOT be treated as
  // a duplicate, since (provider, receiptId) together form the real key.
  const second = await purchases.processPurchase({
    provider: 'stripe',
    receiptId: 'shared-id-123',
    playerId: testPlayerId,
    productId: 'coins_10000',
  });

  assert.equal(second.status, 'credited');

  const balance = await wallet.getBalance(testPlayerId);
  assert.equal(balance, 20000, 'both distinct (provider, receiptId) purchases should be credited');
});

test('PurchaseService: concurrent submission of the same receipt only credits once (idempotency under a race)', async () => {
  const purchases = new PurchaseService(pool, wallet, new MockReceiptValidator());

  const attempt = () =>
    purchases.processPurchase({
      provider: 'mock',
      receiptId: 'race-receipt',
      playerId: testPlayerId,
      productId: 'coins_10000',
    });

  // Fire the same receipt 5 times concurrently, simulating a flaky client
  // retrying a purchase request it thinks failed. At most one of these
  // should actually result in a DB-level insert; concurrent duplicates
  // racing past the idempotency check are expected to fail the receipt's
  // UNIQUE(provider, receipt_id) constraint and should be handled, not
  // crash the process.
  const results = await Promise.allSettled([attempt(), attempt(), attempt(), attempt(), attempt()]);

  const balance = await wallet.getBalance(testPlayerId);
  assert.equal(balance, 10000, 'exactly one credit of 10000 must be applied regardless of concurrent retries');

  // At least one attempt must have succeeded outright.
  const fulfilled = results.filter((r) => r.status === 'fulfilled');
  assert.ok(fulfilled.length >= 1);
});
