using System;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.SignalR.Client;

namespace Monopoly5D
{
    internal sealed class SignalRMultiplayerTransport : IMultiplayerTransport
    {
        private static readonly JsonSerializerOptions SerializerOptions = new()
        {
            PropertyNameCaseInsensitive = true
        };

        private readonly string _serverUrl;
        private readonly string _sessionId;
        private readonly string _playerName;
        private readonly string _clientId;
        private readonly bool _autoAssignPlayerId;
        private byte _localPlayerId;
        private HubConnection? _connection;
        private bool _stopping;
        private bool _connectionLostNotified;
        private static readonly TimeSpan DisconnectTimeout = TimeSpan.FromSeconds(2);
        private const long ClientBufferBytes = 64L * 1024L * 1024L;

        public SignalRMultiplayerTransport(string serverUrl, string sessionId, byte localPlayerId, string playerName, string clientId = "")
        {
            _serverUrl = string.IsNullOrWhiteSpace(serverUrl) ? "http://127.0.0.1:5055" : serverUrl.Trim();
            _sessionId = string.IsNullOrWhiteSpace(sessionId) ? "default" : sessionId.Trim();
            _localPlayerId = localPlayerId;
            _playerName = string.IsNullOrWhiteSpace(playerName) ? $"Player{localPlayerId + 1}" : playerName.Trim();
            _clientId = clientId?.Trim() ?? string.Empty;
        }

        public SignalRMultiplayerTransport(string serverUrl, string sessionId, string playerName, string clientId = "")
        {
            _serverUrl = string.IsNullOrWhiteSpace(serverUrl) ? "http://127.0.0.1:5055" : serverUrl.Trim();
            _sessionId = string.IsNullOrWhiteSpace(sessionId) ? "default" : sessionId.Trim();
            _localPlayerId = byte.MaxValue;
            _playerName = string.IsNullOrWhiteSpace(playerName) ? "Guest" : playerName.Trim();
            _clientId = clientId?.Trim() ?? string.Empty;
            _autoAssignPlayerId = true;
        }

        public byte LocalPlayerId => _localPlayerId;

        public event Action<MultiplayerEnvelope>? MessageReceived;
        public event Action<byte>? PlayerJoined;
        public event Action<byte>? PlayerLeft;
        public event Action<string>? ConnectionLost;

        public async Task StartAsync(CancellationToken cancellationToken = default)
        {
            if (_connection != null)
            {
                return;
            }

            _stopping = false;
            _connectionLostNotified = false;
            string hubUrl = $"{_serverUrl.TrimEnd('/')}/multiplayer";
            HubConnection connection = new HubConnectionBuilder()
                .WithUrl(hubUrl, options =>
                {
                    options.ApplicationMaxBufferSize = ClientBufferBytes;
                    options.TransportMaxBufferSize = ClientBufferBytes;
                })
                .WithAutomaticReconnect()
                .Build();

            connection.On<string>("ReceiveEnvelope", HandleEnvelopeReceived);
            connection.On<byte[]>("SessionRoster", HandleSessionRosterReceived);
            connection.On<byte>("PlayerJoined", playerId => PlayerJoined?.Invoke(playerId));
            connection.On<byte>("PlayerLeft", playerId => PlayerLeft?.Invoke(playerId));
            connection.Reconnecting += exception =>
            {
                NotifyConnectionLost(exception);
                return Task.CompletedTask;
            };
            connection.Closed += exception =>
            {
                NotifyConnectionLost(exception);
                return Task.CompletedTask;
            };
            connection.Reconnected += async _ =>
            {
                _connectionLostNotified = false;
                if (_localPlayerId != byte.MaxValue)
                {
                    await connection.InvokeAsync("JoinSession", _sessionId, _localPlayerId, _playerName, _clientId);
                }
            };

            _connection = connection;
            await connection.StartAsync(cancellationToken);
            if (_autoAssignPlayerId)
            {
                _localPlayerId = await connection.InvokeAsync<byte>("JoinSessionAuto", _sessionId, _playerName, _clientId, cancellationToken);
            }
            else
            {
                await connection.InvokeAsync("JoinSession", _sessionId, _localPlayerId, _playerName, _clientId, cancellationToken);
            }
        }

        public async Task StopAsync(CancellationToken cancellationToken = default)
        {
            HubConnection? connection = _connection;
            if (connection == null)
            {
                return;
            }

            _stopping = true;
            if (connection.State == HubConnectionState.Connected && _localPlayerId != byte.MaxValue)
            {
                await connection.InvokeAsync("LeaveSession", _sessionId, _localPlayerId, cancellationToken).ConfigureAwait(false);
            }

            await connection.StopAsync(cancellationToken).ConfigureAwait(false);
        }

