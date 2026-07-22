import {
  Card,
  PlayerId,
  Trump,
  BidAction,
  DashCallDeclaration,
  CurrentHighestBid,
  TrickPlay,
  validateBidAction,
  BiddingError,
  resolveTrickWinner,
  validatePlay,
  IllegalPlayError,
  completeRound,
  dealNewGame,
} from '@estimation/card-engine';
import { ServerMessage } from './protocol';

export type EmitFn = (target: PlayerId | 'all', message: ServerMessage) => void;

export class TableSessionError extends Error {}

/**
 * Owns the full lifecycle of a single table's current round: dealing,
 * dash-call declarations, bidding, trick-by-trick play, and final scoring.
 *
 * This class is transport-agnostic — it knows nothing about WebSockets.
 * It's driven by explicit method calls (submitDashCall, submitBidAction,
 * submitCardPlay) and communicates outward only via the injected `emit`
 * callback. That's what makes it fully unit-testable without a real
 * network connection (see tests/tableSession.test.ts) and reusable behind
 * any transport (WebSocket today, something else later if ever needed).
 *
 * SERVER-AUTHORITATIVE BY DESIGN: hands are held here, in server memory,
 * never sent to any client except the owning player's own hand. Every
 * incoming action is re-validated against actual game state — a malicious
 * or buggy client cannot force an illegal bid or card play through.
 */
export class TableSession {
  private phase: 'dash_call' | 'bidding' | 'playing' | 'complete' = 'dash_call';

  private hands: Record<PlayerId, Card[]> = {};
  private dashCallDeclarations: DashCallDeclaration[] = [];

  private turnIndex = 0;
  private bidHistory: BidAction[] = [];
  private currentHighest: CurrentHighestBid | null = null;
  private consecutivePasses = 0;

  private currentTrickPlays: TrickPlay[] = [];
  private completedTricks: TrickPlay[][] = [];
  private tricksWonByPlayer: Record<PlayerId, number> = {};
  private leaderIndex = 0;
  private previousRoundAllPassed = false;

  constructor(
    private readonly tableId: string,
    private readonly seatOrder: PlayerId[],
    private readonly emit: EmitFn,
    private readonly rng: () => number = Math.random
  ) {
    if (seatOrder.length !== 4) {
      throw new TableSessionError(`A table requires exactly 4 seated players, got ${seatOrder.length}`);
    }
  }

  /** Starts (or restarts, for a new round) the deal + dash-call phase. */
  startRound(previousRoundAllPassed = false): void {
    this.phase = 'dash_call';
    this.hands = dealNewGame(this.seatOrder, this.rng);
    this.dashCallDeclarations = [];
    this.turnIndex = 0;
    this.bidHistory = [];
    this.currentHighest = null;
    this.consecutivePasses = 0;
    this.currentTrickPlays = [];
    this.completedTricks = [];
    this.tricksWonByPlayer = Object.fromEntries(this.seatOrder.map((id) => [id, 0]));
    this.previousRoundAllPassed = previousRoundAllPassed;
    this.leaderIndex = 0;

    for (const playerId of this.seatOrder) {
      this.emit(playerId, { type: 'your_hand', hand: this.hands[playerId] });
    }
    this.emit('all', { type: 'dash_call_prompt' });
  }

  /**
   * Records one player's Dash Call declaration. Dash Call is asked of all
   * 4 players simultaneously (not turn-based) — bidding begins once every
   * seated player has responded.
   */
  submitDashCall(playerId: PlayerId, wantsDashCall: boolean, variant?: 'over' | 'under'): void {
    this.assertPhase('dash_call');
    this.assertSeated(playerId);

    if (this.dashCallDeclarations.some((d) => d.playerId === playerId)) {
      throw new TableSessionError(`${playerId} has already responded to the Dash Call prompt`);
    }

    const declaration: DashCallDeclaration = wantsDashCall
      ? { playerId, dashCall: true, variant: variant ?? 'over' }
      : { playerId, dashCall: false };

    this.dashCallDeclarations.push(declaration);

    if (this.dashCallDeclarations.length === 4) {
      this.phase = 'bidding';
      this.emit('all', {
        type: 'bidding_turn',
        playerId: this.seatOrder[0],
        currentHighest: null,
      });
    }
  }

