using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.SignalR;

namespace Monopoly5D
{
    internal sealed class SignalRGameHub : Hub
    {
        private sealed record ConnectionInfo(string SessionId, byte PlayerId, string PlayerName, string ClientId);
        private sealed record LobbyConnectionInfo(string RoomCode, string ClientId);
        private sealed record RunningGameInfo(string SessionId, string HostConnectionId, string SnapshotJson, string PublicJoinCode);

        private static readonly ConcurrentDictionary<string, ConnectionInfo> Connections = [];
        private static readonly ConcurrentDictionary<string, LobbyConnectionInfo> LobbyConnections = [];
        private static readonly ConcurrentDictionary<string, string> LobbyRooms = [];
        private static readonly ConcurrentDictionary<string, RunningGameInfo> RunningGames = [];

        private static readonly JsonSerializerOptions SerializerOptions = new()
        {
            PropertyNameCaseInsensitive = true
        };

        public async Task JoinSession(string sessionId, byte playerId, string playerName, string clientId)
        {
            sessionId = NormalizeSessionId(sessionId);
            if (RunningGames.TryGetValue(sessionId, out RunningGameInfo? runningGameInfo))
            {
                string publicJoinCode = NormalizeSessionId(runningGameInfo.PublicJoinCode);
                if (!string.Equals(sessionId, publicJoinCode, StringComparison.OrdinalIgnoreCase))
                {
                    throw new HubException("No running online game is using that code.");
                }

                sessionId = runningGameInfo.SessionId;
            }

            playerName = string.IsNullOrWhiteSpace(playerName) ? $"Player{playerId + 1}" : playerName.Trim();
            clientId = NormalizeClientId(clientId);

            ValidateSessionJoin(sessionId, playerId, clientId);

            byte[] currentPlayers = GetCurrentPlayers(sessionId);

            bool firstConnectionForPlayer = !Connections.Values.Any(connection =>
                connection.SessionId == sessionId && connection.PlayerId == playerId);

            Connections[Context.ConnectionId] = new ConnectionInfo(sessionId, playerId, playerName, clientId);
            await Groups.AddToGroupAsync(Context.ConnectionId, sessionId);
            await Clients.Caller.SendAsync("SessionRoster", currentPlayers);

            if (firstConnectionForPlayer)
            {
                await Clients.OthersInGroup(sessionId).SendAsync("PlayerJoined", playerId);
            }
        }

        public async Task<byte> JoinSessionAuto(string sessionId, string playerName, string clientId)
        {
            sessionId = NormalizeSessionId(sessionId);
            clientId = NormalizeClientId(clientId);
            if (RunningGames.ContainsKey(sessionId))
            {
                throw new HubException("Auto-join is not available for a running online game.");
            }

            byte[] currentPlayers = GetCurrentPlayers(sessionId);
            if (currentPlayers.Length == 0)
            {
                throw new HubException("No hosted room is using that code.");
            }

            byte? assignedPlayerId = Enumerable.Range(1, 7)
                .Select(static value => (byte)value)
                .FirstOrDefault(playerId => !currentPlayers.Contains(playerId));
            if (!assignedPlayerId.HasValue || assignedPlayerId.Value == 0)
            {
                throw new HubException("That room is full.");
            }

            byte playerId = assignedPlayerId.Value;
            playerName = string.IsNullOrWhiteSpace(playerName) ? $"Player{playerId + 1}" : playerName.Trim();

            Connections[Context.ConnectionId] = new ConnectionInfo(sessionId, playerId, playerName, clientId);
            await Groups.AddToGroupAsync(Context.ConnectionId, sessionId);
            await Clients.Caller.SendAsync("SessionRoster", currentPlayers);
            await Clients.OthersInGroup(sessionId).SendAsync("PlayerJoined", playerId);
            return playerId;
        }

        public async Task RegisterRunningGame(string sessionId, string snapshotJson)
        {
            sessionId = NormalizeSessionId(sessionId);
            OnlineRunningGameSnapshot snapshot = DeserializeRunningGameSnapshot(snapshotJson);
            snapshot.SessionId = sessionId;
            NormalizeLobbySlotsForRunningGame(snapshot);
            ValidateRunningGameRegistration(sessionId, snapshot);
            EnsureRunningGameCodeAvailable(sessionId, sessionId, Context.ConnectionId);
            snapshotJson = JsonSerializer.Serialize(snapshot, SerializerOptions);
            IReadOnlyList<string> prunedConnectionIds = UpsertRunningGameAliases(sessionId, Context.ConnectionId, snapshotJson);
            await RemoveRunningGameConnectionsFromGroupAsync(sessionId, prunedConnectionIds);
        }

        public async Task RegisterRunningGameAlias(string sessionId, string aliasSessionId, string snapshotJson)
        {
            sessionId = NormalizeSessionId(sessionId);
            aliasSessionId = NormalizeSessionId(aliasSessionId);
            OnlineRunningGameSnapshot snapshot = DeserializeRunningGameSnapshot(snapshotJson);
            snapshot.SessionId = sessionId;
            NormalizeLobbySlotsForRunningGame(snapshot);
            ValidateRunningGameRegistration(sessionId, snapshot);
            EnsureRunningGameCodeAvailable(aliasSessionId, sessionId, Context.ConnectionId);
            snapshotJson = JsonSerializer.Serialize(snapshot, SerializerOptions);
            IReadOnlyList<string> prunedConnectionIds = UpsertRunningGameAliases(sessionId, Context.ConnectionId, snapshotJson, aliasSessionId, aliasSessionId);
            if (!string.Equals(aliasSessionId, sessionId, StringComparison.OrdinalIgnoreCase))
            {
                RunningGames[aliasSessionId] = new RunningGameInfo(sessionId, Context.ConnectionId, snapshotJson, aliasSessionId);
            }

            await RemoveRunningGameConnectionsFromGroupAsync(sessionId, prunedConnectionIds);
        }

