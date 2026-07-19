using System;
using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace Estimation.Protocol
{
    /// <summary>
    /// WebSocket connection to the game server, exposed to the rest of the
    /// app as the strongly-typed <see cref="Events"/> surface.
    ///
    /// Threading model: ClientWebSocket receives on a background task, but
    /// ALL event handlers are invoked from Update() on Unity's main thread
    /// via a concurrent queue — handlers can safely touch UI/GameObjects.
    ///
    /// Uses System.Net.WebSockets.ClientWebSocket, which works on iOS and
    /// Android IL2CPP builds without extra plugins. (If you later target
    /// WebGL, swap the transport for the NativeWebSocket package — the
    /// Events surface and ServerMessageParser stay unchanged.)
    /// </summary>
    public sealed class GameSocketClient : MonoBehaviour
    {
        public readonly ServerEvents Events = new ServerEvents();

        [Tooltip("e.g. ws://localhost:8080 for local dev, wss://game.yourdomain.com in production")]
        [SerializeField] private string serverUrl = "ws://localhost:8080";

        public bool IsConnected => _socket != null && _socket.State == WebSocketState.Open;

        private ClientWebSocket _socket;
        private CancellationTokenSource _cts;
        private readonly ConcurrentQueue<string> _inbox = new ConcurrentQueue<string>();
        private readonly ConcurrentQueue<string> _outbox = new ConcurrentQueue<string>();
        private Task _sendLoop;

        public async Task Connect(string overrideUrl = null)
        {
            if (IsConnected) return;

            _cts = new CancellationTokenSource();
            _socket = new ClientWebSocket();

            var url = string.IsNullOrEmpty(overrideUrl) ? serverUrl : overrideUrl;
            await _socket.ConnectAsync(new Uri(url), _cts.Token);

            _ = ReceiveLoop(_cts.Token);
            _sendLoop = SendLoop(_cts.Token);
        }

        /// <summary>Queues a message for sending. Safe to call from any thread.</summary>
        public void Send(string json) => _outbox.Enqueue(json);

        private async Task ReceiveLoop(CancellationToken ct)
        {
            var buffer = new byte[16 * 1024];
            var messageBuilder = new StringBuilder();

            try
            {
                while (!ct.IsCancellationRequested && _socket.State == WebSocketState.Open)
                {
                    messageBuilder.Clear();
                    WebSocketReceiveResult result;
                    do
                    {
                        result = await _socket.ReceiveAsync(new ArraySegment<byte>(buffer), ct);
                        if (result.MessageType == WebSocketMessageType.Close)
                        {
                            _inbox.Enqueue("{\"type\":\"error\",\"message\":\"Connection closed by server\"}");
                            return;
                        }
                        messageBuilder.Append(Encoding.UTF8.GetString(buffer, 0, result.Count));
                    } while (!result.EndOfMessage);

                    _inbox.Enqueue(messageBuilder.ToString());
                }
            }
            catch (OperationCanceledException) { /* normal shutdown */ }
            catch (Exception ex)
            {
                _inbox.Enqueue($"{{\"type\":\"error\",\"message\":\"Connection lost: {ex.Message}\"}}");
            }
        }

        private async Task SendLoop(CancellationToken ct)
        {
            try
            {
                while (!ct.IsCancellationRequested)
                {
                    while (_outbox.TryDequeue(out var json) && _socket.State == WebSocketState.Open)
                    {
                        var bytes = Encoding.UTF8.GetBytes(json);
                        await _socket.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, ct);
                    }
                    await Task.Delay(15, ct); // small poll interval; fine for a turn-based card game
                }
            }
            catch (OperationCanceledException) { /* normal shutdown */ }
        }

        private void Update()
        {
            // Drain received messages on the main thread so handlers can
            // safely manipulate Unity objects.
            while (_inbox.TryDequeue(out var raw))
            {
                ServerMessageParser.Dispatch(raw, Events);
            }
        }

        private async void OnDestroy()
        {
            _cts?.Cancel();
            if (_socket != null && _socket.State == WebSocketState.Open)
            {
                try
                {
                    await _socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "client closing", CancellationToken.None);
                }
                catch { /* best-effort close */ }
            }
            _socket?.Dispose();
        }
    }
}
