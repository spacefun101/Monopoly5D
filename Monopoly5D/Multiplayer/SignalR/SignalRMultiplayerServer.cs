using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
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
        private readonly string _bindUrl;
        private readonly string _advertisedUrl;
        private WebApplication? _app;
        private bool _isShared;

        private SignalRMultiplayerServer(string url)
        {
            _url = string.IsNullOrWhiteSpace(url) ? "http://127.0.0.1:5055" : url.Trim();
            _bindUrl = CreateBindUrl(_url);
            _advertisedUrl = CreateAdvertisedUrl(_url);
        }

        public string Url => _url;
        public string AdvertisedUrl => _advertisedUrl;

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
                        LanMultiplayerDiscovery.StartBroadcasting(server.AdvertisedUrl);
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

                LanMultiplayerDiscovery.StopBroadcasting();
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
            builder.WebHost.UseUrls(_bindUrl);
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

        private static string CreateBindUrl(string url)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? uri) || uri.Port <= 0)
            {
                return url;
            }

            UriBuilder builder = new(uri)
            {
                Host = "0.0.0.0"
            };
            return builder.Uri.GetLeftPart(UriPartial.Authority);
        }

        private static string CreateAdvertisedUrl(string url)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? uri) || uri.Port <= 0)
            {
                return url;
            }

            if (!IsLoopbackOrWildcard(uri.Host))
            {
                return uri.GetLeftPart(UriPartial.Authority);
            }

            string host = GetPreferredLanIPv4Address() ?? "127.0.0.1";
            UriBuilder builder = new(uri)
            {
                Host = host
            };
            return builder.Uri.GetLeftPart(UriPartial.Authority);
        }

        private static bool IsLoopbackOrWildcard(string host)
        {
            return string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase)
                || string.Equals(host, "0.0.0.0", StringComparison.OrdinalIgnoreCase)
                || string.Equals(host, "*", StringComparison.OrdinalIgnoreCase)
                || string.Equals(host, "+", StringComparison.OrdinalIgnoreCase)
                || (IPAddress.TryParse(host, out IPAddress? address)
                    && (IPAddress.IsLoopback(address) || address.Equals(IPAddress.Any)));
        }

        private static string? GetPreferredLanIPv4Address()
        {
            try
            {
                return NetworkInterface.GetAllNetworkInterfaces()
                    .Where(static networkInterface =>
                        networkInterface.OperationalStatus == OperationalStatus.Up
                        && networkInterface.NetworkInterfaceType != NetworkInterfaceType.Loopback
                        && networkInterface.NetworkInterfaceType != NetworkInterfaceType.Tunnel)
                    .SelectMany(static networkInterface => networkInterface.GetIPProperties().UnicastAddresses)
                    .Select(static addressInfo => addressInfo.Address)
                    .Where(static address =>
                        address.AddressFamily == AddressFamily.InterNetwork
                        && !IPAddress.IsLoopback(address)
                        && !address.Equals(IPAddress.Any)
                        && !address.ToString().StartsWith("169.254.", StringComparison.Ordinal))
                    .Select(static address => address.ToString())
                    .FirstOrDefault();
            }
            catch
            {
                return null;
            }
        }
    }
}
