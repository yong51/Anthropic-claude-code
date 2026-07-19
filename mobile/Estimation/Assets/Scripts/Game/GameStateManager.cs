using System;
using System.Collections.Generic;
using System.Linq;
using Estimation.Protocol;

namespace Estimation.Game
{
    public enum GamePhase { Disconnected, WaitingForPlayers, DashCall, Bidding, Playing, RoundComplete }

    /// <summary>
    /// Single source of client-side truth for the current table, built
    /// purely from server events. UI controllers read from this and
    /// subscribe to <see cref="OnStateChanged"/>; they never mutate it
    /// directly. Pure C# (no UnityEngine dependency) so it is unit-testable
    /// outside the Unity editor.
    /// </summary>
    public sealed class GameStateManager
    {
        public event Action OnStateChanged;

        public GamePhase Phase { get; private set; } = GamePhase.Disconnected;
        public string TableId { get; private set; }
        public string LocalPlayerId { get; private set; }
        public IReadOnlyList<string> SeatOrder => _seatOrder;
        public IReadOnlyList<Card> Hand => _hand;
        public string CurrentTurnPlayerId { get; private set; }
        public Suit? CurrentLeadSuit { get; private set; }
        public WireBid CurrentHighestBid { get; private set; }
        public WireBid WinningBid { get; private set; }
        public IReadOnlyDictionary<string, int> TricksWon => _tricksWon;
        public IReadOnlyList<(string playerId, Card card)> CurrentTrickPlays => _currentTrick;
        public IReadOnlyList<ScoreEntry> LastRoundBreakdown => _lastBreakdown;
        public string LastError { get; private set; }

        private readonly List<string> _seatOrder = new List<string>();
        private readonly List<Card> _hand = new List<Card>();
        private readonly Dictionary<string, int> _tricksWon = new Dictionary<string, int>();
        private readonly List<(string, Card)> _currentTrick = new List<(string, Card)>();
        private List<ScoreEntry> _lastBreakdown = new List<ScoreEntry>();

        public bool IsLocalPlayersTurn => CurrentTurnPlayerId == LocalPlayerId;

        /// <summary>Wire this manager to a socket client's event surface.</summary>
        public void Bind(ServerEvents events, string localPlayerId)
        {
            LocalPlayerId = localPlayerId;
            Phase = GamePhase.WaitingForPlayers;

            events.OnTableJoined += (tableId, seatOrder) =>
            {
                TableId = tableId;
                _seatOrder.Clear();
                _seatOrder.AddRange(seatOrder);
                Notify();
            };

            events.OnYourHand += wireCards =>
            {
                _hand.Clear();
                foreach (var wc in wireCards)
                    _hand.Add(new Card(Wire.SuitFromWire(wc.Suit), wc.Rank));
                SortHand();
                Notify();
            };

            events.OnDashCallPrompt += () =>
            {
                Phase = GamePhase.DashCall;
                Notify();
            };

            events.OnBiddingTurn += (playerId, currentHighest) =>
            {
                Phase = GamePhase.Bidding;
                CurrentTurnPlayerId = playerId;
                CurrentHighestBid = currentHighest;
                Notify();
            };

            events.OnBiddingComplete += (allPassed, winner) =>
            {
                WinningBid = winner;
                if (allPassed) Phase = GamePhase.RoundComplete;
                Notify();
            };

            events.OnPlayTurn += (playerId, leadSuitWire) =>
            {
                Phase = GamePhase.Playing;
                CurrentTurnPlayerId = playerId;
                CurrentLeadSuit = leadSuitWire == null ? (Suit?)null : Wire.SuitFromWire(leadSuitWire);
                Notify();
            };

            events.OnCardPlayed += (playerId, wireCard) =>
            {
                var card = new Card(Wire.SuitFromWire(wireCard.Suit), wireCard.Rank);
                _currentTrick.Add((playerId, card));
                if (playerId == LocalPlayerId)
                    _hand.Remove(card);
                Notify();
            };

            events.OnTrickComplete += (winnerId, tricksWonByPlayer) =>
            {
                _currentTrick.Clear();
                _tricksWon.Clear();
                foreach (var kv in tricksWonByPlayer)
                    _tricksWon[kv.Key] = kv.Value;
                Notify();
            };

            events.OnRoundComplete += breakdown =>
            {
                Phase = GamePhase.RoundComplete;
                _lastBreakdown = breakdown;
                Notify();
            };

            events.OnServerError += message =>
            {
                LastError = message;
                Notify();
            };
        }

        /// <summary>
        /// Cards the local player may legally play right now — used to
        /// enable/disable card buttons. Empty unless it's our turn in the
        /// Playing phase. Server still re-validates every play.
        /// </summary>
        public List<Card> LocalLegalPlays()
        {
            if (Phase != GamePhase.Playing || !IsLocalPlayersTurn)
                return new List<Card>();
            return PlayableCards.LegalPlays(_hand, CurrentLeadSuit);
        }

        private void SortHand()
        {
            _hand.Sort((a, b) =>
            {
                int suitCompare = a.Suit.CompareTo(b.Suit);
                return suitCompare != 0 ? suitCompare : b.Rank.CompareTo(a.Rank);
            });
        }

        private void Notify() => OnStateChanged?.Invoke();
    }
}
