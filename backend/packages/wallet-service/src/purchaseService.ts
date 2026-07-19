import { Pool } from 'pg';
import { WalletService, WalletTransactionRecord } from './walletService';

export type ReceiptProvider = 'apple' | 'google' | 'stripe' | 'mock';

export interface ReceiptValidationRequest {
  provider: ReceiptProvider;
  receiptId: string;
  playerId: string;
  /** The coin pack SKU the client claims to have purchased, e.g. "coins_10000". */
  productId: string;
}

export interface ReceiptValidationResult {
  valid: boolean;
  /** Resolved coin amount for the validated product — the validator decides
   *  this from ITS OWN trusted product catalog, never trusts a client-sent amount. */
  coinAmount: number;
}

/**
 * Pluggable receipt validation. Swap in a real implementation per
 * provider in production:
 *   - Apple: call the App Store Server API `/inApps/v1/transactions/{id}`
 *     (or verifyReceipt for the legacy flow) and check status + productId.
 *   - Google: call the Play Developer API `purchases.products.get` and
 *     check purchaseState.
 *   - Stripe: verify the webhook signature and check the PaymentIntent's
 *     status is 'succeeded'.
 *
 * The MockReceiptValidator below is what the automated tests use — it
 * lets us verify the WHOLE purchase flow (idempotency, atomic crediting,
 * error handling) without needing real sandbox credentials for every
 * provider in CI.
 */
export interface ReceiptValidator {
  validate(request: ReceiptValidationRequest): Promise<ReceiptValidationResult>;
}

/** A fixed, trusted product catalog — mirrors what a real validator would
 *  look up server-side rather than trusting any client-supplied amount. */
const MOCK_PRODUCT_CATALOG: Record<string, number> = {
  coins_10000: 10000,
  coins_22500: 22500,
  coins_35000: 35000,
  coins_50000: 50000,
};

export class MockReceiptValidator implements ReceiptValidator {
  /** Receipt IDs in this set simulate a provider rejecting the receipt (fraud, refunded, etc.). */
  constructor(private readonly invalidReceiptIds: Set<string> = new Set()) {}

  async validate(request: ReceiptValidationRequest): Promise<ReceiptValidationResult> {
    if (this.invalidReceiptIds.has(request.receiptId)) {
      return { valid: false, coinAmount: 0 };
    }
    const coinAmount = MOCK_PRODUCT_CATALOG[request.productId];
    if (coinAmount === undefined) {
      return { valid: false, coinAmount: 0 };
    }
    return { valid: true, coinAmount };
  }
}

export class PurchaseError extends Error {}

export interface PurchaseResult {
  status: 'credited' | 'already_processed';
  transaction: WalletTransactionRecord | null;
  coinAmount: number;
}

export class PurchaseService {
  constructor(
    private readonly pool: Pool,
    private readonly wallet: WalletService,
    private readonly validator: ReceiptValidator
  ) {}

  /**
   * Processes a purchase end to end:
   *  1. Idempotency check — has this exact (provider, receiptId) already
   *     been processed? If so, return the prior result without crediting
   *     again (handles client retries / webhook redelivery safely).
   *  2. Validate the receipt with the provider (or mock, in tests).
   *  3. If valid: atomically record the receipt AND credit the wallet in
   *     ONE database transaction — either both happen or neither does.
   */
  async processPurchase(request: ReceiptValidationRequest): Promise<PurchaseResult> {
    const existing = await this.pool.query(
      `SELECT coin_amount FROM purchase_receipts WHERE provider = $1 AND receipt_id = $2`,
      [request.provider, request.receiptId]
    );

    if (existing.rowCount && existing.rowCount > 0) {
      return {
        status: 'already_processed',
        transaction: null,
        coinAmount: Number(existing.rows[0].coin_amount),
      };
    }

    const validation = await this.validator.validate(request);
    if (!validation.valid) {
      throw new PurchaseError(
        `Receipt ${request.receiptId} from ${request.provider} failed validation`
      );
    }

    const client = await this.pool.connect();
    try {
      await client.query('BEGIN');

      await client.query(
        `INSERT INTO purchase_receipts (provider, receipt_id, player_id, coin_amount)
         VALUES ($1, $2, $3, $4)`,
        [request.provider, request.receiptId, request.playerId, validation.coinAmount]
      );

      const transaction = await this.wallet.applyTransactionWithinTx(client, {
        playerId: request.playerId,
        type: 'purchase',
        coinDelta: validation.coinAmount,
        reference: `${request.provider}:${request.receiptId}`,
      });

      await client.query('COMMIT');

      return { status: 'credited', transaction, coinAmount: validation.coinAmount };
    } catch (err) {
      await client.query('ROLLBACK');
      throw err;
    } finally {
      client.release();
    }
  }
}
