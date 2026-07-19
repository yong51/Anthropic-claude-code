# Estimation Backend Monorepo

Server-side code for the Estimation card game (Egypt/Arab-region market,
virtual-economy-only monetization per the GDD's compliance framework).

**Test status at time of packaging: 62/62 passing across all packages.**

## Packages

| Package | What it is | Tests |
|---|---|---|
| `packages/card-engine` | Pure game rules: deck, bidding, trick resolution, scoring. Zero dependencies, zero I/O. | 39 |
| `packages/game-server` | WebSocket server + `TableSession` state machine wrapping the card engine for live 4-player rounds. Server-authoritative. | 10 (incl. 2 real end-to-end WebSocket tests) |
| `packages/wallet-service` | Postgres-backed coin wallet (atomic ledger) + idempotent purchase/receipt processing + Express API. | 13 (integration tests against real Postgres) |

## Prerequisites

- Node.js 20+ (uses the built-in `node:test` runner — no Jest needed)
- PostgreSQL 14+ (only needed for `wallet-service` tests/runtime)

## Setup

```bash
npm install          # installs all workspace packages
```

## Building & testing

```bash
# Card engine (no DB needed)
npm run build --workspace=@estimation/card-engine
npm test  --workspace=@estimation/card-engine

# Game server (no DB needed; builds on card-engine — build that first)
npm test  --workspace=@estimation/game-server

# Wallet service (needs a running Postgres and these env vars)
export PGHOST=localhost PGPORT=5432 PGUSER=postgres PGPASSWORD=yourpass PGDATABASE=estimation_test
npm run build --workspace=@estimation/wallet-service
node packages/wallet-service/dist/migrate.js   # apply schema
npm test  --workspace=@estimation/wallet-service
```

## Running the services

```bash
# Game server (WebSocket, default port 8080)
node packages/game-server/dist/src/index.js

# Wallet service (HTTP, default port 8081)
node packages/wallet-service/dist/src/index.js
```

## Key design decisions (see GDD for full context)

1. **Server-authoritative everything.** Hands live in server memory only;
   each client receives exclusively its own hand. Every bid and card play
   is re-validated server-side against real game state.
2. **One choke point for money.** Only `WalletService` writes to
   `wallets`/`wallet_transactions`. Balance updates and ledger rows are
   written in one row-locked transaction (verified by a 20-way concurrency
   test).
3. **Idempotent purchases.** `purchase_receipts` has a
   `UNIQUE(provider, receipt_id)` constraint; resubmitted or concurrently
   retried receipts credit exactly once (verified by a 5-way concurrent
   race test).
4. **Pluggable receipt validation.** `ReceiptValidator` is an interface.
   Tests use `MockReceiptValidator`; production must swap in real
   Apple App Store Server API / Google Play Developer API / Stripe
   webhook-signature validators (implementation notes are in
   `purchaseService.ts`).

## Known bug fixed during development

The first version of `TableSession.submitCardPlay` sent the *stale*
lead-suit (from before the current play was recorded) in the `play_turn`
message to the next player — meaning the second player of every trick was
told there was no led suit yet. Caught by the full-round integration test,
fixed, and covered. Left in the git-less history here as a reminder of why
the "play a whole round through the real state machine" test exists.

## What is intentionally NOT here yet

Per the GDD roadmap: Firebase auth/matchmaking, Agora voice, the
collectibles service (schema is designed in the GDD §4/§14), championship
service, Unity client, and real payment-provider validators. Each is a
subsequent sprint on top of this foundation.
