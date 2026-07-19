import { test } from 'node:test';
import assert from 'node:assert/strict';
import { completeRound } from '../src/match';
import { Card, TrickPlay, DashCallDeclaration } from '../src/types';

const PLAYERS = ['p1', 'p2', 'p3', 'p4'];
const card = (suit: Card['suit'], rank: Card['rank']): Card => ({ suit, rank });

test('completeRound: all-passed produces zero score and does not error', () => {
  const dashCalls: DashCallDeclaration[] = PLAYERS.map((playerId) => ({
    playerId,
    dashCall: false,
  }));

  const { breakdown, roundResult } = completeRound(PLAYERS, null, [], dashCalls, false);

  assert.equal(roundResult.allPassed, true);
  for (const b of breakdown) assert.equal(b.total, 0);
});

test('completeRound: a full 2-trick mini-round resolves tricks and scores correctly', () => {
  const winningBid = { playerId: 'p1', tricks: 1, trump: 'hearts' as const };

  // Trick 1: p1 leads hearts, everyone follows suit, p1's Ace wins
  const trick1: TrickPlay[] = [
    { playerId: 'p1', card: card('hearts', 14) },
    { playerId: 'p2', card: card('hearts', 5) },
    { playerId: 'p3', card: card('hearts', 8) },
    { playerId: 'p4', card: card('hearts', 3) },
  ];

  // Trick 2: p2 leads clubs, p3 trumps in with hearts, p3 wins
  const trick2: TrickPlay[] = [
    { playerId: 'p2', card: card('clubs', 10) },
    { playerId: 'p3', card: card('hearts', 2) }, // trump
    { playerId: 'p4', card: card('clubs', 4) },
    { playerId: 'p1', card: card('clubs', 9) },
  ];

  const dashCalls: DashCallDeclaration[] = PLAYERS.map((playerId) => ({
    playerId,
    dashCall: false,
  }));

  const { breakdown, roundResult } = completeRound(
    PLAYERS,
    winningBid,
    [trick1, trick2],
    dashCalls,
    false
  );

  assert.equal(roundResult.tricksWonByPlayer['p1'], 1); // won trick 1
  assert.equal(roundResult.tricksWonByPlayer['p3'], 1); // won trick 2 by trumping
  assert.equal(roundResult.tricksWonByPlayer['p2'], 0);
  assert.equal(roundResult.tricksWonByPlayer['p4'], 0);

  // Caller (p1) bid 1, actually won 1 -> succeeded
  const p1Score = breakdown.find((b) => b.playerId === 'p1')!;
  assert.equal(p1Score.total, 10 + 1 + 10); // Round Score + Tricks Amount + Caller/With

  // p3 is the sole player with the most tricks among non-callers (1, tied with p1
  // who is excluded as caller) — but p1 also has 1, and "sole" is evaluated across
  // ALL players' trick counts per our implementation, so with p1 and p3 tied at 1,
  // there is no sole winner bonus for p3 here.
  const p3Score = breakdown.find((b) => b.playerId === 'p3')!;
  assert.equal(p3Score.onlyWinnerLoserBonus, 0);
});

test('completeRound: doubles all score components when the previous round was all-passed', () => {
  const winningBid = { playerId: 'p1', tricks: 1, trump: 'sans' as const };

  const trick1: TrickPlay[] = [
    { playerId: 'p1', card: card('spades', 14) },
    { playerId: 'p2', card: card('spades', 5) },
    { playerId: 'p3', card: card('spades', 8) },
    { playerId: 'p4', card: card('spades', 3) },
  ];

  const dashCalls: DashCallDeclaration[] = PLAYERS.map((playerId) => ({
    playerId,
    dashCall: false,
  }));

  const { breakdown } = completeRound(PLAYERS, winningBid, [trick1], dashCalls, true);

  const p1Score = breakdown.find((b) => b.playerId === 'p1')!;
  // Base would be 10 (round) + 1 (tricks) + 10 (caller) = 21, doubled = 42
  assert.equal(p1Score.total, 42);
});
