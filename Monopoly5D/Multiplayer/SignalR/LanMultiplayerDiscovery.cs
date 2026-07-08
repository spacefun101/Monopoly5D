using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Monopoly5D
{
    internal static class LanMultiplayerDiscovery
    {
        private const int DiscoveryPort = 5056;
        private const string QueryMessage = "Monopoly5D:DISCOVER:1";
        private const string ServerPrefix = "Monopoly5D:SERVER:1:";
        private static readonly TimeSpan BroadcastInterval = TimeSpan.FromMilliseconds(350);
        private static readonly TimeSpan ReceiveSlice = TimeSpan.FromMilliseconds(250);
        private static readonly object Sync = new();
        private static CancellationTokenSource? BroadcasterCts;
        private static Task? BroadcasterTask;
        private static string BroadcastUrl = string.Empty;

        public static void StartBroadcasting(string serverUrl)
        {
            serverUrl = serverUrl?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(serverUrl))
            {
                return;
            }

            lock (Sync)
            {
                if (string.Equals(BroadcastUrl, serverUrl, StringComparison.OrdinalIgnoreCase)
                    && BroadcasterTask is { IsCompleted: false })
                {
                    return;
                }

                StopBroadcastingCore();
                BroadcastUrl = serverUrl;
                BroadcasterCts = new CancellationTokenSource();
                BroadcasterTask = Task.Run(() => RunBroadcasterAsync(serverUrl, BroadcasterCts.Token));
            }
        }

        public static void StopBroadcasting()
        {
            lock (Sync)
            {
                StopBroadcastingCore();
            }
        }

        public static Task<IReadOnlyList<string>> DiscoverServersAsync(
            TimeSpan timeout,
            CancellationToken cancellationToken = default)
        {
            return DiscoverServersAsync(timeout, returnAfterFirstResponse: false, cancellationToken);
        }

        public static async Task<IReadOnlyList<string>> DiscoverServersAsync(
            TimeSpan timeout,
            bool returnAfterFirstResponse,
            CancellationToken cancellationToken = default)
        {
            HashSet<string> urls = new(StringComparer.OrdinalIgnoreCase);
            using CancellationTokenSource timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(timeout);

            try
            {
                using UdpClient client = CreateUdpClient(port: 0);
                byte[] query = Encoding.UTF8.GetBytes(QueryMessage);
                await client.SendAsync(query, new IPEndPoint(IPAddress.Broadcast, DiscoveryPort), timeoutCts.Token).ConfigureAwait(false);

                while (!timeoutCts.IsCancellationRequested)
                {
                    UdpReceiveResult result = await client.ReceiveAsync(timeoutCts.Token).ConfigureAwait(false);
                    string message = Encoding.UTF8.GetString(result.Buffer);
                    string? url = TryParseServerUrl(message);
                    if (!string.IsNullOrWhiteSpace(url))
                    {
                        urls.Add(url);
                        if (returnAfterFirstResponse)
                        {
                            break;
                        }
                    }
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch
            {
                // Discovery is opportunistic; localhost probing remains the fallback.
            }

            return [.. urls];
        }

        private static async Task RunBroadcasterAsync(string serverUrl, CancellationToken cancellationToken)
        {
            byte[] response = Encoding.UTF8.GetBytes(ServerPrefix + serverUrl);
            IPEndPoint broadcastEndpoint = new(IPAddress.Broadcast, DiscoveryPort);

            try
            {
                using UdpClient client = CreateUdpClient(DiscoveryPort);
                DateTime nextBroadcast = DateTime.MinValue;
                while (!cancellationToken.IsCancellationRequested)
                {
                    if (DateTime.UtcNow >= nextBroadcast)
                    {
                        await client.SendAsync(response, broadcastEndpoint, cancellationToken).ConfigureAwait(false);
                        nextBroadcast = DateTime.UtcNow + BroadcastInterval;
                    }

                    using CancellationTokenSource receiveCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                    receiveCts.CancelAfter(ReceiveSlice);
                    try
                    {
                        UdpReceiveResult result = await client.ReceiveAsync(receiveCts.Token).ConfigureAwait(false);
                        string message = Encoding.UTF8.GetString(result.Buffer);
                        if (string.Equals(message, QueryMessage, StringComparison.Ordinal))
                        {
                            await client.SendAsync(response, result.RemoteEndPoint, cancellationToken).ConfigureAwait(false);
                        }
                    }
                    catch (OperationCanceledException)
                    {
                    }
                }
            }
            catch
            {
                // LAN discovery is nice-to-have; do not take down the game if UDP is blocked.
            }
        }

        private static UdpClient CreateUdpClient(int port)
        {
            UdpClient client = new(AddressFamily.InterNetwork)
            {
                EnableBroadcast = true,
                ExclusiveAddressUse = false
            };
            client.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            client.Client.Bind(new IPEndPoint(IPAddress.Any, port));
            return client;
        }

        private static string? TryParseServerUrl(string message)
        {
            if (!message.StartsWith(ServerPrefix, StringComparison.Ordinal))
            {
                return null;
            }

            string url = message[ServerPrefix.Length..].Trim();
            return Uri.TryCreate(url, UriKind.Absolute, out Uri? uri)
                && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
                ? uri.GetLeftPart(UriPartial.Authority)
                : null;
        }

        private static void StopBroadcastingCore()
        {
            BroadcastUrl = string.Empty;
            CancellationTokenSource? cts = BroadcasterCts;
            BroadcasterCts = null;
            BroadcasterTask = null;
            if (cts == null)
            {
                return;
            }

            try
            {
                cts.Cancel();
            }
            catch
            {
            }

            cts.Dispose();
        }
    }
}
