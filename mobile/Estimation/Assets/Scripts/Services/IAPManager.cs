using System;
using UnityEngine;

#if UNITY_PURCHASING
using UnityEngine.Purchasing;
using UnityEngine.Purchasing.Extension;
#endif

namespace Estimation.Services
{
    /// <summary>
    /// Coin-pack purchase flow. Without the Unity IAP package installed
    /// (UNITY_PURCHASING not defined), PurchaseCoinPack exercises the full
    /// server pipeline via the mock provider so the flow is testable before
    /// store setup. With com.unity.purchasing installed, this drives real
    /// native store purchases through IDetailedStoreListener.
    ///
    /// FLOW (matches GDD §9):
    ///  1. PurchaseCoinPack(sku) -> native store sheet via Unity IAP
    ///  2. Store returns a receipt/transaction ID
    ///  3. POST it to wallet-service /purchases (server validates with
    ///     Apple/Google and credits coins atomically + idempotently)
    ///  4. On server confirmation -> finalize the store transaction.
    ///     NEVER credit coins locally before server confirmation.
    ///
    /// Product IDs must match the server's trusted catalog
    /// (wallet-service purchaseService.ts) AND the products configured in
    /// App Store Connect / Play Console: coins_10000, coins_22500,
    /// coins_35000, coins_50000.
    /// </summary>
#if UNITY_PURCHASING
    public sealed class IAPManager : MonoBehaviour, IDetailedStoreListener
#else
    public sealed class IAPManager : MonoBehaviour
#endif
    {
        [SerializeField] private WalletApiClient walletApi;

        public event Action<long> OnCoinsCredited;
        public event Action<string> OnPurchaseFailed;

        private string _playerId;

#if UNITY_PURCHASING
        private static readonly string[] CoinProductIds =
            { "coins_10000", "coins_22500", "coins_35000", "coins_50000" };

        private IStoreController _controller;
        private IExtensionProvider _extensions;
#endif

        public void Initialize(string playerId)
        {
            _playerId = playerId;
#if UNITY_PURCHASING
            InitializeUnityIap();
#endif
        }

        public void PurchaseCoinPack(string productId)
        {
#if UNITY_PURCHASING
            BeginStorePurchase(productId);
#else
            // Editor / IAP-not-yet-installed fallback: exercises the full
            // server purchase pipeline with the mock provider so the flow
            // is testable end-to-end before store setup is complete.
            var fakeReceiptId = $"editor-{Guid.NewGuid():N}";
            walletApi.SubmitPurchaseReceipt("mock", fakeReceiptId, _playerId, productId,
                credited => OnCoinsCredited?.Invoke(credited),
                error => OnPurchaseFailed?.Invoke(error));
#endif
        }

#if UNITY_PURCHASING
        private void InitializeUnityIap()
        {
            var builder = ConfigurationBuilder.Instance(StandardPurchasingModule.Instance());
            foreach (var id in CoinProductIds)
                builder.AddProduct(id, ProductType.Consumable);
            UnityPurchasing.Initialize(this, builder);
        }

        private void BeginStorePurchase(string productId)
        {
            if (_controller == null)
            {
                OnPurchaseFailed?.Invoke("Store not initialized yet");
                return;
            }
            _controller.InitiatePurchase(productId);
        }

        void IStoreListener.OnInitialized(IStoreController controller, IExtensionProvider extensions)
        {
            _controller = controller;
            _extensions = extensions;
        }

        void IStoreListener.OnInitializeFailed(InitializationFailureReason error) =>
            OnPurchaseFailed?.Invoke($"IAP init failed: {error}");

        void IDetailedStoreListener.OnInitializeFailed(InitializationFailureReason error, string message) =>
            OnPurchaseFailed?.Invoke($"IAP init failed: {error} ({message})");

        // Called by Unity IAP once the store returns a completed purchase.
        // Returns Pending so the transaction is only finalized after the
        // server confirms the receipt and credits coins — never before.
        PurchaseProcessingResult IStoreListener.ProcessPurchase(PurchaseEventArgs args)
        {
            var provider = Application.platform == RuntimePlatform.IPhonePlayer ? "apple" : "google";
            var receiptId = args.purchasedProduct.transactionID;
            var productId = args.purchasedProduct.definition.id;

            walletApi.SubmitPurchaseReceipt(provider, receiptId, _playerId, productId,
                credited =>
                {
                    OnCoinsCredited?.Invoke(credited);
                    _controller.ConfirmPendingPurchase(args.purchasedProduct);
                },
                error => OnPurchaseFailed?.Invoke(error));

            return PurchaseProcessingResult.Pending;
        }

        void IStoreListener.OnPurchaseFailed(Product product, PurchaseFailureReason reason) =>
            OnPurchaseFailed?.Invoke($"Purchase failed on {product.definition.id}: {reason}");

        void IDetailedStoreListener.OnPurchaseFailed(Product product, PurchaseFailureDescription description) =>
            OnPurchaseFailed?.Invoke(
                $"Purchase failed on {product.definition.id}: {description.reason} - {description.message}");
#endif
    }
}
