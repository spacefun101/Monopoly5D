using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using Monopoly5D.Trading;

namespace Monopoly5D
{
    internal sealed class MultiplayerSessionCoordinator : IAsyncDisposable
    {
        private const int SnapshotThrottleMilliseconds = 110;
        private const int SnapshotMaximumCoalesceMilliseconds = 220;
        private const int CursorThrottleMilliseconds = 33;
        private const int SnapshotDeferralRetryMilliseconds = 25;
        private const int GuestSnapshotCoalesceMilliseconds = 16;
        private const int SnapshotCompressionThresholdCharacters = 64 * 1024;
        private const int HeartbeatIntervalMilliseconds = 2000;
        private static readonly TimeSpan HostHeartbeatTimeout = TimeSpan.FromSeconds(20);

        private static readonly JsonSerializerOptions SerializerOptions = new()
        {
            PropertyNameCaseInsensitive = true
        };

        private readonly GameSession _session;
        private readonly IMultiplayerTransport _transport;
        private readonly SignalRMultiplayerServer? _server;
        private readonly object _snapshotSync = new();
        private readonly SemaphoreSlim _snapshotBroadcastSemaphore = new(1, 1);
        private CancellationTokenSource? _snapshotThrottleCts;
        private CancellationTokenSource? _guestSnapshotPreparationCts;
        private CancellationTokenSource? _heartbeatCts;
        private DateTime _snapshotThrottleStartedUtc = DateTime.MinValue;
        private bool _snapshotBroadcastPending;
        private long _snapshotVersion;
        private long _lastAppliedSnapshotVersion;
        private long _commandSequence;
        private DateTime _lastCursorSentUtc = DateTime.MinValue;
        private MultiplayerSnapshotMessage? _queuedGuestSnapshot;
        private PreparedMultiplayerSnapshot? _deferredSnapshot;
        private DispatcherTimer? _deferredSnapshotTimer;
        private DateTime _lastHostHeartbeatUtc = DateTime.MinValue;
        private bool _hostDisconnectRaised;
        private bool _disposed;
        private bool _suppressSnapshotScheduling;

        private sealed record PreparedMultiplayerSnapshot(long Version, object Snapshot);

        private MultiplayerSessionCoordinator(
            GameSession session,
            IMultiplayerTransport transport,
            SignalRMultiplayerServer? server)
        {
            _session = session;
            _transport = transport;
            _server = server;
        }

        public static async Task<MultiplayerSessionCoordinator> StartSignalRHostAsync(
            GameSession session,
            string serverUrl,
            string sessionId,
            byte localPlayerId,
            string playerName,
            string clientId,
            CancellationToken cancellationToken = default)
        {
            session.ConfigureMultiplayerHost(localPlayerId);
            SignalRMultiplayerServer? server = null;
            SignalRMultiplayerTransport? transport = null;
            MultiplayerSessionCoordinator? coordinator = null;
            bool completed = false;
            try
            {
                server = await SignalRMultiplayerServer.StartAsync(serverUrl, cancellationToken);
                transport = new SignalRMultiplayerTransport(server.Url, sessionId, localPlayerId, playerName, clientId);
                coordinator = new MultiplayerSessionCoordinator(session, transport, server);
                server = null;
                transport = null;
                await coordinator.StartAsync(requestInitialSnapshot: false, cancellationToken);
                await coordinator.BroadcastSnapshotAsync(cancellationToken);
                completed = true;
                return coordinator;
            }
            finally
            {
                if (!completed && coordinator != null)
                {
                    await coordinator.DisposeAsync();
                }

                if (transport != null)
                {
                    await transport.DisposeAsync();
                }

                if (server != null)
                {
                    await server.DisposeAsync();
                }
            }
        }

