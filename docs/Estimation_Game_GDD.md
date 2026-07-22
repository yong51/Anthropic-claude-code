# Estimation Card Game — Full Game Design Document
**Target Market:** Egypt (primary) → Arab region (expansion)
**Platform:** iOS + Android (Unity)
**Doc Version:** 1.1

---

## 0. Implementation Status (v1.1 update)

The following pieces of this GDD now exist as real, tested code
(delivered as `estimation-backend.zip`, a Node/TypeScript monorepo):

| GDD Section | Package | Status |
|---|---|---|
| §2 Core Gameplay Rules | `packages/card-engine` | ✅ Built — 39 tests passing (deck, bidding, trick resolution, full scoring table incl. Dash Call and all-pass double-score) |
| §8.3 Game Server (Phase 1 Sprint 3) | `packages/game-server` | ✅ Built — 10 tests passing incl. 2 end-to-end tests with live WebSocket clients; server-authoritative TableSession state machine |
| §9 Wallet + Purchase Flow (Phase 1 Sprint 5) | `packages/wallet-service` | ✅ Built — 13 integration tests passing against real PostgreSQL 16; atomic row-locked ledger, idempotent receipt processing, Express API |

Notes carried out of implementation:
- Two scoring-rule interpretations (Dash Call variants, "Each Risk")
  are explicitly flagged as assumptions in `card-engine/src/scoring.ts`
  and need game-design confirmation; only that one file changes if the
  intended rules differ.
- A real protocol bug (stale lead-suit sent to the next player) was
  caught by the integration tests and fixed — the test that caught it is
  retained as a permanent regression guard.
- `wallet-service` ships with a `MockReceiptValidator`; real Apple/
  Google/Stripe validators must be swapped in before any production
  deployment (interface + implementation notes in `purchaseService.ts`).

Still to build (per roadmap): Firebase auth/matchmaking, Agora voice +
moderation, collectibles service, championships, profile history,
sharing, ranked/RP, anti-cheat jobs, all Unity client work, and store
submission.

---

## 1. Game Overview

A 4-player trick-taking card game (Estimation/Trix family) with bidding, live voice chat, ranked progression, and a virtual economy. No real-money gambling or cash payouts — monetization is entirely IAP-based (coins, subscriptions, cosmetics).

**Core Pillars:**
- Skill-based bidding & trick-taking (not chance-based → keeps it outside gambling classification)
- Social competitive play (voice chat, friends, championships)
- Long-term progression (levels → collectibles → rank)
- Compliant monetization (virtual currency only, non-transferable, non-cashable)

---

## 2. Core Gameplay Rules

### 2.1 Basics
- 4 players, each dealt 13 cards from a standard 52-card deck.
- Play proceeds counter-clockwise; each player must follow suit if able.
- Modes: **Single** (every player for themselves) or **Couple** (2v2 partnerships).
- Table sizes: **Micro** (short), **Mini** (medium), **Full** (18 rounds: 13 Normal + 5 Color rounds).

### 2.2 Card & Suit Values
- Card rank (high→low): A, K, Q, J, 10, 9, 8, 7, 6, 5, 4, 3, 2
- Suit strength (high→low): **Sans** (no trump) > Spades > Hearts > Diamonds > Clubs

### 2.3 Bidding Phase
- Before bidding, players are asked: **"Dash Call?"** (Yes/No) — a special high-risk/high-reward call.
- A bid = number of tricks (minimum 4) + a trump suit.
- Higher trump suit beats an equal trick-count bid from another player.
- If all players pass, the round is skipped and the **next round starts at double score**.

### 2.4 Scoring
| Outcome | Win | Loss |
|---|---|---|
| Round Score | +10 | -10 |
| Tricks Amount | +Tricks | -Tricks |
| Caller / With | +10 | -10 |
| Only Winner/Loser | +10 | -10 |
| Each Risk | +10 | -10 |
| (+) Dash Call | +25 | -25 |
| (-) Dash Call | +33 | -33 |

### 2.5 Match Structure
- Full mode = 18 rounds (13 Normal + 5 Color), all players compete against each other.
- Time controls: 5s (blitz), 10s, 20s per turn.
- Settings per table: Chat on/off, Spectate on/off, Password-protected tables.

---

## 3. Progression Systems

### 3.1 Player Level & XP
- XP earned per game (win/loss both grant XP, wins grant more).
- Level is separate from Rank — Level = lifetime engagement, Rank = competitive skill tier.
- Level gates: cosmetic unlocks, new avatar options, table themes.

### 3.2 Rank (Competitive Ladder)
- Tiers: Unranked → Bronze → Silver (2-star, 3-star...) → Gold → Platinum → Master.
- Rank Points (RP) gained/lost per ranked match based on win/loss and score margin.
- Higher tiers are locked until prior tier requirements are met (prevents rank inflation).
- **RP Boosters** (x2 / x3, time-limited, monthly usage cap) — IAP or subscription perk.

