import { Card, PlayerId, Suit, Trump, TrickPlay, RoundResult, DashCallDeclaration } from './types';
import { resolveTrickWinner, validatePlay } from './trick';
import { CurrentHighestBid } from './bidding';
import { RoundScoreBreakdown, scoreRound, nextRoundMultiplier } from './scoring';

/**
 * Orchestrates a single completed round from a fixed set of inputs:
 * - the winning bid (or null if all passed)
 * - the full sequence of tricks already played (validated by the caller
 *   as they occurred, via validatePlay from trick.ts)
 * - dash call declarations
 *
 * This is intentionally a pure function over already-decided inputs rather
 * than a stateful "play the whole round for you" engine — in production,
 * the game server drives play trick-by-trick in real time (validating each
 * play against each player's hand as it happens) and calls this at the end
 * purely to compute the final score from the recorded outcome.
 */
export function completeRound(
  playerIds: PlayerId[],
  winningBid: CurrentHighestBid | null,
  tricks: TrickPlay[][],
  dashCallDeclarations: DashCallDeclaration[],
  previousRoundAllPassed: boolean,
  scoringOptions?: Parameters<typeof scoreRound>[2]
): { breakdown: RoundScoreBreakdown[]; roundResult: RoundResult } {
  if (winningBid === null) {
    const roundResult: RoundResult = {
      callerId: '',
      callerBidTricks: 0,
      trump: 'sans',
      tricksWonByPlayer: Object.fromEntries(playerIds.map((id) => [id, 0])),
      allPassed: true,
      dashCallDeclarations,
    };
    return { breakdown: scoreRound(roundResult, playerIds, scoringOptions), roundResult };
  }

  const tricksWonByPlayer: Record<PlayerId, number> = Object.fromEntries(
    playerIds.map((id) => [id, 0])
  );

  for (const trick of tricks) {
    const winnerId = resolveTrickWinner(trick, winningBid.trump);
    tricksWonByPlayer[winnerId] = (tricksWonByPlayer[winnerId] ?? 0) + 1;
  }

  const roundResult: RoundResult = {
    callerId: winningBid.playerId,
    callerBidTricks: winningBid.tricks,
    trump: winningBid.trump,
    tricksWonByPlayer,
    allPassed: false,
    dashCallDeclarations,
  };

  const rawBreakdown = scoreRound(roundResult, playerIds, scoringOptions);
  const multiplier = nextRoundMultiplier(previousRoundAllPassed);

  const breakdown =
    multiplier === 1
      ? rawBreakdown
      : rawBreakdown.map((b) => ({
          ...b,
          roundScore: b.roundScore * multiplier,
          tricksAmount: b.tricksAmount * multiplier,
          callerBonus: b.callerBonus * multiplier,
          onlyWinnerLoserBonus: b.onlyWinnerLoserBonus * multiplier,
          riskBonus: b.riskBonus * multiplier,
          total: b.total * multiplier,
        }));

  return { breakdown, roundResult };
}

/** Re-exported for convenience so consumers of match.ts have what they need
 *  without importing from every sub-module individually. */
export type { Card, PlayerId, Suit, Trump, TrickPlay };
export { validatePlay };
