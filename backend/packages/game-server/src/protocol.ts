import { Card, PlayerId, Trump } from '@estimation/card-engine';

/**
 * All messages a client can send. The server treats every one of these as
 * untrusted input — every field is re-validated against actual server-side
 * game state before being accepted (see TableSession).
 */
export type ClientMessage =
  | { type: 'join_table'; tableId: string; playerId: PlayerId }
  | { type: 'dash_call_response'; tableId: string; playerId: PlayerId; wantsDashCall: boolean; variant?: 'over' | 'under' }
  | { type: 'place_bid'; tableId: string; playerId: PlayerId; tricks: number; trump: Trump }
  | { type: 'pass_bid'; tableId: string; playerId: PlayerId }
  | { type: 'play_card'; tableId: string; playerId: PlayerId; card: Card };

/**
 * All messages the server can send. `your_hand` is only ever sent to the
 * owning player's socket — this is the single most important rule in the
 * whole protocol: a player's hand contents must never be broadcast to
 * anyone else's connection.
 */
export type ServerMessage =
  | { type: 'table_joined'; tableId: string; playerId: PlayerId; seatOrder: PlayerId[] }
  | { type: 'your_hand'; hand: Card[] }
  | { type: 'dash_call_prompt' }
  | { type: 'bidding_turn'; playerId: PlayerId; currentHighest: { playerId: PlayerId; tricks: number; trump: Trump } | null }
  | { type: 'bid_placed'; playerId: PlayerId; tricks: number; trump: Trump }
  | { type: 'bid_passed'; playerId: PlayerId }
  | { type: 'bidding_complete'; allPassed: boolean; winner: { playerId: PlayerId; tricks: number; trump: Trump } | null }
  | { type: 'play_turn'; playerId: PlayerId; leadSuit: Card['suit'] | null }
  | { type: 'card_played'; playerId: PlayerId; card: Card }
  | { type: 'trick_complete'; winnerId: PlayerId; tricksWonByPlayer: Record<PlayerId, number> }
  | { type: 'round_complete'; breakdown: Array<{ playerId: PlayerId; total: number }> }
  | { type: 'player_disconnected'; playerId: PlayerId }
  | { type: 'error'; message: string };
