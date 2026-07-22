using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Estimation.Protocol
{
    /// <summary>
    /// C# mirror of the server protocol
    /// (packages/game-server/src/protocol.ts). Client messages are built
    /// with the factory methods below; server messages are parsed by
    /// ServerMessageParser into strongly-typed events.
    ///
    /// Uses Newtonsoft.Json (Unity package: com.unity.nuget.newtonsoft-json)
    /// because Unity's built-in JsonUtility cannot handle the nullable and
    /// dictionary-shaped fields this protocol needs.
    /// </summary>
    public static class ClientMessages
    {
        public static string JoinTable(string tableId, string playerId) =>
            JsonConvert.SerializeObject(new
            {
                type = "join_table",
                tableId,
                playerId
            });

        public static string DashCallResponse(string tableId, string playerId, bool wantsDashCall, string variant = null)
        {
            if (wantsDashCall && variant != null)
                return JsonConvert.SerializeObject(new { type = "dash_call_response", tableId, playerId, wantsDashCall, variant });
            return JsonConvert.SerializeObject(new { type = "dash_call_response", tableId, playerId, wantsDashCall });
        }

        public static string PlaceBid(string tableId, string playerId, int tricks, string trumpWire) =>
            JsonConvert.SerializeObject(new { type = "place_bid", tableId, playerId, tricks, trump = trumpWire });

        public static string PassBid(string tableId, string playerId) =>
            JsonConvert.SerializeObject(new { type = "pass_bid", tableId, playerId });

        public static string PlayCard(string tableId, string playerId, string suitWire, int rank) =>
            JsonConvert.SerializeObject(new
            {
                type = "play_card",
                tableId,
                playerId,
                card = new { suit = suitWire, rank }
            });
    }

    // ---- Parsed server message DTOs ------------------------------------

    public sealed class WireCard
    {
        [JsonProperty("suit")] public string Suit;
        [JsonProperty("rank")] public int Rank;
    }

    public sealed class WireBid
    {
        [JsonProperty("playerId")] public string PlayerId;
        [JsonProperty("tricks")] public int Tricks;
        [JsonProperty("trump")] public string Trump;
    }

    public sealed class ScoreEntry
    {
        [JsonProperty("playerId")] public string PlayerId;
        [JsonProperty("total")] public int Total;
    }

    /// <summary>
    /// Strongly-typed event surface for everything the server can send.
    /// GameSocketClient parses raw JSON and raises exactly one of these
    /// per message. Handlers are invoked on Unity's main thread (see
    /// GameSocketClient's dispatch queue).
    /// </summary>
    public sealed class ServerEvents
    {
        public Action<string, List<string>> OnTableJoined;                 // tableId, seatOrder
        public Action<List<WireCard>> OnYourHand;
        public Action OnDashCallPrompt;
        public Action<string, WireBid> OnBiddingTurn;                       // playerId whose turn, current highest (nullable)
        public Action<WireBid> OnBidPlaced;
        public Action<string> OnBidPassed;                                  // playerId
        public Action<bool, WireBid> OnBiddingComplete;                     // allPassed, winner (nullable)
        public Action<string, string> OnPlayTurn;                           // playerId, leadSuit wire value (nullable)
        public Action<string, WireCard> OnCardPlayed;                       // playerId, card
        public Action<string, Dictionary<string, int>> OnTrickComplete;     // winnerId, tricksWonByPlayer
        public Action<List<ScoreEntry>> OnRoundComplete;
        public Action<string> OnPlayerDisconnected;                         // playerId
        public Action<string> OnServerError;                                // message
    }

    public static class ServerMessageParser
    {
        /// <summary>
        /// Parses one raw JSON message from the server and dispatches it to
        /// the matching handler on <paramref name="events"/>. Unknown
        /// message types are routed to OnServerError rather than thrown,
        /// so a newer server can add message types without crashing older
        /// clients.
        /// </summary>
        public static void Dispatch(string rawJson, ServerEvents events)
        {
            JObject obj;
            try
            {
                obj = JObject.Parse(rawJson);
            }
            catch (Exception)
            {
                events.OnServerError?.Invoke("Malformed server message (not valid JSON)");
                return;
            }

            var type = (string)obj["type"];
            switch (type)
            {
                case "table_joined":
                    events.OnTableJoined?.Invoke(
                        (string)obj["tableId"],
                        obj["seatOrder"].ToObject<List<string>>());
                    break;

                case "your_hand":
                    events.OnYourHand?.Invoke(obj["hand"].ToObject<List<WireCard>>());
                    break;

                case "dash_call_prompt":
                    events.OnDashCallPrompt?.Invoke();
                    break;

                case "bidding_turn":
                    events.OnBiddingTurn?.Invoke(
                        (string)obj["playerId"],
                        obj["currentHighest"].Type == JTokenType.Null
                            ? null
                            : obj["currentHighest"].ToObject<WireBid>());
                    break;

                case "bid_placed":
                    events.OnBidPlaced?.Invoke(obj.ToObject<WireBid>());
                    break;

                case "bid_passed":
                    events.OnBidPassed?.Invoke((string)obj["playerId"]);
                    break;

                case "bidding_complete":
                    events.OnBiddingComplete?.Invoke(
                        (bool)obj["allPassed"],
                        obj["winner"].Type == JTokenType.Null ? null : obj["winner"].ToObject<WireBid>());
                    break;

                case "play_turn":
                    events.OnPlayTurn?.Invoke(
                        (string)obj["playerId"],
                        obj["leadSuit"].Type == JTokenType.Null ? null : (string)obj["leadSuit"]);
                    break;

                case "card_played":
                    events.OnCardPlayed?.Invoke(
                        (string)obj["playerId"],
                        obj["card"].ToObject<WireCard>());
                    break;

                case "trick_complete":
                    events.OnTrickComplete?.Invoke(
                        (string)obj["winnerId"],
                        obj["tricksWonByPlayer"].ToObject<Dictionary<string, int>>());
                    break;

                case "round_complete":
                    events.OnRoundComplete?.Invoke(obj["breakdown"].ToObject<List<ScoreEntry>>());
                    break;

                case "player_disconnected":
                    events.OnPlayerDisconnected?.Invoke((string)obj["playerId"]);
                    break;

                case "error":
                    events.OnServerError?.Invoke((string)obj["message"]);
                    break;

                default:
                    events.OnServerError?.Invoke($"Unknown server message type '{type}'");
                    break;
            }
        }
    }
}