        public static async Task<MultiplayerSessionCoordinator> StartSignalRGuestAsync(
            GameSession session,
            string serverUrl,
            string sessionId,
            byte localPlayerId,
            string playerName,
            string clientId,
            byte hostPlayerId = 0,
            CancellationToken cancellationToken = default)
        {
            session.ConfigureMultiplayerGuest(localPlayerId, hostPlayerId);
            SignalRMultiplayerTransport? transport = new(serverUrl, sessionId, localPlayerId, playerName, clientId);
            MultiplayerSessionCoordinator? coordinator = null;
            bool completed = false;
            try
            {
                coordinator = new MultiplayerSessionCoordinator(session, transport, server: null);
                transport = null;
                await coordinator.StartAsync(requestInitialSnapshot: true, cancellationToken);
                completed = true;
                return coordinator;
            }
            finally
            {
                if (!completed && coordinator != null)
                {
                    await coordinator.DisposeAsync();
                }

                if (transport != null)
                {
                    await transport.DisposeAsync();
                }
            }
        }

        public static async Task<MultiplayerSessionCoordinator> StartSignalRAutoGuestAsync(
            GameSession session,
            string serverUrl,
            string sessionId,
            string playerName,
            string clientId = "",
            CancellationToken cancellationToken = default)
        {
            SignalRMultiplayerTransport? transport = new(serverUrl, sessionId, playerName, clientId);
            MultiplayerSessionCoordinator? coordinator = null;
            bool completed = false;
            try
            {
                await transport.StartAsync(cancellationToken);
                session.ConfigureMultiplayerGuest(transport.LocalPlayerId);
                coordinator = new MultiplayerSessionCoordinator(session, transport, server: null);
                transport = null;
                await coordinator.StartAsync(requestInitialSnapshot: true, cancellationToken);
                completed = true;
                return coordinator;
            }
            finally
            {
                if (!completed && coordinator != null)
                {
                    await coordinator.DisposeAsync();
                }

                if (transport != null)
                {
                    await transport.DisposeAsync();
                }
            }
        }

        public async ValueTask DisposeAsync()
        {
            if (_disposed)
            {
                return;
            }

            bool notifyGuests = _session.Multiplayer.IsHost;
            _disposed = true;
            Unsubscribe();

            lock (_snapshotSync)
            {
                _snapshotThrottleCts?.Cancel();
                _snapshotThrottleCts?.Dispose();
                _snapshotThrottleCts = null;
                _snapshotThrottleStartedUtc = DateTime.MinValue;
                _guestSnapshotPreparationCts?.Cancel();
                _guestSnapshotPreparationCts?.Dispose();
                _guestSnapshotPreparationCts = null;
                _queuedGuestSnapshot = null;
                _snapshotBroadcastPending = false;
            }

            if (_deferredSnapshotTimer != null)
            {
                _deferredSnapshotTimer.Stop();
                _deferredSnapshotTimer.Tick -= HandleDeferredSnapshotTimerTick;
                _deferredSnapshotTimer = null;
            }

            _heartbeatCts?.Cancel();
            _heartbeatCts?.Dispose();
            _heartbeatCts = null;

            _deferredSnapshot = null;

            if (notifyGuests)
            {
                await SendHostDisconnectedSafelyAsync().ConfigureAwait(false);
            }

            await _transport.DisposeAsync().ConfigureAwait(false);
            if (_server != null)
            {
                await _server.DisposeAsync().ConfigureAwait(false);
            }
        }

        public Task RequestSnapshotAsync(CancellationToken cancellationToken = default)
        {
            return _transport.RequestSnapshotAsync(cancellationToken);
        }

        public Task RegisterRunningGameAsync(OnlineRunningGameSnapshot snapshot, CancellationToken cancellationToken = default)
        {
            return _transport.RegisterRunningGameAsync(snapshot, cancellationToken);
        }

        public Task RegisterRunningGameAliasAsync(
            string joinCode,
            OnlineRunningGameSnapshot snapshot,
            CancellationToken cancellationToken = default)
        {
            return _transport.RegisterRunningGameAliasAsync(joinCode, snapshot, cancellationToken);
        }

        public async Task SendCommandAsync(string commandType, string payloadJson, CancellationToken cancellationToken = default)
        {
            if (!_session.Multiplayer.IsEnabled || string.IsNullOrWhiteSpace(commandType))
            {
                return;
            }

            MultiplayerCommandMessage command = new(
                Guid.NewGuid(),
                Interlocked.Increment(ref _commandSequence),
                _session.Multiplayer.LocalPlayerId,
                commandType.Trim(),
                payloadJson ?? "{}");

            string commandPayload = JsonSerializer.Serialize(command, SerializerOptions);
            await _transport.SendAsync(
                new MultiplayerEnvelope(MultiplayerPayloadKind.Command, _session.Multiplayer.LocalPlayerId, commandPayload),
                cancellationToken);
        }

