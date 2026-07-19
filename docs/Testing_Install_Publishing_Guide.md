# Estimation Game — Complete Beginner's Guide
### Test it → Run it → Install it on your phone → Publish it

You have 3 files:
1. `Estimation_Game_GDD.md` — the design document (read, no install needed)
2. `estimation-backend.zip` — the game server + wallet (runs on your computer)
3. `estimation-unity-client.zip` — the mobile game code (opens in Unity)

This guide assumes **zero prior experience**. Follow the parts in order.

---

# PART 1 — Download & Install These Tools

## Required for TESTING the game (free)

| # | Tool | What it's for | Download link |
|---|---|---|---|
| 1 | **Node.js (LTS version)** | Runs the game server | https://nodejs.org |
| 2 | **PostgreSQL 16** | Database for the coin wallet | https://www.postgresql.org/download/ |
| 3 | **Unity Hub** | Installs & manages Unity | https://unity.com/download |
| 4 | **Unity Editor 2022.3 LTS** | Builds the mobile game (install *through* Unity Hub, not separately) | Opens from inside Unity Hub |
| 5 | **Visual Studio Code** | Edit code files | https://code.visualstudio.com |

**Installation order:** Node.js → PostgreSQL → Unity Hub → then open Unity Hub and install the Editor.

> 💡 During PostgreSQL install, it asks you to set a password for user `postgres` — **write it down**, you'll need it in Part 3.

> 💡 During Unity Editor install (inside Unity Hub), tick these modules:
> ✅ **Android Build Support** (with SDK, NDK & OpenJDK sub-boxes)
> ✅ **iOS Build Support** (only useful if you have a Mac)

## Required for PUBLISHING (paid accounts)

| # | Tool / Account | Cost | Link |
|---|---|---|---|
| 6 | **Google Play Console** account | $25 one-time | https://play.google.com/console/signup |
| 7 | **Apple Developer Program** | $99/year | https://developer.apple.com/programs/enroll/ |
| 8 | **A Mac + Xcode** (iOS only) | Xcode is free (Mac App Store) | https://apps.apple.com/us/app/xcode/id497799835 |

> ⚠️ **Start the Apple enrollment NOW even if iOS comes later** — company accounts need a D-U-N-S number, which can take 1–2 weeks for Egyptian entities. Android has no such delay.
> 💡 No Mac? Launch **Android-first** (which fits the Egyptian market anyway) and add iOS later.

---

# PART 2 — Test the Game Engine (10 minutes)

This proves the card game logic works on your machine. Open a terminal
(Windows: PowerShell / Mac: Terminal):

```bash
# 1. Unzip estimation-backend.zip, then enter the folder
cd backend

# 2. Install dependencies (one time)
npm install

# 3. Build and test the card engine
npm run build --workspace=@estimation/card-engine
npm test --workspace=@estimation/card-engine
```

✅ **Success looks like:** `# pass 39` and `# fail 0` at the bottom.
That's every game rule (dealing, bidding, tricks, scoring) verified.

```bash
# 4. Test the multiplayer server
npm test --workspace=@estimation/game-server
```

✅ **Success looks like:** `# pass 10` / `# fail 0` — including 2 tests where
4 simulated phones play a real round over the network.

---

# PART 3 — Test the Coin Wallet (10 minutes)

```bash
# 1. Create the test database (enter your postgres password when asked)
#    Windows: use the "SQL Shell (psql)" app installed with PostgreSQL
createdb -U postgres estimation_test

# 2. Point the code at your database
#    Mac/Linux:
export PGHOST=localhost PGPORT=5432 PGUSER=postgres PGPASSWORD=YOUR_PASSWORD PGDATABASE=estimation_test
#    Windows PowerShell:
#    $env:PGHOST="localhost"; $env:PGPORT="5432"; $env:PGUSER="postgres"; $env:PGPASSWORD="YOUR_PASSWORD"; $env:PGDATABASE="estimation_test"

# 3. Build, create tables, and run the money tests
npm run build --workspace=@estimation/wallet-service
node packages/wallet-service/dist/migrate.js
npm test --workspace=@estimation/wallet-service
```

✅ **Success looks like:** `# pass 13` / `# fail 0` — including the test
proving a purchase receipt submitted twice only credits coins **once**.

---

# PART 4 — Start the Servers (keep these running)

Open **two terminals**, one per command:

```bash
# Terminal 1 — the game server
node packages/game-server/dist/src/index.js
#  → "Estimation game server listening on ws://localhost:8080"

# Terminal 2 — the wallet (same PG variables as Part 3 first)
node packages/wallet-service/dist/src/index.js
#  → "Wallet service listening on http://localhost:8081"
```

Leave both windows open. Your backend is now live on your computer.

---

# PART 5 — Open the Game in Unity (half a day, one time)

1. Unity Hub → **New project** → template **2D (URP)** → name it `Estimation`.
2. Unzip `estimation-unity-client.zip`. Copy its `Assets/Scripts` folder
   into your Unity project's `Assets/` folder.
3. In Unity: **Window → Package Manager → + → Add package by name** →
   type `com.unity.nuget.newtonsoft-json` → Add.
