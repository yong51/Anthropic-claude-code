import { test } from 'node:test';
import assert from 'node:assert/strict';
import { TableSession } from '../src/tableSession';
import { ServerMessage } from '../src/protocol';
import { Card } from '@estimation/card-engine';

const PLAYERS = ['p1', 'p2', 'p3', 'p4'];

/** Deterministic RNG so dealt hands are reproducible across test runs. */
function seededRng(seed = 1): () => number {
  let value = seed;
  return () => {
    value = (value * 9301 + 49297) % 233280;
    return value / 233280;
  };
}

function makeSession() {
  const messages: Array<{ target: string; message: ServerMessage }> = [];
  const emit = (target: string, message: ServerMessage) => messages.push({ target, message });
  const session = new TableSession('table-1', PLAYERS, emit, seededRng(7));
  return { session, messages };
}

function allPass(session: TableSession) {
  for (const playerId of PLAYERS) {
    session.submitDashCall(playerId, false);
  }
  for (const playerId of PLAYERS) {
    session.submitBidAction(playerId, { type: 'pass' });
  }
}

test('TableSession: constructor rejects a seat order that is not exactly 4 players', () => {
  assert.throws(() => new TableSession('t', ['p1', 'p2'], () => {}));
});

test('TableSession: startRound deals a private hand to each player and prompts dash call', () => {
  const { session, messages } = makeSession();
  session.startRound();

  const handMessages = messages.filter((m) => m.message.type === 'your_hand');
  assert.equal(handMessages.length, 4);

  for (const playerId of PLAYERS) {
    const msg = handMessages.find((m) => m.target === playerId);
    assert.ok(msg, `expected a your_hand message targeted at ${playerId}`);
    assert.equal((msg!.message as { hand: Card[] }).hand.length, 13);
  }

  const promptMessages = messages.filter((m) => m.message.type === 'dash_call_prompt');
  assert.equal(promptMessages.length, 1);
  assert.equal(promptMessages[0].target, 'all');
});

test('TableSession: dash call declarations must come one per player, then advance to bidding', () => {
  const { session, messages } = makeSession();
  session.startRound();

  session.submitDashCall('p1', false);
  session.submitDashCall('p2', true, 'over');
  session.submitDashCall('p3', false);

  // bidding should not have started yet — only 3 of 4 declared
  assert.equal(messages.some((m) => m.message.type === 'bidding_turn'), false);

  session.submitDashCall('p4', false);

  const biddingTurn = messages.find((m) => m.message.type === 'bidding_turn');
  assert.ok(biddingTurn);
});

test('TableSession: rejects a duplicate Dash Call response from the same player', () => {
  const { session } = makeSession();
  session.startRound();
  session.submitDashCall('p1', false);
  assert.throws(() => session.submitDashCall('p1', true, 'over'));
});

test('TableSession: rejects bidding actions before dash call phase completes', () => {
  const { session } = makeSession();
  session.startRound();
  assert.throws(() => session.submitBidAction('p1', { type: 'pass' }));
});

test('TableSession: enforces turn order during bidding', () => {
  const { session } = makeSession();
  session.startRound();
  for (const playerId of PLAYERS) session.submitDashCall(playerId, false);

  // p2 tries to act before p1 (seatOrder[0]) — should be rejected
  assert.throws(() => session.submitBidAction('p2', { type: 'pass' }));
});

test('TableSession: all-pass round resolves to round_complete with zero totals', () => {
  const { session, messages } = makeSession();
  session.startRound();
  allPass(session);

  const roundComplete = messages.find((m) => m.message.type === 'round_complete');
  assert.ok(roundComplete);
  const breakdown = (roundComplete!.message as any).breakdown as Array<{ total: number }>;
  for (const b of breakdown) assert.equal(b.total, 0);

  const biddingComplete = messages.find((m) => m.message.type === 'bidding_complete') as any;
  assert.equal(biddingComplete.message.allPassed, true);
});

test('TableSession: a full round with a winning bid plays out to completion and scores it', () => {
  const { session, messages } = makeSession();
  session.startRound();
  for (const playerId of PLAYERS) session.submitDashCall(playerId, false);

  // p1 bids 4 tricks sans, everyone else passes
  session.submitBidAction('p1', { type: 'bid', tricks: 4, trump: 'sans' });
  session.submitBidAction('p2', { type: 'pass' });
  session.submitBidAction('p3', { type: 'pass' });
  session.submitBidAction('p4', { type: 'pass' });

  const biddingComplete = messages.find((m) => m.message.type === 'bidding_complete') as any;
  assert.equal(biddingComplete.message.allPassed, false);
  assert.equal(biddingComplete.message.winner.playerId, 'p1');
  assert.equal(session.getPhase(), 'playing');

  // Play all 13 tricks. We don't know the exact dealt hands in advance, so
  // drive play generically: on each turn, find whichever seated player is
  // expected next (from the play_turn message) and have them play their
  // first hand-legal card via a small local hand tracker mirroring dealt cards.
  //
  // For a deterministic, fully-controlled trick-by-trick test see
  // match.test.ts in the card-engine package — this test's purpose is to
  // confirm TableSession correctly drives a real round to completion end
  // to end, not to re-verify trick-resolution rules already covered there.
  playAllTricksLegally(session, messages);

  const roundComplete = messages.filter((m) => m.message.type === 'round_complete');
  assert.equal(roundComplete.length, 1);
  assert.equal(session.getPhase(), 'complete');
});

/**
 * Drives the "playing" phase to completion by always playing a legal card
 * for whichever player's turn it is, using the hand each player was dealt
 * (captured from their own your_hand message).
 */
function playAllTricksLegally(
  session: TableSession,
  messages: Array<{ target: string; message: ServerMessage }>
) {
  const hands: Record<string, Card[]> = {};
  for (const playerId of PLAYERS) {
    const msg = messages.find((m) => m.target === playerId && m.message.type === 'your_hand');
    hands[playerId] = [...(msg!.message as { hand: Card[] }).hand];
  }

  let currentLeadSuit: Card['suit'] | null = null;
  let safety = 0;

  while (session.getPhase() === 'playing' && safety < 60) {
    safety += 1;
    const playTurnMessages = messages.filter((m) => m.message.type === 'play_turn');
    const latest = playTurnMessages[playTurnMessages.length - 1].message as {
      playerId: string;
      leadSuit: Card['suit'] | null;
    };
    currentLeadSuit = latest.leadSuit;
    const playerId = latest.playerId;
    const hand = hands[playerId];

    const legalCard =
      currentLeadSuit === null
        ? hand[0]
        : hand.find((c) => c.suit === currentLeadSuit) ?? hand[0];

    session.submitCardPlay(playerId, legalCard);
    hand.splice(hand.indexOf(legalCard), 1);
  }
}
