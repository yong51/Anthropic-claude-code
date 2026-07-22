import { test } from 'node:test';
import assert from 'node:assert/strict';
import { isValidPlay, validatePlay, resolveTrickWinner, IllegalPlayError } from '../src/trick';
import { Card, TrickPlay } from '../src/types';

const card = (suit: Card['suit'], rank: Card['rank']): Card => ({ suit, rank });

test('isValidPlay: leading a trick — any card is legal', () => {
  const hand = [card('hearts', 10), card('clubs', 5)];
  assert.equal(isValidPlay(card('clubs', 5), hand, null), true);
});

test('isValidPlay: must follow suit if holding it', () => {
  const hand = [card('hearts', 10), card('clubs', 5)];
  assert.equal(isValidPlay(card('hearts', 10), hand, 'hearts'), true);
  assert.equal(isValidPlay(card('clubs', 5), hand, 'hearts'), false);
});

test('isValidPlay: free to play anything when void in the led suit', () => {
  const hand = [card('clubs', 5), card('spades', 9)];
  assert.equal(isValidPlay(card('clubs', 5), hand, 'hearts'), true);
  assert.equal(isValidPlay(card('spades', 9), hand, 'hearts'), true);
});

test('validatePlay: throws IllegalPlayError on a suit-following violation', () => {
  const hand = [card('hearts', 10), card('clubs', 5)];
  assert.throws(() => validatePlay(card('clubs', 5), hand, 'hearts'), IllegalPlayError);
});

test('resolveTrickWinner: highest card of led suit wins with no trump involved', () => {
  const plays: TrickPlay[] = [
    { playerId: 'p1', card: card('hearts', 5) },
    { playerId: 'p2', card: card('hearts', 12) }, // Queen of hearts — should win
    { playerId: 'p3', card: card('clubs', 14) }, // Ace of clubs — off-suit, cannot win
    { playerId: 'p4', card: card('hearts', 9) },
  ];
  assert.equal(resolveTrickWinner(plays, 'spades'), 'p2');
});

test('resolveTrickWinner: a played trump card beats a higher led-suit card', () => {
  const plays: TrickPlay[] = [
    { playerId: 'p1', card: card('hearts', 14) }, // Ace of hearts, led suit
    { playerId: 'p2', card: card('clubs', 2) }, // 2 of clubs — but clubs is trump
    { playerId: 'p3', card: card('hearts', 10) },
    { playerId: 'p4', card: card('hearts', 13) },
  ];
  assert.equal(resolveTrickWinner(plays, 'clubs'), 'p2');
});

test('resolveTrickWinner: highest trump wins when multiple trumps are played', () => {
  const plays: TrickPlay[] = [
    { playerId: 'p1', card: card('diamonds', 14) }, // led suit
    { playerId: 'p2', card: card('clubs', 5) }, // trump
    { playerId: 'p3', card: card('clubs', 9) }, // higher trump — should win
    { playerId: 'p4', card: card('diamonds', 10) },
  ];
  assert.equal(resolveTrickWinner(plays, 'clubs'), 'p3');
});

test('resolveTrickWinner: sans (no trump) — highest led-suit card always wins', () => {
  const plays: TrickPlay[] = [
    { playerId: 'p1', card: card('spades', 8) },
    { playerId: 'p2', card: card('hearts', 14) }, // off-suit, cannot win under sans either
    { playerId: 'p3', card: card('spades', 13) }, // highest spade — wins
    { playerId: 'p4', card: card('spades', 2) },
  ];
  assert.equal(resolveTrickWinner(plays, 'sans'), 'p3');
});

test('resolveTrickWinner: throws if not exactly 4 plays', () => {
  const plays: TrickPlay[] = [
    { playerId: 'p1', card: card('spades', 8) },
    { playerId: 'p2', card: card('spades', 9) },
  ];
  assert.throws(() => resolveTrickWinner(plays, 'sans'));
});
