using System;
using Estimation.Game;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Estimation.UI
{
    /// <summary>
    /// Bid input panel: trick-count stepper (4-13), trump selector, and
    /// Bid / Pass buttons. Shown only when it's the local player's turn
    /// during the Bidding phase (TableUIController toggles visibility).
    /// </summary>
    public sealed class BiddingUIController : MonoBehaviour
    {
        [SerializeField] private GameObject panelRoot;
        [SerializeField] private TMP_Text trickCountLabel;
        [SerializeField] private Button trickUpButton;
        [SerializeField] private Button trickDownButton;
        [SerializeField] private TMP_Dropdown trumpDropdown; // options: Sans, Spades, Hearts, Diamonds, Clubs (this order)
        [SerializeField] private Button bidButton;
        [SerializeField] private Button passButton;
        [SerializeField] private TMP_Text currentHighestLabel;

        private const int MinTricks = 4;
        private const int MaxTricks = 13;

        private GameStateManager _state;
        private int _selectedTricks = MinTricks;

        public void Initialize(GameStateManager state, Action<int, Trump> onBid, Action onPass)
        {
            _state = state;

            trickUpButton.onClick.AddListener(() => AdjustTricks(+1));
            trickDownButton.onClick.AddListener(() => AdjustTricks(-1));
            bidButton.onClick.AddListener(() => onBid(_selectedTricks, (Trump)trumpDropdown.value));
            passButton.onClick.AddListener(() => onPass());

            RefreshLabels();
        }

        public void SetVisible(bool visible)
        {
            panelRoot.SetActive(visible);
            if (visible) RefreshLabels();
        }

        private void AdjustTricks(int delta)
        {
            _selectedTricks = Mathf.Clamp(_selectedTricks + delta, MinTricks, MaxTricks);
            RefreshLabels();
        }

        private void RefreshLabels()
        {
            trickCountLabel.text = _selectedTricks.ToString();

            var highest = _state?.CurrentHighestBid;
            currentHighestLabel.text = highest == null
                ? "No bids yet"
                : $"Highest: {highest.Tricks} ({highest.Trump})";
        }
    }
}
