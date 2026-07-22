import { test } from 'node:test';
import assert from 'node:assert/strict';
import { buildDeck, shuffleDeck, dealHands, dealNewGame } from '../src/deck';

test('buildDeck produces exactly 52 unique cards', () => {
  const deck = buildDeck();
  assert.equal(deck.length, 52);

  const unique = new Set(deck.map((c) => `${c.suit}-${c.rank}`));
  assert.equal(unique.size, 52);
});

test('shuffleDeck preserves all cards, only reorders them', () => {
  const deck = buildDeck();
  const shuffled = shuffleDeck(deck, () => 0.42); // deterministic RNG for the test

  assert.equal(shuffled.length, 52);
  const originalSet = new Set(deck.map((c) => `${c.suit}-${c.rank}`));
  const shuffledSet = new Set(shuffled.map((c) => `${c.suit}-${c.rank}`));
  assert.deepEqual(originalSet, shuffledSet);
});

test('dealHands gives each of 4 players exactly 13 cards with no overlap', () => {
  const deck = buildDeck();
  const players = ['p1', 'p2', 'p3', 'p4'];
  const hands = dealHands(deck, players);

  for (const p of players) {
    assert.equal(hands[p].length, 13);
  }

  const allDealtCards = players.flatMap((p) => hands[p]);
  const unique = new Set(allDealtCards.map((c) => `${c.suit}-${c.rank}`));
  assert.equal(unique.size, 52, 'no card should be dealt to more than one player');
});

test('dealHands throws if not exactly 4 players', () => {
  const deck = buildDeck();
  assert.throws(() => dealHands(deck, ['p1', 'p2', 'p3']));
  assert.throws(() => dealHands(deck, ['p1', 'p2', 'p3', 'p4', 'p5']));
});

test('dealHands throws if deck is not exactly 52 cards', () => {
  const shortDeck = buildDeck().slice(0, 40);
  assert.throws(() => dealHands(shortDeck, ['p1', 'p2', 'p3', 'p4']));
});

test('dealNewGame is deterministic when given a seeded rng', () => {
  const players = ['p1', 'p2', 'p3', 'p4'];
  let callCount = 0;
  const seededRng = () => {
    // simple deterministic sequence, not cryptographically meaningful —
    // just needs to be repeatable for the test
    callCount += 1;
    return (callCount * 0.1) % 1;
  };

  const gameA = dealNewGame(players, seededRng);
  callCount = 0;
  const gameB = dealNewGame(players, seededRng);

  assert.deepEqual(gameA, gameB);
});
