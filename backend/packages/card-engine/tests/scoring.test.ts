import { test } from 'node:test';
import assert from 'node:assert/strict';
import { scoreRound, nextRoundMultiplier } from '../src/scoring';
import { RoundResult } from '../src/types';

const PLAYERS = ['p1', 'p2', 'p3', 'p4'];

test('scoreRound: all-passed round returns zero for every player', () => {
  const result: RoundResult = {
    callerId: '',
    callerBidTricks: 0,
    trump: 'sans',
    tricksWonByPlayer: { p1: 0, p2: 0, p3: 0, p4: 0 },
    allPassed: true,
    dashCallDeclarations: [],
  };

  const breakdown = scoreRound(result, PLAYERS);
  for (const b of breakdown) {
    assert.equal(b.total, 0);
  }
});

test('scoreRound: caller who meets their bid scores positively', () => {
  const result: RoundResult = {
    callerId: 'p1',
    callerBidTricks: 6,
    trump: 'hearts',
    tricksWonByPlayer: { p1: 6, p2: 3, p3: 2, p4: 2 },
    allPassed: false,
    dashCallDeclarations: [{ playerId: 'p1', dashCall: false }],
  };

  const breakdown = scoreRound(result, PLAYERS);
  const callerScore = breakdown.find((b) => b.playerId === 'p1')!;

  // Round Score (+10) + Tricks Amount (+6, actual tricks) + Caller/With (+10)
  assert.equal(callerScore.roundScore, 10);
  assert.equal(callerScore.tricksAmount, 6);
  assert.equal(callerScore.callerBonus, 10);
  assert.equal(callerScore.total, 26);
});

test('scoreRound: caller who fails their bid scores negatively, penalized by BID tricks not actual', () => {
  const result: RoundResult = {
    callerId: 'p1',
    callerBidTricks: 8,
    trump: 'hearts',
    tricksWonByPlayer: { p1: 5, p2: 4, p3: 2, p4: 2 },
    allPassed: false,
    dashCallDeclarations: [{ playerId: 'p1', dashCall: false }],
  };

  const breakdown = scoreRound(result, PLAYERS);
  const callerScore = breakdown.find((b) => b.playerId === 'p1')!;

  // Round Score (-10) + Tricks Amount (-8, the BID amount, as a penalty) + Caller/With (-10)
  assert.equal(callerScore.roundScore, -10);
  assert.equal(callerScore.tricksAmount, -8);
  assert.equal(callerScore.callerBonus, -10);
  assert.equal(callerScore.total, -28);
});

test('scoreRound: successful (+) Dash Call gives +25 instead of the normal +10 caller bonus', () => {
  const result: RoundResult = {
    callerId: 'p1',
    callerBidTricks: 6,
    trump: 'hearts',
    tricksWonByPlayer: { p1: 7, p2: 2, p3: 2, p4: 2 },
    allPassed: false,
    dashCallDeclarations: [{ playerId: 'p1', dashCall: true, variant: 'over' }],
  };

  const breakdown = scoreRound(result, PLAYERS);
  const callerScore = breakdown.find((b) => b.playerId === 'p1')!;
  assert.equal(callerScore.callerBonus, 25);
});

test('scoreRound: failed (-) Dash Call gives -33 instead of the normal -10 caller bonus', () => {
  const result: RoundResult = {
    callerId: 'p1',
    callerBidTricks: 10,
    trump: 'hearts',
    tricksWonByPlayer: { p1: 4, p2: 5, p3: 2, p4: 2 },
    allPassed: false,
    dashCallDeclarations: [{ playerId: 'p1', dashCall: true, variant: 'under' }],
  };

  const breakdown = scoreRound(result, PLAYERS);
  const callerScore = breakdown.find((b) => b.playerId === 'p1')!;
  assert.equal(callerScore.callerBonus, -33);
});

test('scoreRound: sole winner of all tricks among non-callers gets +10 Only Winner bonus', () => {
  const result: RoundResult = {
    callerId: 'p1',
    callerBidTricks: 4,
    trump: 'hearts',
    tricksWonByPlayer: { p1: 4, p2: 7, p3: 1, p4: 1 }, // p2 clearly has the most among non-callers
    allPassed: false,
    dashCallDeclarations: [{ playerId: 'p1', dashCall: false }],
  };

  const breakdown = scoreRound(result, PLAYERS);
  const p2Score = breakdown.find((b) => b.playerId === 'p2')!;
  assert.equal(p2Score.onlyWinnerLoserBonus, 10);
});

test('scoreRound: sole player with zero tricks gets -10 Only Loser penalty', () => {
  const result: RoundResult = {
    callerId: 'p1',
    callerBidTricks: 4,
    trump: 'hearts',
    tricksWonByPlayer: { p1: 4, p2: 5, p3: 4, p4: 0 },
    allPassed: false,
    dashCallDeclarations: [{ playerId: 'p1', dashCall: false }],
  };

  const breakdown = scoreRound(result, PLAYERS);
  const p4Score = breakdown.find((b) => b.playerId === 'p4')!;
  assert.equal(p4Score.onlyWinnerLoserBonus, -10);
});

test('scoreRound: no Only Winner/Loser bonus when max or min tricks are tied between players', () => {
  const result: RoundResult = {
    callerId: 'p1',
    callerBidTricks: 4,
    trump: 'hearts',
    tricksWonByPlayer: { p1: 4, p2: 4, p3: 3, p4: 2 }, // p1 and p2 tie for max
    allPassed: false,
    dashCallDeclarations: [{ playerId: 'p1', dashCall: false }],
  };

  const breakdown = scoreRound(result, PLAYERS);
  const p2Score = breakdown.find((b) => b.playerId === 'p2')!;
  assert.equal(p2Score.onlyWinnerLoserBonus, 0, 'tied for max — no sole winner bonus');
});

test('scoreRound: Each Risk bonus applies only to players who opted in, based on success', () => {
  const result: RoundResult = {
    callerId: 'p1',
    callerBidTricks: 4,
    trump: 'hearts',
    tricksWonByPlayer: { p1: 4, p2: 3, p3: 3, p4: 3 },
    allPassed: false,
    dashCallDeclarations: [{ playerId: 'p1', dashCall: false }],
  };

  const breakdown = scoreRound(result, PLAYERS, {
    playersWithRisk: new Set(['p2', 'p3']),
    riskSucceeded: { p2: true, p3: false },
  });

  assert.equal(breakdown.find((b) => b.playerId === 'p2')!.riskBonus, 10);
  assert.equal(breakdown.find((b) => b.playerId === 'p3')!.riskBonus, -10);
  assert.equal(breakdown.find((b) => b.playerId === 'p4')!.riskBonus, 0, 'p4 did not opt into a risk');
});

test('nextRoundMultiplier: returns 2 after an all-passed round, 1 otherwise', () => {
  assert.equal(nextRoundMultiplier(true), 2);
  assert.equal(nextRoundMultiplier(false), 1);
});