        public Task<string> GetRunningGame(string sessionId)
        {
            sessionId = NormalizeSessionId(sessionId);
            if (!RunningGames.TryGetValue(sessionId, out RunningGameInfo? gameInfo))
            {
                throw new HubException("No running online game is using that code.");
            }

            string publicJoinCode = NormalizeSessionId(gameInfo.PublicJoinCode);
            if (!string.Equals(sessionId, publicJoinCode, StringComparison.OrdinalIgnoreCase))
            {
                throw new HubException("No running online game is using that code.");
            }

            if (!Connections.ContainsKey(gameInfo.HostConnectionId))
            {
                RunningGames.TryRemove(sessionId, out _);
                throw new HubException("No running online game is using that code.");
            }

            OnlineRunningGameSnapshot snapshot = DeserializeRunningGameSnapshot(gameInfo.SnapshotJson);
            ReleaseDisconnectedRunningGameSlots(gameInfo, snapshot);
            snapshot.SessionId = gameInfo.SessionId;
            snapshot.PublicJoinCode = gameInfo.PublicJoinCode;
            NormalizeLobbySlotsForRunningGame(snapshot);
            return Task.FromResult(JsonSerializer.Serialize(snapshot, SerializerOptions));
        }

        public async Task RegisterLobbyRoom(string roomCode, string clientId, string snapshotJson)
        {
            roomCode = NormalizeSessionId(roomCode);
            clientId = NormalizeClientId(clientId);
            OnlineLobbySnapshot snapshot = DeserializeLobbySnapshot(snapshotJson);
            if (!OnlineClientIdsCompatible(snapshot.HostClientId, clientId))
            {
                throw new HubException("Only the lobby host can publish this room.");
            }

            EnsureLobbyRoomCodeCanBeRegistered(roomCode, clientId);
            NormalizeLobbySlots(snapshot);
            snapshotJson = JsonSerializer.Serialize(snapshot, SerializerOptions);
            LobbyRooms[roomCode] = snapshotJson;
            LobbyConnections[Context.ConnectionId] = new LobbyConnectionInfo(roomCode, clientId);
            await Groups.AddToGroupAsync(Context.ConnectionId, GetLobbyGroup(roomCode));
            await Clients.Group(GetLobbyGroup(roomCode)).SendAsync("ReceiveLobbySnapshot", snapshotJson);
        }

        public async Task ChangeLobbyRoomCode(string oldRoomCode, string newRoomCode, string snapshotJson)
        {
            oldRoomCode = NormalizeSessionId(oldRoomCode);
            newRoomCode = NormalizeSessionId(newRoomCode);
            EnsureLobbyCallerIsHost(oldRoomCode);
            OnlineLobbySnapshot snapshot = DeserializeLobbySnapshot(snapshotJson);
            if (!LobbyConnections.TryGetValue(Context.ConnectionId, out LobbyConnectionInfo? lobbyInfo)
                || !OnlineClientIdsCompatible(snapshot.HostClientId, lobbyInfo.ClientId))
            {
                throw new HubException("Only the lobby host can change the room code.");
            }

            EnsureNewLobbyRoomCodeAvailable(oldRoomCode, newRoomCode);
            NormalizeLobbySlots(snapshot);
            snapshotJson = JsonSerializer.Serialize(snapshot, SerializerOptions);
            LobbyRooms.TryRemove(oldRoomCode, out _);
            LobbyRooms[newRoomCode] = snapshotJson;

            List<KeyValuePair<string, LobbyConnectionInfo>> renamedConnections = [.. LobbyConnections
                .Where(connection => string.Equals(connection.Value.RoomCode, oldRoomCode, StringComparison.OrdinalIgnoreCase))];
            foreach (KeyValuePair<string, LobbyConnectionInfo> connection in renamedConnections)
            {
                LobbyConnections[connection.Key] = new LobbyConnectionInfo(newRoomCode, connection.Value.ClientId);
                await Groups.RemoveFromGroupAsync(connection.Key, GetLobbyGroup(oldRoomCode));
                await Groups.AddToGroupAsync(connection.Key, GetLobbyGroup(newRoomCode));
            }

            await Clients.Group(GetLobbyGroup(newRoomCode)).SendAsync("ReceiveLobbySnapshot", snapshotJson);
        }

