# NEestimate — Estimation Card Game

A 4-player trick-taking card game (Estimation/Trix family) for iOS +
Android, built in Unity with a Node/TypeScript backend. Full design in
[`docs/Estimation_Game_GDD.md`](docs/Estimation_Game_GDD.md).

## Layout

| Path | What it is |
|---|---|
| `mobile/Estimation/` | Unity Hub project — open this in Unity Hub. See its README for setup/build instructions. |
| `backend/` | Node/TypeScript monorepo: card-engine, game-server (WebSocket), wallet-service (Postgres). |
| `docs/` | Game design doc + full testing/install/publishing guide. |

## Quick start

1. Read [`docs/Testing_Install_Publishing_Guide.md`](docs/Testing_Install_Publishing_Guide.md) —
   it walks through installing tools, running the backend, opening the
   Unity project, and playing a first round end-to-end.
2. Unity-specific setup/build steps (including Android/iOS build menu
   commands) are in [`mobile/Estimation/README.md`](mobile/Estimation/README.md).

## Status

Core game rules, multiplayer server, and wallet/IAP pipeline are built and
tested (52 automated tests passing across the three backend packages). The
Unity client is a real, buildable project with the gameplay screen wired
up end-to-end. **Not yet done, and required before a real store
submission**: server-side receipt validation (currently mocked — flagged
as a hard blocker), auth, bot opponents, TLS backend deployment, art, and
localization. Full breakdown in `mobile/Estimation/README.md`.
