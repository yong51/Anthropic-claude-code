using System;
using System.Collections.Generic;

namespace Estimation.Game
{
    /// <summary>
    /// Client-side domain models. These deliberately mirror the server's
    /// card-engine types 1:1 (packages/card-engine/src/types.ts) — the wire
    /// format uses the server's lowercase string values, mapped here via
    /// the Wire helpers so the rest of the C# code works with clean enums.
    ///
    /// IMPORTANT: the client holds only ITS OWN hand and public table
    /// state. All rule enforcement happens server-side; anything the
    /// client computes locally (e.g. highlighting playable cards) is a
    /// UX convenience, never a substitute for server validation.
    /// </summary>
    public enum Suit { Spades, Hearts, Diamonds, Clubs }

    public enum Trump { Sans, Spades, Hearts, Diamonds, Clubs }

    [Serializable]
    public struct Card : IEquatable<Card>
    {
        public Suit Suit;
        /// <summary>2-10 face value; 11=J, 12=Q, 13=K, 14=A.</summary>
        public int Rank;

        public Card(Suit suit, int rank)
        {
            Suit = suit;
            Rank = rank;
        }

        public bool Equals(Card other) => Suit == other.Suit && Rank == other.Rank;
        public override bool Equals(object obj) => obj is Card other && Equals(other);
        public override int GetHashCode() => ((int)Suit * 31) + Rank;

        public string RankLabel()
        {
            switch (Rank)
            {
                case 11: return "J";
                case 12: return "Q";
                case 13: return "K";
                case 14: return "A";
                default: return Rank.ToString();
            }
        }

        public override string ToString() => $"{RankLabel()} of {Suit}";
    }

    /// <summary>
    /// Wire-format conversion between C# enums and the server's lowercase
    /// string representation ("spades", "sans", etc.).
    /// </summary>
    public static class Wire
    {
        public static string ToWire(Suit suit) => suit.ToString().ToLowerInvariant();
        public static string ToWire(Trump trump) => trump.ToString().ToLowerInvariant();

        public static Suit SuitFromWire(string value)
        {
            switch (value)
            {
                case "spades": return Suit.Spades;
                case "hearts": return Suit.Hearts;
                case "diamonds": return Suit.Diamonds;
                case "clubs": return Suit.Clubs;
                default: throw new ArgumentException($"Unknown suit '{value}'");
            }
        }

        public static Trump TrumpFromWire(string value)
        {
            switch (value)
            {
                case "sans": return Trump.Sans;
                case "spades": return Trump.Spades;
                case "hearts": return Trump.Hearts;
                case "diamonds": return Trump.Diamonds;
                case "clubs": return Trump.Clubs;
                default: throw new ArgumentException($"Unknown trump '{value}'");
            }
        }
    }

    /// <summary>
    /// Pure client-side helper: which cards in a hand are legal to play
    /// given the currently-led suit. Used ONLY to grey out illegal cards
    /// in the UI — the server independently re-validates every play.
    /// Mirrors packages/card-engine/src/trick.ts::isValidPlay.
    /// </summary>
    public static class PlayableCards
    {
        public static List<Card> LegalPlays(IReadOnlyList<Card> hand, Suit? leadSuit)
        {
            var legal = new List<Card>();
            if (leadSuit == null)
            {
                legal.AddRange(hand);
                return legal;
            }

            bool hasLeadSuit = false;
            foreach (var c in hand)
            {
                if (c.Suit == leadSuit.Value) { hasLeadSuit = true; break; }
            }

            foreach (var c in hand)
            {
                if (!hasLeadSuit || c.Suit == leadSuit.Value)
                    legal.Add(c);
            }
            return legal;
        }
    }
}
