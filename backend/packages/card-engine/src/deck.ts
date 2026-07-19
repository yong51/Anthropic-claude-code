import { Card, PlayerId, Rank, Suit } from './types';

const SUITS: Suit[] = ['spades', 'hearts', 'diamonds', 'clubs'];
const RANKS: Rank[] = [2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14];

/** Builds a standard, unshuffled 52-card deck. */
export function buildDeck(): Card[] {
  const deck: Card[] = [];
  for (const suit of SUITS) {
    for (const rank of RANKS) {
      deck.push({ suit, rank });
    }
  }
  return deck;
}

/**
 * Fisher-Yates shuffle. Accepts an injectable RNG so tests can be
 * deterministic (pass a seeded RNG) while production uses Math.random.
 */
export function shuffleDeck(deck: Card[], rng: () => number = Math.random): Card[] {
  const shuffled = [...deck];
  for (let i = shuffled.length - 1; i > 0; i--) {
    const j = Math.floor(rng() * (i + 1));
    [shuffled[i], shuffled[j]] = [shuffled[j], shuffled[i]];
  }
  return shuffled;
}

/**
 * Deals a shuffled 52-card deck evenly to exactly 4 players (13 cards each).
 * Throws if the deck size or player count doesn't divide evenly — this is
 * a hard game-rule invariant, not a soft validation.
 */
export function dealHands(deck: Card[], playerIds: PlayerId[]): Record<PlayerId, Card[]> {
  if (playerIds.length !== 4) {
    throw new Error(`Estimation requires exactly 4 players, got ${playerIds.length}`);
  }
  if (deck.length !== 52) {
    throw new Error(`Deck must contain exactly 52 cards, got ${deck.length}`);
  }

  const hands: Record<PlayerId, Card[]> = {};
  for (const id of playerIds) hands[id] = [];

  deck.forEach((card, index) => {
    const playerId = playerIds[index % 4];
    hands[playerId].push(card);
  });

  return hands;
}

/** Convenience: shuffle + deal in one call, using a fresh standard deck. */
export function dealNewGame(
  playerIds: PlayerId[],
  rng: () => number = Math.random
): Record<PlayerId, Card[]> {
  const deck = shuffleDeck(buildDeck(), rng);
  return dealHands(deck, playerIds);
}