        private async Task StartAsync(bool requestInitialSnapshot, CancellationToken cancellationToken)
        {
            Subscribe();
            await _transport.StartAsync(cancellationToken);
            StartHeartbeatTimer();
            if (requestInitialSnapshot)
            {
                await _transport.RequestSnapshotAsync(cancellationToken);
            }
        }

        private void Subscribe()
        {
            _transport.MessageReceived += HandleMessageReceived;
            _transport.PlayerJoined += HandlePlayerJoined;
            _transport.PlayerLeft += HandlePlayerLeft;
            _transport.ConnectionLost += HandleConnectionLost;
            _session.Multiplayer.LocalCursorMoved += HandleLocalCursorMoved;

            GameState state = _session.State;
            state.TokenUpdated += HandleTokenUpdated;
            state.TimelineUpdated += HandleTimelineUpdated;
            state.MoneyChanged += HandleMoneyChanged;
            state.CardsChanged += HandleCardsChanged;
            state.PropertyChanged += HandlePropertyChanged;
            state.PlayerTurnChanged += HandlePlayerTurnChanged;
            state.ActiveTokensChanged += HandleActiveTokensChanged;
            state.GameEndedChanged += HandleGameEndedChanged;
            state.EventLog.EntryAdded += HandleEventLogEntryAdded;
            state.Marketplace.ProposalAdded += HandleProposalAdded;
            state.Marketplace.ProposalRemoved += HandleProposalRemoved;
            state.Marketplace.ProposalChanged += HandleProposalChanged;
        }

        private void Unsubscribe()
        {
            _transport.MessageReceived -= HandleMessageReceived;
            _transport.PlayerJoined -= HandlePlayerJoined;
            _transport.PlayerLeft -= HandlePlayerLeft;
            _transport.ConnectionLost -= HandleConnectionLost;
            _session.Multiplayer.LocalCursorMoved -= HandleLocalCursorMoved;

            GameState state = _session.State;
            state.TokenUpdated -= HandleTokenUpdated;
            state.TimelineUpdated -= HandleTimelineUpdated;
            state.MoneyChanged -= HandleMoneyChanged;
            state.CardsChanged -= HandleCardsChanged;
            state.PropertyChanged -= HandlePropertyChanged;
            state.PlayerTurnChanged -= HandlePlayerTurnChanged;
            state.ActiveTokensChanged -= HandleActiveTokensChanged;
            state.GameEndedChanged -= HandleGameEndedChanged;
            state.EventLog.EntryAdded -= HandleEventLogEntryAdded;
            state.Marketplace.ProposalAdded -= HandleProposalAdded;
            state.Marketplace.ProposalRemoved -= HandleProposalRemoved;
            state.Marketplace.ProposalChanged -= HandleProposalChanged;
        }

        private void HandleMessageReceived(MultiplayerEnvelope envelope)
        {
            if (_session.Multiplayer.IsGuest && envelope.SenderPlayerId == _session.Multiplayer.HostPlayerId)
            {
                _lastHostHeartbeatUtc = DateTime.UtcNow;
            }

            switch (envelope.Kind)
            {
                case MultiplayerPayloadKind.SnapshotRequest:
                    if (_session.Multiplayer.IsHost)
                    {
                        _ = BroadcastSnapshotSafelyAsync();
                    }
                    break;
                case MultiplayerPayloadKind.Snapshot:
                    if (_session.Multiplayer.IsGuest && envelope.SenderPlayerId == _session.Multiplayer.HostPlayerId)
                    {
                        QueueGuestSnapshot(envelope.PayloadJson);
                    }
                    break;
                case MultiplayerPayloadKind.Cursor:
                    _ = RunOnGameThreadAsync(() => ApplyRemoteCursor(envelope.SenderPlayerId, envelope.PayloadJson));
                    break;
                case MultiplayerPayloadKind.HostDisconnected:
                    if (_session.Multiplayer.IsGuest && envelope.SenderPlayerId == _session.Multiplayer.HostPlayerId)
                    {
                        RaiseGuestHostDisconnected("The host left the online game.");
                    }

                    break;
                case MultiplayerPayloadKind.Heartbeat:
                    break;
                case MultiplayerPayloadKind.Command:
                    _ = RunOnGameThreadAsync(() =>
                    {
                        MultiplayerCommandMessage? command = ApplyCommand(envelope.SenderPlayerId, envelope.PayloadJson);
                        if (_session.Multiplayer.IsHost && ShouldScheduleSnapshotAfterCommand(command))
                        {
                            ScheduleSnapshotBroadcast();
                        }
                    });
                    break;
                default:
                    break;
            }
        }

