import { test } from 'node:test';
import assert from 'node:assert/strict';
import { WebSocket } from 'ws';
import { GameServer } from '../src/server';
import { ServerMessage, ClientMessage } from '../src/protocol';

const PLAYERS = ['p1', 'p2', 'p3', 'p4'];

function send(socket: WebSocket, message: ClientMessage) {
  socket.send(JSON.stringify(message));
}

/** Opens a client socket and resolves once it's actually connected. */
function connect(port: number): Promise<WebSocket> {
  return new Promise((resolve, reject) => {
    const socket = new WebSocket(`ws://localhost:${port}`);
    socket.once('open', () => resolve(socket));
    socket.once('error', reject);
  });
}

/** Collects every parsed ServerMessage received on a socket into an array. */
function collectMessages(socket: WebSocket): ServerMessage[] {
  const received: ServerMessage[] = [];
  socket.on('message', (raw) => {
    received.push(JSON.parse(raw.toString()));
  });
  return received;
}

test('E2E: 4 real WebSocket clients can join a table and complete an all-pass round', async () => {
  const port = 18080 + Math.floor(Math.random() * 1000); // avoid collisions across test runs
  const server = new GameServer(port);

  try {
    const sockets = await Promise.all(PLAYERS.map(() => connect(port)));
    const inboxes = sockets.map((s) => collectMessages(s));

    // All 4 players join the same table.
    PLAYERS.forEach((playerId, i) => {
      send(sockets[i], { type: 'join_table', tableId: 'e2e-table', playerId });
    });

    // Give the event loop a moment to deliver messages.
    await new Promise((r) => setTimeout(r, 200));

    // Every client should have received their own private hand.
    for (let i = 0; i < 4; i++) {
      const handMsg = inboxes[i].find((m) => m.type === 'your_hand');
      assert.ok(handMsg, `player ${PLAYERS[i]} should have received their hand`);
      assert.equal((handMsg as any).hand.length, 13);
    }

    // Every client should have received the dash_call_prompt broadcast.
    for (let i = 0; i < 4; i++) {
      assert.ok(inboxes[i].some((m) => m.type === 'dash_call_prompt'));
    }

    // All 4 players decline the Dash Call.
    PLAYERS.forEach((playerId, i) => {
      send(sockets[i], {
        type: 'dash_call_response',
        tableId: 'e2e-table',
        playerId,
        wantsDashCall: false,
      });
    });
    await new Promise((r) => setTimeout(r, 200));

    // All 4 players pass on bidding -> round should resolve as all-passed.
    PLAYERS.forEach((playerId, i) => {
      send(sockets[i], { type: 'pass_bid', tableId: 'e2e-table', playerId });
    });
    await new Promise((r) => setTimeout(r, 200));

    for (let i = 0; i < 4; i++) {
      const roundComplete = inboxes[i].find((m) => m.type === 'round_complete');
      assert.ok(roundComplete, `player ${PLAYERS[i]} should have received round_complete`);
      const breakdown = (roundComplete as any).breakdown as Array<{ total: number }>;
      for (const b of breakdown) assert.equal(b.total, 0);
    }

    for (const s of sockets) s.close();
  } finally {
    server.close();
  }
});

test('E2E: an out-of-turn bid is rejected with an error message, not silently accepted', async () => {
  const port = 19080 + Math.floor(Math.random() * 1000);
  const server = new GameServer(port);

  try {
    const sockets = await Promise.all(PLAYERS.map(() => connect(port)));
    const inboxes = sockets.map((s) => collectMessages(s));

    PLAYERS.forEach((playerId, i) => {
      send(sockets[i], { type: 'join_table', tableId: 'e2e-table-2', playerId });
    });
    await new Promise((r) => setTimeout(r, 200));

    PLAYERS.forEach((playerId, i) => {
      send(sockets[i], {
        type: 'dash_call_response',
        tableId: 'e2e-table-2',
        playerId,
        wantsDashCall: false,
      });
    });
    await new Promise((r) => setTimeout(r, 200));

    // p2 tries to bid before p1 (seatOrder[0]) — should be rejected.
    send(sockets[1], { type: 'place_bid', tableId: 'e2e-table-2', playerId: 'p2', tricks: 5, trump: 'sans' });
    await new Promise((r) => setTimeout(r, 200));

    const errorMsg = inboxes[1].find((m) => m.type === 'error');
    assert.ok(errorMsg, 'p2 should receive an error for acting out of turn');

    for (const s of sockets) s.close();
  } finally {
    server.close();
  }
});
