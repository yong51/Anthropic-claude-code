using Estimation.Services;
using TMPro;
using UnityEngine;

namespace Estimation.UI
{
    /// <summary>
    /// Profile screen. Only the coin balance and a generated guest display
    /// name are backed by real data (wallet-service's existing
    /// GET /players/:id/wallet — the same PlayerSession dev identity
    /// TableUIController uses). Level, XP, rank, games played, win/loss
    /// ratio, and best streak are NOT wired to anything real yet — the GDD
    /// specs a player_stats_summary table (§14) but wallet-service only
    /// ships wallet_transactions today, so there's no endpoint to read
    /// those from. Their labels are set to "—" placeholders in the scene;
    /// wiring them is a backend feature (new endpoint + schema), not a
    /// Unity-side change.
    /// </summary>
    public sealed class ProfileUIController : MonoBehaviour
    {
        [SerializeField] private WalletApiClient walletApi;
        [SerializeField] private TMP_Text usernameLabel;
        [SerializeField] private TMP_Text coinBalanceLabel;

        private void Start()
        {
            var playerId = PlayerSession.GetOrCreatePlayerId();
            usernameLabel.text = $"Guest-{playerId.Substring(0, 6).ToUpperInvariant()}";

            coinBalanceLabel.text = "…";
            walletApi.GetBalance(playerId,
                balance => coinBalanceLabel.text = balance.ToString("N0"),
                error => coinBalanceLabel.text = "—");
        }
    }
}