        private void HandlePlayerJoined(byte playerId)
        {
            _ = RunOnGameThreadAsync(() => _session.MarkPlayerConnected(playerId));
        }

        private void HandlePlayerLeft(byte playerId)
        {
            _ = RunOnGameThreadAsync(() =>
            {
                _session.MarkPlayerDisconnected(playerId);
                _session.Multiplayer.RemoveRemoteCursor(playerId);
                if (_session.Multiplayer.IsGuest && playerId == _session.Multiplayer.HostPlayerId)
                {
                    RaiseGuestHostDisconnected("The host left the online game.");
                }
            });
        }

        private void HandleConnectionLost(string message)
        {
            if (!_session.Multiplayer.IsGuest)
            {
                return;
            }

            RaiseGuestHostDisconnected(message);
        }

        private void HandleLocalCursorMoved(Point worldPosition)
        {
            if (_disposed || !_session.Multiplayer.IsEnabled)
            {
                return;
            }

            DateTime now = DateTime.UtcNow;
            if ((now - _lastCursorSentUtc).TotalMilliseconds < CursorThrottleMilliseconds)
            {
                return;
            }

            _lastCursorSentUtc = now;
            _ = SendCursorSafelyAsync(worldPosition);
        }

        private async Task SendCursorSafelyAsync(Point worldPosition)
        {
            try
            {
                MultiplayerCursorMessage cursor = new(worldPosition.X, worldPosition.Y);
                string payload = JsonSerializer.Serialize(cursor, SerializerOptions);
                await _transport.SendAsync(new MultiplayerEnvelope(MultiplayerPayloadKind.Cursor, _session.Multiplayer.LocalPlayerId, payload));
            }
            catch
            {
                // Cursor traffic is best-effort and should never interrupt play.
            }
        }

        private async Task SendHostDisconnectedSafelyAsync()
        {
            try
            {
                using CancellationTokenSource cts = new(TimeSpan.FromSeconds(1));
                await _transport.SendAsync(
                    new MultiplayerEnvelope(MultiplayerPayloadKind.HostDisconnected, _session.Multiplayer.LocalPlayerId, "{}"),
                    cts.Token).ConfigureAwait(false);
            }
            catch
            {
                // Host shutdown is best-effort; PlayerLeft/connection loss remain fallback signals.
            }
        }

        private void StartHeartbeatTimer()
        {
            if (!_session.Multiplayer.IsEnabled || _heartbeatCts != null)
            {
                return;
            }

            _lastHostHeartbeatUtc = DateTime.UtcNow;
            _heartbeatCts = new CancellationTokenSource();
            CancellationToken token = _heartbeatCts.Token;
            _ = Task.Run(() => RunHeartbeatLoopAsync(token), CancellationToken.None);
        }

