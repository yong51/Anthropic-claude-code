import { BidAction, PlayerId, Trump, trumpStrength } from './types';

export const MIN_BID_TRICKS = 4;
export const MAX_BID_TRICKS = 13;

export class BiddingError extends Error {}

export interface CurrentHighestBid {
  playerId: PlayerId;
  tricks: number;
  trump: Trump;
}

export interface BiddingOutcome {
  allPassed: boolean;
  winner: CurrentHighestBid | null;
}

/**
 * Returns true if `candidate` legally outbids `current`.
 * A bid outbids the current highest if it names more tricks, OR the same
 * trick count with a strictly stronger trump (Sans > Spades > Hearts >
 * Diamonds > Clubs — lower trumpStrength() value = stronger).
 */
export function outbids(
  candidate: { tricks: number; trump: Trump },
  current: CurrentHighestBid | null
): boolean {
  if (current === null) return true;
  if (candidate.tricks > current.tricks) return true;
  if (candidate.tricks === current.tricks) {
    return trumpStrength(candidate.trump) < trumpStrength(current.trump);
  }
  return false;
}

/**
 * Validates a single incoming bid action against the current state of the
 * auction. Call this in real time as each player acts, BEFORE accepting the
 * action into the round's history — this is what makes the server
 * authoritative rather than trusting client-submitted bids.
 *
 * Throws BiddingError with a human-readable reason on any illegal action.
 */
export function validateBidAction(action: BidAction, current: CurrentHighestBid | null): void {
  if (action.type === 'pass') return; // passing is always legal

  const { tricks, trump } = action;

  if (!Number.isInteger(tricks) || tricks < MIN_BID_TRICKS || tricks > MAX_BID_TRICKS) {
    throw new BiddingError(
      `Bid must be between ${MIN_BID_TRICKS} and ${MAX_BID_TRICKS} tricks, got ${tricks}`
    );
  }

  if (!outbids({ tricks, trump }, current)) {
    throw new BiddingError(
      `Bid of ${tricks} tricks (${trump}) does not outbid current highest ` +
        `(${current!.tricks} tricks, ${current!.trump})`
    );
  }
}

/**
 * Resolves a full, already-validated sequence of bid actions (in the order
 * they occurred) into a final outcome: either everyone passed, or there is
 * a single winning bid.
 *
 * This assumes each action in `actions` already passed
 * `validateBidAction` when it happened — this function does not re-validate
 * legality, only aggregates the final result.
 */
export function resolveBidding(actions: BidAction[]): BiddingOutcome {
  let highest: CurrentHighestBid | null = null;

  for (const action of actions) {
    if (action.type === 'bid') {
      highest = { playerId: action.playerId, tricks: action.tricks, trump: action.trump };
    }
  }

  if (highest === null) {
    return { allPassed: true, winner: null };
  }
  return { allPassed: false, winner: highest };
}