4. Follow **`Docs/UnitySetupGuide.md`** (inside the unity-client zip),
   **Part 2 — Scene Assembly**. This is where you build the visual screen
   (buttons, labels, card prefab) and connect them to the scripts. It's
   click-work in the editor, every step is listed there.

✅ **Success looks like:** zero red errors in Unity's Console window.

---

# PART 6 — Play Your First Game (the magic moment)

A table needs 4 players. You + 3 fake players from your terminal:

```bash
# Install the fake-player tool (one time)
npm install -g wscat

# Open 3 terminals; in each:
wscat -c ws://localhost:8080
# then paste (change bot-1 to bot-2 / bot-3 in the others):
{"type":"join_table","tableId":"table-1","playerId":"bot-1"}
```

Now press **▶ Play** in Unity. When the 4th player (you) joins:
- 13 cards appear in your hand bar
- The **"Dash Call?"** popup appears
- You bid from the panel; drive the bots' turns by pasting messages in
  their terminals (examples in `Docs/UnitySetupGuide.md`, Part 3)

✅ If you finish one round and see the score screen — **the whole stack
works.** Everything from here is polish and content.

---

# PART 7 — Install It On Your Phone

## Android (easiest — start here)
1. On the phone: **Settings → About phone → tap "Build number" 7 times**
   (unlocks Developer options) → **Developer options → enable USB debugging**.
2. Connect phone via USB cable.
3. Unity: **File → Build Settings → Android → Switch Platform**.
4. Click **Build And Run** → the game installs and launches on your phone.

> 💡 Your phone can't reach "localhost". In the scene, set the
> GameSocketClient URL to your computer's Wi-Fi IP, e.g.
> `ws://192.168.1.5:8080` (find it via `ipconfig` on Windows /
> `ifconfig` on Mac), with phone + computer on the same Wi-Fi.

## iOS (needs a Mac)
1. Unity: **Build Settings → iOS → Build** → creates an Xcode project.
2. Open it in Xcode → sign in with your Apple ID (free is fine for
   personal-device testing) → select your iPhone → press ▶.

---

# PART 8 — First-Time Publishing Roadmap

**Do not publish yet.** What you have is a working core — a real store
release needs the remaining GDD items first. The honest sequence:

### Still to build before launch (in order)
1. Server-side **bot opponents** (so real players never wait for 4 humans)
2. **Multi-round matches** (full 18-round games with running totals)
3. **Firebase Auth** (real accounts) + matchmaking
4. **Real receipt validation** — replace `MockReceiptValidator`
   (⚠️ hard blocker: without it, fake receipts could create free coins)
5. Deploy backend to a real server with **wss:// (TLS)** — phones reject
   plain ws:// to the internet
6. Art, sound, Arabic localization
7. Voice chat + moderation (Phase 2)

### Then the actual store submission
| Step | Android | iOS |
|---|---|---|
| Account | Play Console ($25) | Apple Developer ($99/yr) |
| Build file | **AAB** (Build Settings → build App Bundle) | Xcode **Archive** |
| Signing | Create a **keystore** in Unity — ⚠️ back it up; lose it = can never update the app | Managed by Xcode |
| Test track | Internal testing → Closed testing | TestFlight |
| Assets needed | Icon 1024px, screenshots, feature graphic, privacy policy URL | Icon, screenshots per device size, privacy policy URL |
| Compliance | Data safety form; gambling questions → answer **"No real-money gambling"** (true, thanks to the virtual-only economy) | App Privacy form; same gambling answers (Guideline 5.3) |
| Review time | Hours–2 days | 1–3 days typically |

### Common first-time rejections (avoid these)
- App requires login but no test account given → add demo credentials in review notes
- IAP broken in the review sandbox → test sandbox purchases first
- Any "win money / cash prize" wording anywhere → remove it (your design already avoids this — keep it that way)
- Privacy forms not matching what the app actually collects

---

# Quick Reference — Every Download Link

| Tool | Link |
|---|---|
| Node.js | https://nodejs.org |
| PostgreSQL | https://www.postgresql.org/download/ |
| Unity Hub | https://unity.com/download |
| Visual Studio Code | https://code.visualstudio.com |
| Git (optional) | https://git-scm.com |
| Xcode (Mac App Store) | https://apps.apple.com/us/app/xcode/id497799835 |
| Google Play Console signup | https://play.google.com/console/signup |
| Apple Developer Program | https://developer.apple.com/programs/enroll/ |
| Unity docs — Android build | https://docs.unity3d.com/Manual/android-BuildProcess.html |
| Unity docs — iOS build | https://docs.unity3d.com/Manual/iphone-BuildProcess.html |
| Play Console launch checklist | https://developer.android.com/distribute/best-practices/launch/launch-checklist |
| App Store review guidelines | https://developer.apple.com/app-store/review/guidelines/ |

---

## Where you are on the map

```
[✅ Design doc]  →  [✅ Game rules code]  →  [✅ Multiplayer server]  →  [✅ Wallet]
      →  [✅ Unity client code]  →  [YOU ARE HERE: assemble scene + first live game]
      →  [Bots, auth, full matches]  →  [Art + Arabic + voice]  →  [Beta]  →  [Store launch]
```

The single most important thing to do next: **finish Parts 2–6 and play
one full round.** Once you've seen it work end-to-end on your own
machines, every remaining step becomes a concrete, small task instead of
a mystery.