        public async Task<string> JoinLobbyRoom(string roomCode, string clientId)
        {
            roomCode = NormalizeSessionId(roomCode);
            clientId = NormalizeClientId(clientId);
            if (!LobbyRooms.TryGetValue(roomCode, out string? snapshotJson))
            {
                throw new HubException("No hosted room is using that code.");
            }

            OnlineLobbySnapshot snapshot = DeserializeLobbySnapshot(snapshotJson);
            int existingSlotIndex = snapshot.Slots.FindIndex(slot => string.Equals(slot.ClientId, clientId, StringComparison.OrdinalIgnoreCase));
            if (existingSlotIndex >= 0)
            {
                OnlineLobbySlotSnapshot existingSlot = snapshot.Slots[existingSlotIndex];
                existingSlot.IsAssigned = true;
                existingSlot.IsConnected = true;
                NormalizeLobbySlots(snapshot);
                snapshotJson = JsonSerializer.Serialize(snapshot, SerializerOptions);
                LobbyRooms[roomCode] = snapshotJson;
                LobbyConnections[Context.ConnectionId] = new LobbyConnectionInfo(roomCode, clientId);
                await Groups.AddToGroupAsync(Context.ConnectionId, GetLobbyGroup(roomCode));
                await Clients.OthersInGroup(GetLobbyGroup(roomCode)).SendAsync("ReceiveLobbySnapshot", snapshotJson);
                return snapshotJson;
            }

            int slotIndex = snapshot.Slots.FindIndex(static slot => !slot.IsAssigned);
            if (slotIndex < 0)
            {
                throw new HubException("That room is full.");
            }

            OnlineLobbySlotSnapshot slot = snapshot.Slots[slotIndex];
            slot.IsAssigned = true;
            slot.IsConnected = true;
            slot.ClientId = clientId;
            NormalizeLobbySlots(snapshot);
            snapshotJson = JsonSerializer.Serialize(snapshot, SerializerOptions);
            LobbyRooms[roomCode] = snapshotJson;
            LobbyConnections[Context.ConnectionId] = new LobbyConnectionInfo(roomCode, clientId);

            await Groups.AddToGroupAsync(Context.ConnectionId, GetLobbyGroup(roomCode));
            await Clients.OthersInGroup(GetLobbyGroup(roomCode)).SendAsync("ReceiveLobbySnapshot", snapshotJson);
            return snapshotJson;
        }

        public async Task UpdateLobbySnapshot(string roomCode, string clientId, string snapshotJson)
        {
            roomCode = NormalizeSessionId(roomCode);
            if (!LobbyConnections.TryGetValue(Context.ConnectionId, out LobbyConnectionInfo? lobbyInfo)
                || !string.Equals(lobbyInfo.RoomCode, roomCode, StringComparison.OrdinalIgnoreCase))
            {
                throw new HubException("This client is not connected to that lobby.");
            }

            clientId = lobbyInfo.ClientId;
            if (!LobbyRooms.TryGetValue(roomCode, out string? oldSnapshotJson))
            {
                throw new HubException("No hosted room is using that code.");
            }

            OnlineLobbySnapshot oldSnapshot = DeserializeLobbySnapshot(oldSnapshotJson);
            OnlineLobbySnapshot newSnapshot = DeserializeLobbySnapshot(snapshotJson);
            NormalizeLobbySlots(oldSnapshot);
            NormalizeLobbySlots(newSnapshot);
            if (!OnlineClientIdsCompatible(oldSnapshot.HostClientId, clientId)
                && !IsAllowedGuestLobbySnapshotUpdate(oldSnapshot, newSnapshot, clientId))
            {
                throw new HubException("Guests can only update their own lobby slot.");
            }

            snapshotJson = JsonSerializer.Serialize(newSnapshot, SerializerOptions);
            await NotifyKickedLobbyClientsAsync(roomCode, oldSnapshotJson, snapshotJson);
            LobbyRooms[roomCode] = snapshotJson;
            await Clients.OthersInGroup(GetLobbyGroup(roomCode)).SendAsync("ReceiveLobbySnapshot", snapshotJson);
        }

        public async Task StartLobbyGame(string roomCode, string snapshotJson)
        {
            roomCode = NormalizeSessionId(roomCode);
            string groupName = GetLobbyGroup(roomCode);
            EnsureLobbyCallerIsHost(roomCode);
            OnlineLobbySnapshot snapshot = DeserializeLobbySnapshot(snapshotJson);
            NormalizeLobbySlots(snapshot);
            snapshotJson = JsonSerializer.Serialize(snapshot, SerializerOptions);

            HashSet<string> finalClientIds = [.. snapshot.Slots
                .Where(static slot => slot.IsAssigned && !string.IsNullOrWhiteSpace(slot.ClientId))
                .Select(static slot => slot.ClientId)];

            List<string> finalConnectionIds = [.. LobbyConnections
                .Where(connection =>
                    string.Equals(connection.Value.RoomCode, roomCode, StringComparison.OrdinalIgnoreCase)
                    && finalClientIds.Contains(connection.Value.ClientId))
                .Select(static connection => connection.Key)];

            foreach (string connectionId in finalConnectionIds)
            {
                await Clients.Client(connectionId).SendAsync("LobbyGameStarted", snapshotJson);
            }

            List<string> allLobbyConnectionIds = [.. LobbyConnections
                .Where(connection => string.Equals(connection.Value.RoomCode, roomCode, StringComparison.OrdinalIgnoreCase))
                .Select(static connection => connection.Key)];

            LobbyRooms.TryRemove(roomCode, out _);
            foreach (string connectionId in allLobbyConnectionIds)
            {
                LobbyConnections.TryRemove(connectionId, out _);
                await Groups.RemoveFromGroupAsync(connectionId, groupName);
            }
        }

