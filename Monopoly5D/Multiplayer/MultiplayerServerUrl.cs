using System;
using System.Net;

namespace Monopoly5D
{
    internal static class MultiplayerServerUrl
    {
        internal const string DefaultLocalServerUrl = "http://127.0.0.1:5055";
        internal const string DefaultPublicServerUrl = "https://play.trading5d.com";

        internal static string NormalizeOrEmpty(string? url)
        {
            if (string.IsNullOrWhiteSpace(url))
            {
                return string.Empty;
            }

            string trimmed = url.Trim().TrimEnd('/');
            if (trimmed.EndsWith("/multiplayer", StringComparison.OrdinalIgnoreCase))
            {
                trimmed = trimmed[..^"/multiplayer".Length].TrimEnd('/');
            }

            if (!trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
                && !trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                string scheme = ShouldDefaultToHttp(trimmed) ? "http://" : "https://";
                trimmed = scheme + trimmed;
            }

            return trimmed.TrimEnd('/');
        }

        internal static string NormalizeOrDefault(string? url)
        {
            string normalized = NormalizeOrEmpty(url);
            return string.IsNullOrWhiteSpace(normalized) ? DefaultLocalServerUrl : normalized;
        }

        internal static string ToHubUrl(string? baseUrl)
        {
            return $"{NormalizeOrDefault(baseUrl).TrimEnd('/')}/multiplayer";
        }

        private static bool ShouldDefaultToHttp(string urlWithoutScheme)
        {
            string host = urlWithoutScheme;
            int slashIndex = host.IndexOf('/');
            if (slashIndex >= 0)
            {
                host = host[..slashIndex];
            }

            int colonIndex = host.IndexOf(':');
            if (colonIndex >= 0)
            {
                return true;
            }

            return string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase)
                || string.Equals(host, "0.0.0.0", StringComparison.OrdinalIgnoreCase)
                || IPAddress.TryParse(host, out _);
        }
    }
}