        private async Task RunHeartbeatLoopAsync(CancellationToken cancellationToken)
        {
            try
            {
                while (!_disposed && !cancellationToken.IsCancellationRequested)
                {
                    await Task.Delay(HeartbeatIntervalMilliseconds, cancellationToken).ConfigureAwait(false);

                    if (_disposed || cancellationToken.IsCancellationRequested)
                    {
                        return;
                    }

                    if (_session.Multiplayer.IsGuest
                        && DateTime.UtcNow - _lastHostHeartbeatUtc > HostHeartbeatTimeout)
                    {
                        RaiseGuestHostDisconnected("The multiplayer host connection was lost.");
                        return;
                    }

                    await SendHeartbeatSafelyAsync(cancellationToken).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException)
            {
            }
        }

        private async Task SendHeartbeatSafelyAsync(CancellationToken cancellationToken = default)
        {
            try
            {
                await _transport.SendAsync(
                    new MultiplayerEnvelope(MultiplayerPayloadKind.Heartbeat, _session.Multiplayer.LocalPlayerId, "{}"),
                    cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
            }
            catch
            {
                if (_session.Multiplayer.IsGuest)
                {
                    RaiseGuestHostDisconnected("The multiplayer host connection was lost.");
                }
            }
        }

        private void RaiseGuestHostDisconnected(string message)
        {
            if (_disposed || !_session.Multiplayer.IsGuest || _hostDisconnectRaised)
            {
                return;
            }

            _hostDisconnectRaised = true;
            _ = RunOnGameThreadAsync(() => _session.RaiseMultiplayerHostDisconnected(message));
        }

        private void QueueGuestSnapshot(string payloadJson)
        {
            MultiplayerSnapshotMessage? snapshot;
            try
            {
                snapshot = JsonSerializer.Deserialize<MultiplayerSnapshotMessage>(payloadJson, SerializerOptions);
            }
            catch (JsonException)
            {
                return;
            }
            catch (NotSupportedException)
            {
                return;
            }

            if (snapshot == null || snapshot.Version <= Interlocked.Read(ref _lastAppliedSnapshotVersion))
            {
                return;
            }

            CancellationToken token;
            lock (_snapshotSync)
            {
                if (_queuedGuestSnapshot == null || snapshot.Version > _queuedGuestSnapshot.Version)
                {
                    _queuedGuestSnapshot = snapshot;
                }

                _guestSnapshotPreparationCts?.Cancel();
                _guestSnapshotPreparationCts = new CancellationTokenSource();
                token = _guestSnapshotPreparationCts.Token;
            }

            _ = PrepareQueuedGuestSnapshotAsync(token);
        }

        private async Task PrepareQueuedGuestSnapshotAsync(CancellationToken cancellationToken)
        {
            try
            {
                await Task.Delay(GuestSnapshotCoalesceMilliseconds, cancellationToken);

                MultiplayerSnapshotMessage? snapshot;
                lock (_snapshotSync)
                {
                    snapshot = _queuedGuestSnapshot;
                    _queuedGuestSnapshot = null;
                }

                if (snapshot == null || snapshot.Version <= Interlocked.Read(ref _lastAppliedSnapshotVersion))
                {
                    return;
                }

                object preparedSnapshot = await Task.Run(
                    () => GamePersistence.PrepareSnapshotForRestore(GetSnapshotJson(snapshot)),
                    cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();

                PreparedMultiplayerSnapshot prepared = new(snapshot.Version, preparedSnapshot);
                await RunOnGameThreadAsync(
                    () => ApplyPreparedSnapshot(prepared),
                    DispatcherPriority.Background);
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception exception) when (exception is JsonException or InvalidDataException or FormatException or NotSupportedException)
            {
                await ReportSnapshotRestoreFailureAsync(exception);
            }
        }

        private Task ReportSnapshotRestoreFailureAsync(Exception exception)
        {
            Debug.WriteLine($"Multiplayer snapshot restore failed: {exception}");
            return RunOnGameThreadAsync(() => _session.RaiseMultiplayerSnapshotRestoreFailed(exception));
        }

        private void ApplyPreparedSnapshot(PreparedMultiplayerSnapshot snapshot)
        {
            if (snapshot.Version <= Interlocked.Read(ref _lastAppliedSnapshotVersion))
            {
                return;
            }

            if (ShouldDeferSnapshotApply())
            {
                DeferSnapshot(snapshot);
                return;
            }

            try
            {
                ApplySnapshotNow(snapshot);
            }
            catch (OutOfMemoryException)
            {
                GC.Collect();
            }
            catch (Exception exception) when (exception is InvalidOperationException or ArgumentException or InvalidDataException)
            {
                Debug.WriteLine($"Multiplayer snapshot restore failed: {exception}");
                _session.RaiseMultiplayerSnapshotRestoreFailed(exception);
            }
        }

        private void ApplySnapshotNow(PreparedMultiplayerSnapshot snapshot)
        {
            if (snapshot.Version <= Interlocked.Read(ref _lastAppliedSnapshotVersion))
            {
                return;
            }

            _suppressSnapshotScheduling = true;
            try
            {
                SaveGameMetadata? metadata;
                if (_session.Multiplayer.IsGuest)
                {
                    SnapshotRestoreChanges changes;
                    (metadata, changes) = GamePersistence.RestoreFromPreparedSnapshotIncremental(_session, snapshot.Snapshot);
                    _session.Renderer?.ApplySnapshotRestoreChanges(changes);
                }
                else
                {
                    metadata = GamePersistence.RestoreFromPreparedSnapshot(_session, snapshot.Snapshot);
                    _session.Renderer?.RenderCurrentState();
                }

                _session.Renderer?.RefreshMultiplayerContext();
                Interlocked.Exchange(ref _lastAppliedSnapshotVersion, snapshot.Version);
                _session.RaiseMultiplayerSnapshotMetadataReceived(metadata);
            }
            finally
            {
                _suppressSnapshotScheduling = false;
            }
        }

        private bool ShouldDeferSnapshotApply()
        {
            GameVisuals? renderer = _session.Renderer;
            return _session.Multiplayer.IsGuest
                && renderer != null
                && renderer.HasActiveTokenMovementAnimation();
        }

        private void DeferSnapshot(PreparedMultiplayerSnapshot snapshot)
        {
            if (_deferredSnapshot == null || snapshot.Version > _deferredSnapshot.Version)
            {
                _deferredSnapshot = snapshot;
            }

            EnsureDeferredSnapshotTimer();
            _deferredSnapshotTimer?.Start();
        }

        private void EnsureDeferredSnapshotTimer()
        {
            if (_deferredSnapshotTimer != null)
            {
                return;
            }

            Dispatcher dispatcher = _session.Renderer?.UiDispatcher ?? Dispatcher.CurrentDispatcher;
            _deferredSnapshotTimer = new DispatcherTimer(DispatcherPriority.Background, dispatcher)
            {
                Interval = TimeSpan.FromMilliseconds(SnapshotDeferralRetryMilliseconds)
            };
            _deferredSnapshotTimer.Tick += HandleDeferredSnapshotTimerTick;
        }

        private void HandleDeferredSnapshotTimerTick(object? sender, EventArgs e)
        {
            if (_disposed || _deferredSnapshot == null)
            {
                _deferredSnapshotTimer?.Stop();
                return;
            }

            if (ShouldDeferSnapshotApply())
            {
                return;
            }

            PreparedMultiplayerSnapshot snapshot = _deferredSnapshot;
            _deferredSnapshot = null;
            _deferredSnapshotTimer?.Stop();
            ApplyPreparedSnapshot(snapshot);
        }

        private void ApplyRemoteCursor(byte senderPlayerId, string payloadJson)
        {
            MultiplayerCursorMessage? cursor;
            try
            {
                cursor = JsonSerializer.Deserialize<MultiplayerCursorMessage>(payloadJson, SerializerOptions);
            }
            catch (JsonException)
            {
                return;
            }
            catch (NotSupportedException)
            {
                return;
            }

            if (cursor == null)
            {
                return;
            }

            _session.Multiplayer.UpdateRemoteCursor(senderPlayerId, new Point(cursor.WorldX, cursor.WorldY));
        }

        private MultiplayerCommandMessage? ApplyCommand(byte senderPlayerId, string payloadJson)
        {
            MultiplayerCommandMessage? command;
            try
            {
                command = JsonSerializer.Deserialize<MultiplayerCommandMessage>(payloadJson, SerializerOptions);
            }
            catch (JsonException)
            {
                return null;
            }
            catch (NotSupportedException)
            {
                return null;
            }

            if (command == null
                || command.PlayerId != senderPlayerId
                || string.IsNullOrWhiteSpace(command.CommandType))
            {
                return null;
            }

            try
            {
                _session.RaiseMultiplayerCommandReceived(command);
                return command;
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static bool ShouldScheduleSnapshotAfterCommand(MultiplayerCommandMessage? command)
        {
            return false;
        }

        private void ScheduleSnapshotBroadcast()
        {
            if (_disposed || _suppressSnapshotScheduling || !_session.Multiplayer.IsHost)
            {
                return;
            }

            CancellationTokenSource cts = new();
            int delayMilliseconds;
            lock (_snapshotSync)
            {
                DateTime now = DateTime.UtcNow;
                if (_snapshotThrottleCts == null)
                {
                    _snapshotThrottleStartedUtc = now;
                }

                _snapshotThrottleCts?.Cancel();
                _snapshotThrottleCts = cts;
                double elapsedMilliseconds = _snapshotThrottleStartedUtc == DateTime.MinValue
                    ? 0.0
                    : (now - _snapshotThrottleStartedUtc).TotalMilliseconds;
                double remainingCoalesceMilliseconds = SnapshotMaximumCoalesceMilliseconds - elapsedMilliseconds;
                delayMilliseconds = (int)Math.Max(
                    0.0,
                    Math.Min(SnapshotThrottleMilliseconds, remainingCoalesceMilliseconds));
            }

            CancellationToken token = cts.Token;
            _ = Task.Run(async () =>
            {
                try
                {
                    if (delayMilliseconds > 0)
                    {
                        await Task.Delay(delayMilliseconds, token);
                    }

                    await BroadcastSnapshotAsync(token);
                }
                catch (OperationCanceledException)
                {
                }
                finally
                {
                    lock (_snapshotSync)
                    {
                        if (ReferenceEquals(_snapshotThrottleCts, cts))
                        {
                            _snapshotThrottleCts = null;
                            _snapshotThrottleStartedUtc = DateTime.MinValue;
                        }
                    }

                    cts.Dispose();
                }
            }, CancellationToken.None);
        }

        private async Task BroadcastSnapshotSafelyAsync()
        {
            try
            {
                await BroadcastSnapshotAsync();
            }
            catch
            {
            }
        }

        private async Task BroadcastSnapshotAsync(CancellationToken cancellationToken = default)
        {
            if (_disposed || !_session.Multiplayer.IsHost)
            {
                return;
            }

            if (!await _snapshotBroadcastSemaphore.WaitAsync(0, cancellationToken).ConfigureAwait(false))
            {
                MarkSnapshotBroadcastPending();
                return;
            }

            try
            {
                bool sendAgain;
                do
                {
                    ClearSnapshotBroadcastPending();
                    long version = Interlocked.Increment(ref _snapshotVersion);
                    Stopwatch stopwatch = Stopwatch.StartNew();
                    object? capturedSnapshot = null;
                    await RunOnGameThreadAsync(() =>
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        capturedSnapshot = GamePersistence.CaptureSnapshot(_session, _session.CreateMultiplayerSnapshotMetadata());
                    }).ConfigureAwait(false);
                    string payload = await Task.Run(
                        () => CreateSnapshotPayload(version, capturedSnapshot!),
                        cancellationToken).ConfigureAwait(false);
                    stopwatch.Stop();
                    Debug.WriteLine(
                        $"Multiplayer snapshot {version}: {payload.Length / 1024.0:F1} KiB prepared in {stopwatch.ElapsedMilliseconds} ms.");

                    await _transport.SendAsync(
                        new MultiplayerEnvelope(MultiplayerPayloadKind.Snapshot, _session.Multiplayer.LocalPlayerId, payload),
                        cancellationToken).ConfigureAwait(false);
                    sendAgain = TakeSnapshotBroadcastPending();
                } while (!_disposed && _session.Multiplayer.IsHost && sendAgain);
            }
            finally
            {
                _snapshotBroadcastSemaphore.Release();
            }
        }

        private static string CreateSnapshotPayload(long version, object capturedSnapshot)
        {
            string snapshotJson = GamePersistence.SerializeCapturedSnapshot(capturedSnapshot);
            bool shouldCompress = snapshotJson.Length >= SnapshotCompressionThresholdCharacters;
            MultiplayerSnapshotMessage snapshot = shouldCompress
                ? new MultiplayerSnapshotMessage(version, CompressSnapshotJson(snapshotJson), IsCompressed: true)
                : new MultiplayerSnapshotMessage(version, snapshotJson);
            return JsonSerializer.Serialize(snapshot, SerializerOptions);
        }

        private void MarkSnapshotBroadcastPending()
        {
            lock (_snapshotSync)
            {
                _snapshotBroadcastPending = true;
            }
        }

        private void ClearSnapshotBroadcastPending()
        {
            lock (_snapshotSync)
            {
                _snapshotBroadcastPending = false;
            }
        }

        private bool TakeSnapshotBroadcastPending()
        {
            lock (_snapshotSync)
            {
                if (!_snapshotBroadcastPending)
                {
                    return false;
                }

                _snapshotBroadcastPending = false;
                return true;
            }
        }

        private static string GetSnapshotJson(MultiplayerSnapshotMessage snapshot)
        {
            return snapshot.IsCompressed
                ? DecompressSnapshotJson(snapshot.SnapshotJson)
                : snapshot.SnapshotJson;
        }

        private static string CompressSnapshotJson(string snapshotJson)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(snapshotJson);
            using MemoryStream output = new();
            using (GZipStream gzip = new(output, CompressionLevel.Fastest, leaveOpen: true))
            {
                gzip.Write(bytes, 0, bytes.Length);
            }

            return Convert.ToBase64String(output.ToArray());
        }

        private static string DecompressSnapshotJson(string compressedSnapshotJson)
        {
            byte[] bytes = Convert.FromBase64String(compressedSnapshotJson);
            using MemoryStream input = new(bytes);
            using GZipStream gzip = new(input, CompressionMode.Decompress);
            using MemoryStream output = new();
            gzip.CopyTo(output);
            return Encoding.UTF8.GetString(output.ToArray());
        }

        private Task RunOnGameThreadAsync(Action action, DispatcherPriority priority = DispatcherPriority.Normal)
        {
            Dispatcher? dispatcher = _session.Renderer?.UiDispatcher;
            if (dispatcher == null || dispatcher.CheckAccess())
            {
                action();
                return Task.CompletedTask;
            }

            return dispatcher.InvokeAsync(action, priority).Task;
        }

        private void HandleTokenUpdated(Token _) => ScheduleSnapshotBroadcast();
        private void HandleTimelineUpdated(Timeline _) => ScheduleSnapshotBroadcast();
        private void HandleMoneyChanged(Board _, byte __) => ScheduleSnapshotBroadcast();
        private void HandleCardsChanged(Board _, byte __) => ScheduleSnapshotBroadcast();
        private void HandlePropertyChanged(Board _, byte __) => ScheduleSnapshotBroadcast();
        private void HandlePlayerTurnChanged(byte _) => ScheduleSnapshotBroadcast();
        private void HandleActiveTokensChanged() => ScheduleSnapshotBroadcast();
        private void HandleGameEndedChanged()
        {
            if (_session.State.IsGameEnded)
            {
                _ = BroadcastGameEndedCommandAsync();
                _ = BroadcastSnapshotSafelyAsync();
                return;
            }

            ScheduleSnapshotBroadcast();
        }

        private async Task BroadcastGameEndedCommandAsync()
        {
            if (_disposed || !_session.Multiplayer.IsHost)
            {
                return;
            }

            GameEndedCommandPayload payload = new([.. _session.State.Winners]);
            string payloadJson = JsonSerializer.Serialize(payload, SerializerOptions);
            await SendCommandAsync(MultiplayerCommandTypes.GameEnded, payloadJson);
        }
        private void HandleEventLogEntryAdded(EventLogEntry _) => ScheduleSnapshotBroadcast();
        private void HandleProposalAdded(TradeProposal _) => ScheduleSnapshotBroadcast();
        private void HandleProposalRemoved(TradeProposal _) => ScheduleSnapshotBroadcast();
        private void HandleProposalChanged(TradeProposal _) => ScheduleSnapshotBroadcast();
    }
}
