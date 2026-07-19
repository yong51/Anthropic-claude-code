/**
 * Core domain types for the Estimation card engine.
 *
 * This module has zero external dependencies and zero I/O — it is pure
 * game logic, designed to run identically on the server (source of truth)
 * and, if ever needed, inside a Unity client for prediction/preview.
 */

/** The four physical suits used to build the deck. */
export type Suit = 'spades' | 'hearts' | 'diamonds' | 'clubs';

/**
 * The trump options a bid can name. 'sans' means "no trump" and outranks
 * every physical suit, per the game rules (Sans > Spades > Hearts > Diamonds > Clubs).
 */
export type Trump = 'sans' | Suit;

/** Card rank, from lowest (2) to highest (Ace). */
export type Rank = 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9 | 10 | 11 | 12 | 13 | 14;
// 11=J, 12=Q, 13=K, 14=A

export interface Card {
  suit: Suit;
  rank: Rank;
}

export type PlayerId = string;

/** Ordered strongest-to-weakest. Index = strength (0 is strongest). */
export const TRUMP_STRENGTH_ORDER: Trump[] = ['sans', 'spades', 'hearts', 'diamonds', 'clubs'];

/** Lower number = stronger trump. Used to break bidding ties. */
export function trumpStrength(trump: Trump): number {
  const idx = TRUMP_STRENGTH_ORDER.indexOf(trump);
  if (idx === -1) throw new Error(`Unknown trump: ${trump}`);
  return idx;
}

/**
 * A player's declaration during the bidding phase.
 * A player either bids a trick count + trump, or passes.
 */
export type BidAction =
  | { type: 'bid'; playerId: PlayerId; tricks: number; trump: Trump }
  | { type: 'pass'; playerId: PlayerId };

/**
 * Special high-risk call a player may opt into before the bidding phase
 * starts (per the "Dash Call?" Yes/No prompt shown to every player).
 *
 * ASSUMPTION (flag for design confirmation): we model two variants —
 * 'over' (predicting an unusually high trick count) and 'under'
 * (predicting near-zero tricks) — matching the two distinct scoring rows
 * in the design doc: "(+) Dash Call" (+25/-25) and "(-) Dash Call" (+33/-33).
 * If the intended rule differs, only `scoring.ts` needs to change — this
 * type and the bidding/trick logic are unaffected.
 */
export type DashCallDeclaration =
  | { playerId: PlayerId; dashCall: false }
  | { playerId: PlayerId; dashCall: true; variant: 'over' | 'under' };

export interface TrickPlay {
  playerId: PlayerId;
  card: Card;
}

export interface RoundResult {
  callerId: PlayerId;
  callerBidTricks: number;
  trump: Trump;
  tricksWonByPlayer: Record<PlayerId, number>;
  allPassed: boolean;
  dashCallDeclarations: DashCallDeclaration[];
}
