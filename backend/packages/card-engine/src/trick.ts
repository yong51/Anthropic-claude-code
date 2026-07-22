import { Card, PlayerId, Suit, Trump, TrickPlay } from './types';

export class IllegalPlayError extends Error {}

/**
 * Returns true if `card` is a legal play given the player's remaining
 * `hand` and the suit that was led this trick (`leadSuit` is null if this
 * card IS the lead, i.e., first play of the trick).
 *
 * Rule: a player must follow the led suit if they hold any card of that
 * suit; otherwise they may play anything (including trump, if the round
 * has one).
 */
export function isValidPlay(card: Card, hand: Card[], leadSuit: Suit | null): boolean {
  if (leadSuit === null) return true; // leading — any card is legal

  const hasLeadSuit = hand.some((c) => c.suit === leadSuit);
  if (!hasLeadSuit) return true; // void in led suit — free to play anything

  return card.suit === leadSuit;
}

/**
 * Validates a proposed play and throws IllegalPlayError with a clear
 * reason if it violates the follow-suit rule. Call this server-side
 * before accepting any client-submitted card play.
 */
export function validatePlay(card: Card, hand: Card[], leadSuit: Suit | null): void {
  if (!isValidPlay(card, hand, leadSuit)) {
    throw new IllegalPlayError(
      `Must follow suit (${leadSuit}) — player holds a card of that suit and cannot play ${card.suit} ${card.rank}`
    );
  }
}

/**
 * Determines the winner of a completed trick (all 4 plays present).
 *
 * Resolution order:
 *  1. If the round trump is a real suit (not 'sans') and one or more trump
 *     cards were played, the highest-ranked trump card wins.
 *  2. Otherwise, the highest-ranked card of the LED suit wins (cards of a
 *     different, non-trump suit played by a void player never win).
 */
export function resolveTrickWinner(plays: TrickPlay[], trump: Trump): PlayerId {
  if (plays.length !== 4) {
    throw new Error(`A trick must have exactly 4 plays to resolve, got ${plays.length}`);
  }

  const leadSuit = plays[0].card.suit;

  if (trump !== 'sans') {
    const trumpPlays = plays.filter((p) => p.card.suit === trump);
    if (trumpPlays.length > 0) {
      return highestRank(trumpPlays).playerId;
    }
  }

  const leadSuitPlays = plays.filter((p) => p.card.suit === leadSuit);
  return highestRank(leadSuitPlays).playerId;
}

function highestRank(plays: TrickPlay[]): TrickPlay {
  return plays.reduce((best, current) => (current.card.rank > best.card.rank ? current : best));
}