        public async Task LeaveLobbyRoom(string roomCode, string clientId)
        {
            roomCode = NormalizeSessionId(roomCode);
            clientId = NormalizeClientId(clientId);
            string groupName = GetLobbyGroup(roomCode);
            if (LobbyConnections.TryRemove(Context.ConnectionId, out LobbyConnectionInfo? lobbyInfo)
                && string.Equals(lobbyInfo.RoomCode, roomCode, StringComparison.OrdinalIgnoreCase))
            {
                clientId = lobbyInfo.ClientId;
            }

            if (!LobbyRooms.TryGetValue(roomCode, out string? snapshotJson))
            {
                await Groups.RemoveFromGroupAsync(Context.ConnectionId, groupName);
                return;
            }

            OnlineLobbySnapshot snapshot = DeserializeLobbySnapshot(snapshotJson);
            if (string.Equals(snapshot.HostClientId, clientId, StringComparison.OrdinalIgnoreCase))
            {
                LobbyRooms.TryRemove(roomCode, out _);
                await NotifyLobbyClosedClientsAsync(roomCode, groupName);
                await Groups.RemoveFromGroupAsync(Context.ConnectionId, groupName);
                return;
            }

            OnlineLobbySlotSnapshot? slot = snapshot.Slots.FirstOrDefault(slot =>
                string.Equals(slot.ClientId, clientId, StringComparison.OrdinalIgnoreCase));
            if (slot != null)
            {
                slot.IsAssigned = false;
                slot.IsConnected = false;
                slot.ClientId = string.Empty;
                slot.Name = string.Empty;
                slot.ColorIndex = null;
            }

            NormalizeLobbySlots(snapshot);
            snapshotJson = JsonSerializer.Serialize(snapshot, SerializerOptions);
            LobbyRooms[roomCode] = snapshotJson;
            await Clients.OthersInGroup(groupName).SendAsync("ReceiveLobbySnapshot", snapshotJson);
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, groupName);
        }

        public async Task LeaveSession(string sessionId, byte playerId)
        {
            sessionId = NormalizeSessionId(sessionId);
            sessionId = ResolveConnectedSessionId(sessionId);
            RemoveRunningGameIfHostedByThisConnection(sessionId);
            Connections.TryRemove(Context.ConnectionId, out _);
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, sessionId);

