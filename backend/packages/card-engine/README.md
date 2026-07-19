# Estimation Card Engine

Server-authoritative core game logic for the Estimation card game (Phase 1,
Sprint 2 of the project roadmap). Pure TypeScript, zero runtime dependencies,
zero I/O — designed to run inside a Node/Go game server as the single source
of truth for deck/bid/trick/score logic.

## What's included

| Module | Responsibility |
|---|---|
| `src/types.ts` | Core domain types (Card, Suit, Trump, Bid, RoundResult, etc.) |
| `src/deck.ts` | Deck construction, shuffling (injectable RNG for deterministic tests), dealing |
| `src/bidding.ts` | Bid validation (min 4 tricks, trump-tie-breaking, outbidding rules) and auction resolution |
| `src/trick.ts` | Follow-suit validation and trick-winner resolution (trump-aware) |
| `src/scoring.ts` | Full round scoring engine implementing the score table from the design doc |
| `src/match.ts` | Orchestrates a complete round from a decided bid + played tricks into a final score |

## Running it

```bash
npm install
npm test          # type-checks, compiles, and runs all 39 tests
npm run typecheck  # type-check only, no build/run
npm run build      # compiles to dist/
```

All 39 tests currently pass. Tests use Node's built-in test runner
(`node:test` + `node:assert/strict`) — no Jest/Mocha dependency needed.

## Design assumptions flagged for confirmation

The original design doc's scoring table (Round Score, Tricks Amount,
Caller/With, Only Winner/Loser, Each Risk, Dash Call ±25/±33) doesn't fully
specify every edge case. `src/scoring.ts` has a large comment block at the
top documenting exactly which interpretation was implemented and why. If the
real intended rules differ in any specific case, **only `scoring.ts` needs
to change** — bidding and trick resolution are rules-agnostic and don't
encode any scoring assumptions.

Specifically flagged:
- How "Dash Call" relates to a normal bid (modeled as an optional
  declaration a bidder can attach, with two variants: 'over' and 'under',
  matching the two distinct scoring rows in the design doc).
- What "Each Risk" means operationally (modeled as an optional per-player
  boolean flag with a success/failure outcome, not yet wired into the
  bidding phase itself — this is a Phase 3 concept per the roadmap).

## How this plugs into the rest of the architecture

Per the GDD (§8, §16 Sprint 8 note): the game server calls `validatePlay`
and `validateBidAction` in real time as each client action arrives — this is
what makes the server authoritative rather than trusting the Unity client.
`completeRound` is called once, at the end of a round, with the already-
validated, already-recorded sequence of events, to compute the final score
that gets written into `match_history` / `player_stats_summary` (per §14)
and used to update RP (§17 Sprint 1) — all as part of one atomic
match-end transaction, not independent racing writes.

## Not included here (by design)

This package is intentionally scoped to pure game rules. It does **not**
include: networking/WebSocket handling, the Postgres persistence layer,
Firebase auth/matchmaking, or the Unity client. Those are separate pieces
of the roadmap (§8, §9, §16) — this engine is the foundation they all call
into.
