# Unity Setup & Publishing Guide
From these scripts to a live app on the App Store / Play Store.

> **This repo's `mobile/Estimation` project already automates Part 1
> (project settings) and Part 2 (scene assembly) — see its README for the
> two-menu-click version.** The manual steps below are kept for reference
> and for anyone rebuilding the project by hand instead.

This guide is ordered — each part depends on the previous one. Parts 1–4
get you a playable build; Parts 5–7 get you published.

---

## Part 1 — Unity Project Setup (~1 hour)

1. Install **Unity Hub** and Unity **2022.3 LTS** (or 6000.x LTS) with these modules:
   - Android Build Support (incl. SDK/NDK/OpenJDK)
   - iOS Build Support (Mac only — required for App Store builds)
2. Create a new project: **2D (URP)** template, name it `Estimation`.
3. Copy this package's `Assets/Scripts` folder into your project's `Assets/`.
4. Install required packages (Window → Package Manager):
   - **Newtonsoft Json** — click `+` → "Add package by name" → `com.unity.nuget.newtonsoft-json`
   - **TextMeshPro** (usually pre-installed; import TMP Essentials when prompted)
5. Project Settings → Player:
   - Company/Product name (these become your bundle ID: `com.yourcompany.estimation`)
   - **Api Compatibility Level: .NET Standard 2.1**
   - **Scripting Backend: IL2CPP** (both platforms — required for iOS, recommended for Android)
   - Android: Target Architectures → ARM64 (ARMv7 optional)
   - Default orientation: **Landscape** (matches the reference design)

Everything should now compile with zero errors in the Console.

## Part 2 — Scene Assembly (~half a day)

Create scene `Table.unity`:

1. **Canvas** (Screen Space – Overlay, Canvas Scaler → Scale With Screen Size, 1920x1080 reference).
2. Empty GameObject `Network` → add **GameSocketClient**. Set `serverUrl`
   (local dev: `ws://<your-machine-LAN-IP>:8080` — a phone can't reach `localhost`).
3. Empty GameObject `Services` → add **WalletApiClient** (+ base URL) and **IAPManager** (drag WalletApiClient into its field).
4. Under Canvas, build the HUD and assign every serialized field on **TableUIController**:
   - 4 seat panels (name + trick-count TMP_Texts each) arranged bottom/left/top/right
   - Phase, Turn, Trump, and Error TMP_Text labels
   - `DashCallModal` panel: "Dash Call?" text + Yes + No buttons
   - `RoundCompletePanel`: full-screen panel + one TMP_Text
5. **Hand bar**: bottom-anchored panel with a **Horizontal Layout Group** →
   assign as `handContainer` on **HandUIController**.
6. **Card prefab**: UI Button (~110x160), TMP_Text child (autosize, centered)
   → save as prefab, assign as `cardButtonPrefab`.
7. **Bid panel** for **BiddingUIController**: trick label, +/- buttons,
   TMP_Dropdown with options in exactly this order: `Sans, Spades, Hearts,
   Diamonds, Clubs` (order must match the C# `Trump` enum), Bid + Pass
   buttons, current-highest label.
8. Add **TableUIController** to Canvas root; drag in all references.

## Part 3 — First Live Test (the payoff moment)

1. Start the backend (from `estimation-backend.zip`):
   ```bash
   cd backend && npm install
   npm run build --workspace=@estimation/card-engine
   npm run build --workspace=@estimation/game-server
   node packages/game-server/dist/src/index.js     # ws://0.0.0.0:8080
   ```
2. Press **Play** in Unity → the client connects and joins `table-1`.
3. A table needs 4 players. For solo testing, open 3 fake clients with
   `wscat` (`npm i -g wscat`):
   ```bash
   wscat -c ws://localhost:8080
   > {"type":"join_table","tableId":"table-1","playerId":"bot-1"}
   ```
   (repeat for bot-2, bot-3). Once 4 join, hands are dealt — your Unity
   hand bar fills with 13 cards, the Dash Call modal appears, and you can
   drive the bots' turns from the wscat windows.
4. Definition of done for this part: you complete a full bidding round and
   play tricks from the Unity UI against the wscat bots.

> Longer-term: add server-side bot players so a real player never waits —
> that's the "auto-play on timeout" work from Phase 1 Sprint 3 extended
> into full bot opponents (offline mode in the reference screenshots).

## Part 4 — Wallet + IAP Integration

1. Start the wallet service (needs Postgres, see backend README):
   ```bash
   node packages/wallet-service/dist/src/index.js   # http://localhost:8081
   ```
2. In the editor, `IAPManager.PurchaseCoinPack("coins_10000")` exercises
   the **entire** server purchase pipeline via the mock provider —
   idempotency and atomic crediting included. Verify balance updates via
   `WalletApiClient.GetBalance`.
3. For real store billing: Package Manager → add **In App Purchasing**
   (`com.unity.purchasing`), then implement the `IDetailedStoreListener`
   TODOs in `IAPManager.cs` (the exact code is in its comments).
4. Create matching products (`coins_10000`, etc.) in App Store Connect and
   Play Console — IDs must match the server catalog in
   `wallet-service/src/purchaseService.ts`.
5. **Before production**: replace `MockReceiptValidator` in
   `wallet-service/src/index.ts` with real Apple/Google validators
   (implementation notes in `purchaseService.ts`). This is a hard launch
   blocker — without it, forged receipts could credit coins.

## Part 5 — Backend Deployment (before any external testers)

1. Deploy game-server + wallet-service (Docker → AWS ECS/Fargate per GDD §8;
   any Node host works for a first beta).
2. TLS is mandatory: `wss://` for the socket, `https://` for wallet — iOS
   ATS and Android cleartext policies both block plain `ws://`/`http://`
   to remote hosts by default.
3. Managed Postgres (RDS/Supabase), run `migrate.js` against it.
4. Add Firebase Auth (GDD Phase 1 Sprint 1): client sends the ID token
   (`WalletApiClient.SetAuthToken`), backend verifies it via
   firebase-admin and derives playerId from the token — **never** from the
   request body. This closes the biggest security gap in the dev setup.

## Part 6 — Store Accounts & Compliance Prep (start early — reviews take days)

1. **Apple Developer Program** ($99/yr) — needs a D-U-N-S number for org
   accounts (can take 1–2 weeks for Egyptian entities; start now).
2. **Google Play Console** ($25 one-time).
3. Prepare (both stores):
   - Privacy policy URL — must cover voice chat data handling once Agora
     ships, and IAP data
   - App icon (1024x1024), screenshots per device class, feature graphic (Play)
   - Age rating questionnaires — answer the gambling questions accurately:
     **simulated gambling: none; real-money gambling: none** — the GDD's
     virtual-only economy is what makes this answer truthful. Keep every
     trace of "earn money / cash prize / withdraw" out of the listing AND
     the binary (App Store Guideline 5.3, Play Real-Money Gambling policy).
4. Arabic + English store listings (GDD localization plan).

## Part 7 — Build, Test, Submit

**Android**
1. Build Settings → Android → Switch Platform.
2. Player Settings: create a **release keystore** (back it up — losing it
   means you can never update the app), version code/name.
3. Build **AAB** → Play Console → Internal testing track → promote to
   Closed testing (this is your GDD Phase 3 closed beta) → Production.

**iOS** (Mac required)
1. Build Settings → iOS → Build → produces an Xcode project.
2. In Xcode: signing team, bundle ID, capabilities (IAP; Push later).
3. Archive → upload → **TestFlight** (internal, then external beta) →
   App Store review.

**Common first-submission rejections to pre-empt:**
- Login required with no demo access → provide review credentials in
  App Review notes
- Broken IAP in review environment → test sandbox purchases first
- Guideline 4.2 minimum functionality → have real gameplay live, not a shell
- Undeclared data collection → fill in App Privacy / Data Safety accurately
  (voice, purchase history, identifiers)

---

## What is NOT in this package (per GDD roadmap, in build order)

| Missing piece | GDD ref | Notes |
|---|---|---|
| Firebase Auth + matchmaking | Phase 1 Sprint 1/3 | Replaces PlayerSession + manual table IDs |
| Bot opponents / offline mode | Phase 1 Sprint 3 ext. | Server-side; enables solo play & disconnect handling |
| Agora voice + moderation | Phase 2 Sprints 1–2 | Client SDK + Moderation Service |
| Collectibles service + Items UI | Phase 2 Sprint 4 | Schema fully specced in GDD §4/§14 |
| Multi-round match flow (18-round Full mode) | Phase 1 Sprint 2 ext. | TableSession currently plays one round; loop + running totals needed |
| Ranked/RP, championships, challenges | Phase 3 | |
| History, sharing, localization, art/audio | Phases 2–4 | Card art replaces the text-card prefab via `ApplyCardVisual()` |

The architecture is deliberately layered so each of these lands without
rework: new server features = new packages beside wallet-service; new
client features = new controllers beside the existing ones.