            if (!HasConnection(sessionId, playerId))
            {
                await Clients.OthersInGroup(sessionId).SendAsync("PlayerLeft", playerId);
            }
        }

        public async Task SendEnvelope(string sessionId, string envelopeJson)
        {
            sessionId = NormalizeSessionId(sessionId);
            sessionId = ResolveConnectedSessionId(sessionId);
            if (!Connections.TryGetValue(Context.ConnectionId, out ConnectionInfo? connection))
            {
                await Groups.RemoveFromGroupAsync(Context.ConnectionId, sessionId);
                return;
            }

            if (!string.Equals(connection.SessionId, sessionId, StringComparison.OrdinalIgnoreCase))
            {
                await Groups.RemoveFromGroupAsync(Context.ConnectionId, connection.SessionId);
                return;
            }

            if (!IsConnectionAuthorizedForRunningGame(sessionId, connection))
            {
                Connections.TryRemove(Context.ConnectionId, out _);
                await Groups.RemoveFromGroupAsync(Context.ConnectionId, connection.SessionId);
                Context.Abort();
                return;
            }

            MultiplayerEnvelope? envelope;
            try
            {
                envelope = JsonSerializer.Deserialize<MultiplayerEnvelope>(envelopeJson, SerializerOptions);
            }
            catch (JsonException)
            {
                return;
            }

            if (envelope == null)
            {
                return;
            }

            MultiplayerEnvelope authenticatedEnvelope = envelope with
            {
                SenderPlayerId = connection.PlayerId,
                PayloadJson = envelope.PayloadJson ?? "{}"
            };
            string authenticatedJson = JsonSerializer.Serialize(authenticatedEnvelope, SerializerOptions);
            await Clients.OthersInGroup(sessionId).SendAsync("ReceiveEnvelope", authenticatedJson);
        }

        public override async Task OnDisconnectedAsync(Exception? exception)
        {
            if (LobbyConnections.TryRemove(Context.ConnectionId, out LobbyConnectionInfo? lobbyInfo))
            {
                string groupName = GetLobbyGroup(lobbyInfo.RoomCode);
                await Groups.RemoveFromGroupAsync(Context.ConnectionId, groupName);
                if (LobbyRooms.TryGetValue(lobbyInfo.RoomCode, out string? snapshotJson))
                {
                    OnlineLobbySnapshot snapshot = DeserializeLobbySnapshot(snapshotJson);
                    if (string.Equals(snapshot.HostClientId, lobbyInfo.ClientId, StringComparison.OrdinalIgnoreCase))
                    {
                        LobbyRooms.TryRemove(lobbyInfo.RoomCode, out _);
                        await NotifyLobbyClosedClientsAsync(lobbyInfo.RoomCode, groupName);
                    }
                }
            }

            if (Connections.TryRemove(Context.ConnectionId, out ConnectionInfo? info))
            {
                RemoveRunningGameIfHostedByThisConnection(info.SessionId);
                await Groups.RemoveFromGroupAsync(Context.ConnectionId, info.SessionId);
                if (!HasConnection(info.SessionId, info.PlayerId))
                {
                    await Clients.OthersInGroup(info.SessionId).SendAsync("PlayerLeft", info.PlayerId);
                }
            }

            await base.OnDisconnectedAsync(exception);
        }

        private static bool HasConnection(string sessionId, byte playerId)
        {
            return Connections.Values.Any(connection =>
                connection.SessionId == sessionId && connection.PlayerId == playerId);
        }

        private static string ResolveConnectedSessionId(string sessionId)
        {
            if (!RunningGames.TryGetValue(sessionId, out RunningGameInfo? gameInfo))
            {
                return sessionId;
            }

            string publicJoinCode = NormalizeSessionId(gameInfo.PublicJoinCode);
            return string.Equals(sessionId, publicJoinCode, StringComparison.OrdinalIgnoreCase)
                ? gameInfo.SessionId
                : sessionId;
        }

        private static byte[] GetCurrentPlayers(string sessionId)
        {
            return [.. Connections.Values
                .Where(connection => connection.SessionId == sessionId)
                .Select(connection => connection.PlayerId)
                .Distinct()
                .OrderBy(static id => id)];
        }

        private static string NormalizeSessionId(string sessionId)
        {
            return string.IsNullOrWhiteSpace(sessionId) ? "default" : sessionId.Trim();
        }

        private static string NormalizeClientId(string clientId)
        {
            return clientId?.Trim() ?? string.Empty;
        }

        private static void ValidateSessionJoin(string sessionId, byte playerId, string clientId)
        {
            if (RunningGames.TryGetValue(sessionId, out RunningGameInfo? gameInfo))
            {
                OnlineRunningGameSnapshot snapshot = DeserializeRunningGameSnapshot(gameInfo.SnapshotJson);
                ReleaseDisconnectedRunningGameSlots(gameInfo, snapshot);
                if (playerId >= snapshot.Slots.Count)
                {
                    throw new HubException("That player is not part of this online game.");
                }

                OnlineLobbySlotSnapshot slot = snapshot.Slots[playerId];
                if (!slot.IsAssigned)
                {
                    throw new HubException("That player is not part of this online game.");
                }

                if (HasDuplicatePlayerConnection(sessionId, playerId, clientId))
                {
                    throw new HubException("That player slot is already connected by another client.");
                }

                bool playerCurrentlyConnected = Connections.Values.Any(connection =>
                    string.Equals(connection.SessionId, sessionId, StringComparison.OrdinalIgnoreCase)
                    && connection.PlayerId == playerId);

                if (slot.IsDeleted)
                {
                    if (string.IsNullOrWhiteSpace(slot.ClientId)
                        || !OnlineClientIdsCompatible(slot.ClientId, clientId))
                    {
                        throw new HubException("That player has been removed from this online game.");
                    }
                }
                else if (!playerCurrentlyConnected || string.IsNullOrWhiteSpace(slot.ClientId))
                {
                    if (string.IsNullOrWhiteSpace(clientId))
                    {
                        throw new HubException("A client ID is required to join this player slot.");
                    }

                    slot.ClientId = clientId;
                    slot.IsConnected = true;
                    snapshot.SessionId = gameInfo.SessionId;
                    string updatedSnapshotJson = JsonSerializer.Serialize(snapshot, SerializerOptions);
                    UpsertRunningGameAliases(gameInfo.SessionId, gameInfo.HostConnectionId, updatedSnapshotJson, pruneUnauthorizedConnections: false);
                }
                else if (!OnlineClientIdsCompatible(slot.ClientId, clientId))
                {
                    throw new HubException("This client is not assigned to that player slot.");
                }
            }
            else if (GetCurrentPlayers(sessionId).Length > 0
                && !Connections.Values.Any(connection =>
                    string.Equals(connection.SessionId, sessionId, StringComparison.OrdinalIgnoreCase)
                    && connection.PlayerId == playerId
                    && OnlineClientIdsCompatible(connection.ClientId, clientId)))
            {
                throw new HubException("No running game roster is available for that player slot.");
            }

            if (HasDuplicatePlayerConnection(sessionId, playerId, clientId))
            {
                throw new HubException("That player slot is already connected by another client.");
            }
        }

        private static bool HasDuplicatePlayerConnection(string sessionId, byte playerId, string clientId)
        {
            return Connections.Values.Any(connection =>
                string.Equals(connection.SessionId, sessionId, StringComparison.OrdinalIgnoreCase)
                && connection.PlayerId == playerId
                && !OnlineClientIdsCompatible(connection.ClientId, clientId));
        }

        private static bool IsConnectionAuthorizedForRunningGame(string sessionId, ConnectionInfo connection)
        {
            if (!RunningGames.TryGetValue(sessionId, out RunningGameInfo? gameInfo))
            {
                return true;
            }

            try
            {
                OnlineRunningGameSnapshot snapshot = DeserializeRunningGameSnapshot(gameInfo.SnapshotJson);
                return IsConnectionAuthorizedForSnapshot(snapshot, connection);
            }
            catch (HubException)
            {
                return false;
            }
        }

        private static bool IsConnectionAuthorizedForSnapshot(OnlineRunningGameSnapshot snapshot, ConnectionInfo connection)
        {
            if (connection.PlayerId >= snapshot.Slots.Count)
            {
                return false;
            }

            OnlineLobbySlotSnapshot slot = snapshot.Slots[connection.PlayerId];
            return slot.IsAssigned
                && !string.IsNullOrWhiteSpace(slot.ClientId)
                && OnlineClientIdsCompatible(slot.ClientId, connection.ClientId);
        }

        private static bool OnlineClientIdMatches(string candidateClientId, string queryClientId)
        {
            if (string.IsNullOrWhiteSpace(candidateClientId) || string.IsNullOrWhiteSpace(queryClientId))
            {
                return false;
            }

            string candidate = candidateClientId.Trim();
            string query = queryClientId.Trim();
            return string.Equals(candidate, query, StringComparison.OrdinalIgnoreCase)
                || candidate.StartsWith($"{query}:", StringComparison.OrdinalIgnoreCase);
        }

        private static bool OnlineClientIdsCompatible(string firstClientId, string secondClientId)
        {
            return OnlineClientIdMatches(firstClientId, secondClientId)
                || OnlineClientIdMatches(secondClientId, firstClientId);
        }

        private void EnsureLobbyCallerIsHost(string roomCode)
        {
            if (!LobbyConnections.TryGetValue(Context.ConnectionId, out LobbyConnectionInfo? lobbyInfo)
                || !string.Equals(lobbyInfo.RoomCode, roomCode, StringComparison.OrdinalIgnoreCase)
                || !LobbyRooms.TryGetValue(roomCode, out string? snapshotJson))
            {
                throw new HubException("Only the lobby host can perform this action.");
            }

            OnlineLobbySnapshot snapshot = DeserializeLobbySnapshot(snapshotJson);
            if (!OnlineClientIdsCompatible(snapshot.HostClientId, lobbyInfo.ClientId))
            {
                throw new HubException("Only the lobby host can perform this action.");
            }
        }

        private static bool IsAllowedGuestLobbySnapshotUpdate(
            OnlineLobbySnapshot oldSnapshot,
            OnlineLobbySnapshot newSnapshot,
            string clientId)
        {
            if (string.IsNullOrWhiteSpace(clientId)
                || !LobbySettingsMatch(oldSnapshot, newSnapshot)
                || oldSnapshot.Slots.Count != newSnapshot.Slots.Count)
            {
                return false;
            }

            int ownIndex = oldSnapshot.Slots.FindIndex(slot =>
                slot.IsAssigned
                && !slot.IsDeleted
                && OnlineClientIdsCompatible(slot.ClientId, clientId));
            if (ownIndex < 0)
            {
                return false;
            }

            for (int i = 0; i < oldSnapshot.Slots.Count; i++)
            {
                OnlineLobbySlotSnapshot oldSlot = oldSnapshot.Slots[i];
                OnlineLobbySlotSnapshot newSlot = newSnapshot.Slots[i];
                if (i == ownIndex)
                {
                    if (!oldSlot.IsAssigned
                        || !newSlot.IsAssigned
                        || oldSlot.IsDeleted != newSlot.IsDeleted
                        || !OnlineClientIdsCompatible(oldSlot.ClientId, newSlot.ClientId)
                        || !OnlineClientIdsCompatible(newSlot.ClientId, clientId))
                    {
                        return false;
                    }

                    continue;
                }

                if (!LobbySlotsMatchExactly(oldSlot, newSlot))
                {
                    return false;
                }
            }

            return true;
        }

        private static bool LobbySettingsMatch(OnlineLobbySnapshot oldSnapshot, OnlineLobbySnapshot newSnapshot)
        {
            return string.Equals(oldSnapshot.RoomCode, newSnapshot.RoomCode, StringComparison.OrdinalIgnoreCase)
                && OnlineClientIdsCompatible(oldSnapshot.HostClientId, newSnapshot.HostClientId)
                && oldSnapshot.RandomizePlayerOrder == newSnapshot.RandomizePlayerOrder
                && oldSnapshot.HardBankruptcy == newSnapshot.HardBankruptcy
                && oldSnapshot.JailPresent == newSnapshot.JailPresent
                && oldSnapshot.ForceAuctions == newSnapshot.ForceAuctions
                && oldSnapshot.StrictPresence == newSnapshot.StrictPresence
                && oldSnapshot.WinCondition == newSnapshot.WinCondition
                && oldSnapshot.StartingCapital == newSnapshot.StartingCapital
                && oldSnapshot.TravelCarryMoneyLimit == newSnapshot.TravelCarryMoneyLimit
                && oldSnapshot.TravelCarryCardLimit == newSnapshot.TravelCarryCardLimit
                && string.Equals(oldSnapshot.GameServerUrl, newSnapshot.GameServerUrl, StringComparison.OrdinalIgnoreCase);
        }

        private static bool LobbySlotsMatchExactly(OnlineLobbySlotSnapshot oldSlot, OnlineLobbySlotSnapshot newSlot)
        {
            return oldSlot.IsAssigned == newSlot.IsAssigned
                && oldSlot.IsConnected == newSlot.IsConnected
                && oldSlot.IsDeleted == newSlot.IsDeleted
                && string.Equals(oldSlot.ClientId, newSlot.ClientId, StringComparison.OrdinalIgnoreCase)
                && string.Equals(oldSlot.Name, newSlot.Name, StringComparison.Ordinal)
                && oldSlot.ColorIndex == newSlot.ColorIndex;
        }

        private static void EnsureRunningGameCodeAvailable(string code, string sessionId, string hostConnectionId)
        {
            code = NormalizeSessionId(code);
            sessionId = NormalizeSessionId(sessionId);
            if (LobbyRooms.TryGetValue(code, out string? existingLobbyJson))
            {
                OnlineLobbySnapshot existingLobby = DeserializeLobbySnapshot(existingLobbyJson);
                bool sameHostTransition = Connections.TryGetValue(hostConnectionId, out ConnectionInfo? hostConnection)
                    && OnlineClientIdsCompatible(existingLobby.HostClientId, hostConnection.ClientId);
                if (!sameHostTransition)
                {
                    throw new HubException("That online room code is already in use.");
                }
            }

            if (!TryGetLiveRunningGameInfo(code, out RunningGameInfo? existingInfo))
            {
                return;
            }

            RunningGameInfo liveInfo = existingInfo!;
            bool sameRunningGame = string.Equals(liveInfo.SessionId, sessionId, StringComparison.OrdinalIgnoreCase)
                && string.Equals(liveInfo.HostConnectionId, hostConnectionId, StringComparison.Ordinal);
            if (!sameRunningGame)
            {
                throw new HubException("That online room code is already in use.");
            }
        }

        private static void EnsureLobbyRoomCodeCanBeRegistered(string roomCode, string hostClientId)
        {
            roomCode = NormalizeSessionId(roomCode);
            hostClientId = NormalizeClientId(hostClientId);
            if (LobbyRooms.TryGetValue(roomCode, out string? existingSnapshotJson))
            {
                OnlineLobbySnapshot existingSnapshot = DeserializeLobbySnapshot(existingSnapshotJson);
                if (!OnlineClientIdsCompatible(existingSnapshot.HostClientId, hostClientId))
                {
                    throw new HubException("That online room code is already in use.");
                }
            }

            if (TryGetLiveRunningGameInfo(roomCode, out _))
            {
                throw new HubException("That online room code is already in use.");
            }
        }

        private static void EnsureNewLobbyRoomCodeAvailable(string oldRoomCode, string newRoomCode)
        {
            oldRoomCode = NormalizeSessionId(oldRoomCode);
            newRoomCode = NormalizeSessionId(newRoomCode);
            if (string.Equals(oldRoomCode, newRoomCode, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            if (LobbyRooms.ContainsKey(newRoomCode) || TryGetLiveRunningGameInfo(newRoomCode, out _))
            {
                throw new HubException("That online room code is already in use.");
            }
        }

        private static bool TryGetLiveRunningGameInfo(string code, out RunningGameInfo? gameInfo)
        {
            code = NormalizeSessionId(code);
            if (!RunningGames.TryGetValue(code, out gameInfo))
            {
                return false;
            }

            if (Connections.ContainsKey(gameInfo.HostConnectionId))
            {
                return true;
            }

            string sessionId = gameInfo.SessionId;
            foreach ((string key, RunningGameInfo existingInfo) in RunningGames.ToArray())
            {
                if (string.Equals(existingInfo.SessionId, sessionId, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(existingInfo.HostConnectionId, gameInfo.HostConnectionId, StringComparison.Ordinal))
                {
                    RunningGames.TryRemove(key, out _);
                }
            }

            gameInfo = null;
            return false;
        }

        private void ValidateRunningGameRegistration(string sessionId, OnlineRunningGameSnapshot snapshot)
        {
            if (!Connections.TryGetValue(Context.ConnectionId, out ConnectionInfo? connection)
                || !string.Equals(connection.SessionId, sessionId, StringComparison.OrdinalIgnoreCase))
            {
                throw new HubException("Only a connected session host can publish an online game.");
            }

            int hostPlayerId = snapshot.Slots.FindIndex(slot =>
                slot.IsAssigned
                && OnlineClientIdsCompatible(slot.ClientId, snapshot.HostClientId));
            if (hostPlayerId < 0
                || hostPlayerId != connection.PlayerId
                || !OnlineClientIdsCompatible(connection.ClientId, snapshot.HostClientId))
            {
                throw new HubException("Only the assigned host client can publish an online game.");
            }
        }

        private static string GetLobbyGroup(string roomCode)
        {
            return $"lobby:{NormalizeSessionId(roomCode)}";
        }

        private static void NormalizeLobbySlots(OnlineLobbySnapshot snapshot)
        {
            snapshot.Slots =
            [
                .. snapshot.Slots.Where(static slot => slot.IsAssigned),
                .. snapshot.Slots.Where(static slot => !slot.IsAssigned)
            ];
        }

        private static void NormalizeLobbySlotsForRunningGame(OnlineRunningGameSnapshot snapshot)
        {
            snapshot.Slots =
            [
                .. snapshot.Slots.Where(static slot => slot.IsAssigned),
                .. snapshot.Slots.Where(static slot => !slot.IsAssigned)
            ];
        }

        private static void ReleaseDisconnectedRunningGameSlots(
            RunningGameInfo gameInfo,
            OnlineRunningGameSnapshot snapshot)
        {
            bool changed = false;
            for (int playerId = 0; playerId < snapshot.Slots.Count; ++playerId)
            {
                OnlineLobbySlotSnapshot slot = snapshot.Slots[playerId];
                if (!slot.IsAssigned
                    || slot.IsDeleted
                    || string.IsNullOrWhiteSpace(slot.ClientId)
                    || Connections.Values.Any(connection =>
                        string.Equals(connection.SessionId, gameInfo.SessionId, StringComparison.OrdinalIgnoreCase)
                        && connection.PlayerId == playerId))
                {
                    continue;
                }

                slot.ClientId = string.Empty;
                slot.IsConnected = false;
                changed = true;
            }

            if (!changed)
            {
                return;
            }

            snapshot.SessionId = gameInfo.SessionId;
            snapshot.PublicJoinCode = gameInfo.PublicJoinCode;
            string updatedSnapshotJson = JsonSerializer.Serialize(snapshot, SerializerOptions);
            UpsertRunningGameAliases(
                gameInfo.SessionId,
                gameInfo.HostConnectionId,
                updatedSnapshotJson,
                pruneUnauthorizedConnections: false);
        }

        private void RemoveRunningGameIfHostedByThisConnection(string sessionId)
        {
            sessionId = NormalizeSessionId(sessionId);
            foreach ((string key, RunningGameInfo gameInfo) in RunningGames.ToArray())
            {
                if (string.Equals(gameInfo.SessionId, sessionId, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(gameInfo.HostConnectionId, Context.ConnectionId, StringComparison.Ordinal))
                {
                    RunningGames.TryRemove(key, out _);
                }
            }
        }

        private static IReadOnlyList<string> UpsertRunningGameAliases(
            string sessionId,
            string hostConnectionId,
            string snapshotJson,
            string? activeAliasSessionId = null,
            string? publicJoinCode = null,
            bool pruneUnauthorizedConnections = true)
        {
            publicJoinCode = NormalizeSessionId(publicJoinCode ?? GetCurrentPublicJoinCode(sessionId));
            RunningGameInfo updatedInfo = new(sessionId, hostConnectionId, snapshotJson, publicJoinCode);
            bool updatedExisting = false;
            foreach ((string key, RunningGameInfo existingInfo) in RunningGames.ToArray())
            {
                if (string.Equals(existingInfo.SessionId, sessionId, StringComparison.OrdinalIgnoreCase))
                {
                    if (!string.IsNullOrWhiteSpace(activeAliasSessionId)
                        && !string.Equals(key, sessionId, StringComparison.OrdinalIgnoreCase)
                        && !string.Equals(key, activeAliasSessionId, StringComparison.OrdinalIgnoreCase))
                    {
                        RunningGames.TryRemove(key, out _);
                        continue;
                    }

                    RunningGames[key] = updatedInfo;
                    updatedExisting = true;
                }
            }

            if (!updatedExisting || !RunningGames.ContainsKey(sessionId))
            {
                RunningGames[sessionId] = updatedInfo;
            }

            if (!pruneUnauthorizedConnections)
            {
                return [];
            }

            try
            {
                OnlineRunningGameSnapshot snapshot = DeserializeRunningGameSnapshot(snapshotJson);
                return PruneUnauthorizedRunningGameConnections(sessionId, snapshot);
            }
            catch (HubException)
            {
                return [];
            }
        }

        private static string GetCurrentPublicJoinCode(string sessionId)
        {
            foreach (RunningGameInfo info in RunningGames.Values)
            {
                if (string.Equals(info.SessionId, sessionId, StringComparison.OrdinalIgnoreCase)
                    && !string.IsNullOrWhiteSpace(info.PublicJoinCode))
                {
                    return info.PublicJoinCode;
                }
            }

            return sessionId;
        }

        private async Task RemoveRunningGameConnectionsFromGroupAsync(string sessionId, IReadOnlyList<string> connectionIds)
        {
            foreach (string connectionId in connectionIds.Distinct(StringComparer.Ordinal))
            {
                await Groups.RemoveFromGroupAsync(connectionId, sessionId);
            }
        }

        private static IReadOnlyList<string> PruneUnauthorizedRunningGameConnections(string sessionId, OnlineRunningGameSnapshot snapshot)
        {
            List<string> removedConnectionIds = [];
            foreach ((string connectionId, ConnectionInfo connection) in Connections.ToArray())
            {
                if (!string.Equals(connection.SessionId, sessionId, StringComparison.OrdinalIgnoreCase)
                    || IsConnectionAuthorizedForSnapshot(snapshot, connection))
                {
                    continue;
                }

                if (Connections.TryRemove(connectionId, out _))
                {
                    removedConnectionIds.Add(connectionId);
                }
            }

            return removedConnectionIds;
        }

        private async Task NotifyKickedLobbyClientsAsync(string roomCode, string oldSnapshotJson, string newSnapshotJson)
        {
            OnlineLobbySnapshot oldSnapshot = DeserializeLobbySnapshot(oldSnapshotJson);
            OnlineLobbySnapshot newSnapshot = DeserializeLobbySnapshot(newSnapshotJson);
            HashSet<string> remainingClientIds = [.. newSnapshot.Slots
                .Where(static slot => slot.IsAssigned && !string.IsNullOrWhiteSpace(slot.ClientId))
                .Select(static slot => slot.ClientId)];

            List<string> removedClientIds = [.. oldSnapshot.Slots
                .Where(static slot => slot.IsAssigned && !string.IsNullOrWhiteSpace(slot.ClientId))
                .Select(static slot => slot.ClientId)
                .Where(clientId => !remainingClientIds.Contains(clientId))];

            if (removedClientIds.Count == 0)
            {
                return;
            }

            foreach ((string connectionId, LobbyConnectionInfo lobbyInfo) in LobbyConnections)
            {
                if (!string.Equals(lobbyInfo.RoomCode, roomCode, StringComparison.OrdinalIgnoreCase)
                    || !removedClientIds.Contains(lobbyInfo.ClientId))
                {
                    continue;
                }

                await Clients.Client(connectionId).SendAsync("LobbyKicked");
                await Groups.RemoveFromGroupAsync(connectionId, GetLobbyGroup(roomCode));
                LobbyConnections.TryRemove(connectionId, out _);
            }
        }

        private async Task NotifyLobbyClosedClientsAsync(string roomCode, string groupName)
        {
            List<string> notifiedConnectionIds = [.. LobbyConnections
                .Where(connection =>
                    string.Equals(connection.Value.RoomCode, roomCode, StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(connection.Key, Context.ConnectionId, StringComparison.OrdinalIgnoreCase))
                .Select(static connection => connection.Key)];

            foreach (string connectionId in notifiedConnectionIds)
            {
                await Clients.Client(connectionId).SendAsync("LobbyClosed");
                await Groups.RemoveFromGroupAsync(connectionId, groupName);
                LobbyConnections.TryRemove(connectionId, out _);
            }

            // Keep a group fallback for any connection that joined before tracking metadata was updated.
            await Clients.OthersInGroup(groupName).SendAsync("LobbyClosed");
        }

        private static OnlineLobbySnapshot DeserializeLobbySnapshot(string snapshotJson)
        {
            try
            {
                return JsonSerializer.Deserialize<OnlineLobbySnapshot>(snapshotJson, SerializerOptions)
                    ?? throw new HubException("Invalid lobby snapshot.");
            }
            catch (JsonException)
            {
                throw new HubException("Invalid lobby snapshot.");
            }
            catch (NotSupportedException)
            {
                throw new HubException("Invalid lobby snapshot.");
            }
        }

        private static OnlineRunningGameSnapshot DeserializeRunningGameSnapshot(string snapshotJson)
        {
            try
            {
                return JsonSerializer.Deserialize<OnlineRunningGameSnapshot>(snapshotJson, SerializerOptions)
                    ?? throw new HubException("Invalid running game snapshot.");
            }
            catch (JsonException)
            {
                throw new HubException("Invalid running game snapshot.");
            }
            catch (NotSupportedException)
            {
                throw new HubException("Invalid running game snapshot.");
            }
        }
    }
}
