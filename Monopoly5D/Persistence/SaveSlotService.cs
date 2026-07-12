using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Monopoly5D
{
    internal sealed record SaveSlotInfo(
        int SlotNumber,
        string Path,
        bool Exists,
        SaveGameMetadata? Metadata,
        long SizeBytes);

    internal static class SaveSlotService
    {
        public const int SlotCount = 8;

        public static string SaveDirectory =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Monopoly5D", "Saves");

        public static string GetSlotPath(int slotNumber)
        {
            int clampedSlot = Math.Clamp(slotNumber, 1, SlotCount);
            return Path.Combine(SaveDirectory, $"slot{clampedSlot}.json");
        }

        public static IReadOnlyList<SaveSlotInfo> GetSlots()
        {
            List<SaveSlotInfo> slots = [];
            for (int slot = 1; slot <= SlotCount; ++slot)
            {
                string path = GetSlotPath(slot);
                FileInfo info = new(path);
                SaveGameMetadata? metadata = null;
                if (info.Exists)
                {
                    try
                    {
                        metadata = GamePersistence.ReadMetadata(path);
                    }
                    catch
                    {
                        metadata = null;
                    }
                }

                slots.Add(new SaveSlotInfo(slot, path, info.Exists, metadata, info.Exists ? info.Length : 0L));
            }

            return slots;
        }

        public static SaveSlotInfo GetSlot(int slotNumber)
        {
            return GetSlots().First(slot => slot.SlotNumber == Math.Clamp(slotNumber, 1, SlotCount));
        }

        public static void SaveToSlot(
            GameSession session,
            int slotNumber,
            string saveName,
            byte[] playerColors,
            string[] playerNames,
            double timePlayedSeconds,
            string gameMode = SaveGameMetadata.LocalGameMode,
            string onlineSessionId = "",
            string onlineHostClientId = "",
            string[]? onlinePlayerClientIds = null)
        {
            Directory.CreateDirectory(SaveDirectory);
            SaveSlotInfo existingSlot = GetSlot(slotNumber);
            DateTime now = DateTime.UtcNow;
            string normalizedGameMode = string.IsNullOrWhiteSpace(gameMode)
                ? SaveGameMetadata.LocalGameMode
                : gameMode.Trim();
            bool onlineMode = string.Equals(normalizedGameMode, SaveGameMetadata.OnlineGameMode, StringComparison.OrdinalIgnoreCase);
            SaveGameMetadata metadata = new()
            {
                SaveName = string.IsNullOrWhiteSpace(saveName) ? $"Save Slot {slotNumber}" : saveName.Trim(),
                GameMode = normalizedGameMode,
                CreatedUtc = existingSlot.Metadata?.CreatedUtc ?? now,
                UpdatedUtc = now,
                TimePlayedSeconds = Math.Max(0.0, timePlayedSeconds),
                PlayerColors = [.. playerColors],
                PlayerNames = [.. playerNames],
                OnlineSessionId = onlineMode ? string.Empty : onlineSessionId,
                OnlineHostClientId = onlineHostClientId,
                OnlinePlayerClientIds = onlinePlayerClientIds == null ? [] : [.. onlinePlayerClientIds]
            };

            GamePersistence.Save(session, GetSlotPath(slotNumber), metadata);
        }

        public static GameSession LoadSlot(int slotNumber, IProgress<double>? progress = null)
        {
            string path = GetSlotPath(slotNumber);
            if (!File.Exists(path))
            {
                throw new FileNotFoundException("Save slot is empty.", path);
            }

            return GamePersistence.Load(path, progress);
        }

        public static void DeleteSlot(int slotNumber)
        {
            string path = GetSlotPath(slotNumber);
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }
}
