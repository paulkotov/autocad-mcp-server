using System.Threading;
using AutoCADCommandDispatcher;
using AutoCADCommandModel;
using AcadApp = Autodesk.AutoCAD.ApplicationServices.Application;
using Newtonsoft.Json;

namespace AutoCADConnector.Transport
{
    public sealed class PendingCall
    {
        public PendingCall(Protocol.DataExchangeRequest request)
        {
            Request = request;
        }

        public Protocol.DataExchangeRequest Request { get; }
        public TaskCompletionSource<bool> Started { get; } =
            new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource<Protocol.DataExchangeResponse> Finished { get; } =
            new TaskCompletionSource<Protocol.DataExchangeResponse>(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>0 queued, 1 started, 2 dropped before start.</summary>
        public int State;
    }

    public sealed class IdleCommandQueue : IDisposable
    {
        private readonly object _gate = new object();
        private readonly Queue<PendingCall> _queue = new Queue<PendingCall>();
        private readonly AutoCadCommandExecutor _executor;
        private readonly Func<bool> _isListening;
        private readonly TimeSpan _startTimeout;
        private bool _hooked;

        /// <summary>Only touched from OnIdle, which AutoCAD raises on its UI thread.</summary>
        private bool _executing;

        public IdleCommandQueue(AutoCadCommandExecutor executor, Func<bool> isListening, TimeSpan startTimeout)
        {
            _executor = executor ?? throw new ArgumentNullException(nameof(executor));
            _isListening = isListening ?? throw new ArgumentNullException(nameof(isListening));
            _startTimeout = startTimeout;
        }

        /// <param name="cancellationToken">
        /// Cancelled when the connection that sent <paramref name="raw"/> closes. A call that
        /// has not started by then is dropped and never runs.
        /// </param>
        public async Task<Protocol.DataExchangeResponse> ProcessAsync(string raw, CancellationToken cancellationToken)
        {
            Protocol.DataExchangeRequest request;
            try
            {
                request = JsonConvert.DeserializeObject<Protocol.DataExchangeRequest>(raw);
            }
            catch (JsonException ex)
            {
                return Protocol.DataExchangeResponse.FromError(null, JsonRpcErrorCodes.ParseError, ex.Message);
            }

            if (request == null || string.IsNullOrWhiteSpace(request.Method))
            {
                return Protocol.DataExchangeResponse.FromError(
                    request?.Id,
                    JsonRpcErrorCodes.InvalidRequest,
                    "Missing 'method' or malformed request.");
            }

            if (!_isListening())
            {
                if (request.IsNotification)
                {
                    return null;
                }

                return Protocol.DataExchangeResponse.FromError(
                    request.Id,
                    JsonRpcErrorCodes.NotListening,
                    "AutoCAD is not listening. Press Connect.");
            }

            var pending = new PendingCall(request);
            lock (_gate)
            {
                _queue.Enqueue(pending);
                if (!_hooked)
                {
                    AcadApp.Idle += OnIdle;
                    _hooked = true;
                }
            }

            if (request.IsNotification)
            {
                return null;
            }

            using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
            {
                timeout.CancelAfter(_startTimeout);
                var winner = await Task.WhenAny(
                    pending.Started.Task,
                    Task.Delay(Timeout.Infinite, timeout.Token)).ConfigureAwait(false);
                if (winner != pending.Started.Task)
                {
                    // Start timeout, or the connection that sent the call closed. Mark the call
                    // dropped before anything else: a call left queued would still run later
                    // and change the drawing after the caller already got an error.
                    var dropped = Interlocked.CompareExchange(ref pending.State, 2, 0) == 0;
                    cancellationToken.ThrowIfCancellationRequested();
                    if (dropped)
                    {
                        return Protocol.DataExchangeResponse.FromError(
                            request.Id,
                            JsonRpcErrorCodes.ExecutionTimeout,
                            "AutoCAD did not start the command in time.");
                    }
                }
            }

            // Started already: AutoCAD cannot interrupt it, so wait for the outcome.
            return await pending.Finished.Task.ConfigureAwait(false);
        }

        public void Dispose()
        {
            lock (_gate)
            {
                if (!_hooked)
                {
                    return;
                }

                AcadApp.Idle -= OnIdle;
                _hooked = false;
            }
        }

        private void OnIdle(object sender, EventArgs e)
        {
            // Idle can fire again from the nested message loop of a modal window that a
            // running command shows. Starting another command then would run it inside the
            // first command's document lock and transaction. The queued call waits instead.
            // The same applies to a command the user is running (a prompt or its own dialog).
            if (_executing || IsUserCommandRunning())
            {
                return;
            }

            _executing = true;
            try
            {
                ExecuteNext();
            }
            finally
            {
                _executing = false;
            }
        }

        private void ExecuteNext()
        {
            PendingCall pending;
            lock (_gate)
            {
                if (_queue.Count == 0)
                {
                    AcadApp.Idle -= OnIdle;
                    _hooked = false;
                    return;
                }

                pending = _queue.Dequeue();
            }

            if (Interlocked.CompareExchange(ref pending.State, 1, 0) != 0)
            {
                UnhookIfEmpty();
                return;
            }

            pending.Started.TrySetResult(true);
            Protocol.DataExchangeResponse response;
            try
            {
                if (!_isListening())
                {
                    response = Protocol.DataExchangeResponse.FromError(
                        pending.Request.Id,
                        JsonRpcErrorCodes.NotListening,
                        "AutoCAD is not listening. Press Connect.");
                }
                else
                {
                    var document = AcadApp.DocumentManager.MdiActiveDocument;
                    var result = _executor.Execute(new CommandContext(document), pending.Request.Method, pending.Request.Params);
                    response = Protocol.DataExchangeResponse.FromResult(pending.Request.Id, result);
                }
            }
            catch (Exception ex)
            {
                response = Protocol.DataExchangeResponse.FromError(
                    pending.Request.Id,
                    CommandExceptionMap.ToErrorCode(ex),
                    ex.Message);
            }

            pending.Finished.TrySetResult(response);
            UnhookIfEmpty();
        }

        private static bool IsUserCommandRunning()
        {
            var document = AcadApp.DocumentManager.MdiActiveDocument;
            return document != null && !string.IsNullOrEmpty(document.CommandInProgress);
        }

        private void UnhookIfEmpty()
        {
            lock (_gate)
            {
                if (_queue.Count == 0 && _hooked)
                {
                    AcadApp.Idle -= OnIdle;
                    _hooked = false;
                }
            }
        }
    }
}
