import { createPool } from './db';
import { createApp } from './server';
import { MockReceiptValidator } from './purchaseService';

export { WalletService, InsufficientBalanceError, WalletServiceError } from './walletService';
export { PurchaseService, PurchaseError, MockReceiptValidator } from './purchaseService';
export type { ReceiptValidator, ReceiptValidationRequest, ReceiptValidationResult } from './purchaseService';
export { createApp } from './server';
export { createPool } from './db';

if (require.main === module) {
  const pool = createPool();
  // NOTE: swap MockReceiptValidator for real Apple/Google/Stripe validators
  // before deploying to any real environment — see purchaseService.ts.
  const app = createApp(pool, new MockReceiptValidator());
  const PORT = Number(process.env.PORT ?? 8081);
  app.listen(PORT, () => {
    // eslint-disable-next-line no-console
    console.log(`Wallet service listening on http://localhost:${PORT}`);
  });
}