        public async Task SendAsync(MultiplayerEnvelope envelope, CancellationToken cancellationToken = default)
        {
            HubConnection? connection = _connection;
            if (connection == null || connection.State != HubConnectionState.Connected)
            {
                NotifyConnectionLost("The multiplayer host connection was lost.");
                return;
            }

            string json = JsonSerializer.Serialize(envelope, SerializerOptions);
            try
            {
                await connection.InvokeAsync("SendEnvelope", _sessionId, json, cancellationToken);
            }
            catch (Exception exception) when (!_stopping)
            {
                NotifyConnectionLost(exception);
            }
        }

        public Task RequestSnapshotAsync(CancellationToken cancellationToken = default)
        {
            return SendAsync(
                new MultiplayerEnvelope(MultiplayerPayloadKind.SnapshotRequest, _localPlayerId, "{}"),
                cancellationToken);
        }

        public async Task RegisterRunningGameAsync(OnlineRunningGameSnapshot snapshot, CancellationToken cancellationToken = default)
        {
            HubConnection? connection = _connection;
            if (connection == null || connection.State != HubConnectionState.Connected)
            {
                NotifyConnectionLost("The multiplayer host connection was lost.");
                return;
            }

            string json = JsonSerializer.Serialize(snapshot, SerializerOptions);
            await connection.InvokeAsync("RegisterRunningGame", _sessionId, json, cancellationToken).ConfigureAwait(false);
        }

        public async Task RegisterRunningGameAliasAsync(
            string joinCode,
            OnlineRunningGameSnapshot snapshot,
            CancellationToken cancellationToken = default)
        {
            HubConnection? connection = _connection;
            if (connection == null || connection.State != HubConnectionState.Connected)
            {
                NotifyConnectionLost("The multiplayer host connection was lost.");
                return;
            }

            string json = JsonSerializer.Serialize(snapshot, SerializerOptions);
            await connection.InvokeAsync("RegisterRunningGameAlias", _sessionId, joinCode, json, cancellationToken).ConfigureAwait(false);
        }

        public async ValueTask DisposeAsync()
        {
            HubConnection? connection = _connection;
            _connection = null;
            _stopping = true;
            if (connection == null)
            {
                return;
            }

            try
            {
                using CancellationTokenSource stopCts = new(DisconnectTimeout);
                await StopConnectionAsync(connection, stopCts.Token).ConfigureAwait(false);
            }
            catch
            {
                // Shutdown should be best-effort so stale SignalR state does not keep the app alive.
            }
            finally
            {
                try
                {
                    await connection.DisposeAsync().AsTask().WaitAsync(DisconnectTimeout).ConfigureAwait(false);
                }
                catch
                {
                    // Ignore late transport cleanup failures during application shutdown.
                }
            }
        }

        private void HandleEnvelopeReceived(string envelopeJson)
        {
            MultiplayerEnvelope? envelope;
            try
            {
                envelope = JsonSerializer.Deserialize<MultiplayerEnvelope>(envelopeJson, SerializerOptions);
            }
            catch (JsonException)
            {
                return;
            }
            catch (NotSupportedException)
            {
                return;
            }

            if (envelope == null || envelope.SenderPlayerId == _localPlayerId)
            {
                return;
            }

            MessageReceived?.Invoke(envelope);
        }

        private void HandleSessionRosterReceived(byte[] playerIds)
        {
            foreach (byte playerId in playerIds)
            {
                if (playerId != _localPlayerId)
                {
                    PlayerJoined?.Invoke(playerId);
                }
            }
        }

        private void NotifyConnectionLost(Exception? exception)
        {
            NotifyConnectionLost("The multiplayer host connection was lost.");
        }

        private void NotifyConnectionLost(string message)
        {
            if (_stopping || _connectionLostNotified)
            {
                return;
            }

            _connectionLostNotified = true;
            ConnectionLost?.Invoke(message);
        }

        private async Task StopConnectionAsync(HubConnection connection, CancellationToken cancellationToken = default)
        {
            _stopping = true;
            if (connection.State == HubConnectionState.Connected && _localPlayerId != byte.MaxValue)
            {
                await connection.InvokeAsync("LeaveSession", _sessionId, _localPlayerId, cancellationToken).ConfigureAwait(false);
            }

            await connection.StopAsync(cancellationToken).ConfigureAwait(false);
        }
    }
}