### 3.3 Achievements
- Milestone-based (Level 10/20/30/40/50...), one-time app install achievements, skill achievements (best win streak, etc.)
- Purely cosmetic/bragging rewards — badges, profile flair. No monetary value.

### 3.4 Championships
- Monthly recurring tournament ("Estimation Professionals League").
- Entry via ticket (earned or purchased with coins — **never cash**).
- Leaderboard tracked by rounds won + score; live countdown to entry deadline.
- **Prize pool is virtual only**: coins + RP, e.g., "#1 Winner: 250,000 coins + 10,000 RP."
- Daily/weekly challenge system (e.g., "Win 4 dash calls," "Win King with 100+ point difference") rewarding coins + XP.

---

## 4. Collectibles & Level Rewards (Off-Chain, NFT-Feel System)

See separate technical spec (already delivered) — summary:
- Every collectible (card back, table skin, avatar, badge) has a **serial number** and optional **max supply**, giving a "limited edition" collector feel without blockchain/crypto exposure.
- Unlock sources: `level`, `purchase`, `championship_reward`, `event`.
- Stored in Postgres (`collectible_definitions`, `player_collectibles`) — server-authoritative, atomic serial assignment via row-locking to prevent duplicates.
- Explicitly **non-transferable and non-tradeable** between players (stated in ToS) — keeps this a cosmetic/collection feature, not a financial instrument.
- Future option: mirror this schema on-chain for non-Egypt/non-GCC markets only, as a separate later product decision with its own legal review.

---

## 5. Monetization (Compliant Model)

### 5.1 Principles (non-negotiable)
- **No cash payouts, ever.** Coins/RP/collectibles have no real-world redemption value.
- All purchase language avoids "earn money," "cash prize," "withdraw" — use "Coins," "Rank Points," "Rewards."
- Coins are non-transferable between player accounts.

### 5.2 Revenue Streams
| Stream | Description |
|---|---|
| Coin packs | 10,000 to 500,000 coins, tiered pricing (EGP-denominated) |
| Golden/Silver Subscription | Remove ads, x2 coins, x2 XP, RP boosters, cosmetic "Stand Out" flair |
| Cosmetic store | Card skins, table skins, avatars, taunts/memes/clips (per-item micro-purchases) |
| RP Boosters | x2 (12h) / x3 (6h) RP multiplier, capped uses/month, resets monthly |
| Championship tickets | Optional paid entry (coins) for bonus championship formats |

### 5.3 Anti-Pay-to-Win Rule
- Purchases may only affect: cosmetics, XP/RP multipliers, convenience (extra table slots, chat features).
- Purchases must **never** affect: card draws, bidding advantage, opponent AI difficulty in ranked play.

---

## 6. Social & Voice Chat System

### 6.1 Voice
- Provider: **Agora** (fastest to integrate; migrate to self-hosted WebRTC SFU only past ~50k DAU for cost).
- Push-to-talk default; toggle to open-mic optional per table.
- **Disabled or delayed in ranked Couple mode** to prevent bid-signaling collusion between partners.

