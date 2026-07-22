# Estimation — Unity Client

A real, openable Unity project (not just loose scripts) for the Estimation
card game described in `docs/Estimation_Game_GDD.md`. Gameplay code
(networking, state, UI controllers, wallet/IAP) was delivered pre-built and
tested against the backend; this project wraps it with the pieces a Unity
project actually needs to open, build, and run: package manifest, Player
Settings for Android/iOS, and a scene.

## Open it

1. Unity Hub → **Add** → select this folder (`mobile/Estimation`).
2. It's pinned to Unity **2022.3.50f1** (`ProjectSettings/ProjectVersion.txt`).
   If you have a different 2022.3.x LTS patch installed, Unity Hub will
   offer to open with that version instead — that's fine, any 2022.3 LTS
   works. Only get a mismatch warning if you're on a materially different
   major version (6000.x etc.), in which case install 2022.3 LTS through
   Unity Hub, or edit that file to match what you have.
3. First open triggers Unity resolving packages from `Packages/manifest.json`
   (Newtonsoft Json, TextMeshPro, Unity IAP, UGUI/web-request modules) —
   this can take a minute or two and needs network access.

## First-time setup (two clicks, one time only)

Project settings (bundle ID, landscape orientation, IL2CPP, ARM64, min OS
versions) apply themselves automatically the first time the project opens
in a session — check the Console for an `[Estimation]` log line confirming
this. What can't be automated safely (both involve a Unity modal dialog,
which can't be driven from code) are:

1. **Estimation ▸ Setup ▸ 1) Import TMP Essential Resources** — click
   **Import** in the dialog that appears. One-time, standard for any
   project's first use of TextMeshPro.
2. **Estimation ▸ Setup ▸ 2) Assemble Table Scene** — builds
   `Assets/Scenes/Table.unity` from scratch (Canvas, HUD, hand bar, bid
   panel, Dash Call modal, card-button prefab) and wires every serialized
   field on `TableUIController` / `HandUIController` / `BiddingUIController`.
3. **Estimation ▸ Setup ▸ 3) Assemble Profile Scene** — builds
   `Assets/Scenes/Profile.unity` the same way, wiring `ProfileUIController`.
   The avatar icon top-left in `Table.unity` opens it; its own "Back to
   Table" button returns. Both directions use `SceneNavigationButton`.

Both scene builders are editor scripts rather than hand-authored `.unity`
files — they run Unity's own UI-creation code, so the result is guaranteed
well-formed for whichever Unity/TMP version you have, rather than a YAML
file nobody has actually opened in an editor.

After that: zero red errors in the Console, and both scenes are in Build
Settings.

## Visual style — placeholder art, not final art

`Assets/Art/Generated/` has ~24 original PNGs (panels, buttons, a suit
compass, circular avatar frame, card back/face, HUD icons) in a navy+gold
palette matching the reference screenshots this look was based on. They're
generated shapes (`gen_art.py`, kept outside the Unity project — regenerate
by re-running it if you want to tweak colors/shapes), not copied from any
existing app's actual art files, and they auto-import as Sprites via
`EstimationArtPostprocessor` — no manual Texture Type clicking needed.

**Wired into real gameplay data** (update live as the server sends state):
seat avatars/names/trick counts, phase/turn/trump/error labels, the Dash
Call modal, round-complete panel, hand of cards, and the full bid panel.

**Decorative only — not backed by any field or server message yet**
(rendered once, never update): the icon rail matching the reference's
Game's Scores / King / Kooz / Last Trick / Rank badges, and the
settings/chat icons. There's no `TableUIController` field, no protocol
message, and in "Kooz"'s case no GDD concept at all backing these — they
exist purely so the screen isn't visually empty where the reference has
something. Wiring any of them up is a real, separate feature (new
protocol message + client handling), not a scene-builder change.

