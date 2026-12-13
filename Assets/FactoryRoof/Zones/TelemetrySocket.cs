using System;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#else
using System.Collections.Concurrent;
using System.IO;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
#endif

namespace FactoryZones
{
    /// <summary>Receives the data feed's text messages and reconnects whenever the link drops.</summary>
    internal sealed class TelemetrySocket : IDisposable
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        // Browsers do not allow .NET sockets, so the page's own WebSocket is used.
        [DllImport("__Internal")] private static extern int ZoneSocketOpen(string url);
        [DllImport("__Internal")] private static extern string ZoneSocketReceive(int id);
        [DllImport("__Internal")] private static extern void ZoneSocketClose(int id);
        [DllImport("__Internal")] private static extern void ZoneSocketSend(int id, string message);

        private readonly int id;

        public TelemetrySocket(string url) => id = ZoneSocketOpen(url);

        public bool TryReceive(out string message)
        {
            message = ZoneSocketReceive(id);
            return !string.IsNullOrEmpty(message);
        }

        public void Send(string message) => ZoneSocketSend(id, message);

        public void Dispose() => ZoneSocketClose(id);
#else
        private const int RetryMilliseconds = 2000;

        private readonly ConcurrentQueue<string> messages = new ConcurrentQueue<string>();
        private readonly CancellationTokenSource cancel = new CancellationTokenSource();

        private volatile ClientWebSocket open;
        private Task sending = Task.CompletedTask;

        public TelemetrySocket(string url)
        {
            CancellationToken token = cancel.Token;
            Task.Run(() => Run(new Uri(url), token), token);
        }

        public bool TryReceive(out string message) => messages.TryDequeue(out message);

        /// <summary>Sends a message if connected. Called from one thread only.</summary>
        public void Send(string message)
        {
            ClientWebSocket socket = open;
            if (socket == null || socket.State != WebSocketState.Open) return;
            var bytes = new ArraySegment<byte>(Encoding.UTF8.GetBytes(message));
            // One send at a time is all a socket allows, so each waits for the one before.
            sending = sending.ContinueWith(_ =>
                socket.SendAsync(bytes, WebSocketMessageType.Text, true, cancel.Token), cancel.Token).Unwrap();
        }

        public void Dispose() => cancel.Cancel();

        private async Task Run(Uri address, CancellationToken token)
        {
            var buffer = new byte[64 * 1024];
            var text = new MemoryStream();
            while (!token.IsCancellationRequested)
            {
                try
                {
                    using var socket = new ClientWebSocket();
                    await socket.ConnectAsync(address, token);
                    text.SetLength(0);
                    open = socket;
                    while (socket.State == WebSocketState.Open)
                    {
                        WebSocketReceiveResult result =
                            await socket.ReceiveAsync(new ArraySegment<byte>(buffer), token);
                        if (result.MessageType == WebSocketMessageType.Close) break;
                        text.Write(buffer, 0, result.Count);
                        if (!result.EndOfMessage) continue;
                        messages.Enqueue(Encoding.UTF8.GetString(text.GetBuffer(), 0, (int)text.Length));
                        text.SetLength(0);
                    }
                }
                catch (Exception) when (!token.IsCancellationRequested)
                {
                    // Not running yet, or the link dropped. The card reports it; keep trying.
                }
                catch (OperationCanceledException)
                {
                    return;
                }

                try
                {
                    await Task.Delay(RetryMilliseconds, token);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
            }
        }
#endif
    }
}
