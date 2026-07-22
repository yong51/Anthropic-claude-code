import express, { Express, Request, Response } from 'express';
import { Pool } from 'pg';
import { WalletService, InsufficientBalanceError, WalletServiceError } from './walletService';
import { PurchaseService, PurchaseError, ReceiptValidator } from './purchaseService';

export function createApp(pool: Pool, validator: ReceiptValidator): Express {
  const wallet = new WalletService(pool);
  const purchases = new PurchaseService(pool, wallet, validator);

  const app = express();
  app.use(express.json());

  app.get('/players/:playerId/wallet', async (req: Request, res: Response) => {
    const { playerId } = req.params;
    const balance = await wallet.getBalance(playerId);
    res.json({ playerId, coinBalance: balance });
  });

  app.get('/players/:playerId/wallet/transactions', async (req: Request, res: Response) => {
    const { playerId } = req.params;
    const limit = req.query.limit ? Number(req.query.limit) : 50;
    const history = await wallet.getTransactionHistory(playerId, limit);
    res.json({ playerId, transactions: history });
  });

  app.post('/players/:playerId/wallet/spend', async (req: Request, res: Response) => {
    const { playerId } = req.params;
    const { amount, reference } = req.body as { amount: number; reference?: string };

    try {
      const transaction = await wallet.spend(playerId, amount, reference);
      res.json({ status: 'ok', transaction });
    } catch (err) {
      if (err instanceof InsufficientBalanceError) {
        res.status(409).json({ error: err.message });
      } else if (err instanceof WalletServiceError) {
        res.status(400).json({ error: err.message });
      } else {
        res.status(500).json({ error: 'Internal server error' });
      }
    }
  });

  app.post('/purchases', async (req: Request, res: Response) => {
    const { provider, receiptId, playerId, productId } = req.body as {
      provider: string;
      receiptId: string;
      playerId: string;
      productId: string;
    };

    try {
      const result = await purchases.processPurchase({
        provider: provider as any,
        receiptId,
        playerId,
        productId,
      });
      res.json(result);
    } catch (err) {
      if (err instanceof PurchaseError) {
        res.status(422).json({ error: err.message });
      } else {
        res.status(500).json({ error: 'Internal server error' });
      }
    }
  });

  return app;
}
