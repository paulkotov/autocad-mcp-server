using System.IO;
using System.Net.WebSockets;
using System.Text;
using AutoCADConnector.Configuration;
using Newtonsoft.Json;

namespace AutoCADConnector.Transport
{
    public sealed class WebSocketClient : IDisposable
    {
        private readonly ConnectorSettings _settings;
        private readonly SemaphoreSlim _sendLock = new SemaphoreSlim(1, 1);
        private IdleCommandQueue _queue;
        private CancellationTokenSource _lifetime;
        private ClientWebSocket _socket;
        private int _running;
        private int _listening;
        private volatile string _socketState = "disconnected";

        public WebSocketClient(ConnectorSettings settings)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        }

        public bool IsListening => Volatile.Read(ref _listening) == 1;

        /// <summary>Last published socket state: "connecting", "connected" or "disconnected".</summary>
        public string SocketState => _socketState;

        public event Action<string, bool> StatusChanged;

        public void Attach(IdleCommandQueue queue)
        {
            _queue = queue ?? throw new ArgumentNullException(nameof(queue));
        }

        public void RequestListen()
        {
            Interlocked.Exchange(ref _listening, 1);
            Publish();
        }

        public void RequestStopListening()
        {
            Interlocked.Exchange(ref _listening, 0);
            Publish();
        }

        public void Start()
        {
            if (Interlocked.Exchange(ref _running, 1) == 1)
            {
                return;
            }

            _lifetime = new CancellationTokenSource();
            Task.Run(() => Loop(_lifetime.Token));
        }

        public void Stop()
        {
            Interlocked.Exchange(ref _running, 0);
            Interlocked.Exchange(ref _listening, 0);
            try
            {
                _lifetime?.Cancel();
            }
            catch (Exception)
            {
                // Already disposed.
            }

            CloseSocket();
        }

        public void Dispose()
        {
            Stop();
            _sendLock.Dispose();
            _lifetime?.Dispose();
        }

        private async Task Loop(CancellationToken cancellationToken)
        {
            var delayMs = Math.Max(_settings.InitialBackoffMs, 1000);
            while (!cancellationToken.IsCancellationRequested)
            {
                ClientWebSocket socket = null;
                try
                {
                    socket = new ClientWebSocket();
                    socket.Options.KeepAliveInterval = _settings.HeartbeatInterval;
                    Publish("connecting");
                    await socket.ConnectAsync(_settings.Uri, cancellationToken).ConfigureAwait(false);
                    _socket = socket;
                    delayMs = Math.Max(_settings.InitialBackoffMs, 1000);
                    Publish("connected");
                    await ReceiveLoop(socket, cancellationToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    Utils.Logger.Warn("WebSocket connection failed: " + ex.Message);
                }
                finally
                {
                    if (ReferenceEquals(_socket, socket))
                    {
                        _socket = null;
                    }

                    if (socket != null)
                    {
                        try
                        {
                            socket.Dispose();
                        }
                        catch (Exception)
                        {
                            // Already closed.
                        }
                    }

                    Publish("disconnected");
                }

                try
                {
                    await Task.Delay(delayMs, cancellationToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    break;
                }

                delayMs = Math.Min(delayMs * 2, Math.Max(_settings.MaxBackoffMs, delayMs));
            }
        }

        private async Task ReceiveLoop(ClientWebSocket socket, CancellationToken cancellationToken)
        {
            // Calls from this connection are answered only on this connection. When it closes,
            // Node has already failed them, so the ones not started yet must not run at all.
            // Not linked to cancellationToken: stopping also ends this loop and runs finally.
            var connection = new CancellationTokenSource();
            try
            {
                while (socket.State == WebSocketState.Open && !cancellationToken.IsCancellationRequested)
                {
                    var raw = await ReceiveTextAsync(socket, cancellationToken).ConfigureAwait(false);
                    if (raw == null)
                    {
                        break;
                    }

                    if (_queue == null)
                    {
                        continue;
                    }

                    // Do not await: a long command (for example one waiting on a modal window)
                    // must not stop this loop from reading the next request or the close frame.
                    _ = RespondAsync(socket, raw, connection.Token);
                }
            }
            finally
            {
                // Not disposed: RespondAsync tasks may still be reading the token.
                connection.Cancel();
            }
        }

        private async Task RespondAsync(ClientWebSocket socket, string raw, CancellationToken connection)
        {
            try
            {
                var response = await _queue.ProcessAsync(raw, connection).ConfigureAwait(false);
                if (response == null)
                {
                    return;
                }

                if (connection.IsCancellationRequested || socket.State != WebSocketState.Open)
                {
                    Utils.Logger.Warn(
                        "A command finished after its connection closed; the result was not delivered. Id: "
                        + response.Id);
                    return;
                }

                await SendAsync(socket, JsonConvert.SerializeObject(response), connection).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (connection.IsCancellationRequested)
            {
                // The connection closed before the call started; it was dropped from the queue.
            }
            catch (Exception ex)
            {
                Utils.Logger.Warn("Failed to answer an MCP request: " + ex.Message);
            }
        }

        private async Task SendAsync(ClientWebSocket socket, string json, CancellationToken cancellationToken)
        {
            var bytes = Encoding.UTF8.GetBytes(json);
            await _sendLock.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                await socket.SendAsync(
                    new ArraySegment<byte>(bytes),
                    WebSocketMessageType.Text,
                    true,
                    cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                _sendLock.Release();
            }
        }

        private static async Task<string> ReceiveTextAsync(ClientWebSocket socket, CancellationToken cancellationToken)
        {
            var buffer = new byte[8192];
            using (var stream = new MemoryStream())
            {
                WebSocketReceiveResult result;
                do
                {
                    result = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), cancellationToken)
                        .ConfigureAwait(false);
                    if (result.MessageType == WebSocketMessageType.Close)
                    {
                        return null;
                    }

                    stream.Write(buffer, 0, result.Count);
                }
                while (!result.EndOfMessage);

                return Encoding.UTF8.GetString(stream.ToArray());
            }
        }

        private void CloseSocket()
        {
            var socket = _socket;
            _socket = null;
            if (socket == null)
            {
                return;
            }

            try
            {
                socket.Abort();
            }
            catch (Exception)
            {
                // Already closed.
            }
        }

        private void Publish(string socketState = null)
        {
            if (socketState != null)
            {
                _socketState = socketState;
            }

            StatusChanged?.Invoke(_socketState, IsListening);
        }
    }
}