**Generated but not placed anywhere yet**: `card_back.png` (for
face-down opponent cards — currently opponents' cards aren't rendered at
all, only counts), `suit_spade/heart/diamond/club/sans.png`, and
`icon_timer_ring/fill.png` (for an animated per-turn countdown — no
deadline is sent by the server yet, see GDD Phase 1 Sprint 3's "auto-play
on timeout"). Free to wire up once those features land.

If you need this to visually match a *specific* existing app pixel-for-pixel
rather than "the same general shapes and color story," that requires real
licensed/owned art assets, not something a generated placeholder can do —
flag it and we can scope that separately.

## Profile screen — one real field, the rest are placeholders

`Profile.unity` (`ProfileUIController.cs`) exists because a couple of the
reference screenshots showed a profile/stats screen the project didn't
have at all yet. Only two things on it are real:

- **Coin balance** — reads from wallet-service's existing
  `GET /players/:id/wallet`, same as `IAPManager` uses.
- **Guest display name** — derived from the same `PlayerSession` GUID
  `TableUIController` already uses for its dev identity.

**Everything else is a static "—" placeholder, not live data**: Level, XP,
Rank, Games Played, Win/Lose Ratio, Best Round Win Streak, the RP Booster
badge, and the Subscribe button (disabled). The GDD specs a
`player_stats_summary` table for exactly this (§14), but `wallet-service`
only ships `wallet_transactions` today — there's no endpoint to read
level/stats/rank from yet. Wiring these up is backend work (new
endpoint + schema), not a Unity change; flag it if you want that scoped.

## Run it against the backend

See `docs/Testing_Install_Publishing_Guide.md` Parts 2–4. Short version:

```bash
cd backend
npm install
npm run build --workspace=@estimation/card-engine
npm run build --workspace=@estimation/game-server
node packages/game-server/dist/src/index.js     # ws://0.0.0.0:8080
```

Press **Play** in Unity — the client connects to `ws://localhost:8080` and
joins `table-1`. A table needs 4 players; for solo testing, open 3
`wscat -c ws://localhost:8080` sessions and join as `bot-1`/`bot-2`/`bot-3`
(exact commands in the guide, Part 3).

On a physical phone, `localhost` doesn't resolve to your dev machine — set
the `GameSocketClient.serverUrl` field on the `Network` GameObject in
`Table.unity` to your machine's LAN IP (`ws://192.168.x.x:8080`) with the
phone on the same Wi-Fi.

## Build for Android / iOS

Menu (or headless via `-executeMethod` for CI):

| Menu item | What it does |
|---|---|
| `Estimation ▸ Build ▸ Android APK (Debug, on device)` | Fast local device build, debuggable |
| `Estimation ▸ Build ▸ Android AAB (Release)` | Play Console upload format |
| `Estimation ▸ Build ▸ iOS Xcode Project` | Generates the Xcode project — open it in Xcode, set your signing team, Archive → TestFlight |

Android release signing reads a keystore from environment variables so it
never has to be committed to git:

```
ANDROID_KEYSTORE_PATH, ANDROID_KEYSTORE_PASS, ANDROID_KEY_ALIAS, ANDROID_KEY_PASS
```

Without them, the build falls back to Unity's debug keystore — installs
fine on a device, but Play Console will reject it. Create a real release
keystore (Player Settings ▸ Publishing Settings) before your first upload
and **back it up somewhere durable** — losing it means you can never ship
an update to the same app listing again.

## In-app purchases

`IAPManager` now has a complete `com.unity.purchasing` integration
(`IDetailedStoreListener`, guarded by `UNITY_PURCHASING` so it's already
in `Packages/manifest.json` and active). Coin-pack product IDs
(`coins_10000`, `coins_22500`, `coins_35000`, `coins_50000`) must be
created to match in App Store Connect and Play Console before purchases
will resolve there. Every purchase still round-trips through
`wallet-service` for server-side receipt validation before crediting
coins — the client never trusts a local purchase result.

## What's genuinely NOT done — read before you submit to a store

This client is playable end-to-end against the dev backend, but per the
GDD's own roadmap (`docs/Estimation_Game_GDD.md` §0, §11–13) and the
guide's Part 8, these are still open — some are hard blockers, not
polish:

| Gap | Why it matters |
|---|---|
| **`MockReceiptValidator` in `wallet-service`** | Flagged in the GDD as a hard launch blocker — forged receipts could currently mint free coins. Must be swapped for real Apple/Google receipt validation before any real purchase goes live. |
| **No Firebase Auth** | `playerId` is currently a random `PlayerPrefs` GUID (see `PlayerSession` in `TableUIController.cs`) trusted as-is by the server. Needs real auth + server-side token verification before this is safe to expose publicly. |
| **No bot/offline opponents** | Every table needs 4 real (or `wscat`-simulated) players right now — no solo play. |
| **No multi-round match loop** | Server currently plays one round at a time, not the GDD's 18-round Full mode with running totals. |
| **Backend is dev-only** | Plain `ws://`/`http://`, no TLS, no managed Postgres. iOS App Transport Security and Android cleartext policy will both block this against a real remote host — needs `wss://`/`https://` and a real deploy. |
| **No art, audio, or Arabic localization** | Cards are text-labelled buttons (`HandUIController.ApplyCardVisual`) — swapping in real card art only touches that one method. |
| **No voice chat, collectibles, ranked, championships** | Phase 2–3 in the GDD roadmap; architecture is laid out for them but none are built. |

None of these block opening the project, playing a local test round, or
producing an installable dev build. They block a **public store listing**.
Tackling the receipt validator and Firebase auth is the natural next step
if you want to move toward a real release — say the word and that's a
scoped follow-up.
