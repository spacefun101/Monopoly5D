using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Monopoly5D
{
    internal sealed class SignalRMultiplayerServer : IAsyncDisposable
    {
        private static readonly SemaphoreSlim SharedServerLock = new(1, 1);
        private static SignalRMultiplayerServer? SharedServer;
        private static readonly TimeSpan ShutdownTimeout = TimeSpan.FromSeconds(2);
        private const int LocalPortProbeCount = 24;
        private const long MaximumSignalRMessageBytes = 64L * 1024L * 1024L;

        private readonly string _url;
        private WebApplication? _app;
        private bool _isShared;

        private SignalRMultiplayerServer(string url)
        {
            _url = string.IsNullOrWhiteSpace(url) ? "http://127.0.0.1:5055" : url.Trim();
        }

        public string Url => _url;

        public static async Task<SignalRMultiplayerServer> StartAsync(string url, CancellationToken cancellationToken = default)
        {
            string normalizedUrl = string.IsNullOrWhiteSpace(url) ? "http://127.0.0.1:5055" : url.Trim();
            await SharedServerLock.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                if (SharedServer != null)
                {
                    return SharedServer;
                }

                Exception? lastAddressInUseException = null;
                foreach (string candidateUrl in GetCandidateUrls(normalizedUrl))
                {
                    SignalRMultiplayerServer server = new(candidateUrl)
                    {
                        _isShared = true
                    };

                    try
                    {
                        await server.StartCoreAsync(cancellationToken).ConfigureAwait(false);
                        SharedServer = server;
                        return server;
                    }
                    catch (Exception ex) when (IsAddressAlreadyInUse(ex))
                    {
                        lastAddressInUseException = ex;
                    }
                }

                throw lastAddressInUseException
                    ?? new InvalidOperationException($"Unable to start multiplayer server at {normalizedUrl}.");
            }
            finally
            {
                SharedServerLock.Release();
            }
        }

        public static IReadOnlyList<string> GetCandidateUrls(string url)
        {
            string normalizedUrl = string.IsNullOrWhiteSpace(url) ? "http://127.0.0.1:5055" : url.Trim();
            List<string> urls = [normalizedUrl];
            if (!Uri.TryCreate(normalizedUrl, UriKind.Absolute, out Uri? uri) || uri.Port <= 0)
            {
                return urls;
            }

            for (int i = 1; i < LocalPortProbeCount; ++i)
            {
                try
                {
                    UriBuilder builder = new(uri)
                    {
                        Port = uri.Port + i
                    };
                    urls.Add(builder.Uri.GetLeftPart(UriPartial.Authority));
                }
                catch
                {
                    break;
                }
            }

            return urls;
        }

        public static async Task ShutdownSharedAsync()
        {
            if (!await SharedServerLock.WaitAsync(ShutdownTimeout).ConfigureAwait(false))
            {
                return;
            }

            try
            {
                SignalRMultiplayerServer? server = SharedServer;
                SharedServer = null;
                if (server != null)
                {
                    await server.DisposeCoreAsync().ConfigureAwait(false);
                }
            }
            finally
            {
                SharedServerLock.Release();
            }
        }

        public async ValueTask DisposeAsync()
        {
            if (_isShared)
            {
                return;
            }

            await DisposeCoreAsync().ConfigureAwait(false);
        }

        private async Task DisposeCoreAsync()
        {
            if (_app == null)
            {
                return;
            }

            try
            {
                await _app.StopAsync(ShutdownTimeout).WaitAsync(ShutdownTimeout).ConfigureAwait(false);
            }
            catch
            {
                // Shutdown is best-effort; do not leave the WPF app hanging on a local relay stop.
            }

            try
            {
                await _app.DisposeAsync().AsTask().WaitAsync(ShutdownTimeout).ConfigureAwait(false);
            }
            catch
            {
                // Ignore late Kestrel cleanup failures during application shutdown.
            }

            _app = null;
        }

        private async Task StartCoreAsync(CancellationToken cancellationToken)
        {
            WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions
            {
                Args = []
            });
            builder.WebHost.UseUrls(_url);
            builder.Logging.ClearProviders();
            builder.Services.AddSignalR(options =>
            {
                options.MaximumReceiveMessageSize = MaximumSignalRMessageBytes;
            });

            WebApplication app = builder.Build();
            app.MapHub<SignalRGameHub>("/multiplayer");
            try
            {
                await app.StartAsync(cancellationToken).ConfigureAwait(false);
                _app = app;
            }
            catch
            {
                await app.DisposeAsync().ConfigureAwait(false);
                throw;
            }
        }

        private static bool IsAddressAlreadyInUse(Exception exception)
        {
            for (Exception? current = exception; current != null; current = current.InnerException)
            {
                if (current.Message.Contains("address already in use", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
