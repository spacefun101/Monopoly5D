using System;
using System.Collections.Generic;
using System.Linq;

namespace Monopoly5D
{
    internal enum OnlineJoinResult
    {
        Joined,
        NotFound,
        Full,
        NotAllowed,
        ConnectionFailed
    }

    internal sealed class OnlineLobbySlot
    {
        public bool IsAssigned { get; set; }
        public bool IsConnected { get; set; }
        public string ClientId { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public byte? ColorIndex { get; set; }
    }

    internal sealed class OnlineLobbyRoom
    {
        public OnlineLobbyRoom(string roomCode, string hostClientId)
        {
            RoomCode = roomCode;
            HostClientId = hostClientId;
            Slots.Add(new OnlineLobbySlot
            {
                IsAssigned = true,
                IsConnected = true,
                ClientId = hostClientId
            });
        }

        public string RoomCode { get; private set; }
        public string HostClientId { get; }
        public List<OnlineLobbySlot> Slots { get; } = [];
        public bool RandomizePlayerOrder { get; set; } = true;
        public bool HardBankruptcy { get; set; }
        public bool JailPresent { get; set; } = true;
        public bool ForceAuctions { get; set; }
        public bool StrictPresence { get; set; } = true;
        public byte WinCondition { get; set; }
        public int StartingCapital { get; set; } = 1500;
        public int TravelCarryMoneyLimit { get; set; } = 1000;
        public int TravelCarryCardLimit { get; set; } = 3;

        public void ChangeRoomCode(string roomCode)
        {
            RoomCode = roomCode;
        }
    }

    internal sealed class OnlineLobbySnapshot
    {
        public string RoomCode { get; set; } = string.Empty;
        public string HostClientId { get; set; } = string.Empty;
        public bool RandomizePlayerOrder { get; set; } = true;
        public bool HardBankruptcy { get; set; }
        public bool JailPresent { get; set; } = true;
        public bool ForceAuctions { get; set; }
        public bool StrictPresence { get; set; } = true;
        public byte WinCondition { get; set; }
        public int StartingCapital { get; set; } = 1500;
        public int TravelCarryMoneyLimit { get; set; } = 1000;
        public int TravelCarryCardLimit { get; set; } = 3;
        public string GameServerUrl { get; set; } = string.Empty;
        public List<OnlineLobbySlotSnapshot> Slots { get; set; } = [];
    }

    internal sealed class OnlineLobbySlotSnapshot
    {
        public bool IsAssigned { get; set; }
        public bool IsConnected { get; set; }
        public bool IsDeleted { get; set; }
        public string ClientId { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public byte? ColorIndex { get; set; }
    }

    internal sealed class OnlineRunningGameSnapshot
    {
        public string SessionId { get; set; } = string.Empty;
        public string PublicJoinCode { get; set; } = string.Empty;
        public string SaveName { get; set; } = string.Empty;
        public string HostClientId { get; set; } = string.Empty;
        public string ServerUrl { get; set; } = string.Empty;
        public DateTime UpdatedUtc { get; set; } = DateTime.UtcNow;
        public List<OnlineLobbySlotSnapshot> Slots { get; set; } = [];
    }

    internal sealed class OnlinePlayerManagementSnapshot
    {
        public string RoomCode { get; set; } = string.Empty;
        public List<OnlinePlayerManagementEntry> Players { get; set; } = [];
    }

    internal sealed class OnlinePlayerManagementEntry
    {
        public byte PlayerId { get; set; }
        public string Name { get; set; } = string.Empty;
        public byte ColorIndex { get; set; }
        public bool IsConnected { get; set; }
        public bool IsHost { get; set; }
        public bool IsLocalHost { get; set; }
        public bool IsAbandoned { get; set; }
        public bool IsDeleted { get; set; }
    }

    internal static class OnlineLobbyService
    {
        private const int RoomCodeLength = 5;
        private const string RoomCodeCharacters = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";
        private static readonly Random Random = new();
        private static readonly Dictionary<string, OnlineLobbyRoom> Rooms = new(StringComparer.OrdinalIgnoreCase);

        public static OnlineLobbyRoom CreateRoom(string hostClientId)
        {
            string code = GenerateUnusedRoomCode();
            OnlineLobbyRoom room = new(code, hostClientId);
            Rooms[code] = room;
            return room;
        }

        public static void RegisterRoom(OnlineLobbyRoom room)
        {
            Rooms[room.RoomCode] = room;
        }

        public static string GenerateUnusedRoomCode()
        {
            string code;
            do
            {
                code = GenerateRoomCode();
            }
            while (Rooms.ContainsKey(code));

            return code;
        }

        public static void ChangeRoomCode(OnlineLobbyRoom room)
        {
            Rooms.Remove(room.RoomCode);
            room.ChangeRoomCode(GenerateUnusedRoomCode());
            Rooms[room.RoomCode] = room;
        }

        public static OnlineJoinResult TryJoinRoom(string roomCode, string clientId, out OnlineLobbyRoom? room, out int slotIndex)
        {
            room = null;
            slotIndex = -1;
            string normalizedCode = NormalizeRoomCode(roomCode);
            if (!Rooms.TryGetValue(normalizedCode, out OnlineLobbyRoom? foundRoom))
            {
                return OnlineJoinResult.NotFound;
            }

            int openSlotIndex = foundRoom.Slots.FindIndex(static slot => !slot.IsAssigned);
            if (openSlotIndex < 0)
            {
                return OnlineJoinResult.Full;
            }

            OnlineLobbySlot slot = foundRoom.Slots[openSlotIndex];
            slot.IsAssigned = true;
            slot.IsConnected = true;
            slot.ClientId = clientId;
            room = foundRoom;
            slotIndex = openSlotIndex;
            return OnlineJoinResult.Joined;
        }

        public static IReadOnlyList<OnlineLobbyRoom> GetHostedRooms()
        {
            return Rooms.Values.ToArray();
        }

        public static string NormalizeRoomCode(string roomCode)
        {
            Span<char> buffer = stackalloc char[RoomCodeLength];
            int count = 0;
            foreach (char raw in roomCode)
            {
                if (count >= RoomCodeLength)
                {
                    break;
                }

                char upper = char.ToUpperInvariant(raw);
                if (RoomCodeCharacters.Contains(upper, StringComparison.Ordinal))
                {
                    buffer[count++] = upper;
                }
            }

            return new string(buffer[..count]);
        }

        private static string GenerateRoomCode()
        {
            char[] code = new char[RoomCodeLength];
            for (int i = 0; i < code.Length; ++i)
            {
                code[i] = RoomCodeCharacters[Random.Next(RoomCodeCharacters.Length)];
            }

            return new string(code);
        }
    }
}
