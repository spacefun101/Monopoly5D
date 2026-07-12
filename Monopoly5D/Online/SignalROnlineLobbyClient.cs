using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;

namespace Monopoly5D
{
    internal sealed class SignalROnlineLobbyClient : IAsyncDisposable
    {
        private static readonly JsonSerializerOptions SerializerOptions = new()
        {
            PropertyNameCaseInsensitive = true
        };

        private readonly string _serverUrl;
        private readonly string _clientId;
        private HubConnection? _connection;
        private static readonly TimeSpan DisconnectTimeout = TimeSpan.FromSeconds(2);
        private const int RoomCodePublishRetryCount = 8;
        private const string RoomCodeCollisionMessage = "That online room code is already in use.";

        private SignalROnlineLobbyClient(string serverUrl, string roomCode, string clientId)
        {
            _serverUrl = MultiplayerServerUrl.NormalizeOrDefault(serverUrl);
            RoomCode = roomCode;
            _clientId = clientId;
        }

        public string RoomCode { get; private set; }

        public string ServerUrl => _serverUrl;

        public event Action<OnlineLobbySnapshot>? SnapshotReceived;
        public event Action<OnlineLobbySnapshot>? GameStarted;
        public event Action? Kicked;
        public event Action? LobbyClosed;

        public static async Task<SignalROnlineLobbyClient> StartHostAsync(
            string serverUrl,
            OnlineLobbySnapshot snapshot,
            string clientId,
            CancellationToken cancellationToken = default)
        {
            SignalROnlineLobbyClient client = new(serverUrl, snapshot.RoomCode, clientId);
            try
            {
                await client.StartConnectionAsync(cancellationToken).ConfigureAwait(false);
                HashSet<string> attemptedCodes = [snapshot.RoomCode];
                for (int attempt = 0; ; attempt++)
                {
                    try
                    {
                        await client.Connection.InvokeAsync(
                            "RegisterLobbyRoom",
                            snapshot.RoomCode,
                            clientId,
                            SerializeSnapshot(snapshot),
                            cancellationToken).ConfigureAwait(false);
                        client.RoomCode = snapshot.RoomCode;
                        break;
                    }
                    catch (HubException ex) when (IsRoomCodeCollision(ex) && attempt < RoomCodePublishRetryCount)
                    {
                        snapshot.RoomCode = GenerateRetryRoomCode(attemptedCodes);
                    }
                }

                return client;
            }
            catch
            {
                await client.DisposeAsync().ConfigureAwait(false);
                throw;
            }
        }

        public static async Task<(SignalROnlineLobbyClient Client, OnlineLobbySnapshot Snapshot)> JoinAsync(
            string serverUrl,
            string roomCode,
            string clientId,
            CancellationToken cancellationToken = default)
        {
            SignalROnlineLobbyClient client = new(serverUrl, roomCode, clientId);
            try
            {
                await client.StartConnectionAsync(cancellationToken).ConfigureAwait(false);
                string snapshotJson = await client.Connection.InvokeAsync<string>(
                    "JoinLobbyRoom",
                    roomCode,
                    clientId,
                    cancellationToken).ConfigureAwait(false);
                return (client, DeserializeSnapshot(snapshotJson));
            }
            catch
            {
                await client.DisposeAsync().ConfigureAwait(false);
                throw;
            }
        }

        public static async Task<IReadOnlyList<OnlineRunningGameSnapshot>> GetRunningGamesForClientAsync(
            string serverUrl,
            string clientId,
            CancellationToken cancellationToken = default)
        {
            string hubUrl = MultiplayerServerUrl.ToHubUrl(serverUrl);
            HubConnection connection = new HubConnectionBuilder()
                .WithUrl(hubUrl)
                .Build();
            try
            {
                await connection.StartAsync(cancellationToken).ConfigureAwait(false);
                string json = await connection.InvokeAsync<string>(
                    "GetRunningGamesForClient",
                    clientId,
                    cancellationToken).ConfigureAwait(false);
                return JsonSerializer.Deserialize<List<OnlineRunningGameSnapshot>>(json, SerializerOptions) ?? [];
            }
            finally
            {
                try
                {
                    using CancellationTokenSource stopCts = new(DisconnectTimeout);
                    await connection.StopAsync(stopCts.Token).ConfigureAwait(false);
                }
                catch
                {
                    // This is a short-lived query connection; cleanup is best-effort.
                }

                try
                {
                    await connection.DisposeAsync().AsTask().WaitAsync(DisconnectTimeout).ConfigureAwait(false);
                }
                catch
                {
                    // Ignore late disposal failures during a menu query.
                }
            }
        }

        public static async Task<OnlineRunningGameSnapshot> GetRunningGameAsync(
            string serverUrl,
            string sessionId,
            CancellationToken cancellationToken = default)
        {
            string hubUrl = MultiplayerServerUrl.ToHubUrl(serverUrl);
            HubConnection connection = new HubConnectionBuilder()
                .WithUrl(hubUrl)
                .Build();
            try
            {
                await connection.StartAsync(cancellationToken).ConfigureAwait(false);
                string json = await connection.InvokeAsync<string>(
                    "GetRunningGame",
                    sessionId,
                    cancellationToken).ConfigureAwait(false);
                return JsonSerializer.Deserialize<OnlineRunningGameSnapshot>(json, SerializerOptions)
                    ?? throw new InvalidOperationException("Invalid running game snapshot.");
            }
            finally
            {
                try
                {
                    using CancellationTokenSource stopCts = new(DisconnectTimeout);
                    await connection.StopAsync(stopCts.Token).ConfigureAwait(false);
                }
                catch
                {
                    // This is a short-lived query connection; cleanup is best-effort.
                }

                try
                {
                    await connection.DisposeAsync().AsTask().WaitAsync(DisconnectTimeout).ConfigureAwait(false);
                }
                catch
                {
                    // Ignore late disposal failures during a menu query.
                }
            }
        }

