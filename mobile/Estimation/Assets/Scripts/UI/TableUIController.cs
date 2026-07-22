using System.Threading.Tasks;
using Estimation.Game;
using Estimation.Protocol;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Estimation.UI
{
    /// <summary>
    /// Root controller for the gameplay screen. Owns the connection
    /// lifecycle and delegates hand rendering / bidding input to the
    /// child controllers. Wire the serialized fields up in the Unity
    /// editor per Docs/UnitySetupGuide.md.
    ///
    /// Screen layout matches the GDD's Game UI reference: 4 seats,
    /// score/trick counters, turn indicator, bid panel, dash-call modal.
    /// </summary>
    public sealed class TableUIController : MonoBehaviour
    {
        [Header("Connection")]
        [SerializeField] private GameSocketClient socketClient;
        [SerializeField] private string tableId = "table-1";

        [Header("Child Controllers")]
        [SerializeField] private HandUIController handController;
        [SerializeField] private BiddingUIController biddingController;

        [Header("HUD")]
        [SerializeField] private TMP_Text phaseLabel;
        [SerializeField] private TMP_Text turnLabel;
        [SerializeField] private TMP_Text trumpLabel;
        [SerializeField] private TMP_Text errorLabel;
        [SerializeField] private TMP_Text[] seatNameLabels = new TMP_Text[4];
        [SerializeField] private TMP_Text[] seatTrickLabels = new TMP_Text[4];

        [Header("Dash Call Modal")]
        [SerializeField] private GameObject dashCallModal;
        [SerializeField] private Button dashCallYesButton;
        [SerializeField] private Button dashCallNoButton;

        [Header("Round Complete")]
        [SerializeField] private GameObject roundCompletePanel;
        [SerializeField] private TMP_Text roundCompleteText;

        private readonly GameStateManager _state = new GameStateManager();
        private string _localPlayerId;

        public GameStateManager State => _state;

        private async void Start()
        {
            // In production the player ID comes from Firebase Auth; for
            // dev/testing we generate a throwaway one per launch.
            _localPlayerId = PlayerSession.GetOrCreatePlayerId();

            _state.Bind(socketClient.Events, _localPlayerId);
            _state.OnStateChanged += Render;

            handController.Initialize(_state, PlayLocalCard);
            biddingController.Initialize(_state, PlaceBid, PassBid);

            dashCallYesButton.onClick.AddListener(() => RespondDashCall(true));
            dashCallNoButton.onClick.AddListener(() => RespondDashCall(false));

            await ConnectAndJoin();
        }

        private async Task ConnectAndJoin()
        {
            await socketClient.Connect();
            socketClient.Send(ClientMessages.JoinTable(tableId, _localPlayerId));
        }

        private void RespondDashCall(bool wants)
        {
            // v1 always uses the 'over' variant when opting in; the variant
            // picker UI is a Phase-2 refinement per the GDD's flagged
            // scoring assumption.
            socketClient.Send(ClientMessages.DashCallResponse(tableId, _localPlayerId, wants, wants ? "over" : null));
            dashCallModal.SetActive(false);
        }

        private void PlaceBid(int tricks, Trump trump)
        {
            socketClient.Send(ClientMessages.PlaceBid(tableId, _localPlayerId, tricks, Wire.ToWire(trump)));
        }

        private void PassBid()
        {
            socketClient.Send(ClientMessages.PassBid(tableId, _localPlayerId));
        }

        private void PlayLocalCard(Card card)
        {
            socketClient.Send(ClientMessages.PlayCard(tableId, _localPlayerId, Wire.ToWire(card.Suit), card.Rank));
        }

        /// <summary>Re-renders the whole HUD from current state. Cheap for a
        /// turn-based game; no need for granular dirty-tracking in v1.</summary>
        private void Render()
        {
            phaseLabel.text = _state.Phase.ToString();
            turnLabel.text = _state.CurrentTurnPlayerId == null
                ? ""
                : (_state.IsLocalPlayersTurn ? "Your turn" : $"Waiting for {ShortName(_state.CurrentTurnPlayerId)}");

            trumpLabel.text = _state.WinningBid == null
                ? ""
                : $"Trump: {_state.WinningBid.Trump}  •  Caller: {ShortName(_state.WinningBid.PlayerId)} ({_state.WinningBid.Tricks})";

            errorLabel.text = _state.LastError ?? "";

            for (int i = 0; i < 4 && i < _state.SeatOrder.Count; i++)
            {
                var pid = _state.SeatOrder[i];
                seatNameLabels[i].text = pid == _localPlayerId ? "You" : ShortName(pid);
                seatTrickLabels[i].text = _state.TricksWon.TryGetValue(pid, out var t) ? t.ToString() : "0";
            }

            dashCallModal.SetActive(_state.Phase == GamePhase.DashCall);
            biddingController.SetVisible(_state.Phase == GamePhase.Bidding && _state.IsLocalPlayersTurn);

            bool roundOver = _state.Phase == GamePhase.RoundComplete;
            roundCompletePanel.SetActive(roundOver);
            if (roundOver && _state.LastRoundBreakdown.Count > 0)
            {
                var lines = new System.Text.StringBuilder("Round Complete\n\n");
                foreach (var entry in _state.LastRoundBreakdown)
                {
                    var name = entry.PlayerId == _localPlayerId ? "You" : ShortName(entry.PlayerId);
                    lines.AppendLine($"{name}: {entry.Total:+#;-#;0}");
                }
                roundCompleteText.text = lines.ToString();
            }

            handController.Render();
        }

        private static string ShortName(string playerId) =>
            playerId != null && playerId.Length > 8 ? playerId.Substring(0, 8) : playerId;
    }

    /// <summary>Minimal local identity for development. Replaced by
    /// Firebase Auth UID once auth is integrated (GDD Phase 1 Sprint 1).</summary>
    public static class PlayerSession
    {
        private const string Key = "estimation.playerId";

        public static string GetOrCreatePlayerId()
        {
            var existing = PlayerPrefs.GetString(Key, null);
            if (!string.IsNullOrEmpty(existing)) return existing;

            var fresh = System.Guid.NewGuid().ToString("N").Substring(0, 12);
            PlayerPrefs.SetString(Key, fresh);
            PlayerPrefs.Save();
            return fresh;
        }
    }
}
