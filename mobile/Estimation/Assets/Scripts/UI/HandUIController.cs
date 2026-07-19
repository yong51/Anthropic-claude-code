using System;
using System.Collections.Generic;
using Estimation.Game;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Estimation.UI
{
    /// <summary>
    /// Renders the local player's hand as a row of card buttons and routes
    /// taps to the play callback. Legal cards (per client-side prediction)
    /// are interactable; illegal ones are greyed out. The server remains
    /// the final validator regardless.
    ///
    /// v1 uses simple text-labelled buttons from a prefab; swapping in
    /// card-art sprites later only touches ApplyCardVisual().
    /// </summary>
    public sealed class HandUIController : MonoBehaviour
    {
        [SerializeField] private Transform handContainer;    // Horizontal Layout Group
        [SerializeField] private GameObject cardButtonPrefab; // Button + TMP_Text child

        private GameStateManager _state;
        private Action<Card> _onPlayCard;
        private readonly List<GameObject> _spawned = new List<GameObject>();

        public void Initialize(GameStateManager state, Action<Card> onPlayCard)
        {
            _state = state;
            _onPlayCard = onPlayCard;
        }

        public void Render()
        {
            foreach (var go in _spawned) Destroy(go);
            _spawned.Clear();

            var legal = new HashSet<Card>(_state.LocalLegalPlays());
            bool canPlayNow = _state.Phase == GamePhase.Playing && _state.IsLocalPlayersTurn;

            foreach (var card in _state.Hand)
            {
                var go = Instantiate(cardButtonPrefab, handContainer);
                _spawned.Add(go);

                ApplyCardVisual(go, card);

                var button = go.GetComponent<Button>();
                button.interactable = canPlayNow && legal.Contains(card);

                var captured = card; // avoid closure-over-loop-variable bug
                button.onClick.AddListener(() => _onPlayCard(captured));
            }
        }

        private static void ApplyCardVisual(GameObject cardObject, Card card)
        {
            var label = cardObject.GetComponentInChildren<TMP_Text>();
            label.text = $"{card.RankLabel()}\n{SuitGlyph(card.Suit)}";
            label.color = (card.Suit == Suit.Hearts || card.Suit == Suit.Diamonds)
                ? new Color(0.8f, 0.1f, 0.1f)
                : Color.black;
        }

        private static string SuitGlyph(Suit suit)
        {
            switch (suit)
            {
                case Suit.Spades: return "\u2660";
                case Suit.Hearts: return "\u2665";
                case Suit.Diamonds: return "\u2666";
                default: return "\u2663";
            }
        }
    }
}