        public Task PublishSnapshotAsync(OnlineLobbySnapshot snapshot, CancellationToken cancellationToken = default)
        {
            RoomCode = snapshot.RoomCode;
            return Connection.InvokeAsync(
                "UpdateLobbySnapshot",
                snapshot.RoomCode,
                _clientId,
                SerializeSnapshot(snapshot),
                cancellationToken);
        }

        public async Task ChangeRoomCodeAsync(OnlineLobbySnapshot snapshot, string oldRoomCode, CancellationToken cancellationToken = default)
        {
            HashSet<string> attemptedCodes = [oldRoomCode, snapshot.RoomCode];
            for (int attempt = 0; ; attempt++)
            {
                try
                {
                    await Connection.InvokeAsync(
                        "ChangeLobbyRoomCode",
                        oldRoomCode,
                        snapshot.RoomCode,
                        SerializeSnapshot(snapshot),
                        cancellationToken).ConfigureAwait(false);
                    RoomCode = snapshot.RoomCode;
                    break;
                }
                catch (HubException ex) when (IsRoomCodeCollision(ex) && attempt < RoomCodePublishRetryCount)
                {
                    snapshot.RoomCode = GenerateRetryRoomCode(attemptedCodes);
                }
            }
        }

        public Task StartGameAsync(OnlineLobbySnapshot snapshot, CancellationToken cancellationToken = default)
        {
            return Connection.InvokeAsync(
                "StartLobbyGame",
                snapshot.RoomCode,
                SerializeSnapshot(snapshot),
                cancellationToken);
        }

        public Task LeaveLobbyAsync(OnlineLobbySnapshot snapshot, CancellationToken cancellationToken = default)
        {
            return Connection.InvokeAsync(
                "LeaveLobbyRoom",
                snapshot.RoomCode,
                _clientId,
                cancellationToken);
        }

        public async ValueTask DisposeAsync()
        {
            HubConnection? connection = _connection;
            _connection = null;
            if (connection == null)
            {
                return;
            }

            try
            {
                using CancellationTokenSource stopCts = new(DisconnectTimeout);
                await connection.StopAsync(stopCts.Token).ConfigureAwait(false);
            }
            catch
            {
                // Shutdown is best-effort; a stale lobby server must not keep the app process alive.
            }

            try
            {
                await connection.DisposeAsync().AsTask().WaitAsync(DisconnectTimeout).ConfigureAwait(false);
            }
            catch
            {
                // Ignore late transport cleanup failures during application shutdown.
            }
        }

        private HubConnection Connection => _connection ?? throw new InvalidOperationException("Lobby connection has not started.");

        private async Task StartConnectionAsync(CancellationToken cancellationToken)
        {
            string hubUrl = MultiplayerServerUrl.ToHubUrl(_serverUrl);
            HubConnection connection = new HubConnectionBuilder()
                .WithUrl(hubUrl)
                .WithAutomaticReconnect()
                .Build();

            connection.On<string>("ReceiveLobbySnapshot", async snapshotJson =>
            {
                OnlineLobbySnapshot snapshot = DeserializeSnapshot(snapshotJson);
                if (!string.Equals(snapshot.RoomCode, RoomCode, StringComparison.OrdinalIgnoreCase))
                {
                    RoomCode = snapshot.RoomCode;
                    await RejoinRenamedRoomAsync(snapshot.RoomCode).ConfigureAwait(false);
                }

                SnapshotReceived?.Invoke(snapshot);
            });
            connection.On<string>("LobbyGameStarted", snapshotJson =>
            {
                GameStarted?.Invoke(DeserializeSnapshot(snapshotJson));
            });
            connection.On("LobbyKicked", () => Kicked?.Invoke());
            connection.On("LobbyClosed", () => LobbyClosed?.Invoke());

            _connection = connection;
            await connection.StartAsync(cancellationToken).ConfigureAwait(false);
        }

        private async Task RejoinRenamedRoomAsync(string roomCode)
        {
            try
            {
                await Connection.InvokeAsync<string>("JoinLobbyRoom", roomCode, _clientId).ConfigureAwait(false);
            }
            catch
            {
                // A room rename is a convenience feature; the next explicit lobby action can recover if this fails.
            }
        }

        private static string SerializeSnapshot(OnlineLobbySnapshot snapshot)
        {
            return JsonSerializer.Serialize(snapshot, SerializerOptions);
        }

        private static OnlineLobbySnapshot DeserializeSnapshot(string snapshotJson)
        {
            return JsonSerializer.Deserialize<OnlineLobbySnapshot>(snapshotJson, SerializerOptions)
                ?? throw new InvalidOperationException("Invalid lobby snapshot.");
        }

        private static bool IsRoomCodeCollision(Exception exception)
        {
            return exception.Message.Contains(RoomCodeCollisionMessage, StringComparison.OrdinalIgnoreCase);
        }

        private static string GenerateRetryRoomCode(HashSet<string> attemptedCodes)
        {
            for (int attempt = 0; attempt < 128; attempt++)
            {
                string roomCode = OnlineLobbyService.GenerateUnusedRoomCode();
                if (attemptedCodes.Add(roomCode))
                {
                    return roomCode;
                }
            }

            throw new InvalidOperationException("Unable to generate an unused online room code.");
        }
    }
}
