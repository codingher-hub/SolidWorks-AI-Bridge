using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace SwAiAddin
{
    internal sealed partial class SwHttpServer : IDisposable
    {
        private const string Prefix = "http://127.0.0.1:5100/";
        private const int MaxRequestBodyBytes = 1024 * 1024;
        private static readonly TimeSpan DispatchTimeout = TimeSpan.FromSeconds(300);
        private static readonly TimeSpan SimulationSolveTimeout = TimeSpan.FromSeconds(1800);
        private static readonly TimeSpan GateTimeout = TimeSpan.FromSeconds(30);

        private readonly SwController _controller;
        private readonly Control _dispatcher;
        private readonly SemaphoreSlim _requestGate = new SemaphoreSlim(1, 1);
        private HttpListener _listener;
        private CancellationTokenSource _cancellation;
        private Task _listenerTask;
        private bool _disposed;

        public SwHttpServer(SwController controller, Control dispatcher)
        {
            _controller = controller ?? throw new ArgumentNullException(nameof(controller));
            _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
        }

        public void Start()
        {
            if (_listener != null)
            {
                return;
            }

            _listener = new HttpListener();
            _listener.Prefixes.Add(Prefix);
            _listener.Start();
            _cancellation = new CancellationTokenSource();
            _listenerTask = Task.Run(() => ListenAsync(_cancellation.Token));
            AddinLog.Write("HTTP server started at " + Prefix);
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            if (_cancellation != null)
            {
                _cancellation.Cancel();
            }

            StopListener();
            WaitForListener();
            if (_cancellation != null)
            {
                _cancellation.Dispose();
            }

            _requestGate.Dispose();
            AddinLog.Write("HTTP server stopped.");
        }

        private void StopListener()
        {
            if (_listener == null)
            {
                return;
            }

            try
            {
                _listener.Stop();
                _listener.Close();
            }
            catch (Exception ex)
            {
                AddinLog.Error("Failed to stop HTTP listener.", ex);
            }
        }

        private void WaitForListener()
        {
            if (_listenerTask == null)
            {
                return;
            }

            try
            {
                _listenerTask.Wait(TimeSpan.FromSeconds(5));
            }
            catch (Exception ex)
            {
                AddinLog.Error("HTTP listener did not stop cleanly.", ex);
            }
        }

        private async Task ListenAsync(CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                HttpListenerContext context;
                try
                {
                    context = await _listener.GetContextAsync().ConfigureAwait(false);
                }
                catch (ObjectDisposedException)
                {
                    break;
                }
                catch (HttpListenerException)
                {
                    break;
                }

                _ = Task.Run(() => HandleContext(context));
            }
        }

        private void HandleContext(HttpListenerContext context)
        {
            var watch = Stopwatch.StartNew();
            var response = ExecuteRequest(context, out var statusCode);
            WriteResponseSafe(context, statusCode, response);
            watch.Stop();
            LogRequest(context, statusCode, watch.ElapsedMilliseconds);
            context.Response.Close();
        }

        private ApiResponse ExecuteRequest(HttpListenerContext context, out int statusCode)
        {
            statusCode = 200;
            try
            {
                if (!string.Equals(context.Request.HttpMethod, "POST", StringComparison.OrdinalIgnoreCase))
                {
                    throw new ApiException(
                        ErrorCodes.InvalidArgument,
                        "只支持 POST 请求。",
                        "method=" + context.Request.HttpMethod,
                        400);
                }

                var body = ReadBody(context.Request);
                var path = context.Request.Url.AbsolutePath.ToLowerInvariant();
                var timeout = string.Equals(path, "/run_simulation_study", StringComparison.Ordinal)
                    ? SimulationSolveTimeout
                    : DispatchTimeout;
                var data = ExecuteOnMainThread(() => RouteCommand(path, body), timeout);
                return ApiResponse.Success(data);
            }
            catch (ApiException ex)
            {
                statusCode = ex.StatusCode;
                return ApiResponse.Failure(ex.Code, ex.Message, ex.Detail);
            }
            catch (AggregateException ex) when (ex.InnerException is ApiException apiException)
            {
                statusCode = apiException.StatusCode;
                return ApiResponse.Failure(
                    apiException.Code,
                    apiException.Message,
                    apiException.Detail);
            }
            catch (Exception ex)
            {
                statusCode = 500;
                AddinLog.Error("Unhandled request error.", ex);
                return ApiResponse.Failure(
                    ErrorCodes.InternalError,
                    "SolidWorks 插件处理请求时发生未预期错误。",
                    ex.ToString());
            }
        }

        private object RouteCommand(string path, string body)
        {
            var result = RouteDocument(path, body)
                ?? RoutePart(path, body)
                ?? RouteAssembly(path, body)
                ?? RouteSketch(path, body)
                ?? RouteFeature(path, body)
                ?? RouteView(path, body)
                ?? RouteDrawing(path, body)
                ?? RouteEngineeringCommands(path, body)
                ?? RouteValidationCommands(path, body)
                ?? RouteSimulationCommands(path, body);
            if (result == null)
            {
                throw new ApiException(
                    ErrorCodes.UnknownEndpoint,
                    "请求的接口不存在。",
                    "path=" + path,
                    404);
            }

            return result;
        }

    }
}