### 6.2 Moderation
- Mute / block / report per player, always available mid-game.
- Server-side voice session logs retained 30 days for dispute resolution only (not permanently stored).
- Custom Arabic + Egyptian-dialect abuse-word list (Agora's default filters are English-first) + human report review queue.
- Age gate at signup (13+/18+ per store policy); no chat data used for anything beyond moderation.

### 6.3 Social Features
- Friends list, invites, online status indicator.
- Spectate mode (toggleable per table).
- In-app chat (text) toggle per table, separate from voice.

---

## 7. Anti-Cheat Design

- **Server-authoritative game state** — the server holds the full deck/hand state; Unity client only ever receives *its own* hand + publicly visible table state. Never trust client-submitted card plays without server validation against the actual dealt hand.
- Randomized matchmaking for ranked solo play; partner mode ranked matches use randomized partner assignment (not player-selected) to reduce collusion incentive.
- Anomaly detection: flag statistically improbable win-rates, especially in Couple/ranked queues, for manual review.
- Voice or chat "signal words" detection is out of scope for v1 — rely on structural mitigations (randomized partners, no partner voice in ranked) instead of trying to police natural conversation.

---

## 8. Technical Architecture

### 8.1 Stack
| Layer | Choice | Reason |
|---|---|---|
| Client Engine | Unity | Cross-platform, mature 2D/UI tooling, huge asset ecosystem for card games |
| Realtime/Presence | Firebase (Auth, Realtime DB, Cloud Functions) | Fast to ship matchmaking, presence, push notifications |
| Transactional Data | PostgreSQL (via RDS/Supabase) | ACID guarantees for wallet, collectibles, championship ledger |
| Voice | Agora | Fast integration, built-in moderation hooks |
| Payments | Stripe (+ local EGP payment rails / app store IAP) | Strong fraud tooling, Connect API if ever needed for legitimate business payouts (e.g., sponsorship prizes) |
| Hosting | AWS (ECS/Fargate + RDS) | Mature game-server tooling (GameLift available if needed later) |
| Asset Delivery | Unity Addressables + CloudFront CDN | Ship new skins/characters without app store resubmission |
| Containerization | Docker | Fast, consistent deploys across environments |

### 8.2 High-Level Data Flow
```
[Unity Client]
   │  WebSocket/gRPC (game state)          Agora SDK (voice)         Stripe/IAP SDK
   ▼                                            ▼                        ▼
[Game Server — AWS ECS, Docker]          [Agora Voice Cloud]         [Stripe / App Store]
   │        │                                                              │
   ▼        ▼                                                              ▼
[Firebase: Auth, Presence,          [PostgreSQL: Wallet, Collectibles,   [Receipt validation
 Matchmaking, Push]                  Championship Ledger, Player Progress]  service]
```

### 8.3 Core Services (backend microservices)
1. **Auth Service** — Firebase Auth (Google/Facebook/Apple/Guest login).
2. **Matchmaking Service** — Firebase-backed, queues by rank tier + mode.
3. **Game Server** — authoritative card game logic, one instance per active table.
4. **Wallet Service** — Postgres-backed, isolated from game server; only this service writes to coin balances (prevents game logic bugs from creating currency exploits).
5. **Collectibles Service** — as previously specced (atomic serial assignment).
6. **Purchase/Receipt Service** — validates Apple/Google IAP receipts and Stripe webhooks before crediting the Wallet Service.
7. **Championship Service** — tournament scheduling, leaderboard aggregation, reward distribution (virtual only).
8. **Moderation Service** — report queue, mute/block state, Arabic abuse-word filtering hooks into Agora.

---

## 9. Purchase Flow (Coins → Collectible/Cosmetic)

1. Player taps "Buy" on a coin pack or cosmetic item in Unity.
2. Client requests a purchase session from **Purchase Service** (never talks to Stripe/App Store directly for balance changes).
3. Native IAP sheet (Apple/Google) or Stripe Checkout (web/direct) completes payment.
4. Purchase Service validates the receipt server-side (Apple `verifyReceipt` / Google Play Developer API / Stripe webhook signature check).
5. On valid receipt: Purchase Service calls **Wallet Service** to credit coins, or **Collectibles Service** to grant the cosmetic (with atomic serial assignment if applicable).
6. Client polls/refreshes balance from Wallet Service — **never trusts a locally-cached balance** as source of truth.
7. All transactions logged immutably (append-only ledger table) for support/dispute resolution and financial auditing.

```sql
CREATE TABLE wallet_transactions (
    id              UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    player_id       UUID NOT NULL REFERENCES players(id),
    type            VARCHAR(20) NOT NULL CHECK (type IN ('purchase','reward','spend','refund')),
    coin_delta      BIGINT NOT NULL,           -- positive or negative
    reference       VARCHAR(255),               -- e.g. IAP receipt ID, championship ID
    balance_after   BIGINT NOT NULL,
    created_at      TIMESTAMPTZ NOT NULL DEFAULT now()
);
```

---

## 10. Legal & Compliance Summary

| Risk Area | Status | Mitigation |
|---|---|---|
| Real-money gambling | Illegal for Egyptian nationals; no online licensing regime exists | Virtual currency only, no cash-out anywhere in or outside the app |
| Off-app cash settlement (Telegram/InstaPay) | Does not legalize the activity; adds unlicensed money-transmission risk | Not implemented — flagged and rejected during design phase |
| Cryptocurrency / NFTs | Effectively illegal in Egypt (CBE Law 194/2020); NFTs treated as crypto-adjacent | Off-chain collectible system built instead; real NFTs deferred to a separate future decision for non-Egypt markets only |
| App Store / Play Store policy | Gambling-adjacent language/mechanics risk rejection | No "earn money"/"cash prize"/"withdraw" language anywhere; virtual-only framing throughout |
| Voice chat abuse/minors | Ongoing risk in any live-voice product | Age gate, report/mute/block, moderation queue, Arabic-language filtering |

**This is not legal advice** — before public launch, have Egyptian counsel review: Terms of Service (non-transferability clauses), Privacy Policy (voice data retention), and payment provider terms (Stripe/local payment rails' gaming-app compliance requirements).

---

## 11. Roadmap / Milestones

**Phase 1 — Core Loop (Months 1–3)**
- Unity client: card game rules engine, bidding, scoring, Single + Full mode.
- Server-authoritative game server (AWS ECS).
- Firebase Auth + basic matchmaking.
- Coin wallet + basic IAP purchase flow.

**Phase 2 — Social & Progression (Months 3–5)**
- Agora voice integration + moderation tools.
- Level/XP system, achievements.
- Collectibles system (Postgres schema + serial assignment service).
- Cosmetic store (cards, tables, avatars).

**Phase 3 — Competitive Layer (Months 5–7)**
- Ranked ladder + RP system + RP boosters.
- Championship system (monthly tournaments, leaderboards).
- Anti-cheat: anomaly detection, randomized ranked partner assignment.

**Phase 4 — Polish & Launch (Months 7–9)**
- Full Arabic localization (MSA + Egyptian dialect voice/text).
- Subscription tiers (Golden/Silver).
- Legal review (ToS, privacy policy, payment compliance) with Egyptian counsel.
- Soft launch (Egypt) → phased Arab-region rollout.

**Phase 5 — Post-Launch (Ongoing)**
- Live-ops: seasonal cosmetics, events, daily/weekly challenges.
- Evaluate (separately, with legal counsel) whether a geofenced non-Egypt real-NFT collectible tier is worth pursuing.

---

## 12. Open Decisions Needing Your Input
1. Confirm Postgres hosting choice (AWS RDS vs. Supabase) — affects DevOps setup in Phase 1.
2. Decide subscription pricing tiers for Silver vs Golden (reference shows 199.99 EGP/month, 1,799.99 EGP/year for Golden — confirm Silver tier pricing/features).
3. Confirm whether Couple (2v2) ranked mode ships in Phase 1 or is deferred to reduce collusion-detection engineering scope at launch.

---

## 13. Phase 1 Sprint Breakdown (Core Loop, Months 1–3, ~6 x 2-week sprints)

Assumes a small team: 1 Unity/client dev, 1 backend dev, 1 shared QA/PM. Adjust parallelism if team is larger.

### Sprint 1 — Foundations & Repo Setup
**Goal:** Empty-but-running skeleton on both ends; team can deploy from day one.
- [ ] Unity project scaffold (folder structure, Addressables config, target iOS/Android build settings)
- [ ] Backend repo scaffold: Node/Go game-server skeleton + Dockerfile + docker-compose (local Postgres + Redis)
- [ ] AWS account setup: ECS/Fargate cluster (staging), RDS Postgres instance (staging), CI/CD pipeline (GitHub Actions → ECR → ECS)
- [ ] Firebase project setup: Auth (email + guest login first, social login later), Realtime DB rules
- [ ] Base Postgres schema migration tool set up (e.g., `node-pg-migrate` or `Flyway`)
- **Exit criteria:** Unity client can hit a "hello world" endpoint on the deployed game server; CI deploys on merge to `main`.

### Sprint 2 — Card Engine & Game Rules (server-authoritative)
**Goal:** Full round of Estimation playable via automated tests, no UI yet.
- [ ] Deck model, shuffle, deal (13 cards x 4 players) — server-side only
- [ ] Bidding phase logic: bid validation (min 4 tricks), trump hierarchy (Sans > Spades > Hearts > Diamonds > Clubs), pass handling, all-pass → double-score-next-round rule
- [ ] Dash Call flow (yes/no prompt before bidding, scoring impact: +25/-25 and +33/-33 cases)
- [ ] Trick-resolution logic: follow-suit enforcement, trick winner determination
- [ ] Scoring engine per the table in §2.4 (Round Score, Tricks Amount, Caller/With, Only Winner/Loser, Each Risk)
- [ ] Unit tests covering: normal round, all-pass round, dash call win/loss, edge case of no valid follow-suit card
- **Exit criteria:** A full 18-round Full-mode game can be simulated end-to-end via test harness with correct final scores.

### Sprint 3 — Networking & Matchmaking
**Goal:** Two real devices/emulators can join the same table and play a round live.
- [ ] WebSocket (or gRPC) protocol definition: join table, play card, receive table state, disconnect/reconnect handling
- [ ] Game server session management: one authoritative instance per active table, hosted on ECS
- [ ] Firebase-backed matchmaking queue (Quick Join): filter by mode (Single/Couple), table size (Micro/Mini/Full), time control (5/10/20s)
- [ ] Reconnect logic: player drops mid-round → server holds seat for grace period → auto-play or forfeit after timeout
- [ ] Basic Unity networking client: connect, send card play, render opponents' plays
- **Exit criteria:** 4 test devices can complete a full round together over the network, including one simulated disconnect/reconnect.

### Sprint 4 — Unity UI: Gameplay Screen
**Goal:** Playable, presentable table UI matching the reference screenshots' gameplay layout.
- [ ] Table UI: 4 player seats, hand fan display, played-card area, score/trick counters (per the "Game UI" reference: Player positions, Your Score, Rank Level, Tricks Amount, Game's Scores, Last Trick, Round Status, Round Trump, Turn Timer)
- [ ] Bidding UI: bid selector (trick count + trump suit), Dash Call yes/no modal
- [ ] Turn timer visual (5/10/20s countdown ring)
- [ ] Basic settings menu (audio sliders, language toggle EN/Franco/Arabic per reference screenshot)
- [ ] Caller indicator ("C" badge) and round status icons
- **Exit criteria:** A full round is playable start-to-finish through the actual Unity UI, not just test harness/logs.

### Sprint 5 — Wallet, IAP Skeleton, and Table Setup Flow
**Goal:** Players can configure a table (per the Game Mode / Rank / Time reference screen) and coins exist as a concept, even if store isn't final.
- [ ] Table creation/join UI: Game Mode selector (Micro/Mini/Full, Single/Couple), Rank filter, Time control selector, Cards/Table cosmetic preview slots (non-functional placeholders OK)
- [ ] Wallet Service (Postgres `wallet_transactions` table from §9) — deployed as isolated microservice
- [ ] Basic IAP integration: Apple/Google sandbox purchase → Purchase Service receipt validation → Wallet Service credit
- [ ] Player profile screen: coin balance display, games played, win/loss ratio (matches reference Profile screenshot fields)
- **Exit criteria:** A sandbox IAP purchase correctly and atomically credits a player's coin balance, verified via the `wallet_transactions` ledger.

### Sprint 6 — Stabilization, QA Pass, Internal Alpha
**Goal:** Phase 1 exit — playable internal alpha build.
- [ ] Load/stress test game server (simulate 50+ concurrent tables on staging ECS)
- [ ] Fix race conditions found in bidding/trick resolution under network latency/jitter
- [ ] Full regression pass on scoring engine against the §2.4 table (automated test suite)
- [ ] Crash reporting integration (Firebase Crashlytics)
- [ ] Internal alpha build distributed (TestFlight / Play Internal Testing) to core team
- **Exit criteria:** Phase 1 sign-off — a small internal group can play full ranked-free games end-to-end with no game-breaking bugs, and Sprint 2's Phase 2 kickoff (Agora voice, collectibles) can begin cleanly on top of this foundation.

### Cross-Sprint Ongoing Tasks
- Weekly playtest with the founding team (dogfooding) starting Sprint 3 onward.
- Keep a living risk log for anything touching money/collectibles — flag early if any feature drifts toward the compliance boundaries in §10.
- Localization strings pipeline set up by Sprint 4 even if Arabic translation itself happens later (avoids costly re-work).

---

## 14. Profile History Feature

### 14.1 Purpose
Give players a persistent, detailed record of their play — both for personal engagement ("look how far I've come") and as the data source for social sharing (§15). This extends the existing Profile screen (games played, win/loss ratio, best streak) with a full browsable history.

### 14.2 Data Model
```sql
-- One row per completed match (not per round — rounds are nested inside)
CREATE TABLE match_history (
    id                  UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    table_mode          VARCHAR(20) NOT NULL,     -- 'micro','mini','full'
    party_mode          VARCHAR(20) NOT NULL,     -- 'single','couple'
    is_ranked           BOOLEAN NOT NULL DEFAULT false,
    started_at          TIMESTAMPTZ NOT NULL,
    ended_at            TIMESTAMPTZ NOT NULL,
    winner_player_id    UUID REFERENCES players(id),  -- NULL if couple mode (see match_participants)
    round_count         INT NOT NULL
);

-- One row per player per match (handles both Single and Couple modes)
CREATE TABLE match_participants (
    id                  UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    match_id            UUID NOT NULL REFERENCES match_history(id),
    player_id           UUID NOT NULL REFERENCES players(id),
    final_score         INT NOT NULL,
    placement           INT NOT NULL,              -- 1st, 2nd, 3rd, 4th
    rp_delta            INT,                        -- rank points gained/lost, NULL if unranked
    xp_gained           INT NOT NULL DEFAULT 0,
    coins_gained        INT NOT NULL DEFAULT 0,
    best_round_streak   INT NOT NULL DEFAULT 0,     -- consecutive rounds won within this match
    dash_calls_won      INT NOT NULL DEFAULT 0,
    dash_calls_lost     INT NOT NULL DEFAULT 0
);

CREATE INDEX idx_match_participants_player ON match_participants(player_id, match_id);
```

### 14.3 Aggregated Stats (computed, cached for fast profile load)
```sql
-- Refreshed after each match via trigger or async job — avoids expensive
-- full-history aggregation on every profile view
CREATE TABLE player_stats_summary (
    player_id           UUID PRIMARY KEY REFERENCES players(id),
    games_played        INT NOT NULL DEFAULT 0,
    games_won           INT NOT NULL DEFAULT 0,
    win_loss_ratio      NUMERIC(5,2) NOT NULL DEFAULT 0,
    best_round_streak   INT NOT NULL DEFAULT 0,
    king_positioning_pct NUMERIC(5,2),   -- % of games as "King" position (from your reference chart)
    full_mode_pct       NUMERIC(5,2),
    last_updated        TIMESTAMPTZ NOT NULL DEFAULT now()
);
```
This mirrors the "Chart" screen already in your reference screenshots (Positioning pie chart, Game Length pie chart, Game Types bars) — those visuals become straightforward reads off this summary table instead of live-aggregating raw history each time.

### 14.4 UI/UX
- **History tab** (new, alongside existing Profile/Chart/Achievements tabs): scrollable list of past matches — date, mode, placement, score, RP change, expandable to a per-round breakdown.
- Filter/sort: by date range, by mode (ranked/unranked, Single/Couple), by result (wins only).
- Tapping a match opens a **Match Summary card** — this exact card is also the shareable image (see §15).

### 14.5 Backend Notes
- Write `match_history` + `match_participants` rows at match end, inside the same transaction that updates `player_stats_summary` and grants any Championship/collectible rewards — keeps everything consistent (no dangling half-recorded matches).
- Paginate history queries (cursor-based, not offset) since long-term players will accumulate thousands of matches.

---

## 15. Social Media Sharing

### 15.1 Purpose
Turn key moments (championship win, rank-up, big score, rare collectible unlock, achievement) into shareable content — this is a low-cost viral growth loop, and carries no legal/compliance risk since it's just image/text sharing, not a money mechanic.

### 15.2 Shareable Moments (trigger points)
- Championship placement (especially Top 3)
- Rank promotion (e.g., Silver → Gold)
- New achievement unlocked
- Rare/legendary collectible acquired (serial-numbered flex, e.g., "#00047 / 100")
- Big win (score threshold, e.g., "Won King with 100+ point difference" — matches your existing daily challenge)
- Best round win streak milestone

### 15.3 Share Card Generation
Two implementation options — recommend starting with **Option A** for speed, moving to **Option B** if share volume/quality demands it later.

**Option A — Client-side rendered (Unity)**
- Build a dedicated "Share Card" Unity scene/prefab: player avatar, name, achievement/result text, app logo/branding, collectible serial if applicable.
- Render to texture (`RenderTexture` → `Texture2D` → PNG bytes) entirely on-device.
- Use native share sheet: iOS `UIActivityViewController` / Android `Intent.ACTION_SEND` (Unity plugins: `NativeShare` asset, or a thin native plugin) to hand the PNG to WhatsApp/Instagram/Facebook/X/Telegram — whatever the OS share sheet offers, no per-platform API integration needed.
- **Pros:** no server cost, works offline-to-share, fast to build.
- **Cons:** harder to update card design without an app update (mitigate with Addressables-driven card templates).

**Option B — Server-side rendered (for higher-quality/marketing-controlled cards later)**
- Dedicated microservice (Node + `node-canvas` or a headless-browser renderer) generates the image from match/achievement data.
- Returns a shareable deep-link (`https://yourapp.com/share/{shareId}`) with Open Graph meta tags so the shared post itself shows a rich preview even before the recipient opens the app.
- Enables tracking share-to-install conversion (attach a referral code to the link) — useful for measuring the growth loop's actual value.
- **Pros:** richer, on-brand, trackable, updatable without app releases.
- **Cons:** more infra, more Sprint time.

### 15.4 Data Model (share tracking, works with either option)
```sql
CREATE TABLE share_events (
    id              UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    player_id       UUID NOT NULL REFERENCES players(id),
    share_type      VARCHAR(30) NOT NULL,   -- 'championship_result','rank_up','achievement','collectible','streak'
    reference_id    UUID,                    -- match_id, collectible_id, achievement_id, etc.
    platform        VARCHAR(20),              -- 'whatsapp','instagram','facebook','x','telegram','other' (best-effort, OS share sheet doesn't always report this)
    share_link       TEXT,                    -- only if Option B deep-link used
    created_at      TIMESTAMPTZ NOT NULL DEFAULT now()
);
```

### 15.5 Growth Loop (optional, Phase 2+)
- If a shared link (Option B) leads to a new install, attribute it via referral code and grant **both** the sharer and the new player a small one-time coin bonus — a standard, compliant referral mechanic (still virtual currency only, no cash).
- Track via a simple `referrals` table: `referrer_player_id`, `new_player_id`, `rewarded_at`.

### 15.6 Compliance Note
- Shared content must **never** display real-money amounts, "cash prize," or anything implying real-world monetary value — keep all shared text/imagery to coins/RP/rank/badges, consistent with §10.
- If referral bonuses are added, they follow the same non-transferable virtual-currency rules as the rest of the economy.

### 15.7 Suggested Sprint Placement
- Add as a **Sprint 7-8** addition to Phase 2 (Social & Progression), after collectibles and achievements exist (since sharing depends on having something worth sharing).
- Start with Option A (client-rendered) to ship fast; revisit Option B only once you have usage data suggesting it's worth the investment.

---

## 16. Phase 2 Sprint Breakdown (Social & Progression, Months 3–5, ~8 x 2-week sprints)

Builds directly on the Phase 1 alpha (§13). Same small-team assumption (1 Unity dev, 1 backend dev, shared QA/PM) — call out if your team is bigger and this can parallelize.

### Sprint 1 — Voice Chat Integration
**Goal:** Players can talk to each other at a table.
- [ ] Agora SDK integration in Unity (join/leave voice channel tied to table session)
- [ ] Push-to-talk UI (default) + toggle for open-mic mode
- [ ] Voice channel lifecycle tied to game server: created on table start, torn down on table end
- [ ] Mic permission handling (iOS/Android) with graceful fallback if denied
- **Exit criteria:** 4 devices in the same table can hear each other live with acceptable latency (<300ms).

### Sprint 2 — Moderation Tools
**Goal:** Voice/social features are safe to expose to real users.
- [ ] Mute / block / report UI, available mid-game per player
- [ ] Moderation Service: report queue (backend), stores reporter/reported/table/timestamp/reason
- [ ] Server-side voice session logging (30-day retention, dispute-resolution only — not permanent storage)
- [ ] Age gate at signup flow
- [ ] Custom Arabic/Egyptian-dialect abuse word list wired into Agora's moderation hooks (start with a curated list; expand post-launch from report data)
- **Exit criteria:** A test report flow (mute → report → appears in an internal review queue/dashboard) works end-to-end.

### Sprint 3 — Level/XP & Achievements
**Goal:** Players earn and see visible progression beyond a single match.
- [ ] `player_progress` table (level, XP) wired to XP-per-match logic (win/loss both grant XP, wins more)
- [ ] Achievement definitions + unlock triggers (e.g., "Reach Level 10," "Install Estimation Calculator App," milestone streaks)
- [ ] Achievements tab UI (locked/unlocked grid, matches your reference screenshot's "18/20" style layout)
- [ ] Level-up notification/animation moment (this becomes a share trigger in Sprint 7)
- **Exit criteria:** Playing matches visibly increases level/XP and unlocks at least 3 real achievements end-to-end.

### Sprint 4 — Collectibles Service
**Goal:** The off-chain "NFT-feel" system from §4 is live.
- [ ] Deploy `collectible_definitions`, `collectible_serial_counters`, `player_collectibles` schema (already specced)
- [ ] `grantCollectibleOnLevelUp` service with row-locking (already specced) — wire to the level-up events from Sprint 3
- [ ] `GET /players/:id/collectibles` endpoint
- [ ] Basic "Items" screen in Unity showing owned collectibles with serial number display (`#00047 / 100`)
- **Exit criteria:** Leveling up in a live match grants a real, uniquely-serialized collectible visible in the player's Items screen, with no duplicate serials possible under concurrent testing.

### Sprint 5 — Cosmetic Store & Purchase Flow
**Goal:** Players can buy cosmetics with coins, per §9's purchase flow.
- [ ] Cosmetic store UI (Cards/Tables/Avatars tabs, matches reference screenshots' Store layout)
- [ ] Purchase Service: receipt validation (Apple/Google sandbox + Stripe webhook) wired to Wallet Service and Collectibles Service
- [ ] Equip/unequip flow for owned cosmetics (card backs, table skins, avatar frames)
- [ ] `wallet_transactions` ledger live and queryable for support/debugging
- **Exit criteria:** A sandbox purchase correctly grants a cosmetic, debits coins, is equippable in a live match, and is fully traceable in the transaction ledger.

### Sprint 6 — Profile History
**Goal:** Every match is recorded and browsable, per §14.
- [ ] `match_history` + `match_participants` tables written transactionally at match end (alongside XP/collectible/RP updates from the same match)
- [ ] `player_stats_summary` cache table, updated via trigger or async job after each match
- [ ] History tab UI: paginated (cursor-based) match list, filter by mode/result/date, expandable match detail
- [ ] Wire existing Chart screen (Positioning, Game Length, Game Types pie charts) to read from `player_stats_summary` instead of any ad-hoc calculation
- **Exit criteria:** Playing 10+ matches produces an accurate, correctly-filtered history list and correctly-updated chart stats.

### Sprint 7 — Social Sharing
**Goal:** Key moments are shareable to external social platforms, per §15.
- [ ] Share Card Unity scene/prefab (Option A: client-rendered) — avatar, result text, branding, collectible serial if applicable
- [ ] Native share sheet integration (iOS/Android) via `NativeShare` or equivalent plugin
- [ ] Trigger points wired: championship placement, rank-up, achievement unlock, rare collectible, big win, streak milestone
- [ ] `share_events` table logging share attempts (best-effort platform detection)
- **Exit criteria:** Triggering any of the 6 share moments produces a correctly-rendered share card that successfully posts via at least WhatsApp and Instagram share sheets on both iOS and Android.

### Sprint 8 — Integration, Ranked Prep, Internal Beta
**Goal:** Phase 2 exit — a feature-complete internal beta combining everything from Phases 1–2.
- [ ] Full regression pass: voice + moderation + progression + collectibles + store + history + sharing all interacting correctly in real matches
- [ ] Load test with voice channels active (Agora concurrent channel limits, cost check at target DAU)
- [ ] Fix any race conditions found where multiple systems fire off the same match-end event (XP + collectible + history + RP all triggered from one match completion — ensure this is one atomic/sequenced flow, not 4 independent race-prone writes)
- [ ] Crash/ANR monitoring review (Crashlytics dashboards)
- [ ] Internal beta build distributed (TestFlight / Play Internal Testing) to a wider test group than Phase 1's alpha
- **Exit criteria:** Phase 2 sign-off — internal beta testers can play full social, voice-enabled matches with visible progression, purchase cosmetics, browse history, and share a result — with no game-breaking bugs — clearing the way for Phase 3 (ranked ladder, championships, anti-cheat).

### Cross-Sprint Ongoing Tasks (Phase 2)
- Continue weekly dogfooding, now including voice chat sessions specifically (latency, moderation false-positives/negatives).
- Watch Agora usage costs against projected DAU — this is the point to validate whether self-hosted WebRTC migration should move up the roadmap.
- Every new IAP-adjacent feature (cosmetics, referral bonuses) gets checked against the §10 compliance table before merging — keep this a standing PR-review checklist item, not a one-time audit.

---

## 17. Phase 3 Sprint Breakdown (Competitive Layer, Months 5–7, ~6 x 2-week sprints)

### Sprint 1 — Ranked Ladder Core
**Goal:** RP exists and moves correctly based on match outcome.
- [ ] `player_rank` table (current tier, RP value, promotion/demotion thresholds)
- [ ] RP delta calculation service, triggered from the same atomic match-end flow as XP/history (§16 Sprint 8 note)
- [ ] Tier promotion/demotion logic with the "locked until requirements met" rule from §3.2
- [ ] Rank badge UI (Bronze/Silver/Gold/Platinum/Master, star sub-tiers) matching reference screenshots
- **Exit criteria:** Ranked matches correctly move players between tiers, including edge cases (exactly at a tier boundary, demotion protection if you choose to add it).

### Sprint 2 — Randomized Ranked Matchmaking & RP Boosters
**Goal:** Ranked queue is fair and monetizable per §5.2/§7.
- [ ] Rank-tier-aware matchmaking queue (avoid huge skill gaps in ranked)
- [ ] Randomized partner assignment for ranked Couple mode (collusion mitigation from §7) — **or** confirm Couple ranked is deferred per the open decision in §12
- [ ] RP Booster item (x2/x3, time-limited, monthly cap) — IAP-purchasable, wired to Wallet/Purchase Service
- [ ] Booster UI (active timer, remaining monthly uses) matching reference screenshot
- **Exit criteria:** A booster purchase correctly multiplies RP gained in subsequent matches until expiry, and monthly use caps reset correctly.

### Sprint 3 — Anomaly Detection (Anti-Cheat)
**Goal:** Statistically suspicious play patterns get flagged for review.
- [ ] Backend job (scheduled, e.g., nightly) scanning `match_participants` for outlier win-rates, especially in Couple/ranked queues
- [ ] Flagging thresholds (start conservative — e.g., win rate >2 std deviations above queue average over a rolling window)
- [ ] Internal admin dashboard (basic) listing flagged accounts/pairs for manual review
- [ ] Manual action tooling: warn, suspend ranked access, ban (soft-launch this manually before any auto-ban logic)
- **Exit criteria:** Synthetic test data with an injected "colluding pair" pattern gets correctly flagged by the nightly job.

### Sprint 4 — Championship System
**Goal:** Monthly tournament per §3.4 is fully functional.
- [ ] Championship Service: scheduling (recurring monthly), entry window/deadline logic (per reference screenshot's countdown)
- [ ] Ticket-based entry (earned via challenges or purchased with coins — never cash, per §10)
- [ ] Live leaderboard aggregation (rounds won, score) with tie-breaking rules defined
- [ ] Reward distribution job: virtual-only prizes (coins + RP) credited atomically at championship close
- **Exit criteria:** A full simulated championship cycle (entry → matches → leaderboard → close → rewards credited) runs correctly end-to-end on staging.

### Sprint 5 — Daily/Weekly Challenges
**Goal:** Short-loop engagement hooks per reference screenshot ("Win 4 dash calls," etc.)
- [ ] Challenge definitions table (type, target count, reward, reset cadence)
- [ ] Progress tracking hooked into match-end events (same atomic flow pattern as XP/RP/history)
- [ ] Challenge tab UI with countdown timer and progress bars (matches reference screenshot)
- **Exit criteria:** Playing matches correctly increments challenge progress and grants rewards on completion, resetting on schedule.

### Sprint 6 — Competitive Layer Stabilization & Closed Beta
**Goal:** Phase 3 exit — ranked, championships, and anti-cheat are trustworthy enough for real users.
- [ ] Full regression across ranked + championship + challenges + anomaly detection interacting together
- [ ] Load test a full championship cycle at higher simulated concurrency
- [ ] Review flagged accounts from 2+ weeks of internal beta anomaly detection data — tune thresholds
- [ ] Closed beta release (larger external group, NDA'd or soft-launch region) to get real collusion/abuse signal before public launch
- **Exit criteria:** Phase 3 sign-off — ranked ladder, championships, and challenges are live and stable in closed beta, clearing the way for Phase 4 (localization, subscriptions, legal review, launch).
