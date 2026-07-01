using System;

namespace Monopoly5D
{
    internal sealed class SaveGameMetadata
    {
        public const string LocalGameMode = "Local";
        public const string OnlineGameMode = "Online";

        public string SaveName { get; set; } = string.Empty;
        public string GameMode { get; set; } = LocalGameMode;
        public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedUtc { get; set; } = DateTime.UtcNow;
        public double TimePlayedSeconds { get; set; }
        public string[] PlayerNames { get; set; } = [];
        public byte[] PlayerColors { get; set; } = [];
        public string OnlineSessionId { get; set; } = string.Empty;
        public string OnlineHostClientId { get; set; } = string.Empty;
        public string[] OnlinePlayerClientIds { get; set; } = [];
    }
}
