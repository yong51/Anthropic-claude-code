import { DashCallDeclaration, PlayerId, RoundResult } from './types';

/**
 * ============================================================================
 * ASSUMPTIONS — FLAG FOR GAME-DESIGN CONFIRMATION BEFORE SHIPPING
 * ============================================================================
 * The design doc's scoring table (§2.4) lists these rows, but doesn't fully
 * specify which player(s) each row applies to in every edge case. This
 * implementation encodes one consistent, testable interpretation. If actual
 * intended rules differ, only this file needs to change — bidding.ts and
 * trick.ts are rules-agnostic and unaffected.
 *
 *   Round Score        (+10/-10)  → applies to the Caller only, based on
 *                                    whether they met their bid.
 *   Tricks Amount       (+N/-N)   → applies to the Caller only: their
 *                                    ACTUAL tricks won if they succeeded,
 *                                    or their BID tricks (as a penalty) if
 *                                    they failed.
 *   Caller / With       (+10/-10) → a flat bonus/penalty to the Caller,
 *                                    stacked on top of Round Score.
 *   Only Winner/Loser    (+10/-10) → applies to any non-Caller player who
 *                                    was the SOLE player to win the most
 *                                    tricks, or the SOLE player to win zero
 *                                    tricks, in the round.
 *   Each Risk            (+10/-10) → applies per additional optional "risk"
 *                                    a player opts into (modeled here as a
 *                                    simple boolean per player for
 *                                    extensibility; not exercised by the
 *                                    Sprint 2 MVP scope).
 *   (+) Dash Call        (+25/-25) → replaces Caller/With for a Caller who
 *                                    declared the 'over' Dash Call variant.
 *   (-) Dash Call        (+33/-33) → replaces Caller/With for a Caller who
 *                                    declared the 'under' Dash Call variant.
 * ============================================================================
 */

export interface RoundScoreBreakdown {
  playerId: PlayerId;
  roundScore: number;
  tricksAmount: number;
  callerBonus: number;
  onlyWinnerLoserBonus: number;
  riskBonus: number;
  total: number;
}

export interface ScoringOptions {
  /** Players who opted into an additional "risk" this round. Optional, defaults to none. */
  playersWithRisk?: Set<PlayerId>;
  /** Whether a risk was successful for a given player (if they took one). Optional. */
  riskSucceeded?: Record<PlayerId, boolean>;
}

/**
 * Computes the full per-player score breakdown for a completed round.
 *
 * If `result.allPassed` is true, returns an empty breakdown for all
 * players with `total: 0` — the caller is responsible for separately
 * applying the "next round starts at double score" multiplier flag to
 * whatever round follows (this function only scores the round it's given).
 */
export function scoreRound(
  result: RoundResult,
  playerIds: PlayerId[],
  options: ScoringOptions = {}
): RoundScoreBreakdown[] {
  if (result.allPassed) {
    return playerIds.map((playerId) => emptyBreakdown(playerId));
  }

  const { callerId, callerBidTricks, tricksWonByPlayer, dashCallDeclarations } = result;

  const callerActualTricks = tricksWonByPlayer[callerId] ?? 0;
  const callerSucceeded = callerActualTricks >= callerBidTricks;

  const dashDeclaration = dashCallDeclarations.find(
    (d): d is Extract<DashCallDeclaration, { dashCall: true }> =>
      d.playerId === callerId && d.dashCall === true
  );

  const breakdowns: RoundScoreBreakdown[] = playerIds.map((playerId) => {
    if (playerId === callerId) {
      return scoreCallerBreakdown(playerId, callerSucceeded, callerActualTricks, callerBidTricks, dashDeclaration);
    }
    return scoreNonCallerBreakdown(playerId, result, options);
  });

  return breakdowns;
}

function scoreCallerBreakdown(
  playerId: PlayerId,
  succeeded: boolean,
  actualTricks: number,
  bidTricks: number,
  dashDeclaration: Extract<DashCallDeclaration, { dashCall: true }> | undefined
): RoundScoreBreakdown {
  const sign = succeeded ? 1 : -1;

  const roundScore = sign * 10;
  const tricksAmount = sign * (succeeded ? actualTricks : bidTricks);

  let callerBonus: number;
  if (dashDeclaration?.variant === 'over') {
    callerBonus = sign * 25;
  } else if (dashDeclaration?.variant === 'under') {
    callerBonus = sign * 33;
  } else {
    callerBonus = sign * 10;
  }

  const total = roundScore + tricksAmount + callerBonus;

  return {
    playerId,
    roundScore,
    tricksAmount,
    callerBonus,
    onlyWinnerLoserBonus: 0,
    riskBonus: 0,
    total,
  };
}

function scoreNonCallerBreakdown(
  playerId: PlayerId,
  result: RoundResult,
  options: ScoringOptions
): RoundScoreBreakdown {
  const onlyWinnerLoserBonus = computeOnlyWinnerLoserBonus(playerId, result);
  const riskBonus = computeRiskBonus(playerId, options);

  const total = onlyWinnerLoserBonus + riskBonus;

  return {
    playerId,
    roundScore: 0,
    tricksAmount: 0,
    callerBonus: 0,
    onlyWinnerLoserBonus,
    riskBonus,
    total,
  };
}

function computeOnlyWinnerLoserBonus(playerId: PlayerId, result: RoundResult): number {
  const entries = Object.entries(result.tricksWonByPlayer);
  const maxTricks = Math.max(...entries.map(([, count]) => count));
  const minTricks = Math.min(...entries.map(([, count]) => count));

  const playersWithMax = entries.filter(([, count]) => count === maxTricks);
  const playersWithMin = entries.filter(([, count]) => count === minTricks);

  const isSoleWinner = playersWithMax.length === 1 && playersWithMax[0][0] === playerId;
  const isSoleLoser =
    playersWithMin.length === 1 && playersWithMin[0][0] === playerId && minTricks === 0;

  if (isSoleWinner) return 10;
  if (isSoleLoser) return -10;
  return 0;
}

function computeRiskBonus(playerId: PlayerId, options: ScoringOptions): number {
  if (!options.playersWithRisk?.has(playerId)) return 0;
  const succeeded = options.riskSucceeded?.[playerId] ?? false;
  return succeeded ? 10 : -10;
}

function emptyBreakdown(playerId: PlayerId): RoundScoreBreakdown {
  return {
    playerId,
    roundScore: 0,
    tricksAmount: 0,
    callerBonus: 0,
    onlyWinnerLoserBonus: 0,
    riskBonus: 0,
    total: 0,
  };
}

/**
 * When a round has `allPassed: true`, the NEXT round's score multiplier
 * should be 2 per the design doc ("all players passed → next round starts
 * with double score"). Multiply every component of the next round's
 * breakdown by this factor before persisting to the match total.
 */
export function nextRoundMultiplier(previousRoundAllPassed: boolean): number {
  return previousRoundAllPassed ? 2 : 1;
}