  /** Records a bid or pass from the player whose turn it currently is. */
  submitBidAction(playerId: PlayerId, action: { type: 'bid'; tricks: number; trump: Trump } | { type: 'pass' }): void {
    this.assertPhase('bidding');
    this.assertSeated(playerId);

    const expectedPlayer = this.seatOrder[this.turnIndex % 4];
    if (playerId !== expectedPlayer) {
      throw new TableSessionError(`It is not ${playerId}'s turn to bid (expected ${expectedPlayer})`);
    }

    const bidAction: BidAction =
      action.type === 'bid'
        ? { type: 'bid', playerId, tricks: action.tricks, trump: action.trump }
        : { type: 'pass', playerId };

    validateBidAction(bidAction, this.currentHighest); // throws BiddingError if illegal

    this.bidHistory.push(bidAction);

    if (bidAction.type === 'bid') {
      this.currentHighest = { playerId, tricks: bidAction.tricks, trump: bidAction.trump };
      this.consecutivePasses = 0;
      this.emit('all', { type: 'bid_placed', playerId, tricks: bidAction.tricks, trump: bidAction.trump });
    } else {
      this.consecutivePasses += 1;
      this.emit('all', { type: 'bid_passed', playerId });
    }

    this.turnIndex += 1;

    const biddingResolved =
      (this.currentHighest !== null && this.consecutivePasses >= 3) ||
      (this.currentHighest === null && this.consecutivePasses >= 4);

    if (biddingResolved) {
      this.resolveBiddingPhase();
      return;
    }

    this.emit('all', {
      type: 'bidding_turn',
      playerId: this.seatOrder[this.turnIndex % 4],
      currentHighest: this.currentHighest,
    });
  }

  private resolveBiddingPhase(): void {
    const allPassed = this.currentHighest === null;
    this.emit('all', { type: 'bidding_complete', allPassed, winner: this.currentHighest });

    if (allPassed) {
      this.finalizeRound();
      return;
    }

    this.phase = 'playing';
    this.leaderIndex = this.seatOrder.indexOf(this.currentHighest!.playerId);
    this.emit('all', {
      type: 'play_turn',
      playerId: this.seatOrder[this.leaderIndex],
      leadSuit: null,
    });
  }

  /** Records a card play from whichever player's turn it currently is. */
  submitCardPlay(playerId: PlayerId, card: Card): void {
    this.assertPhase('playing');
    this.assertSeated(playerId);

    const expectedPlayer = this.seatOrder[(this.leaderIndex + this.currentTrickPlays.length) % 4];
    if (playerId !== expectedPlayer) {
      throw new TableSessionError(`It is not ${playerId}'s turn to play (expected ${expectedPlayer})`);
    }

    const hand = this.hands[playerId];
    // The suit that was led BEFORE this play — null only if this play IS the
    // lead. Used purely to validate follow-suit for the play happening now.
    const precedingLeadSuit = this.currentTrickPlays.length === 0 ? null : this.currentTrickPlays[0].card.suit;

    validatePlay(card, hand, precedingLeadSuit); // throws IllegalPlayError if it violates follow-suit

    const cardIndex = hand.findIndex((c) => c.suit === card.suit && c.rank === card.rank);
    if (cardIndex === -1) {
      throw new TableSessionError(`${playerId} does not hold ${card.suit} ${card.rank}`);
    }
    hand.splice(cardIndex, 1);

    this.currentTrickPlays.push({ playerId, card });
    this.emit('all', { type: 'card_played', playerId, card });

    if (this.currentTrickPlays.length < 4) {
      // Now that at least one card has been played this trick, the suit
      // led is definitively currentTrickPlays[0]'s suit — this is what the
      // NEXT player needs to know in order to follow suit correctly.
      const trickLeadSuit = this.currentTrickPlays[0].card.suit;
      const nextPlayer = this.seatOrder[(this.leaderIndex + this.currentTrickPlays.length) % 4];
      this.emit('all', { type: 'play_turn', playerId: nextPlayer, leadSuit: trickLeadSuit });
      return;
    }

    // Trick complete — resolve it.
    const winnerId = resolveTrickWinner(this.currentTrickPlays, this.currentHighest!.trump);
    this.completedTricks.push(this.currentTrickPlays);
    this.tricksWonByPlayer[winnerId] = (this.tricksWonByPlayer[winnerId] ?? 0) + 1;

    this.emit('all', {
      type: 'trick_complete',
      winnerId,
      tricksWonByPlayer: { ...this.tricksWonByPlayer },
    });

    this.currentTrickPlays = [];
    this.leaderIndex = this.seatOrder.indexOf(winnerId);

    if (this.completedTricks.length === 13) {
      this.finalizeRound();
      return;
    }

    this.emit('all', { type: 'play_turn', playerId: this.seatOrder[this.leaderIndex], leadSuit: null });
  }

  private finalizeRound(): void {
    const { breakdown } = completeRound(
      this.seatOrder,
      this.currentHighest,
      this.completedTricks,
      this.dashCallDeclarations,
      this.previousRoundAllPassed
    );

    this.phase = 'complete';
    this.emit('all', {
      type: 'round_complete',
      breakdown: breakdown.map((b: { playerId: string; total: number }) => ({
        playerId: b.playerId,
        total: b.total,
      })),
    });
  }

  private assertPhase(expected: 'dash_call' | 'bidding' | 'playing' | 'complete'): void {
    if (this.phase !== expected) {
      throw new TableSessionError(`Action not valid in phase '${this.phase}' (expected '${expected}')`);
    }
  }

  private assertSeated(playerId: PlayerId): void {
    if (!this.seatOrder.includes(playerId)) {
      throw new TableSessionError(`${playerId} is not seated at table ${this.tableId}`);
    }
  }

  /** Exposed for tests and for reconnect logic (send a snapshot to a rejoining client). */
  getPhase() {
    return this.phase;
  }
}
