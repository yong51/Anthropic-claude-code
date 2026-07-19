-- Wallet & Purchase Service schema.
--
-- NOTE: In production this service shares a database with the rest of the
-- platform, so `players` already exists (created by the Auth service). For
-- this standalone, independently-testable package, we create a minimal
-- `players` stub table so foreign keys are real and enforced rather than
-- commented-out placeholders.

CREATE TABLE IF NOT EXISTS players (
    id          UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    created_at  TIMESTAMPTZ NOT NULL DEFAULT now()
);

-- Denormalized current balance per player — fast to read, always updated
-- in the SAME transaction as the append-only ledger row below, with the
-- row locked (SELECT ... FOR UPDATE) to make concurrent credits/debits safe.
CREATE TABLE IF NOT EXISTS wallets (
    player_id       UUID PRIMARY KEY REFERENCES players(id),
    coin_balance    BIGINT NOT NULL DEFAULT 0 CHECK (coin_balance >= 0),
    updated_at      TIMESTAMPTZ NOT NULL DEFAULT now()
);

-- Append-only, immutable transaction ledger. This is the source of truth
-- for auditing/support/dispute-resolution — `wallets.coin_balance` is a
-- derived cache that must always match the sum of this table's coin_delta
-- for a given player (enforced by application logic, not by the DB).
CREATE TABLE IF NOT EXISTS wallet_transactions (
    id              UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    player_id       UUID NOT NULL REFERENCES players(id),
    type            VARCHAR(20) NOT NULL CHECK (type IN ('purchase','reward','spend','refund')),
    coin_delta      BIGINT NOT NULL,
    reference       VARCHAR(255),
    balance_after   BIGINT NOT NULL,
    created_at      TIMESTAMPTZ NOT NULL DEFAULT now()
);

CREATE INDEX IF NOT EXISTS idx_wallet_transactions_player ON wallet_transactions(player_id, created_at);

-- Tracks every purchase receipt we've ever processed, keyed by a
-- provider-specific receipt/transaction ID. This is what makes purchase
-- crediting idempotent: if the same receipt is submitted twice (client
-- retry, webhook redelivery, etc.), the second attempt is a no-op rather
-- than double-crediting coins.
CREATE TABLE IF NOT EXISTS purchase_receipts (
    id              UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    provider        VARCHAR(20) NOT NULL CHECK (provider IN ('apple','google','stripe','mock')),
    receipt_id      VARCHAR(255) NOT NULL,
    player_id       UUID NOT NULL REFERENCES players(id),
    coin_amount     BIGINT NOT NULL,
    processed_at    TIMESTAMPTZ NOT NULL DEFAULT now(),
    UNIQUE (provider, receipt_id)
);
