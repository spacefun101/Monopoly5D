using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Monopoly5D
{
public sealed class GameSession : IDisposable, IAsyncDisposable
    {
        public GameState State { get; }
        public GameEngine Engine { get; }
        internal MultiplayerContext Multiplayer { get; } = new();
        internal GameVisuals? Renderer { get; private set; }
        internal event Action<MultiplayerCommandMessage>? MultiplayerCommandReceived;
        internal event Action<SaveGameMetadata>? MultiplayerSnapshotMetadataReceived;
        internal event Action<Exception>? MultiplayerSnapshotRestoreFailed;
        internal event Action<string>? MultiplayerHostDisconnected;

        private GameInteractionController? _interactionController;
        private MultiplayerSessionCoordinator? _multiplayerCoordinator;

        public GameSession(int? randomSeed = null)
            : this(ClassicGameDefinition.CreateClassic(), randomSeed)
        {
        }

        public GameSession(GameDefinition definition, int? randomSeed = null)
        {
            State = new GameState(definition, randomSeed);
            Engine = new GameEngine(State);
        }

        public void AttachRenderer(
            MainWindow mainWindow,
            byte[] colors,
            string[] names,
            GameVisualThemeKind themeKind = GameVisualThemeKind.Classic,
            GameVisualLayout? layout = null,
            IProgress<double>? renderProgress = null)
        {
            _interactionController?.Dispose();
            _interactionController = null;

            State.SetPlayerNames(names);
            Renderer?.Dispose();
            Renderer = new GameVisuals(State, mainWindow, colors, names, themeKind, layout, Engine, Multiplayer);
            _interactionController = new GameInteractionController(this, Renderer);
            Renderer.RenderCurrentState(renderProgress);
        }

        public void ConfigureMultiplayerHost(byte localPlayerId)
        {
            Multiplayer.ConfigureHost(localPlayerId);
            Renderer?.RefreshMultiplayerContext();
        }

        public void ConfigureMultiplayerGuest(byte localPlayerId, byte hostPlayerId = 0)
        {
            Multiplayer.ConfigureGuest(localPlayerId, hostPlayerId);
            Renderer?.RefreshMultiplayerContext();
        }

        public void DisableMultiplayer()
        {
            Multiplayer.Disable();
            Renderer?.RefreshMultiplayerContext();
        }

        public async Task StartSignalRHostAsync(
            string serverUrl,
            byte localPlayerId,
            string playerName,
            string clientId,
            string sessionId = "default",
            CancellationToken cancellationToken = default)
        {
            await StopMultiplayerAsync(cancellationToken);
            try
            {
                _multiplayerCoordinator = await MultiplayerSessionCoordinator.StartSignalRHostAsync(
                    this,
                    serverUrl,
                    sessionId,
                    localPlayerId,
                    playerName,
                    clientId,
                    cancellationToken);
            }
            catch
            {
                DisableMultiplayer();
                throw;
            }
        }

        public async Task StartSignalRGuestAsync(
            string serverUrl,
            byte localPlayerId,
            string playerName,
            string clientId,
            string sessionId = "default",
            byte hostPlayerId = 0,
            CancellationToken cancellationToken = default)
        {
            await StopMultiplayerAsync(cancellationToken);
            try
            {
                _multiplayerCoordinator = await MultiplayerSessionCoordinator.StartSignalRGuestAsync(
                    this,
                    serverUrl,
                    sessionId,
                    localPlayerId,
                    playerName,
                    clientId,
                    hostPlayerId,
                    cancellationToken);
            }
            catch
            {
                DisableMultiplayer();
                throw;
            }
        }

        public async Task StartSignalRAutoGuestAsync(
            string serverUrl,
            string playerName,
            string clientId = "",
            string sessionId = "default",
            CancellationToken cancellationToken = default)
        {
            await StopMultiplayerAsync(cancellationToken);
            try
            {
                _multiplayerCoordinator = await MultiplayerSessionCoordinator.StartSignalRAutoGuestAsync(
                    this,
                    serverUrl,
                    sessionId,
                    playerName,
                    clientId,
                    cancellationToken);
            }
            catch
            {
                DisableMultiplayer();
                throw;
            }
        }

        public async Task StopMultiplayerAsync(CancellationToken cancellationToken = default)
        {
            MultiplayerSessionCoordinator? coordinator = _multiplayerCoordinator;
            _multiplayerCoordinator = null;
            if (coordinator != null)
            {
                await coordinator.DisposeAsync();
            }

            DisableMultiplayer();
        }

        public async ValueTask DisposeAsync()
        {
            if (_multiplayerCoordinator != null)
            {
                MultiplayerSessionCoordinator coordinator = _multiplayerCoordinator;
                _multiplayerCoordinator = null;
                await coordinator.DisposeAsync();
            }

            _interactionController?.Dispose();
            _interactionController = null;
            Renderer?.Dispose();
            Renderer = null;
        }

        public Task RequestMultiplayerSnapshotAsync(CancellationToken cancellationToken = default)
        {
            return _multiplayerCoordinator?.RequestSnapshotAsync(cancellationToken) ?? Task.CompletedTask;
        }

        internal Task RegisterOnlineRunningGameAsync(OnlineRunningGameSnapshot snapshot, CancellationToken cancellationToken = default)
        {
            return _multiplayerCoordinator?.RegisterRunningGameAsync(snapshot, cancellationToken)
                ?? Task.CompletedTask;
        }

        internal Task RegisterOnlineRunningGameAliasAsync(
            string joinCode,
            OnlineRunningGameSnapshot snapshot,
            CancellationToken cancellationToken = default)
        {
            return _multiplayerCoordinator?.RegisterRunningGameAliasAsync(joinCode, snapshot, cancellationToken)
                ?? Task.CompletedTask;
        }

        internal Task SendMultiplayerCommandAsync(
            string commandType,
            string payloadJson,
            CancellationToken cancellationToken = default)
        {
            return _multiplayerCoordinator?.SendCommandAsync(commandType, payloadJson, cancellationToken)
                ?? Task.CompletedTask;
        }

        public void MarkPlayerConnected(byte playerId)
        {
            if (Multiplayer.SetPlayerConnected(playerId, isConnected: true))
            {
                Engine.LogPlayerJoined(playerId);
            }

            Renderer?.RefreshMultiplayerContext();
        }

        public void MarkPlayerDisconnected(byte playerId)
        {
            if (Multiplayer.SetPlayerConnected(playerId, isConnected: false))
            {
                Engine.LogPlayerLeft(playerId);
            }

            Renderer?.RefreshMultiplayerContext();
        }

        internal bool TryGrantCheatAccess(byte playerId)
        {
            if (!Multiplayer.IsHost)
            {
                return false;
            }

            bool changed = Multiplayer.GrantCheatAccess(playerId);
            Renderer?.RefreshMultiplayerContext();
            return changed;
        }

        internal bool TryKickPlayer(byte playerId)
        {
            if (!Multiplayer.CanKickPlayers || playerId == Multiplayer.LocalPlayerId)
            {
                return false;
            }

            Engine.Bankrupt(playerId);
            MarkPlayerDisconnected(playerId);
            return true;
        }

        public void Save(string path)
        {
            GamePersistence.Save(this, path);
        }

        internal void Save(string path, SaveGameMetadata metadata)
        {
            GamePersistence.Save(this, path, metadata);
        }

        public static GameSession Load(string path)
        {
            return GamePersistence.Load(path);
        }

        public void Dispose()
        {
            if (_multiplayerCoordinator != null)
            {
                _multiplayerCoordinator.DisposeAsync().AsTask().ConfigureAwait(false).GetAwaiter().GetResult();
                _multiplayerCoordinator = null;
            }

            _interactionController?.Dispose();
            _interactionController = null;
            Renderer?.Dispose();
            Renderer = null;
        }

        internal SaveGameMetadata CreateMultiplayerSnapshotMetadata()
        {
            return new SaveGameMetadata
            {
                GameMode = SaveGameMetadata.OnlineGameMode,
                UpdatedUtc = DateTime.UtcNow,
                PlayerNames = [.. Enumerable.Range(0, State.NPlayers).Select(playerId => State.GetPlayerName((byte)playerId))],
                PlayerColors = Renderer?.PlayerColorIndices.Length >= State.NPlayers
                    ? [.. Renderer.PlayerColorIndices.Take(State.NPlayers)]
                    : [.. Enumerable.Range(0, State.NPlayers).Select(static playerId => (byte)(playerId % 8))]
            };
        }

        internal void RaiseMultiplayerCommandReceived(MultiplayerCommandMessage command)
        {
            MultiplayerCommandReceived?.Invoke(command);
        }

        internal void RaiseMultiplayerSnapshotMetadataReceived(SaveGameMetadata? metadata)
        {
            if (metadata != null)
            {
                MultiplayerSnapshotMetadataReceived?.Invoke(metadata);
            }
        }

        internal void RaiseMultiplayerSnapshotRestoreFailed(Exception exception)
        {
            MultiplayerSnapshotRestoreFailed?.Invoke(exception);
        }

        internal void RaiseMultiplayerHostDisconnected(string message)
        {
            MultiplayerHostDisconnected?.Invoke(message);
        }

        internal bool TryTogglePausedAutoroll()
        {
            return _interactionController?.TryTogglePausedAutoroll() == true;
        }

        internal bool TryHandleAutorollRequested()
        {
            return _interactionController?.TryHandleAutorollRequested() == true;
        }

        internal bool TryCancelAutoroll()
        {
            return _interactionController?.TryCancelAutoroll() == true;
        }

        internal bool PauseAutorollForUserInteraction()
        {
            return _interactionController?.PauseAutorollForUserInteraction() == true;
        }

        internal void NotifyManualCameraControlUsed()
        {
            _interactionController?.NotifyManualCameraControlUsed();
        }
    }
}
