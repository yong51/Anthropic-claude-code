import { test } from 'node:test';
import assert from 'node:assert/strict';
import {
  outbids,
  validateBidAction,
  resolveBidding,
  BiddingError,
} from '../src/bidding';
import { BidAction } from '../src/types';

test('outbids: higher trick count always outbids', () => {
  assert.equal(
    outbids({ tricks: 6, trump: 'clubs' }, { playerId: 'p1', tricks: 5, trump: 'sans' }),
    true
  );
});

test('outbids: equal tricks requires strictly stronger trump', () => {
  assert.equal(
    outbids({ tricks: 5, trump: 'spades' }, { playerId: 'p1', tricks: 5, trump: 'hearts' }),
    true
  );
  assert.equal(
    outbids({ tricks: 5, trump: 'hearts' }, { playerId: 'p1', tricks: 5, trump: 'spades' }),
    false
  );
  assert.equal(
    outbids({ tricks: 5, trump: 'hearts' }, { playerId: 'p1', tricks: 5, trump: 'hearts' }),
    false,
    'identical bid does not outbid — must be strictly stronger'
  );
});

test('outbids: sans is the strongest possible trump', () => {
  assert.equal(
    outbids({ tricks: 5, trump: 'sans' }, { playerId: 'p1', tricks: 5, trump: 'spades' }),
    true
  );
});

test('outbids: any first bid outbids a null current highest', () => {
  assert.equal(outbids({ tricks: 4, trump: 'clubs' }, null), true);
});

test('validateBidAction: rejects bids below the minimum of 4 tricks', () => {
  const action: BidAction = { type: 'bid', playerId: 'p1', tricks: 3, trump: 'sans' };
  assert.throws(() => validateBidAction(action, null), BiddingError);
});

test('validateBidAction: rejects bids above 13 tricks', () => {
  const action: BidAction = { type: 'bid', playerId: 'p1', tricks: 14, trump: 'sans' };
  assert.throws(() => validateBidAction(action, null), BiddingError);
});

test('validateBidAction: rejects a bid that does not outbid the current highest', () => {
  const current = { playerId: 'p1', tricks: 6, trump: 'sans' as const };
  const action: BidAction = { type: 'bid', playerId: 'p2', tricks: 5, trump: 'sans' };
  assert.throws(() => validateBidAction(action, current), BiddingError);
});

test('validateBidAction: always allows passing regardless of current state', () => {
  const current = { playerId: 'p1', tricks: 6, trump: 'sans' as const };
  assert.doesNotThrow(() => validateBidAction({ type: 'pass', playerId: 'p2' }, current));
  assert.doesNotThrow(() => validateBidAction({ type: 'pass', playerId: 'p2' }, null));
});

test('resolveBidding: returns allPassed=true when every player passes', () => {
  const actions: BidAction[] = [
    { type: 'pass', playerId: 'p1' },
    { type: 'pass', playerId: 'p2' },
    { type: 'pass', playerId: 'p3' },
    { type: 'pass', playerId: 'p4' },
  ];
  const outcome = resolveBidding(actions);
  assert.equal(outcome.allPassed, true);
  assert.equal(outcome.winner, null);
});

test('resolveBidding: the last (highest) bid in the sequence wins', () => {
  const actions: BidAction[] = [
    { type: 'bid', playerId: 'p1', tricks: 4, trump: 'clubs' },
    { type: 'pass', playerId: 'p2' },
    { type: 'bid', playerId: 'p3', tricks: 6, trump: 'hearts' },
    { type: 'pass', playerId: 'p4' },
    { type: 'pass', playerId: 'p1' },
  ];
  const outcome = resolveBidding(actions);
  assert.equal(outcome.allPassed, false);
  assert.deepEqual(outcome.winner, { playerId: 'p3', tricks: 6, trump: 'hearts' });
});

test('resolveBidding: a same-trick-count stronger-trump bid overtakes the prior winner', () => {
  const actions: BidAction[] = [
    { type: 'bid', playerId: 'p1', tricks: 5, trump: 'clubs' },
    { type: 'bid', playerId: 'p2', tricks: 5, trump: 'sans' },
    { type: 'pass', playerId: 'p3' },
    { type: 'pass', playerId: 'p4' },
  ];
  const outcome = resolveBidding(actions);
  assert.deepEqual(outcome.winner, { playerId: 'p2', tricks: 5, trump: 'sans' });
});
