using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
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

        private SignalROnlineLobbyClient(string serverUrl, string roomCode, string clientId)
        {
            _serverUrl = string.IsNullOrWhiteSpace(serverUrl) ? "http://127.0.0.1:5055" : serverUrl.Trim();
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
            await client.StartConnectionAsync(cancellationToken).ConfigureAwait(false);
            await client.Connection.InvokeAsync(
                "RegisterLobbyRoom",
                snapshot.RoomCode,
                clientId,
                SerializeSnapshot(snapshot),
                cancellationToken).ConfigureAwait(false);
            return client;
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
            string hubUrl = $"{(string.IsNullOrWhiteSpace(serverUrl) ? "http://127.0.0.1:5055" : serverUrl.Trim()).TrimEnd('/')}/multiplayer";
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
            string hubUrl = $"{(string.IsNullOrWhiteSpace(serverUrl) ? "http://127.0.0.1:5055" : serverUrl.Trim()).TrimEnd('/')}/multiplayer";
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
            await Connection.InvokeAsync(
                "ChangeLobbyRoomCode",
                oldRoomCode,
                snapshot.RoomCode,
                SerializeSnapshot(snapshot),
                cancellationToken).ConfigureAwait(false);
            RoomCode = snapshot.RoomCode;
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
            string hubUrl = $"{_serverUrl.TrimEnd('/')}/multiplayer";
            HubConnection connection = new HubConnectionBuilder()
                .WithUrl(hubUrl)
                .WithAutomaticReconnect()
                .Build();

            connection.On<string>("ReceiveLobbySnapshot", snapshotJson =>
            {
                OnlineLobbySnapshot snapshot = DeserializeSnapshot(snapshotJson);
                if (!string.Equals(snapshot.RoomCode, RoomCode, StringComparison.OrdinalIgnoreCase))
                {
                    RoomCode = snapshot.RoomCode;
                    _ = RejoinRenamedRoomAsync(snapshot.RoomCode);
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
    }
}
