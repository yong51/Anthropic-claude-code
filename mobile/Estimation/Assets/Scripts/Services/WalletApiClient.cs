using System;
using System.Collections;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Networking;

namespace Estimation.Services
{
    /// <summary>
    /// HTTP client for the wallet-service backend
    /// (packages/wallet-service — GET /players/:id/wallet,
    /// POST /players/:id/wallet/spend, POST /purchases).
    ///
    /// Coroutine-based (UnityWebRequest) so it works identically on
    /// iOS/Android IL2CPP without async/await AOT edge cases.
    ///
    /// SECURITY NOTE: in production every request must carry the Firebase
    /// Auth ID token in an Authorization header, and the backend must
    /// verify it — a client-supplied playerId alone must never be trusted
    /// for wallet operations. The hook is already here (SetAuthToken);
    /// server-side verification is part of the auth sprint.
    /// </summary>
    public sealed class WalletApiClient : MonoBehaviour
    {
        [SerializeField] private string baseUrl = "http://localhost:8081";

        private string _authToken;

        public void SetAuthToken(string token) => _authToken = token;

        public void GetBalance(string playerId, Action<long> onSuccess, Action<string> onError)
        {
            StartCoroutine(GetRequest($"{baseUrl}/players/{playerId}/wallet",
                json => onSuccess(JObject.Parse(json)["coinBalance"].Value<long>()),
                onError));
        }

        public void SpendCoins(string playerId, long amount, string reference, Action onSuccess, Action<string> onError)
        {
            var body = JsonConvert.SerializeObject(new { amount, reference });
            StartCoroutine(PostRequest($"{baseUrl}/players/{playerId}/wallet/spend", body,
                _ => onSuccess(), onError));
        }

        /// <summary>
        /// Submits a store receipt for server-side validation + crediting.
        /// Idempotent server-side: resubmitting the same receipt (e.g. on a
        /// flaky connection retry) will never double-credit.
        /// </summary>
        public void SubmitPurchaseReceipt(string provider, string receiptId, string playerId, string productId,
            Action<long> onCredited, Action<string> onError)
        {
            var body = JsonConvert.SerializeObject(new { provider, receiptId, playerId, productId });
            StartCoroutine(PostRequest($"{baseUrl}/purchases", body,
                json => onCredited(JObject.Parse(json)["coinAmount"].Value<long>()),
                onError));
        }

        private IEnumerator GetRequest(string url, Action<string> onSuccess, Action<string> onError)
        {
            using (var req = UnityWebRequest.Get(url))
            {
                ApplyHeaders(req);
                yield return req.SendWebRequest();
                HandleResponse(req, onSuccess, onError);
            }
        }

        private IEnumerator PostRequest(string url, string jsonBody, Action<string> onSuccess, Action<string> onError)
        {
            using (var req = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPOST))
            {
                var bytes = System.Text.Encoding.UTF8.GetBytes(jsonBody);
                req.uploadHandler = new UploadHandlerRaw(bytes);
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json");
                ApplyHeaders(req);
                yield return req.SendWebRequest();
                HandleResponse(req, onSuccess, onError);
            }
        }

        private void ApplyHeaders(UnityWebRequest req)
        {
            if (!string.IsNullOrEmpty(_authToken))
                req.SetRequestHeader("Authorization", $"Bearer {_authToken}");
        }

        private static void HandleResponse(UnityWebRequest req, Action<string> onSuccess, Action<string> onError)
        {
            if (req.result == UnityWebRequest.Result.Success)
            {
                onSuccess(req.downloadHandler.text);
            }
            else
            {
                var detail = string.IsNullOrEmpty(req.downloadHandler?.text)
                    ? req.error
                    : req.downloadHandler.text;
                onError(detail);
            }
        }
    }
}
