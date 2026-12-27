using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Ink;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;
using System.Windows.Threading;
using System.Xml.Linq;

namespace Monopoly5D
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        private readonly HashSet<Key> _keysDown = [];
        private readonly SessionManager _sessionManager = new();
        private GameSession? _session;
        private MenuScreenPresenter? _menuPresenter;
        private GameVisuals? _menuOverlayRenderer;
        private byte[] _playerColors = [1, 4, 7, 3, 5, 2, 0, 6];
        private string[] _playerNames = ["Player1", "Player2", "Player3", "Player4", "Player5", "Player6", "Player7", "Player8"];
        private readonly string _savePath = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Monopoly5D", "savegame.json");
        private readonly SemaphoreSlim _onlineLobbySyncLock = new(1, 1);
        private SignalRMultiplayerServer? _onlineSetupServer;
        private SignalROnlineLobbyClient? _onlineLobbyClient;
        private OnlineLobbySnapshot? _lastOnlineLobbySnapshot;
        private bool _onlineLobbyIsHost;
        private string _onlineLobbyServerUrl = DefaultMultiplayerServerUrl;
        private string _onlineLobbyLocalClientId = string.Empty;
        private readonly string _onlineRuntimeClientId = CreateRuntimeOnlineClientId();

        private readonly DispatcherTimer _cameraInputTimer;
        private readonly DispatcherTimer _interactionEndTimer;
        private readonly DispatcherTimer _interactionQualityRestoreTimer;
        private bool _inInteractionPerfMode;
        private bool _tokenMovementInteractionLocked;
        private double _pendingWheelSteps;
        private Point _lastWheelCenter;
        private Point _lastCursorScreenPosition;
        private bool _hasLastCursorScreenPosition;

        private const double InteractionCooldownMs = 350.0;
        private const double InteractionQualityRestoreMs = 150.0;
        private const double BoardOnlyHitTestZoomThreshold = 0.17;
        private const double BoardFocusFitPadding = 0.9;
        private const double BoardFocusScaleSnapEpsilon = 0.015;
        private const double BoardFocusTranslationSnapEpsilon = 6.0;
        private const double PresentBoardSelectionMinimumZoom = 1.0;
        private const double CameraInputTimerIntervalMs = 16.0;
        private const double MouseWheelDeltaPerStep = 120.0;
        private const double BoardFocusBottomInsetViewportMaxRatio = 0.3;
        private const double ViewportCullingScaleEpsilon = 0.000001;
        private const double WheelEpsilon = 0.01;
        private const double DesktopShutdownWatchdogSeconds = 4.0;
        private const string DefaultMultiplayerServerUrl = MultiplayerServerUrl.DefaultLocalServerUrl;
        private const string MultiplayerServerUrlsEnvironmentVariable = "MONOPOLY5D_MULTIPLAYER_SERVER_URLS";
        private static readonly TimeSpan OnlineSetupJoinTimeout = TimeSpan.FromSeconds(6);
        private static readonly TimeSpan OnlineRunningGameProbeTimeout = TimeSpan.FromMilliseconds(750);
        private static readonly TimeSpan OnlineQuickDiscoveryTimeout = TimeSpan.FromMilliseconds(350);
        private bool _desktopShutdownWatchdogStarted;
        private bool _isQuittingToMainMenu;

        private static string CreateRuntimeOnlineClientId()
        {
            string persistentId = AppSettingsStore.GetOnlineClientId();
            return $"{persistentId}:{Guid.NewGuid():N}";
        }

        //private Game game;
        public MainWindow()
        {
            InitializeComponent();
            this.PreviewKeyDown += Window_PreviewKeyDown;
            this.KeyDown += Window_KeyDown;
            this.KeyUp += Window_KeyUp;
            this.KeyDown += MainWindow_KeyDown;
            this.PreviewMouseDown += Window_PreviewMouseDown;
            this.PreviewMouseLeftButtonDown += Window_PreviewMouseLeftButtonDown;
            this.Closing += MainWindow_Closing;
            this.Closed += MainWindow_Closed;
            this.SizeChanged += (_, _) =>
            {
                UpdateViewportCulling();
                ApplyHitTestMode();
                _session?.Renderer?.UpdateRemoteCursorScreenPositions();
                _session?.Renderer?.RefreshHudLayoutForWindowSize();
            };

            _cameraInputTimer = new DispatcherTimer(DispatcherPriority.Render)
            {
                Interval = TimeSpan.FromMilliseconds(CameraInputTimerIntervalMs)
            };
            _cameraInputTimer.Tick += (_, _) => Update();

            _interactionEndTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(InteractionCooldownMs)
            };
            _interactionEndTimer.Tick += (_, _) => BeginInteractionExitPhase();

            _interactionQualityRestoreTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(InteractionQualityRestoreMs)
            };
            _interactionQualityRestoreTimer.Tick += (_, _) => EndInteractionPerfModeFinal();
        }

        private void Window_Loaded(object? sender, RoutedEventArgs e)
        {
            ToggleFullScreen();

            this.Focus();
            Keyboard.Focus(this);

            _lastWheelCenter = new Point(Overlay.ActualWidth / 2, Overlay.ActualHeight / 2);
            ApplyWindowThemeBackground();
            ShowTitleScreen();
        }

        private bool IsMenuActive => _menuPresenter?.IsVisible == true;

        private void ShowTitleScreen()
        {
            ApplyWindowThemeBackground();
            ScreenUi.Visibility = Visibility.Visible;
            _menuPresenter ??= new MenuScreenPresenter(
                this,
                _onlineRuntimeClientId,
                ShowMenuRulesOverlay,
                ShowMenuSettingsOverlay,
                StartConfiguredLocalGame,
                StartOnlineGuestGame,
                FindExistingOnlineGamesAsync,
                StartOnlineGuestGameFromRunningGame,
                HandleOnlineLobbyChanged,
                HandleOnlineLobbyLeft,
                ShowLoadSlotMenu,
                ClearPendingInitialSaveSlot,
                Close);
            _menuPresenter.ShowTitleScreen();
            ClearGameCursor();
            UpdateViewportCulling();
            ApplyHitTestMode();
        }

        private void ShowMenuRulesOverlay()
        {
            EnsureMenuOverlayRenderer().ShowRulesOverlay();
        }

        private void ShowMenuSettingsOverlay()
        {
            EnsureMenuOverlayRenderer().ShowSettingsOverlay();
        }

        private GameVisuals EnsureMenuOverlayRenderer()
        {
            if (_menuOverlayRenderer != null)
            {
                return _menuOverlayRenderer;
            }

            GameState menuState = new();
            _menuOverlayRenderer = new GameVisuals(menuState, this, _playerColors, _playerNames);
            WireRendererRequests(_menuOverlayRenderer);
            return _menuOverlayRenderer;
        }

        private void StartConfiguredLocalGame(LocalGameSetupOptions options)
        {
            RunWithLoadingScreen("Creating game...", progress => StartConfiguredLocalGameCore(options, progress));
        }

        private void StartConfiguredLocalGameCore(LocalGameSetupOptions options, IProgress<double>? progress = null)
        {
            progress?.Report(0.04);
            List<LocalGameSetupPlayer> players = [.. options.Players];
            if (options.RandomizePlayerOrder)
            {
                Random rng = new();
                for (int i = players.Count - 1; i > 0; --i)
                {
                    int j = rng.Next(i + 1);
                    (players[i], players[j]) = (players[j], players[i]);
                }
            }

            byte[] playerColors = [.. players.Select(static player => player.ColorIndex)];
            string[] playerNames = [.. players.Select(static player => player.Name)];
            _playerColors = playerColors;
            _playerNames = playerNames;
            progress?.Report(0.12);

            bool onlineMode = string.Equals(
                string.IsNullOrWhiteSpace(_pendingInitialSaveMode) ? options.GameMode : _pendingInitialSaveMode,
                SaveGameMetadata.OnlineGameMode,
                StringComparison.OrdinalIgnoreCase);
            byte onlineLocalPlayerId = 0;
            string onlineLocalPlayerName = playerNames.Length > 0 ? playerNames[0] : Environment.UserName;
            if (onlineMode)
            {
                string hostClientId = _lastOnlineLobbySnapshot?.HostClientId ?? string.Empty;
                _onlineLobbyLocalClientId = string.IsNullOrWhiteSpace(hostClientId)
                    ? _menuPresenter?.OnlineClientId ?? _onlineRuntimeClientId
                    : hostClientId;
                int hostIndex = players.FindIndex(player =>
                    string.Equals(player.OnlineClientId, hostClientId, StringComparison.OrdinalIgnoreCase));
                if (hostIndex >= 0)
                {
                    onlineLocalPlayerId = (byte)hostIndex;
                    onlineLocalPlayerName = playerNames[hostIndex];
                }

                UpdateOnlineLobbySnapshotForGameStart(players, options);
            }
            else
            {
                _currentOnlineSessionId = string.Empty;
                _currentOnlineJoinCode = string.Empty;
                _currentOnlineHostClientId = string.Empty;
                _currentOnlinePlayerClientIds = [];
            }
            progress?.Report(0.18);

            _menuOverlayRenderer?.Dispose();
            _menuOverlayRenderer = null;
            _menuPresenter?.Dispose();
            _menuPresenter = null;
            StopAutosaveTracking();

            if (_session != null)
            {
                _sessionManager.CloseSession(_session);
                _session = null;
            }
            progress?.Report(0.24);

            ResetCamera();
            GameDefinition definition = CreateDefinitionWithStartingCapital(options.StartingCapital);
            _session = _sessionManager.CreateSession(definition);
            _session.Engine.StartGame((byte)players.Count, options.HardBankruptcy, options.WinCondition);
            _session.State.JailPresent = options.JailPresent;
            _session.State.ForceAuctions = options.ForceAuctions;
            _session.State.StrictPresence = options.StrictPresence;
            _session.State.TravelCarryMoneyLimit = options.TravelCarryMoneyLimit;
            _session.State.TravelCarryCardLimit = options.TravelCarryCardLimit;
            AttachMultiplayerSnapshotMetadataHandler(_session);
            int? initialSaveSlot = _pendingInitialSaveSlot;
            string? initialSaveName = _pendingInitialSaveName;
            string initialSaveMode = string.IsNullOrWhiteSpace(_pendingInitialSaveMode)
                ? options.GameMode
                : _pendingInitialSaveMode;
            ClearPendingInitialSaveSlot();
            _currentSaveMode = initialSaveMode;
            BeginGameRunTracking(initialSaveSlot, elapsedSecondsBeforeRun: 0.0);
            ApplyWindowThemeBackground();
            progress?.Report(0.34);
            IProgress<double>? renderProgress = progress == null ? null : MapLoadingProgress(progress, 0.34, 0.92);
            _session.AttachRenderer(this, playerColors, playerNames, renderProgress: renderProgress);
            if (_session.Renderer != null)
            {
                WireRendererRequests(_session.Renderer);
            }
            progress?.Report(0.93);

            if (onlineMode)
            {
                _ = StartOnlineHostGameAndNotifyLobbyAsync(options.OnlineRoomCode, onlineLocalPlayerId, onlineLocalPlayerName);
            }

            RefreshGameCursor();

            if (initialSaveSlot.HasValue)
            {
                SaveToSlot(initialSaveSlot.Value, string.IsNullOrWhiteSpace(initialSaveName) ? $"Save Slot {initialSaveSlot.Value}" : initialSaveName);
            }

            _lastWheelCenter = new Point(Overlay.ActualWidth / 2, Overlay.ActualHeight / 2);
            UpdateViewportCulling();
            ApplyHitTestMode();
            PrewarmInteractionCache();
            progress?.Report(0.98);
        }

        private void UpdateOnlineLobbySnapshotForGameStart(IReadOnlyList<LocalGameSetupPlayer> players, LocalGameSetupOptions options)
        {
            OnlineLobbySnapshot snapshot = _lastOnlineLobbySnapshot ?? new OnlineLobbySnapshot();
            snapshot.RoomCode = options.OnlineRoomCode;
            snapshot.RandomizePlayerOrder = options.RandomizePlayerOrder;
            snapshot.HardBankruptcy = options.HardBankruptcy;
            snapshot.JailPresent = options.JailPresent;
            snapshot.ForceAuctions = options.ForceAuctions;
            snapshot.StrictPresence = options.StrictPresence;
            snapshot.WinCondition = options.WinCondition;
            snapshot.StartingCapital = options.StartingCapital;
            snapshot.TravelCarryMoneyLimit = options.TravelCarryMoneyLimit;
            snapshot.TravelCarryCardLimit = options.TravelCarryCardLimit;
            snapshot.GameServerUrl = GetAdvertisedOnlineServerUrl();
            snapshot.Slots = [.. players.Select(static player => new OnlineLobbySlotSnapshot
            {
                IsAssigned = true,
                IsConnected = true,
                ClientId = player.OnlineClientId,
                Name = player.Name,
                ColorIndex = player.ColorIndex
            })];
            _lastOnlineLobbySnapshot = snapshot;
            _currentOnlineSessionId = NormalizeMultiplayerRoomCode(options.OnlineRoomCode);
            _currentOnlineJoinCode = _currentOnlineSessionId;
            _currentOnlineHostClientId = string.IsNullOrWhiteSpace(snapshot.HostClientId)
                ? _onlineRuntimeClientId
                : snapshot.HostClientId;
            _currentOnlinePlayerClientIds = [.. snapshot.Slots.Select(static slot => slot.ClientId)];
        }

        private async Task<bool> StartOnlineHostSessionAsync(string roomCode, byte localPlayerId, string playerName)
        {
            if (_session == null || _playerNames.Length == 0)
            {
                return false;
            }

            try
            {
                await _session.StartSignalRHostAsync(
                    _onlineLobbyClient?.ServerUrl ?? _onlineSetupServer?.Url ?? _onlineLobbyServerUrl,
                    localPlayerId,
                    playerName,
                    string.IsNullOrWhiteSpace(_currentOnlineHostClientId) ? _onlineRuntimeClientId : _currentOnlineHostClientId,
                    sessionId: NormalizeMultiplayerRoomCode(roomCode));
                return true;
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    this,
                    $"Unable to host online room.\n\n{ex.Message}",
                    "Multiplayer Host Failed",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return false;
            }
        }

        private async Task<OnlineJoinResult> StartOnlineGuestGame(string roomCode)
        {
            string normalizedRoomCode = OnlineLobbyService.NormalizeRoomCode(roomCode);
            if (string.IsNullOrWhiteSpace(normalizedRoomCode))
            {
                return OnlineJoinResult.NotFound;
            }

            bool joiningScreenVisible = true;
            ShowLoadingScreen("Joining", showProgressBar: false);

            try
            {
                string clientId = _menuPresenter?.OnlineClientId ?? _onlineRuntimeClientId;
                _onlineLobbyLocalClientId = clientId;
                if (_onlineLobbyClient != null)
                {
                    await _onlineLobbyClient.DisposeAsync();
                    _onlineLobbyClient = null;
                }

                IReadOnlyList<string> candidates = await GetOnlineServerCandidatesAsync(quickDiscovery: true);
                OnlineSetupJoinProbeResult setupJoinResult =
                    await TryJoinOnlineSetupRoomAsync(candidates, normalizedRoomCode, clientId);
                if (setupJoinResult.Client != null && setupJoinResult.Snapshot != null)
                {
                    HideLoadingScreen();
                    joiningScreenVisible = false;
                    _onlineLobbyClient = setupJoinResult.Client;
                    _onlineLobbyIsHost = false;
                    _onlineLobbyServerUrl = setupJoinResult.Client.ServerUrl;
                    _lastOnlineLobbySnapshot = setupJoinResult.Snapshot;
                    AttachOnlineLobbyClientHandlers(setupJoinResult.Client);
                    _menuPresenter?.ShowOnlineGuestSetupScreen(setupJoinResult.Snapshot);
                    return OnlineJoinResult.Joined;
                }

                if (setupJoinResult.Result == OnlineJoinResult.Full)
                {
                    return OnlineJoinResult.Full;
                }

                OnlineRunningGameProbeResult runningGameResult =
                    await FindOnlineRunningGameByCodeAsync(normalizedRoomCode, candidates);
                if (runningGameResult.Game != null)
                {
                    HideLoadingScreen();
                    joiningScreenVisible = false;
                    return TryStartOnlineGuestGameFromRunningGame(runningGameResult.Game, showWarnings: false);
                }

                Exception? unexpectedFailure = setupJoinResult.Failure ?? runningGameResult.Failure;
                if (unexpectedFailure != null)
                {
                    HideLoadingScreen();
                    joiningScreenVisible = false;
                    MessageBox.Show(
                        this,
                        CreateJoinFailureMessage(normalizedRoomCode, unexpectedFailure),
                        "Multiplayer Join Failed",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                    return OnlineJoinResult.ConnectionFailed;
                }

                return OnlineJoinResult.NotFound;
            }
            finally
            {
                if (joiningScreenVisible)
                {
                    HideLoadingScreen();
                }
            }
        }

        private async Task<OnlineSetupJoinProbeResult> TryJoinOnlineSetupRoomAsync(
            IReadOnlyList<string> candidates,
            string roomCode,
            string clientId)
        {
            if (candidates.Count == 0)
            {
                return OnlineSetupJoinProbeResult.NotFound();
            }

            OnlineSetupJoinProbeResult? full = null;
            OnlineSetupJoinProbeResult? failure = null;
            foreach (string serverUrl in candidates)
            {
                OnlineSetupJoinProbeResult result = await ProbeOnlineSetupRoomAsync(serverUrl, roomCode, clientId);
                if (result.Result == OnlineJoinResult.Joined
                    && result.Client != null
                    && result.Snapshot != null)
                {
                    return result;
                }

                if (result.Result == OnlineJoinResult.Full)
                {
                    full ??= result;
                    continue;
                }

                if (result.Failure != null)
                {
                    failure ??= result;
                }
            }

            return full
                ?? failure
                ?? OnlineSetupJoinProbeResult.NotFound();
        }

        private static async Task<OnlineSetupJoinProbeResult> ProbeOnlineSetupRoomAsync(
            string serverUrl,
            string roomCode,
            string clientId)
        {
            try
            {
                using CancellationTokenSource joinCts = new(OnlineSetupJoinTimeout);
                (SignalROnlineLobbyClient client, OnlineLobbySnapshot snapshot) =
                    await SignalROnlineLobbyClient.JoinAsync(serverUrl, roomCode, clientId, joinCts.Token);
                return OnlineSetupJoinProbeResult.Joined(client, snapshot);
            }
            catch (Exception ex)
            {
                if (IsRoomFullException(ex))
                {
                    return OnlineSetupJoinProbeResult.Full();
                }

                if (IsRoomNotFoundException(ex)
                    || IsSetupHostUnavailableException(ex))
                {
                    return OnlineSetupJoinProbeResult.NotFound();
                }

                return OnlineSetupJoinProbeResult.Failed(ex);
            }
        }

        private sealed class OnlineSetupJoinProbeResult
        {
            private OnlineSetupJoinProbeResult(
                OnlineJoinResult result,
                SignalROnlineLobbyClient? client = null,
                OnlineLobbySnapshot? snapshot = null,
                Exception? failure = null)
            {
                Result = result;
                Client = client;
                Snapshot = snapshot;
                Failure = failure;
            }

            public OnlineJoinResult Result { get; }

            public SignalROnlineLobbyClient? Client { get; }

            public OnlineLobbySnapshot? Snapshot { get; }

            public Exception? Failure { get; }

            public static OnlineSetupJoinProbeResult Joined(SignalROnlineLobbyClient client, OnlineLobbySnapshot snapshot)
                => new(OnlineJoinResult.Joined, client, snapshot);

            public static OnlineSetupJoinProbeResult Full()
                => new(OnlineJoinResult.Full);

            public static OnlineSetupJoinProbeResult NotFound()
                => new(OnlineJoinResult.NotFound);

            public static OnlineSetupJoinProbeResult Failed(Exception failure)
                => new(OnlineJoinResult.ConnectionFailed, failure: failure);
        }

        private static bool IsRoomNotFoundException(Exception exception)
        {
            return FlattenExceptionMessages(exception).Contains("No hosted room", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsRoomFullException(Exception exception)
        {
            return FlattenExceptionMessages(exception).Contains("room is full", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsSetupHostUnavailableException(Exception exception)
        {
            string message = FlattenExceptionMessages(exception);
            return message.Contains("actively refused", StringComparison.OrdinalIgnoreCase)
                || message.Contains("connection refused", StringComparison.OrdinalIgnoreCase)
                || message.Contains("No connection could be made", StringComparison.OrdinalIgnoreCase)
                || message.Contains("Connection refused", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsRunningGameNotFoundException(Exception exception)
        {
            return FlattenExceptionMessages(exception).Contains("No running online game", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsOnlineProbeTimeoutException(Exception exception)
        {
            for (Exception? current = exception; current != null; current = current.InnerException)
            {
                if (current is OperationCanceledException or TimeoutException)
                {
                    return true;
                }
            }

            return false;
        }

        private static string FlattenExceptionMessages(Exception exception)
        {
            StringBuilder builder = new(exception.Message);
            for (Exception? inner = exception.InnerException; inner != null; inner = inner.InnerException)
            {
                builder.Append(' ');
                builder.Append(inner.Message);
            }

            return builder.ToString();
        }

        private async void HandleOnlineLobbyChanged(OnlineLobbySnapshot snapshot, string? oldRoomCode)
        {
            _lastOnlineLobbySnapshot = snapshot;
            string requestedRoomCode = snapshot.RoomCode;
            await _onlineLobbySyncLock.WaitAsync();
            try
            {
                bool isLocalHost = string.Equals(
                    snapshot.HostClientId,
                    _menuPresenter?.OnlineClientId,
                    StringComparison.OrdinalIgnoreCase);
                if (isLocalHost)
                {
                    _onlineLobbyLocalClientId = snapshot.HostClientId;
                }

                if (_onlineLobbyClient == null)
                {
                    if (!isLocalHost)
                    {
                        return;
                    }

                    _onlineSetupServer ??= await SignalRMultiplayerServer.StartAsync(DefaultMultiplayerServerUrl);
                    _onlineLobbyServerUrl = _onlineSetupServer.Url;
                    _onlineLobbyClient = await SignalROnlineLobbyClient.StartHostAsync(
                        _onlineLobbyServerUrl,
                        snapshot,
                        snapshot.HostClientId);
                    _onlineLobbyIsHost = true;
                    AttachOnlineLobbyClientHandlers(_onlineLobbyClient);
                    ApplyOnlineLobbyRetriedRoomCode(snapshot, requestedRoomCode);
                    return;
                }

                if (!string.IsNullOrWhiteSpace(oldRoomCode))
                {
                    await _onlineLobbyClient.ChangeRoomCodeAsync(snapshot, oldRoomCode);
                }
                else
                {
                    await _onlineLobbyClient.PublishSnapshotAsync(snapshot);
                }

                ApplyOnlineLobbyRetriedRoomCode(snapshot, requestedRoomCode);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    this,
                    $"Unable to publish the online setup lobby.\n\n{ex.Message}",
                    "Online Lobby Failed",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
            finally
            {
                _onlineLobbySyncLock.Release();
            }
        }

        private void ApplyOnlineLobbyRetriedRoomCode(OnlineLobbySnapshot snapshot, string requestedRoomCode)
        {
            if (string.Equals(snapshot.RoomCode, requestedRoomCode, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            _lastOnlineLobbySnapshot = snapshot;
            _menuPresenter?.ApplyOnlineLobbySnapshot(snapshot);
        }

        private void AttachOnlineLobbyClientHandlers(SignalROnlineLobbyClient client)
        {
            client.SnapshotReceived += snapshot =>
            {
                Dispatcher.BeginInvoke(() =>
                {
                    if (!ReferenceEquals(_onlineLobbyClient, client))
                    {
                        return;
                    }

                    _lastOnlineLobbySnapshot = snapshot;
                    _menuPresenter?.ApplyOnlineLobbySnapshot(snapshot);
                });
            };

            client.GameStarted += snapshot =>
            {
                Dispatcher.BeginInvoke(() =>
                {
                    if (!ReferenceEquals(_onlineLobbyClient, client))
                    {
                        return;
                    }

                    _lastOnlineLobbySnapshot = snapshot;
                    string localClientId = string.IsNullOrWhiteSpace(_onlineLobbyLocalClientId)
                        ? _menuPresenter?.OnlineClientId ?? _onlineRuntimeClientId
                        : _onlineLobbyLocalClientId;
                    bool isHostClient = string.Equals(snapshot.HostClientId, localClientId, StringComparison.OrdinalIgnoreCase);
                    if (!_onlineLobbyIsHost && !isHostClient)
                    {
                        StartOnlineGuestGameFromLobby(snapshot);
                    }
                });
            };

            client.Kicked += () =>
            {
                Dispatcher.BeginInvoke(() =>
                {
                    if (!ReferenceEquals(_onlineLobbyClient, client))
                    {
                        return;
                    }

                    _ = DisposeOnlineLobbyClientAsync();
                    _menuPresenter?.ShowOnlineKickedScreen();
                });
            };

            client.LobbyClosed += () =>
            {
                Dispatcher.BeginInvoke(() =>
                {
                    if (!ReferenceEquals(_onlineLobbyClient, client))
                    {
                        return;
                    }

                    _ = DisposeOnlineLobbyClientAsync();
                    _menuPresenter?.ShowOnlineLobbyClosedScreen();
                });
            };
        }

        private async void HandleOnlineLobbyLeft(OnlineLobbySnapshot snapshot)
        {
            await LeaveOnlineLobbyAndDisposeAsync(snapshot);
        }

        private async Task LeaveOnlineLobbyAndDisposeAsync(OnlineLobbySnapshot? snapshot)
        {
            SignalROnlineLobbyClient? client = _onlineLobbyClient;
            _onlineLobbyClient = null;
            _onlineLobbyIsHost = false;
            _lastOnlineLobbySnapshot = null;
            if (client == null)
            {
                return;
            }

            try
            {
                if (snapshot != null)
                {
                    using CancellationTokenSource leaveCts = new(TimeSpan.FromSeconds(2));
                    await client.LeaveLobbyAsync(snapshot, leaveCts.Token).ConfigureAwait(false);
                }
            }
            catch
            {
                // Leaving/kicked cleanup should not trap the player in the lobby.
            }
            finally
            {
                await client.DisposeAsync().ConfigureAwait(false);
            }
        }

        private async Task StartOnlineHostGameAndNotifyLobbyAsync(string roomCode, byte localPlayerId, string playerName)
        {
            string gameServerUrl = GetAdvertisedOnlineServerUrl();
            bool started = await StartOnlineHostSessionAsync(roomCode, localPlayerId, playerName);
            if (!started)
            {
                return;
            }

            await RegisterCurrentOnlineRunningGameAsync();

            await _onlineLobbySyncLock.WaitAsync();
            try
            {
                if (_onlineLobbyClient == null || _lastOnlineLobbySnapshot == null)
                {
                    MessageBox.Show(
                        this,
                        "The online game was started locally, but no setup lobby connection was available to notify guests.",
                        "Online Game Start Failed",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                    return;
                }

                _lastOnlineLobbySnapshot.RoomCode = roomCode;
                _lastOnlineLobbySnapshot.GameServerUrl = gameServerUrl;
                await _onlineLobbyClient.StartGameAsync(_lastOnlineLobbySnapshot);
                await DisposeOnlineLobbyClientAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    this,
                    $"The online game was started locally, but guests could not be notified.\n\n{ex.Message}",
                    "Online Game Start Failed",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
            finally
            {
                _onlineLobbySyncLock.Release();
            }
        }

        private async Task DisposeOnlineLobbyClientAsync()
        {
            SignalROnlineLobbyClient? client = _onlineLobbyClient;
            _onlineLobbyClient = null;
            _onlineLobbyIsHost = false;
            _lastOnlineLobbySnapshot = null;
            _onlineLobbyLocalClientId = string.Empty;
            if (client != null)
            {
                await client.DisposeAsync();
            }
        }

        private async void StartOnlineGuestGameFromLobby(OnlineLobbySnapshot snapshot)
        {
            string normalizedRoomCode = NormalizeMultiplayerRoomCode(snapshot.RoomCode);
            if (string.IsNullOrWhiteSpace(normalizedRoomCode))
            {
                return;
            }

            ShowLoadingScreen("Loading game", showProgressBar: true);
            IProgress<double> progress = new LoadingProgressReporter(ReportLoadingProgress);
            progress.Report(0.04);
            List<OnlineLobbySlotSnapshot> assignedSlots = [.. snapshot.Slots.Where(static slot => slot.IsAssigned)];
            byte[] guestColors = [.. assignedSlots.Select((slot, index) => slot.ColorIndex ?? (byte)(index % 8))];
            string[] guestNames = [.. assignedSlots.Select((slot, index) =>
                string.IsNullOrWhiteSpace(slot.Name) ? $"Player{index + 1}" : slot.Name.Trim())];
            string localClientId = string.IsNullOrWhiteSpace(_onlineLobbyLocalClientId)
                ? _menuPresenter?.OnlineClientId ?? _onlineRuntimeClientId
                : _onlineLobbyLocalClientId;
            int localPlayerIndex = assignedSlots.FindIndex(slot =>
                string.Equals(slot.ClientId, localClientId, StringComparison.OrdinalIgnoreCase));
            int hostPlayerIndex = assignedSlots.FindIndex(slot =>
                string.Equals(slot.ClientId, snapshot.HostClientId, StringComparison.OrdinalIgnoreCase));
            _currentOnlineSessionId = normalizedRoomCode;
            _currentOnlineJoinCode = normalizedRoomCode;
            _currentOnlineHostClientId = snapshot.HostClientId;
            _currentOnlinePlayerClientIds = [.. assignedSlots.Select(static slot => slot.ClientId)];
            if (localPlayerIndex < 0 || localPlayerIndex >= assignedSlots.Count)
            {
                HideLoadingScreen();
                MessageBox.Show(
                    this,
                    "The online game started, but this client was not present in the final lobby roster.",
                    "Multiplayer Join Failed",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            string localPlayerName = localPlayerIndex >= 0 && localPlayerIndex < guestNames.Length
                ? guestNames[localPlayerIndex]
                : Environment.UserName;
            string gameServerUrl = string.IsNullOrWhiteSpace(snapshot.GameServerUrl)
                ? _onlineLobbyClient?.ServerUrl ?? _onlineLobbyServerUrl
                : snapshot.GameServerUrl;

            GameDefinition definition = CreateDefinitionWithStartingCapital(1500);
            GameSession guestSession = _sessionManager.CreateSession(definition);
            TaskCompletionSource<object?> firstSnapshotRestored = new(TaskCreationOptions.RunContinuationsAsynchronously);
            void HandleFirstSnapshotRestored(SaveGameMetadata _) => firstSnapshotRestored.TrySetResult(null);
            void HandleFirstSnapshotFailed(Exception exception) => firstSnapshotRestored.TrySetException(
                new InvalidOperationException($"The initial game board could not be restored. {exception.Message}", exception));
            bool firstSnapshotHandlerAttached = false;
            try
            {
                AttachMultiplayerSnapshotMetadataHandler(guestSession);
                guestSession.MultiplayerSnapshotMetadataReceived += HandleFirstSnapshotRestored;
                guestSession.MultiplayerSnapshotRestoreFailed += HandleFirstSnapshotFailed;
                firstSnapshotHandlerAttached = true;

                IProgress<double> renderProgress = MapLoadingProgress(progress, 0.18, 0.58);
                guestSession.AttachRenderer(this, guestColors, guestNames, AppSettingsStore.Current.VisualTheme, renderProgress: renderProgress);
                if (guestSession.Renderer != null)
                {
                    WireRendererRequests(guestSession.Renderer);
                }

                progress.Report(0.62);
                await guestSession.StartSignalRGuestAsync(
                    gameServerUrl,
                    localPlayerId: (byte)localPlayerIndex,
                    playerName: localPlayerName,
                    clientId: localClientId,
                    sessionId: normalizedRoomCode,
                    hostPlayerId: (byte)Math.Max(0, hostPlayerIndex));

                progress.Report(0.72);
                using (CancellationTokenSource firstSnapshotWait = new(TimeSpan.FromSeconds(10)))
                {
                    try
                    {
                        await firstSnapshotRestored.Task.WaitAsync(firstSnapshotWait.Token);
                    }
                    catch (OperationCanceledException) when (firstSnapshotWait.IsCancellationRequested)
                    {
                        throw new TimeoutException("The host connected, but the initial game board was not received. Please rejoin the game.");
                    }
                }

                progress.Report(0.88);
                string claimPayload = JsonSerializer.Serialize(
                    new MultiplayerPlayerManagementCommandPayload((byte)localPlayerIndex, localClientId));
                await guestSession.SendMultiplayerCommandAsync(MultiplayerCommandTypes.PlayerClaimed, claimPayload);

                _menuOverlayRenderer?.Dispose();
                _menuOverlayRenderer = null;
                _menuPresenter?.Dispose();
                _menuPresenter = null;
                StopAutosaveTracking();

                if (_session != null)
                {
                    _sessionManager.CloseSession(_session);
                }

                _session = guestSession;
                _playerColors = guestColors;
                _playerNames = guestNames;
                _session.Renderer?.RenderCurrentState();
                await DisposeOnlineLobbyClientAsync();
                ResetCamera();
                _currentSaveMode = SaveGameMetadata.OnlineGameMode;
                BeginGameRunTracking(slotNumber: null, elapsedSecondsBeforeRun: 0.0);
                ApplyWindowThemeBackground();
                RefreshGameCursor();
                _lastWheelCenter = new Point(Overlay.ActualWidth / 2, Overlay.ActualHeight / 2);
                UpdateViewportCulling();
                ApplyHitTestMode();
                _session.Renderer?.RefreshHudVisibility();
                PrewarmInteractionCache();
                progress.Report(1.0);
                HideLoadingScreen();
            }
            catch (Exception ex)
            {
                _sessionManager.CloseSession(guestSession);
                HideLoadingScreen();
                MessageBox.Show(
                    this,
                    CreateJoinFailureMessage(normalizedRoomCode, ex),
                    "Multiplayer Join Failed",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
            finally
            {
                if (firstSnapshotHandlerAttached)
                {
                    guestSession.MultiplayerSnapshotMetadataReceived -= HandleFirstSnapshotRestored;
                    guestSession.MultiplayerSnapshotRestoreFailed -= HandleFirstSnapshotFailed;
                }
            }
        }

        private static string CreateJoinFailureMessage(string roomCode, Exception exception)
        {
            string message = exception.Message;
            for (Exception? current = exception; current != null; current = current.InnerException)
            {
                if (current is System.Net.Http.HttpRequestException httpException
                    && httpException.StatusCode == System.Net.HttpStatusCode.BadGateway)
                {
                    return $"Unable to join online room {roomCode}.\n\n"
                        + "The selected online service returned 502 Bad Gateway. Check that both players are using the same online server mode and try again.";
                }
            }

            bool refused = message.Contains("actively refused", StringComparison.OrdinalIgnoreCase)
                || message.Contains("connection refused", StringComparison.OrdinalIgnoreCase);
            if (refused)
            {
                return $"Unable to join online room {roomCode}.\n\n"
                    + "No multiplayer setup host is listening at this address. Make sure the host has opened the online setup screen and is using the same room code.";
            }

            return $"Unable to join online room {roomCode}.\n\n{message}";
        }

        private async Task<IReadOnlyList<string>> GetOnlineServerCandidatesAsync(bool quickDiscovery = false)
        {
            AppSettings settings = AppSettingsStore.Current;
            List<string> candidates = [];
            bool useLanDiscovery = settings.OnlineServerMode == OnlineServerMode.LanLocal;

            switch (settings.OnlineServerMode)
            {
                case OnlineServerMode.CustomServer:
                    if (!AddDistinctServerUrl(candidates, settings.OnlineCustomServerUrl))
                    {
                        AddDistinctServerUrl(candidates, MultiplayerServerUrl.DefaultPublicServerUrl);
                    }
                    break;
                case OnlineServerMode.LanLocal:
                    break;
                case OnlineServerMode.PublicServer:
                default:
                    AddDistinctServerUrl(candidates, MultiplayerServerUrl.DefaultPublicServerUrl);
                    break;
            }

            AddDistinctServerUrls(candidates, GetConfiguredOnlineServerUrls());

            if (useLanDiscovery)
            {
                AddDistinctServerUrls(candidates, SignalRMultiplayerServer.GetCandidateUrls(DefaultMultiplayerServerUrl));
                TimeSpan discoveryTimeout = quickDiscovery ? OnlineQuickDiscoveryTimeout : OnlineRunningGameProbeTimeout;
                foreach (string discoveredUrl in await LanMultiplayerDiscovery.DiscoverServersAsync(
                    discoveryTimeout,
                    returnAfterFirstResponse: quickDiscovery))
                {
                    AddDistinctServerUrl(candidates, discoveredUrl);
                }
            }

            return candidates;
        }

        private static IEnumerable<string> GetConfiguredOnlineServerUrls()
        {
            string raw = Environment.GetEnvironmentVariable(MultiplayerServerUrlsEnvironmentVariable) ?? string.Empty;
            return raw.Split([';', ','], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(MultiplayerServerUrl.NormalizeOrEmpty)
                .Where(static url => !string.IsNullOrWhiteSpace(url));
        }

        private static void AddDistinctServerUrls(List<string> candidates, IEnumerable<string> urls)
        {
            foreach (string url in urls)
            {
                AddDistinctServerUrl(candidates, url);
            }
        }

        private static bool AddDistinctServerUrl(List<string> candidates, string url)
        {
            string normalizedUrl = MultiplayerServerUrl.NormalizeOrEmpty(url);
            if (string.IsNullOrWhiteSpace(normalizedUrl)
                || candidates.Any(candidate =>
                    string.Equals(candidate.TrimEnd('/'), normalizedUrl.TrimEnd('/'), StringComparison.OrdinalIgnoreCase)))
            {
                return false;
            }

            candidates.Add(normalizedUrl);
            return true;
        }

        private string GetAdvertisedOnlineServerUrl()
        {
            AppSettings settings = AppSettingsStore.Current;
            if (settings.OnlineServerMode == OnlineServerMode.PublicServer)
            {
                return MultiplayerServerUrl.DefaultPublicServerUrl;
            }

            if (settings.OnlineServerMode == OnlineServerMode.CustomServer)
            {
                string customUrl = MultiplayerServerUrl.NormalizeOrEmpty(settings.OnlineCustomServerUrl);
                if (!string.IsNullOrWhiteSpace(customUrl))
                {
                    return customUrl;
                }

                return MultiplayerServerUrl.DefaultPublicServerUrl;
            }

            if (_onlineSetupServer != null)
            {
                return _onlineSetupServer.AdvertisedUrl;
            }

            return _onlineLobbyClient?.ServerUrl ?? _onlineLobbyServerUrl;
        }

        private async Task<IReadOnlyList<OnlineRunningGameSnapshot>> FindExistingOnlineGamesAsync()
        {
            string clientId = AppSettingsStore.GetOnlineClientId();
            Dictionary<string, OnlineRunningGameSnapshot> gamesByKey = new(StringComparer.OrdinalIgnoreCase);

            async Task<(string ServerUrl, IReadOnlyList<OnlineRunningGameSnapshot> Games)?> QueryServerAsync(string serverUrl)
            {
                try
                {
                    using CancellationTokenSource queryCts = new(OnlineRunningGameProbeTimeout);
                    IReadOnlyList<OnlineRunningGameSnapshot> games =
                        await SignalROnlineLobbyClient.GetRunningGamesForClientAsync(serverUrl, clientId, queryCts.Token);
                    return (serverUrl, games);
                }
                catch
                {
                    // Most candidate ports will not be active; an empty result is not an error for the menu.
                    return null;
                }
            }

            Task<(string ServerUrl, IReadOnlyList<OnlineRunningGameSnapshot> Games)?>[] queries =
            [
                .. (await GetOnlineServerCandidatesAsync())
                    .Select(QueryServerAsync)
            ];

            foreach ((string ServerUrl, IReadOnlyList<OnlineRunningGameSnapshot> Games)? result in await Task.WhenAll(queries))
            {
                if (!result.HasValue)
                {
                    continue;
                }

                (string serverUrl, IReadOnlyList<OnlineRunningGameSnapshot> games) = result.Value;
                foreach (OnlineRunningGameSnapshot game in games)
                {
                    if (string.IsNullOrWhiteSpace(game.ServerUrl))
                    {
                        game.ServerUrl = serverUrl;
                    }

                    string key = $"{game.ServerUrl.TrimEnd('/')}|{game.SessionId}";
                    gamesByKey[key] = game;
                }
            }

            return [.. gamesByKey.Values.OrderByDescending(static game => game.UpdatedUtc)];
        }

        private async Task<OnlineJoinResult> TryStartOnlineRunningGameFromCodeAsync(string roomCode)
        {
            OnlineRunningGameProbeResult result = await FindOnlineRunningGameByCodeAsync(roomCode);
            if (result.Game != null)
            {
                return TryStartOnlineGuestGameFromRunningGame(result.Game, showWarnings: false);
            }

            if (result.Failure != null)
            {
                MessageBox.Show(
                    this,
                    CreateJoinFailureMessage(roomCode, result.Failure),
                    "Multiplayer Join Failed",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return OnlineJoinResult.ConnectionFailed;
            }

            return result.Result;
        }

        private async Task<OnlineRunningGameProbeResult> FindOnlineRunningGameByCodeAsync(
            string roomCode,
            IReadOnlyList<string>? candidates = null)
        {
            candidates ??= await GetOnlineServerCandidatesAsync(quickDiscovery: true);
            if (candidates.Count == 0)
            {
                return OnlineRunningGameProbeResult.NotFound();
            }

            OnlineRunningGameProbeResult[] results = await Task.WhenAll(
                candidates.Select(serverUrl => ProbeOnlineRunningGameByCodeAsync(serverUrl, roomCode)));

            return results.FirstOrDefault(static result => result.Game != null)
                ?? results.FirstOrDefault(static result => result.Failure != null)
                ?? OnlineRunningGameProbeResult.NotFound();
        }

        private static async Task<OnlineRunningGameProbeResult> ProbeOnlineRunningGameByCodeAsync(
            string serverUrl,
            string roomCode)
        {
            try
            {
                using CancellationTokenSource queryCts = new(OnlineRunningGameProbeTimeout);
                OnlineRunningGameSnapshot game =
                    await SignalROnlineLobbyClient.GetRunningGameAsync(serverUrl, roomCode, queryCts.Token);
                if (string.IsNullOrWhiteSpace(game.ServerUrl))
                {
                    game.ServerUrl = serverUrl;
                }

                return OnlineRunningGameProbeResult.Found(game);
            }
            catch (Exception ex)
            {
                if (IsRunningGameNotFoundException(ex)
                    || IsSetupHostUnavailableException(ex)
                    || IsOnlineProbeTimeoutException(ex))
                {
                    return OnlineRunningGameProbeResult.NotFound();
                }

                return OnlineRunningGameProbeResult.Failed(ex);
            }
        }

        private sealed class OnlineRunningGameProbeResult
        {
            private OnlineRunningGameProbeResult(
                OnlineJoinResult result,
                OnlineRunningGameSnapshot? game = null,
                Exception? failure = null)
            {
                Result = result;
                Game = game;
                Failure = failure;
            }

            public OnlineJoinResult Result { get; }

            public OnlineRunningGameSnapshot? Game { get; }

            public Exception? Failure { get; }

            public static OnlineRunningGameProbeResult Found(OnlineRunningGameSnapshot game)
                => new(OnlineJoinResult.Joined, game);

            public static OnlineRunningGameProbeResult NotFound()
                => new(OnlineJoinResult.NotFound);

            public static OnlineRunningGameProbeResult Failed(Exception failure)
                => new(OnlineJoinResult.ConnectionFailed, failure: failure);
        }

        private void StartOnlineGuestGameFromRunningGame(OnlineRunningGameSnapshot runningGame)
        {
            _ = TryStartOnlineGuestGameFromRunningGame(runningGame, showWarnings: true);
        }

        private OnlineJoinResult TryStartOnlineGuestGameFromRunningGame(OnlineRunningGameSnapshot runningGame, bool showWarnings)
        {
            if (TryResolveRunningGameAssignedClientId(runningGame, allowPersistentFallback: false, out string assignedClientId))
            {
                _onlineLobbyLocalClientId = assignedClientId;
                StartOnlineGuestGameFromRunningGameSnapshot(runningGame);
                return OnlineJoinResult.Joined;
            }

            List<int> claimableSlots = [.. runningGame.Slots
                .Select((slot, index) => (slot, index))
                .Where(static item =>
                    item.slot.IsAssigned
                    && !item.slot.IsDeleted
                    && string.IsNullOrWhiteSpace(item.slot.ClientId))
                .Select(static item => item.index)];

            if (claimableSlots.Count == 1)
            {
                ClaimAbandonedRunningGameSlot(runningGame, claimableSlots[0]);
                return OnlineJoinResult.Joined;
            }

            if (claimableSlots.Count > 1)
            {
                _menuPresenter?.ShowClaimAbandonedPlayerScreen(runningGame, claimableSlots, ClaimAbandonedRunningGameSlot);
                return OnlineJoinResult.Joined;
            }

            if (TryResolveRunningGameAssignedClientId(runningGame, allowPersistentFallback: true, out assignedClientId))
            {
                _onlineLobbyLocalClientId = assignedClientId;
                StartOnlineGuestGameFromRunningGameSnapshot(runningGame);
                return OnlineJoinResult.Joined;
            }

            if (showWarnings)
            {
                _menuPresenter?.ShowOnlineJoinRejectedScreen();
            }

            return OnlineJoinResult.NotAllowed;
        }

        private void ClaimAbandonedRunningGameSlot(OnlineRunningGameSnapshot runningGame, int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= runningGame.Slots.Count)
            {
                _menuPresenter?.ShowOnlineJoinRejectedScreen();
                return;
            }

            OnlineLobbySlotSnapshot slot = runningGame.Slots[slotIndex];
            if (!slot.IsAssigned || slot.IsDeleted || !string.IsNullOrWhiteSpace(slot.ClientId))
            {
                _menuPresenter?.ShowOnlineJoinRejectedScreen();
                return;
            }

            slot.ClientId = _onlineRuntimeClientId;
            slot.IsConnected = true;
            _onlineLobbyLocalClientId = _onlineRuntimeClientId;
            StartOnlineGuestGameFromRunningGameSnapshot(runningGame);
        }

        private void StartOnlineGuestGameFromRunningGameSnapshot(OnlineRunningGameSnapshot runningGame)
        {
            string joinCode = NormalizeMultiplayerRoomCode(
                string.IsNullOrWhiteSpace(runningGame.PublicJoinCode)
                    ? runningGame.SessionId
                    : runningGame.PublicJoinCode);
            OnlineLobbySnapshot snapshot = new()
            {
                RoomCode = joinCode,
                HostClientId = runningGame.HostClientId,
                GameServerUrl = runningGame.ServerUrl,
                Slots = [.. runningGame.Slots]
            };
            StartOnlineGuestGameFromLobby(snapshot);
        }

        private bool TryResolveRunningGameAssignedClientId(
            OnlineRunningGameSnapshot runningGame,
            bool allowPersistentFallback,
            out string clientId)
        {
            clientId = string.Empty;
            OnlineLobbySlotSnapshot? slot = runningGame.Slots.FirstOrDefault(slot =>
                slot.IsAssigned
                && !slot.IsDeleted
                && string.Equals(slot.ClientId?.Trim(), _onlineRuntimeClientId, StringComparison.OrdinalIgnoreCase));
            if (slot == null && allowPersistentFallback)
            {
                string persistentClientId = AppSettingsStore.GetOnlineClientId();
                slot = runningGame.Slots.FirstOrDefault(slot =>
                    slot.IsAssigned
                    && !slot.IsDeleted
                    && OnlineClientIdMatches(slot.ClientId, persistentClientId));
            }

            if (string.IsNullOrWhiteSpace(slot?.ClientId))
            {
                return false;
            }

            clientId = slot.ClientId;
            return true;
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

        private async Task RegisterCurrentOnlineRunningGameAsync()
        {
            if (_session == null
                || !_session.Multiplayer.IsHost
                || !string.Equals(_currentSaveMode, SaveGameMetadata.OnlineGameMode, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            OnlineRunningGameSnapshot snapshot = CreateCurrentOnlineRunningGameSnapshot();
            if (string.IsNullOrWhiteSpace(snapshot.SessionId))
            {
                return;
            }

            try
            {
                await _session.RegisterOnlineRunningGameAsync(snapshot);
                string joinCode = NormalizeMultiplayerRoomCode(_currentOnlineJoinCode);
                if (!string.IsNullOrWhiteSpace(joinCode)
                    && !string.Equals(joinCode, snapshot.SessionId, StringComparison.OrdinalIgnoreCase))
                {
                    await _session.RegisterOnlineRunningGameAliasAsync(joinCode, snapshot);
                }
            }
            catch
            {
                // Rejoin advertisement is best-effort; gameplay should continue even if it fails.
            }
        }

        private OnlineRunningGameSnapshot CreateCurrentOnlineRunningGameSnapshot()
        {
            int playerCount = _session?.State.NPlayers ?? _playerNames.Length;
            string[] names = GetActivePlayerNames();
            byte[] colors = GetActivePlayerColors();
            string[] clientIds = EnsureOnlinePlayerClientIds(playerCount);
            string saveName = _currentSaveSlot.HasValue
                ? SaveSlotService.GetSlot(_currentSaveSlot.Value).Metadata?.SaveName ?? $"Save Slot {_currentSaveSlot.Value}"
                : _pendingInitialSaveName ?? "Unsaved Online Game";

            return new OnlineRunningGameSnapshot
            {
                SessionId = NormalizeMultiplayerRoomCode(_currentOnlineSessionId),
                PublicJoinCode = NormalizeMultiplayerRoomCode(
                    string.IsNullOrWhiteSpace(_currentOnlineJoinCode)
                        ? _currentOnlineSessionId
                        : _currentOnlineJoinCode),
                SaveName = saveName,
                HostClientId = string.IsNullOrWhiteSpace(_currentOnlineHostClientId)
                    ? _onlineRuntimeClientId
                    : _currentOnlineHostClientId,
                ServerUrl = GetAdvertisedOnlineServerUrl(),
                UpdatedUtc = DateTime.UtcNow,
                Slots =
                [
                    .. Enumerable.Range(0, playerCount).Select(index => new OnlineLobbySlotSnapshot
                    {
                        IsAssigned = true,
                        IsConnected = index == _session?.Multiplayer.LocalPlayerId
                            || (_session?.Multiplayer.IsConnected((byte)index) ?? false),
                        IsDeleted = _session?.State.IsPlayerGloballyBankrupt((byte)index) == true,
                        ClientId = index < clientIds.Length ? clientIds[index] : string.Empty,
                        Name = index < names.Length ? names[index] : $"Player{index + 1}",
                        ColorIndex = index < colors.Length ? colors[index] : (byte)(index % 8)
                    })
                ]
            };
        }

        private string[] EnsureOnlinePlayerClientIds(int playerCount)
        {
            string[] clientIds = new string[playerCount];
            for (int i = 0; i < playerCount; ++i)
            {
                clientIds[i] = i < _currentOnlinePlayerClientIds.Length ? _currentOnlinePlayerClientIds[i] : string.Empty;
            }

            string localClientId = _onlineRuntimeClientId;
            if (_session?.Multiplayer.IsEnabled == true)
            {
                int localIndex = _session.Multiplayer.LocalPlayerId;
                if (localIndex >= 0 && localIndex < clientIds.Length && string.IsNullOrWhiteSpace(clientIds[localIndex]))
                {
                    clientIds[localIndex] = localClientId;
                }
            }
            else if (clientIds.Length > 0 && string.IsNullOrWhiteSpace(clientIds[0]))
            {
                clientIds[0] = localClientId;
            }

            _currentOnlinePlayerClientIds = clientIds;
            return clientIds;
        }

        private async Task StartLoadedOnlineHostAsync(SaveGameMetadata? metadata)
        {
            if (_session == null)
            {
                return;
            }

            string localClientId = _onlineRuntimeClientId;
            int playerCount = _session.State.NPlayers;
            string[] clientIds = EnsureOnlinePlayerClientIds(playerCount);
            int localPlayerIndex = Array.FindIndex(clientIds, id =>
                string.Equals(id, localClientId, StringComparison.OrdinalIgnoreCase));
            if (localPlayerIndex < 0)
            {
                localPlayerIndex = Array.FindIndex(clientIds, id =>
                    string.Equals(id, _currentOnlineHostClientId, StringComparison.OrdinalIgnoreCase));
            }

            if (localPlayerIndex < 0)
            {
                localPlayerIndex = 0;
                clientIds[0] = localClientId;
            }

            _currentOnlineHostClientId = string.IsNullOrWhiteSpace(clientIds[localPlayerIndex])
                ? localClientId
                : clientIds[localPlayerIndex];
            clientIds[localPlayerIndex] = _currentOnlineHostClientId;
            _currentOnlinePlayerClientIds = clientIds;

            try
            {
                _onlineSetupServer ??= await SignalRMultiplayerServer.StartAsync(DefaultMultiplayerServerUrl);
                _onlineLobbyServerUrl = _onlineSetupServer.Url;
                await AssignFreshOnlineSessionCodeAsync(_onlineSetupServer.Url);
                string playerName = localPlayerIndex < _playerNames.Length ? _playerNames[localPlayerIndex] : Environment.UserName;
                bool started = await StartOnlineHostSessionAsync(_currentOnlineSessionId, (byte)localPlayerIndex, playerName);
                if (started)
                {
                    await RegisterCurrentOnlineRunningGameAsync();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    this,
                    $"The online save loaded locally, but it could not be advertised for rejoining.\n\n{ex.Message}",
                    "Online Rejoin Hosting Failed",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
        }

        private static string NormalizeMultiplayerRoomCode(string roomCode)
        {
            return string.IsNullOrWhiteSpace(roomCode)
                ? "DEFAULT"
                : new string(roomCode.Where(char.IsLetterOrDigit).Select(char.ToUpperInvariant).Take(12).ToArray());
        }

        private void AttachMultiplayerSnapshotMetadataHandler(GameSession session)
        {
            session.MultiplayerSnapshotMetadataReceived -= HandleMultiplayerSnapshotMetadataReceived;
            session.MultiplayerHostDisconnected -= HandleMultiplayerHostDisconnected;
            session.MultiplayerCommandReceived -= HandleMainWindowMultiplayerCommandReceived;
            session.MultiplayerSnapshotMetadataReceived += HandleMultiplayerSnapshotMetadataReceived;
            session.MultiplayerHostDisconnected += HandleMultiplayerHostDisconnected;
            session.MultiplayerCommandReceived += HandleMainWindowMultiplayerCommandReceived;
        }

        private void HandleMainWindowMultiplayerCommandReceived(MultiplayerCommandMessage command)
        {
            if (_session == null)
            {
                return;
            }

            switch (command.CommandType)
            {
                case MultiplayerCommandTypes.PlayerKicked:
                    HandlePlayerKickedCommand(command);
                    break;
                case MultiplayerCommandTypes.PlayerClaimed:
                    HandlePlayerClaimedCommand(command);
                    break;
            }
        }

        private void HandlePlayerKickedCommand(MultiplayerCommandMessage command)
        {
            if (_session == null || command.PlayerId != _session.Multiplayer.HostPlayerId)
            {
                return;
            }

            MultiplayerPlayerManagementCommandPayload? payload =
                TryDeserializeCommandPayload<MultiplayerPlayerManagementCommandPayload>(command.PayloadJson);
            if (payload == null
                || payload.PlayerId >= _currentOnlinePlayerClientIds.Length
                || string.IsNullOrWhiteSpace(payload.ClientId))
            {
                return;
            }

            _currentOnlinePlayerClientIds[payload.PlayerId] = string.Empty;

            _session.MarkPlayerDisconnected(payload.PlayerId);

            bool kickedThisClient = _session.Multiplayer.LocalPlayerId == payload.PlayerId
                && (OnlineClientIdMatches(payload.ClientId, _onlineRuntimeClientId)
                    || OnlineClientIdMatches(payload.ClientId, AppSettingsStore.GetOnlineClientId()));
            if (!kickedThisClient)
            {
                return;
            }

            Dispatcher.BeginInvoke(async () =>
            {
                await QuitToMainMenuCoreAsync();
                _menuPresenter?.ShowOnlineKickedScreen();
            });
        }

        private async void HandlePlayerClaimedCommand(MultiplayerCommandMessage command)
        {
            if (_session?.Multiplayer.IsHost != true)
            {
                return;
            }

            MultiplayerPlayerManagementCommandPayload? payload =
                TryDeserializeCommandPayload<MultiplayerPlayerManagementCommandPayload>(command.PayloadJson);
            if (payload == null
                || payload.PlayerId != command.PlayerId
                || payload.PlayerId >= _session.State.NPlayers
                || _session.State.IsPlayerGloballyBankrupt(payload.PlayerId)
                || string.IsNullOrWhiteSpace(payload.ClientId))
            {
                return;
            }

            string[] clientIds = EnsureOnlinePlayerClientIds(_session.State.NPlayers);
            string existingClientId = payload.PlayerId < clientIds.Length ? clientIds[payload.PlayerId] : string.Empty;
            if (!string.IsNullOrWhiteSpace(existingClientId)
                && !OnlineClientIdMatches(existingClientId, payload.ClientId)
                && !OnlineClientIdMatches(payload.ClientId, existingClientId))
            {
                return;
            }

            clientIds[payload.PlayerId] = payload.ClientId.Trim();
            _currentOnlinePlayerClientIds = clientIds;
            _session.MarkPlayerConnected(payload.PlayerId);
            await RegisterCurrentOnlineRunningGameAsync();
        }

        private static T? TryDeserializeCommandPayload<T>(string payloadJson)
        {
            try
            {
                return JsonSerializer.Deserialize<T>(payloadJson);
            }
            catch (JsonException)
            {
                return default;
            }
            catch (NotSupportedException)
            {
                return default;
            }
        }

        private void HandleMultiplayerSnapshotMetadataReceived(SaveGameMetadata metadata)
        {
            if (_session == null || metadata.PlayerNames.Length == 0 || metadata.PlayerColors.Length == 0)
            {
                return;
            }

            bool sameNames = _playerNames.SequenceEqual(metadata.PlayerNames);
            bool sameColors = _playerColors.SequenceEqual(metadata.PlayerColors);
            if (sameNames && sameColors)
            {
                return;
            }

            ApplyLoadedPlayerMetadata(_session.State, metadata);
            _session.AttachRenderer(this, _playerColors, _playerNames, AppSettingsStore.Current.VisualTheme);
            if (_session.Renderer != null)
            {
                WireRendererRequests(_session.Renderer);
            }

            RefreshGameCursor();
            UpdateViewportCulling();
            ApplyHitTestMode();
        }

        private async void HandleMultiplayerHostDisconnected(string _)
        {
            if (_session?.Renderer?.IsMultiplayerGuest != true)
            {
                return;
            }

            await QuitToMainMenuCoreAsync();
            _menuPresenter?.ShowOnlineGameHostLeftScreen();
        }

        private static GameDefinition CreateDefinitionWithStartingCapital(int startingCapital)
        {
            GameDefinition classic = ClassicGameDefinition.CreateClassic();
            return new GameDefinition(
                classic.Name,
                startingCapital,
                classic.StartSpaceIndex,
                classic.Spaces,
                classic.Blocks,
                classic.ChanceDeck,
                classic.CommunityChestDeck);
        }

        private void Update()
        {
            if (HasActiveUiOverlay() && !HasActiveWorldChoiceOverlay())
            {
                _cameraInputTimer.Stop();
                return;
            }

            bool shiftDown = IsFastModifierDown();

            double dx = 0;
            double dy = 0;

            double panStep = AppSettingsStore.Current.CameraPanPixelsPerTick;
            double fastPanStep = panStep * AppSettingsStore.Current.CameraFastPanMultiplier;

            if (IsKeyDownForAction(GameKeyBindingAction.CameraPanUp)) dy += shiftDown ? fastPanStep : panStep;
            if (IsKeyDownForAction(GameKeyBindingAction.CameraPanDown)) dy -= shiftDown ? fastPanStep : panStep;
            if (IsKeyDownForAction(GameKeyBindingAction.CameraPanLeft)) dx += shiftDown ? fastPanStep : panStep;
            if (IsKeyDownForAction(GameKeyBindingAction.CameraPanRight)) dx -= shiftDown ? fastPanStep : panStep;

            if (dx != 0 || dy != 0)
            {
                NotifyAutorollCameraControlUsed();
                Pan(dx, dy);
            }

            double zoom = 1.0;

            double zoomStep = shiftDown
                ? AppSettingsStore.Current.KeyboardFastZoomFactor
                : AppSettingsStore.Current.KeyboardZoomFactor;

            if (IsKeyDownForAction(GameKeyBindingAction.CameraZoomIn)) zoom *= zoomStep;
            if (IsKeyDownForAction(GameKeyBindingAction.CameraZoomOut)) zoom /= zoomStep;
            if (zoom != 1.0)
            {
                NotifyAutorollCameraControlUsed();
                Zoom(zoom, new(Overlay.ActualWidth / 2, Overlay.ActualHeight / 2));
            }

            ApplyPendingWheelZoom();
            UpdateCameraInputTimerState();
        }

        private void ApplyPendingWheelZoom()
        {
            if (Math.Abs(_pendingWheelSteps) < WheelEpsilon)
            {
                _pendingWheelSteps = 0;
                return;
            }

            double step = Math.Sign(_pendingWheelSteps) * Math.Min(Math.Abs(_pendingWheelSteps), AppSettingsStore.Current.MouseWheelStepsPerTick);
            _pendingWheelSteps -= step;

            double zoomFactor = Math.Pow(AppSettingsStore.Current.MouseWheelZoomFactor, step);
            Zoom(zoomFactor, _lastWheelCenter);
        }

        private void MainWindow_KeyDown(object? sender, KeyEventArgs e)
        {
            Key key = GetEffectiveKey(e);
            if (key == Key.None)
            {
                return;
            }

            if (_saveLoadOverlayRoot != null)
            {
                return;
            }

            bool ctrlDown = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
            bool shiftDown = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);

            if (IsMenuActive && !HasActiveUiOverlay())
            {
                if (_menuPresenter?.TryHandleKey(e.Key, Keyboard.Modifiers, e.IsRepeat) == true)
                {
                    e.Handled = true;
                    return;
                }

                if (e.Key == Key.F11)
                {
                    ToggleFullScreen();
                    e.Handled = true;
                    return;
                }

                return;
            }

            if (IsTokenMovementInteractionLocked() && IsBlockedDuringTokenMovement(key: e.Key))
            {
                if (!TryResolveTokenMovementInteractionBlock())
                {
                    e.Handled = true;
                    return;
                }
            }

            if (!HasActiveUiOverlay() && _session?.Renderer?.IsChatTextInputFocused == true)
            {
                if (_session.Renderer.TryHandleChatKey(
                    key,
                    MapConfiguredNavigationKey(e.Key),
                    Keyboard.Modifiers,
                    e.IsRepeat,
                    isToggleKey: false))
                {
                    e.Handled = true;
                    return;
                }

                if (e.Key == Key.F11)
                {
                    ToggleFullScreen();
                    e.Handled = true;
                    return;
                }

                if (e.Key != Key.Escape)
                {
                    return;
                }
            }

            if (!ctrlDown && IsActionKey(key, GameKeyBindingAction.ToggleHud) && _session?.Renderer != null)
            {
                ToggleHudVisibility();
                e.Handled = true;
                return;
            }

            if (!ctrlDown && IsActionKey(e.Key, GameKeyBindingAction.EventLog))
            {
                GameVisuals? eventLogRenderer = GetActiveUiOverlayRenderer() ?? _session?.Renderer;
                bool forceFullEventLog = shiftDown || HasActiveUiOverlay() || HasActiveWorldChoiceOverlay();
                if (eventLogRenderer?.TryHandleEventLogHotkey(forceFullEventLog, e.IsRepeat) == true)
                {
                    e.Handled = true;
                    return;
                }
            }

            if (!HasActiveUiOverlay()
                && !HasActiveWorldChoiceOverlay()
                && _session?.Renderer?.TryHandleChatKey(
                    key,
                    MapConfiguredNavigationKey(e.Key),
                    Keyboard.Modifiers,
                    e.IsRepeat,
                    IsActionKey(key, GameKeyBindingAction.Chat)
                        && !Keyboard.Modifiers.HasFlag(ModifierKeys.Control)
                        && !Keyboard.Modifiers.HasFlag(ModifierKeys.Alt)) == true)
            {
                e.Handled = true;
                return;
            }

            if (HasActiveWorldChoiceOverlay())
            {
                if (IsCameraKeyboardControlKey(e.Key))
                {
                    return;
                }

                if (e.Key == Key.Escape)
                {
                    _session?.Renderer?.ClearWorldChoiceOverlay();
                    e.Handled = true;
                    return;
                }

                if (IsActionKey(e.Key, GameKeyBindingAction.ResetCamera))
                {
                    if (!e.IsRepeat)
                    {
                        NotifyAutorollCameraControlUsed();
                        ResetCamera();
                    }

                    e.Handled = true;
                    return;
                }

                if (e.Key == Key.F11)
                {
                    ToggleFullScreen();
                    e.Handled = true;
                    return;
                }

                if (e.IsRepeat)
                {
                    e.Handled = true;
                    return;
                }

                if (_session?.Renderer?.TryHandleWorldChoiceOverlayKey(MapConfiguredNavigationKey(e.Key), Keyboard.Modifiers) == true)
                {
                    e.Handled = true;
                    return;
                }

                e.Handled = true;
                return;
            }

            if (!HasActiveUiOverlay()
                && KeyboardSelectionNavigationEnabled()
                && _session?.Renderer?.TryHandleArmageddonNavigationKey(MapConfiguredNavigationKey(e.Key), Keyboard.Modifiers, e.IsRepeat) == true)
            {
                e.Handled = true;
                return;
            }

            if (!HasActiveUiOverlay() && IsTextInputFocused())
            {
                if (e.Key == Key.F11)
                {
                    ToggleFullScreen();
                    e.Handled = true;
                }

                return;
            }

            if (!ctrlDown && IsActionKey(e.Key, GameKeyBindingAction.Autoroll))
            {
                if (e.IsRepeat)
                {
                    e.Handled = true;
                    return;
                }

                if (shiftDown)
                {
                    if (_session?.TryCancelAutoroll() == true)
                    {
                        e.Handled = true;
                        return;
                    }
                }
                else if (_session?.TryTogglePausedAutoroll() == true)
                {
                    e.Handled = true;
                    return;
                }
            }

            GameVisuals? overlayRenderer = GetActiveUiOverlayRenderer();
            if (overlayRenderer != null)
            {
                if (ctrlDown
                    && key == Key.D
                    && (_keysDown.Contains(Key.D5) || _keysDown.Contains(Key.NumPad5))
                    && overlayRenderer.TryUnlockSettingsCheats())
                {
                    e.Handled = true;
                    return;
                }

                if (overlayRenderer.TryHandleSettingsResetHotkey(key, Keyboard.Modifiers))
                {
                    e.Handled = true;
                    return;
                }

                if (overlayRenderer.TryHandleSettingsRebindKey(key, Keyboard.Modifiers))
                {
                    e.Handled = true;
                    return;
                }

                Key mappedNavigationKey = MapConfiguredNavigationKey(e.Key);
                bool textInputFocused = IsTextInputFocused();
                if (key == Key.Escape)
                {
                    if (overlayRenderer.TryHandleActiveUiOverlayEscapeKey())
                    {
                        e.Handled = true;
                        return;
                    }

                    overlayRenderer.TryCloseActiveUiOverlay(UiOverlayCloseReason.EscapeKey);
                    e.Handled = true;
                    return;
                }

                if (textInputFocused && key is not Key.Return and not Key.Enter)
                {
                    return;
                }

                if (overlayRenderer.TryHandleActiveAuctionOverlayKey(mappedNavigationKey, Keyboard.Modifiers, e.IsRepeat))
                {
                    e.Handled = true;
                    return;
                }

                if (overlayRenderer.TryHandleActiveInformationOverlayKey(mappedNavigationKey, Keyboard.Modifiers, e.IsRepeat))
                {
                    e.Handled = true;
                    return;
                }

                if (key == Key.Return || key == Key.Enter)
                {
                    if (e.IsRepeat)
                    {
                        e.Handled = true;
                        return;
                    }

                    if (overlayRenderer.TryHandleActiveUiOverlayEnterKey())
                    {
                        e.Handled = true;
                        return;
                    }

                    if (overlayRenderer.BeginSelectedButtonKeyboardPress())
                    {
                        e.Handled = true;
                        return;
                    }
                }

                if (IsConfiguredNavigationKey(key))
                {
                    if (e.IsRepeat)
                    {
                        e.Handled = true;
                        return;
                    }

                    if (overlayRenderer.TryHandleActiveCardDisplaySelectionKey(mappedNavigationKey, Keyboard.Modifiers))
                    {
                        e.Handled = true;
                        return;
                    }
                }

                if (key == Key.R || key == Key.Tab)
                {
                    e.Handled = true;
                    return;
                }
            }

            if (IsActionKey(e.Key, GameKeyBindingAction.Settings))
            {
                PauseAutorollForKeyboardInteraction();
                if (_session?.Renderer?.TryActivateHudSettingsButton() != true)
                {
                    _session?.Renderer?.ShowUiOverlay();
                }
                e.Handled = true;
                return;
            }

            if (IsActionGesture(e.Key, Keyboard.Modifiers, GameKeyBindingAction.SaveGame))
            {
                SaveSession();
                e.Handled = true;
                return;
            }

            if (!HasActiveUiOverlay() && (e.Key == Key.Return || e.Key == Key.Enter))
            {
                if (e.IsRepeat)
                {
                    e.Handled = true;
                    return;
                }

                PauseAutorollForSelectedButtonActivation();
                if (_session?.Renderer?.BeginSelectedButtonKeyboardPress() == true)
                {
                    e.Handled = true;
                }

                return;
            }

            if (!HasActiveUiOverlay())
            {
                bool isHudActionHotkey = IsHudActionHotkey(e.Key);
                if (isHudActionHotkey && e.IsRepeat)
                {
                    e.Handled = true;
                    return;
                }

                if (isHudActionHotkey)
                {
                    PauseAutorollForKeyboardInteraction();
                    bool handledHudAction = TryHandleHudActionHotkey(e.Key);

                    if (handledHudAction)
                    {
                        e.Handled = true;
                        return;
                    }
                }
            }

            if (TryHandleTabTokenHotkey(key, Keyboard.Modifiers, e.IsRepeat))
            {
                e.Handled = true;
                return;
            }

            if (!HasActiveUiOverlay() && KeyboardSelectionNavigationEnabled() && IsActionKey(e.Key, GameKeyBindingAction.BoardFocus))
            {
                if (e.IsRepeat)
                {
                    e.Handled = true;
                    return;
                }

                PauseAutorollForKeyboardInteraction();
                if (_session?.Renderer != null
                    && _session.Renderer.TryGetSelectedButtonOriginBoard(out Board? selectedBoard)
                    && selectedBoard != null)
                {
                    FocusCameraOnBoard(selectedBoard, _session.Renderer.IsSelectedButtonOnPresentBoard(), forceCenter: true, fitToBoard: true);
                }
                else
                {
                    _session?.Renderer?.TryRestoreLastSelectedWorldButton();
                }

                e.Handled = true;
                return;
            }

            if (!HasActiveUiOverlay() && IsActionKey(e.Key, GameKeyBindingAction.CardFocus))
            {
                if (e.IsRepeat)
                {
                    e.Handled = true;
                    return;
                }

                PauseAutorollForKeyboardInteraction();
                bool handledHudCardKey = _session?.Renderer?.TrySyncHudTimelineToSelectedBoard() == true;
                if (!handledHudCardKey && KeyboardSelectionNavigationEnabled())
                {
                    handledHudCardKey = _session?.Renderer?.TryHandleHudCardFocusRequest() == true;
                }

                if (handledHudCardKey)
                {
                    e.Handled = true;
                    return;
                }
            }

            if (!HasActiveUiOverlay()
                && KeyboardSelectionNavigationEnabled()
                && !(_session?.Renderer?.TryGetSelectedButtonOriginBoard(out _) == true)
                && TryGetHudCardHotkeyIndex(e.Key, out int hudCardIndex))
            {
                PauseAutorollForKeyboardInteraction();
                if (_session?.Renderer?.TryQuickSelectHudCard(hudCardIndex) == true)
                {
                    e.Handled = true;
                    return;
                }
            }

            if (!HasActiveUiOverlay() && IsSelectionNavigationKey(e.Key))
            {
                if (e.IsRepeat)
                {
                    e.Handled = true;
                    return;
                }

                PauseAutorollForKeyboardInteraction();
                if (KeyboardSelectionNavigationEnabled()
                    && _session?.Renderer?.TryHandleHudSelectionKey(MapConfiguredNavigationKey(e.Key), Keyboard.Modifiers) == true)
                {
                    e.Handled = true;
                    return;
                }

                Board? previousBoard = null;
                if (KeyboardSelectionNavigationEnabled() && _session?.Renderer != null)
                {
                    _session.Renderer.TryGetSelectedButtonOriginBoard(out previousBoard);
                }

                if (_session?.Renderer?.TryHandleSelectionNavigationKey(MapConfiguredNavigationKey(e.Key), Keyboard.Modifiers) == true)
                {
                    FocusCameraOnSelectedBoardChange(previousBoard);
                    e.Handled = true;
                    return;
                }
            }

            if (IsActionKey(e.Key, GameKeyBindingAction.ResetCamera))
            {
                if (e.IsRepeat)
                {
                    e.Handled = true;
                    return;
                }

                NotifyAutorollCameraControlUsed();
                ResetCamera();
                e.Handled = true;
                return;
            }

            if (key == Key.F11)
            {
                ToggleFullScreen();
                e.Handled = true;
            }
        }

        private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            Key key = GetEffectiveKey(e);
            if (IsActionGesture(key, Keyboard.Modifiers, GameKeyBindingAction.CloseGame))
            {
                RequestQuitToDesktop();
                e.Handled = true;
                return;
            }

            if (_saveLoadOverlayRoot == null
                && !IsMenuActive
                && !HasActiveUiOverlay()
                && _session?.Renderer?.IsChatTextInputFocused == true)
            {
                if (key == Key.Tab)
                {
                    _session.Renderer.TryReleaseChatTextInput(selectActiveChannelButton: true);
                    e.Handled = true;
                    return;
                }

                if (key == Key.Escape)
                {
                    _session.Renderer.TryReleaseChatTextInput(selectActiveChannelButton: true);
                    PauseAutorollForKeyboardInteraction();
                    if (_session.Renderer.TryActivateHudSettingsButton() != true)
                    {
                        _session.Renderer.ShowSettingsOverlay();
                    }

                    e.Handled = true;
                    return;
                }
            }

            if (_saveLoadOverlayRoot == null
                && !IsMenuActive
                && !HasActiveUiOverlay()
                && _session?.Renderer?.IsChatTextInputFocused != true
                && !IsTextInputFocused()
                && TryHandleTabTokenHotkey(key, Keyboard.Modifiers, e.IsRepeat))
            {
                e.Handled = true;
            }
        }

        private void Window_KeyDown(object sender, KeyEventArgs e)
        {
            if (_saveLoadOverlayRoot != null)
            {
                return;
            }

            if (IsMenuActive && !HasActiveUiOverlay())
            {
                return;
            }

            if (HasActiveWorldChoiceOverlay() && !IsWorldChoiceCameraControlKey(e.Key))
            {
                return;
            }

            if (HasActiveUiOverlay() && !HasActiveWorldChoiceOverlay())
            {
                if (IsTextInputFocused())
                {
                    return;
                }

                if (e.Key == Key.Escape)
                {
                    return;
                }

                Key key = GetEffectiveKey(e);
                GameVisuals? overlayRenderer = GetActiveUiOverlayRenderer();
                if (overlayRenderer?.TryHandleSettingsResetHotkey(key, Keyboard.Modifiers) == true)
                {
                    e.Handled = true;
                    return;
                }

                if (overlayRenderer?.TryHandleSettingsRebindKey(key, Keyboard.Modifiers) == true)
                {
                    e.Handled = true;
                    return;
                }

                if (IsCameraKeyboardControlKey(e.Key) || e.Key == Key.Tab)
                {
                    e.Handled = true;
                    return;
                }
            }

            if (!HasActiveUiOverlay() && IsTextInputFocused())
            {
                return;
            }

            _keysDown.Add(e.Key);
            UpdateCameraInputTimerState();
        }

        private void Window_KeyUp(object sender, KeyEventArgs e)
        {
            _keysDown.Remove(e.Key);

            if (e.Key is Key.Return or Key.Enter or Key.Space)
            {
                if (IsMenuActive && !HasActiveUiOverlay())
                {
                    _menuPresenter?.EndKeyboardPress();
                }
                else
                {
                    GameVisuals? overlayRenderer = GetActiveUiOverlayRenderer();
                    if (overlayRenderer != null)
                    {
                        overlayRenderer.EndSelectedButtonKeyboardPress();
                    }
                    else
                    {
                        _session?.Renderer?.EndSelectedButtonKeyboardPress();
                    }
                }
            }

            UpdateCameraInputTimerState();
        }

        private void Window_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (IsMenuActive && !HasActiveUiOverlay())
            {
                return;
            }

            if (!TryResolveTokenMovementInteractionBlock())
            {
                e.Handled = true;
                return;
            }

            if (HasActiveWorldChoiceOverlay())
            {
                return;
            }

            PauseAutorollForPointerInteraction(e.OriginalSource as DependencyObject);
            _session?.Renderer?.UpdateSelectedButtonFromPointerSource(e.OriginalSource as DependencyObject);
        }

        private void Window_PreviewMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (GetActiveUiOverlayRenderer()?.TryHandleSettingsRebindMouse(e.ChangedButton) == true)
            {
                e.Handled = true;
                return;
            }

            if (!HasActiveUiOverlay())
            {
                _session?.Renderer?.TryReleaseChatTextInputFromPointerSource(e.OriginalSource as DependencyObject);
            }
        }

        private void SaveSession()
        {
            if (_session?.Renderer?.CanSaveOrLoad == false)
            {
                return;
            }

            SaveCurrentSessionOrOpenSaveAs();
        }

        private void LoadSession()
        {
            if (_session?.Renderer?.CanSaveOrLoad == false)
            {
                return;
            }

            if (_currentSaveSlot.HasValue && SaveSlotService.GetSlot(_currentSaveSlot.Value).Exists)
            {
                LoadFromSlot(_currentSaveSlot.Value);
                return;
            }

            ShowLoadSlotMenu();
        }

        private void WireRendererRequests(GameVisuals renderer)
        {
            renderer.SaveGameRequested -= SaveSession;
            renderer.SaveAsRequested -= ShowSaveSlotMenuFromSettings;
            renderer.SynchronizeWithHostRequested -= RequestHostSynchronization;
            renderer.QuitToMenuRequested -= RequestQuitToMainMenu;
            renderer.QuitToDesktopRequested -= RequestQuitToDesktop;
            renderer.VisualThemeChangedRequested -= RefreshVisualTheme;
            renderer.FullScreenToggleRequested -= ToggleFullScreen;
            renderer.OnlinePlayerKickRequested -= HandleOnlinePlayerKickRequested;
            renderer.OnlinePlayerDeleteRequested -= HandleOnlinePlayerDeleteRequested;
            renderer.OnlineJoinCodeNewRequested = null;

            renderer.SaveGameRequested += SaveSession;
            renderer.SaveAsRequested += ShowSaveSlotMenuFromSettings;
            renderer.SynchronizeWithHostRequested += RequestHostSynchronization;
            renderer.QuitToMenuRequested += RequestQuitToMainMenu;
            renderer.QuitToDesktopRequested += RequestQuitToDesktop;
            renderer.VisualThemeChangedRequested += RefreshVisualTheme;
            renderer.FullScreenToggleRequested += ToggleFullScreen;
            renderer.OnlinePlayerManagementSnapshotRequested = CreateOnlinePlayerManagementSnapshot;
            renderer.OnlineJoinCodeNewRequested = HandleOnlineJoinCodeNewRequested;
            renderer.OnlinePlayerKickRequested += HandleOnlinePlayerKickRequested;
            renderer.OnlinePlayerDeleteRequested += HandleOnlinePlayerDeleteRequested;
        }

        private OnlinePlayerManagementSnapshot CreateOnlinePlayerManagementSnapshot()
        {
            int playerCount = _session?.State.NPlayers ?? _playerNames.Length;
            string[] names = GetActivePlayerNames();
            byte[] colors = GetActivePlayerColors();
            string[] clientIds = EnsureOnlinePlayerClientIds(playerCount);
            byte localPlayerId = _session?.Multiplayer.LocalPlayerId ?? 0;
            string hostClientId = string.IsNullOrWhiteSpace(_currentOnlineHostClientId)
                ? _onlineRuntimeClientId
                : _currentOnlineHostClientId;

            OnlinePlayerManagementSnapshot snapshot = new()
            {
                RoomCode = string.IsNullOrWhiteSpace(_currentOnlineJoinCode)
                    ? NormalizeMultiplayerRoomCode(_currentOnlineSessionId)
                    : NormalizeMultiplayerRoomCode(_currentOnlineJoinCode)
            };

            for (int i = 0; i < playerCount; ++i)
            {
                byte playerId = (byte)i;
                bool deleted = _session?.State.IsPlayerGloballyBankrupt(playerId) == true;
                string clientId = i < clientIds.Length ? clientIds[i] : string.Empty;
                snapshot.Players.Add(new OnlinePlayerManagementEntry
                {
                    PlayerId = playerId,
                    Name = i < names.Length && !string.IsNullOrWhiteSpace(names[i]) ? names[i] : $"Player{i + 1}",
                    ColorIndex = i < colors.Length ? colors[i] : (byte)(i % 8),
                    IsConnected = _session?.Multiplayer.IsConnected(playerId) == true,
                    IsHost = OnlineClientIdMatches(clientId, hostClientId) || OnlineClientIdMatches(hostClientId, clientId),
                    IsLocalHost = playerId == localPlayerId,
                    IsAbandoned = !deleted && string.IsNullOrWhiteSpace(clientId),
                    IsDeleted = deleted
                });
            }

            return snapshot;
        }

        private bool IsOnlineHostPlayer(byte playerId)
        {
            int playerCount = _session?.State.NPlayers ?? _currentOnlinePlayerClientIds.Length;
            if (playerId >= playerCount)
            {
                return false;
            }

            string[] clientIds = EnsureOnlinePlayerClientIds(playerCount);
            string playerClientId = playerId < clientIds.Length ? clientIds[playerId] : string.Empty;
            string hostClientId = string.IsNullOrWhiteSpace(_currentOnlineHostClientId)
                ? _onlineRuntimeClientId
                : _currentOnlineHostClientId;
            return OnlineClientIdMatches(playerClientId, hostClientId)
                || OnlineClientIdMatches(hostClientId, playerClientId);
        }

        private async void HandleOnlinePlayerKickRequested(byte playerId)
        {
            if (_session?.Multiplayer.IsHost != true
                || playerId >= _session.State.NPlayers
                || playerId == _session.Multiplayer.LocalPlayerId
                || IsOnlineHostPlayer(playerId)
                || _session.State.IsPlayerGloballyBankrupt(playerId))
            {
                return;
            }

            string[] clientIds = EnsureOnlinePlayerClientIds(_session.State.NPlayers);
            string kickedClientId = playerId < clientIds.Length ? clientIds[playerId] : string.Empty;
            if (playerId < clientIds.Length)
            {
                clientIds[playerId] = string.Empty;
            }

            _currentOnlinePlayerClientIds = clientIds;
            _session.MarkPlayerDisconnected(playerId);
            _session.Renderer?.RefreshMultiplayerContext();
            await RegisterCurrentOnlineRunningGameAsync();

            if (!string.IsNullOrWhiteSpace(kickedClientId))
            {
                string payload = JsonSerializer.Serialize(
                    new MultiplayerPlayerManagementCommandPayload(playerId, kickedClientId));
                await _session.SendMultiplayerCommandAsync(MultiplayerCommandTypes.PlayerKicked, payload);
            }
        }

        private async void HandleOnlinePlayerDeleteRequested(byte playerId)
        {
            if (_session?.Multiplayer.IsHost != true
                || playerId >= _session.State.NPlayers
                || playerId == _session.Multiplayer.LocalPlayerId
                || IsOnlineHostPlayer(playerId)
                || _session.State.IsPlayerGloballyBankrupt(playerId))
            {
                return;
            }

            _session.Engine.Bankrupt(playerId);
            _session.Renderer?.RefreshMultiplayerContext();
            await RegisterCurrentOnlineRunningGameAsync();
        }

        private string? HandleOnlineJoinCodeNewRequested()
        {
            if (_session?.Multiplayer.IsHost != true)
            {
                return null;
            }

            string newCode = OnlineLobbyService.GenerateUnusedRoomCode();
            _currentOnlineJoinCode = NormalizeMultiplayerRoomCode(newCode);
            _ = RegisterCurrentOnlineRunningGameAsync();
            return _currentOnlineJoinCode;
        }

        private async void RequestHostSynchronization()
        {
            if (_session == null)
            {
                return;
            }

            try
            {
                await _session.RequestMultiplayerSnapshotAsync();
            }
            catch
            {
                // Synchronization is an explicit recovery action; a failed request should leave the current view intact.
            }
        }

        private void RefreshVisualTheme()
        {
            ApplyWindowThemeBackground();
            if (_session != null)
            {
                _session.AttachRenderer(this, _playerColors, _playerNames, AppSettingsStore.Current.VisualTheme);
                if (_session.Renderer != null)
                {
                    WireRendererRequests(_session.Renderer);
                    _session.Renderer.ShowSettingsOverlay();
                }

                RefreshGameCursor();
                UpdateViewportCulling();
                ApplyHitTestMode();
                return;
            }

            bool shouldReopenSettings = _menuOverlayRenderer?.HasActiveUiOverlay == true || IsMenuActive;
            _menuOverlayRenderer?.Dispose();
            _menuOverlayRenderer = null;
            _menuPresenter?.RefreshCurrentScreen();
            if (shouldReopenSettings)
            {
                ShowMenuSettingsOverlay();
            }

            UpdateViewportCulling();
            ApplyHitTestMode();
        }

        private void ApplyWindowThemeBackground()
        {
            Background = AppSettingsStore.Current.VisualTheme == GameVisualThemeKind.Light
                ? Brushes.White
                : Brushes.Black;
        }

        private void RequestQuitToMainMenu()
        {
            RequestGameExit(QuitToMainMenuCoreAsync);
        }

        private void RequestQuitToDesktop()
        {
            RequestGameExit(CloseWithoutSavePrompt);
        }

        private async Task QuitToMainMenuCore()
        {
            await QuitToMainMenuCoreAsync();
        }

        private async Task QuitToMainMenuCoreAsync()
        {
            if (_isQuittingToMainMenu)
            {
                return;
            }

            _isQuittingToMainMenu = true;
            try
            {
                _session?.Renderer?.TryCloseActiveUiOverlay(UiOverlayCloseReason.Programmatic);
                _menuOverlayRenderer?.TryCloseActiveUiOverlay(UiOverlayCloseReason.Programmatic);

                GameSession? session = _session;
                if (session != null)
                {
                    StopAutosaveTracking();
                    _session = null;
                }

                ClearGameCursor();
                _currentSaveSlot = null;
                _currentSaveMode = SaveGameMetadata.LocalGameMode;
                ClearCurrentOnlineSessionCodes();
                _elapsedSecondsBeforeCurrentRun = 0.0;
                _lastSessionSaveUtc = null;

                ResetCamera();
                ShowTitleScreen();

                if (session != null)
                {
                    await _sessionManager.CloseSessionAsync(session);
                }
            }
            finally
            {
                _isQuittingToMainMenu = false;
            }
        }

        private void CloseWithoutSavePrompt()
        {
            _allowWindowCloseWithoutSavePrompt = true;
            BeginDesktopShutdownWatchdog();
            Close();
        }

        private void BeginDesktopShutdownWatchdog()
        {
            if (_desktopShutdownWatchdogStarted)
            {
                return;
            }

            _desktopShutdownWatchdogStarted = true;
            _ = Task.Run(async () =>
            {
                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(DesktopShutdownWatchdogSeconds));
                }
                catch
                {
                }

                Environment.Exit(0);
            });
        }

        private bool HasActiveUiOverlay()
        {
            return GetActiveUiOverlayRenderer() != null;
        }

        private GameVisuals? GetActiveUiOverlayRenderer()
        {
            if (_session?.Renderer?.HasActiveUiOverlay == true)
            {
                return _session.Renderer;
            }

            if (_menuOverlayRenderer?.HasActiveUiOverlay == true)
            {
                return _menuOverlayRenderer;
            }

            return null;
        }

        private bool HasActiveWorldChoiceOverlay()
        {
            return _session?.Renderer?.HasActiveWorldChoiceOverlay == true;
        }

        private void PauseAutorollForKeyboardInteraction()
        {
            _session?.PauseAutorollForUserInteraction();
        }

        private void NotifyAutorollCameraControlUsed()
        {
            _session?.NotifyManualCameraControlUsed();
        }

        private void PauseAutorollForSelectedButtonActivation()
        {
            GameVisuals? renderer = _session?.Renderer;
            if (renderer != null && renderer.IsHudAutorollButton(renderer.SelectedButton))
            {
                return;
            }

            _session?.PauseAutorollForUserInteraction();
        }

        private void PauseAutorollForPointerInteraction(DependencyObject? source)
        {
            if (HasActiveUiOverlay() || _session?.Renderer == null)
            {
                return;
            }

            GameVisuals renderer = _session.Renderer;
            if (!renderer.TryGetSelectableButtonFromPointerSource(source, out GameButton? button) || button == null)
            {
                return;
            }

            if (renderer.IsHudAutorollButton(button))
            {
                return;
            }

            if (renderer.IsHudButton(button) || renderer.TryGetButtonOriginBoard(button, out _))
            {
                _session.PauseAutorollForUserInteraction();
            }
        }

        private bool KeyboardSelectionNavigationEnabled()
        {
            return _session?.Renderer?.KeyboardSelectionNavigationEnabled == true;
        }

        private void ToggleHudVisibility()
        {
            AppSettings settings = AppSettingsStore.Current;
            settings.HudVisible = !settings.HudVisible;
            AppSettingsStore.Save(settings);
            _session?.Renderer?.RefreshHudVisibility();
            RefreshGameCursor();
        }

        private bool IsTokenMovementInteractionLocked()
        {
            return _tokenMovementInteractionLocked;
        }

        private bool TryResolveTokenMovementInteractionBlock()
        {
            if (!IsTokenMovementInteractionLocked())
            {
                return true;
            }

            if (_session?.Renderer?.TrySkipActiveTokenMovementAnimation() != true)
            {
                return false;
            }

            return !HasActiveUiOverlay();
        }

        private bool TryHandleTabTokenHotkey(Key key, ModifierKeys modifiers, bool isRepeat)
        {
            if (key != Key.Tab && !IsActionKey(key, GameKeyBindingAction.TabToken))
            {
                return false;
            }

            if (isRepeat)
            {
                return true;
            }

            if (HasActiveUiOverlay())
            {
                return true;
            }

            PauseAutorollForKeyboardInteraction();
            if (_session?.State.ActiveTokens.Count > 0)
            {
                TryFocusAdjacentActiveToken(
                    modifiers.HasFlag(ModifierKeys.Shift) ? -1 : 1,
                    selectToken: KeyboardSelectionNavigationEnabled());
            }
            else if (KeyboardSelectionNavigationEnabled())
            {
                _session?.Renderer?.TrySelectHudSubmitButton();
            }

            return true;
        }

        private static bool IsBlockedDuringTokenMovement(Key key)
        {
            return key is Key.Enter or Key.Return
                or Key.Escape
                or Key.Tab
                or Key.B
                or Key.C
                or Key.A
                or Key.S
                or Key.D
                or Key.W
                or Key.Q
                or Key.E
                or Key.R
                or Key.O
                or Key.T
                or Key.P
                or Key.Y
                or Key.Oem2
                or Key.Divide
                or Key.D0
                or Key.D1
                or Key.D2
                or Key.D3
                or Key.D4
                or Key.D5
                or Key.D6
                or Key.D7
                or Key.D8
                or Key.D9
                or Key.NumPad0
                or Key.NumPad1
                or Key.NumPad2
                or Key.NumPad3
                or Key.NumPad4
                or Key.NumPad5
                or Key.NumPad6
                or Key.NumPad7
                or Key.NumPad8
                or Key.NumPad9
                || IsCameraKeyboardControlKey(key)
                || IsConfiguredNavigationKey(key)
                || IsActionKey(key, GameKeyBindingAction.SelectionOut)
                || IsActionKey(key, GameKeyBindingAction.SelectionIn)
                || IsActionKey(key, GameKeyBindingAction.Settings)
                || IsActionKey(key, GameKeyBindingAction.Help)
                || IsActionKey(key, GameKeyBindingAction.Submit)
                || IsActionKey(key, GameKeyBindingAction.Trade)
                || IsActionKey(key, GameKeyBindingAction.Portfolio)
                || IsActionKey(key, GameKeyBindingAction.Autoroll)
                || IsActionKey(key, GameKeyBindingAction.BoardFocus)
                || IsActionKey(key, GameKeyBindingAction.CardFocus)
                || IsActionKey(key, GameKeyBindingAction.ResetCamera);
        }

        private static bool IsActionKey(Key key, GameKeyBindingAction action)
        {
            GameInputBinding binding = AppSettingsStore.Current.GetBinding(action);
            return binding.Kind == GameInputBindingKind.Key && key == binding.Key;
        }

        private static Key GetEffectiveKey(KeyEventArgs e)
        {
            if (e.Key == Key.System)
            {
                return e.SystemKey;
            }

            if (e.Key == Key.ImeProcessed)
            {
                return e.ImeProcessedKey;
            }

            return e.Key;
        }

        private static bool IsActionGesture(Key key, ModifierKeys modifiers, GameKeyBindingAction action)
        {
            GameInputBinding binding = AppSettingsStore.Current.GetBinding(action);
            if (binding.Kind != GameInputBindingKind.Key || key != binding.Key)
            {
                return false;
            }

            ModifierKeys normalizedModifiers = NormalizeGestureModifiers(modifiers);
            return normalizedModifiers == NormalizeGestureModifiers(binding.Modifiers);
        }

        private bool IsKeyDownForAction(GameKeyBindingAction action)
        {
            GameInputBinding binding = AppSettingsStore.Current.GetBinding(action);
            return binding.Kind == GameInputBindingKind.Key
                && binding.Key != Key.None
                && _keysDown.Contains(binding.Key);
        }

        private bool IsFastModifierDown()
        {
            GameInputBinding binding = AppSettingsStore.Current.GetBinding(GameKeyBindingAction.FastModifier);
            return _keysDown.Contains(Key.LeftShift)
                || _keysDown.Contains(Key.RightShift)
                || (binding.Kind == GameInputBindingKind.Key && _keysDown.Contains(binding.Key));
        }

        private static bool IsFastModifierKey(Key key)
        {
            return key is Key.LeftShift or Key.RightShift
                || IsActionKey(key, GameKeyBindingAction.FastModifier);
        }

        private static ModifierKeys NormalizeGestureModifiers(ModifierKeys modifiers)
        {
            return modifiers & (ModifierKeys.Control | ModifierKeys.Shift | ModifierKeys.Alt);
        }

        private static bool IsConfiguredNavigationKey(Key key)
        {
            return key is Key.A or Key.D or Key.W or Key.S
                || IsActionKey(key, GameKeyBindingAction.Previous)
                || IsActionKey(key, GameKeyBindingAction.Next)
                || IsActionKey(key, GameKeyBindingAction.Up)
                || IsActionKey(key, GameKeyBindingAction.Down);
        }

        private static Key MapConfiguredNavigationKey(Key key)
        {
            if (IsActionKey(key, GameKeyBindingAction.Previous))
            {
                return Key.A;
            }

            if (IsActionKey(key, GameKeyBindingAction.Next))
            {
                return Key.D;
            }

            if (IsActionKey(key, GameKeyBindingAction.Up))
            {
                return Key.W;
            }

            if (IsActionKey(key, GameKeyBindingAction.Down))
            {
                return Key.S;
            }

            if (IsActionKey(key, GameKeyBindingAction.SelectionOut))
            {
                return Key.Q;
            }

            if (IsActionKey(key, GameKeyBindingAction.SelectionIn))
            {
                return Key.E;
            }

            return key;
        }

        private bool IsHudActionHotkey(Key key)
        {
            return IsActionKey(key, GameKeyBindingAction.Help)
                || key == Key.Divide
                || IsActionKey(key, GameKeyBindingAction.Portfolio)
                || IsActionKey(key, GameKeyBindingAction.Trade)
                || IsActionKey(key, GameKeyBindingAction.Submit)
                || IsActionKey(key, GameKeyBindingAction.Autoroll);
        }

        private bool TryHandleHudActionHotkey(Key key)
        {
            if (IsActionKey(key, GameKeyBindingAction.Help) || key == Key.Divide)
            {
                return _session?.Renderer?.TryActivateHudHelpButton() == true;
            }

            if (IsActionKey(key, GameKeyBindingAction.Portfolio))
            {
                return _session?.Renderer?.TryActivateHudPortfolioButton() == true;
            }

            if (IsActionKey(key, GameKeyBindingAction.Trade))
            {
                return _session?.Renderer?.TryActivateHudTradeButton() == true;
            }

            if (IsActionKey(key, GameKeyBindingAction.Submit))
            {
                return _session?.Renderer?.TryActivateHudSubmitButton() == true;
            }

            if (IsActionKey(key, GameKeyBindingAction.Autoroll))
            {
                return _session?.Renderer?.TryActivateHudAutorollButton() == true;
            }

            return false;
        }

        private static bool IsSelectionNavigationKey(Key key)
        {
            return IsConfiguredNavigationKey(key)
                || IsActionKey(key, GameKeyBindingAction.SelectionIn)
                || IsActionKey(key, GameKeyBindingAction.SelectionOut)
                || key is Key.E or Key.Q or Key.R
                or Key.D1 or Key.D2 or Key.D3 or Key.D4 or Key.D5 or Key.D6 or Key.D7 or Key.D8
                or Key.NumPad1 or Key.NumPad2 or Key.NumPad3 or Key.NumPad4
                or Key.NumPad5 or Key.NumPad6 or Key.NumPad7 or Key.NumPad8;
        }

        private static bool IsTextInputFocused()
        {
            return Keyboard.FocusedElement is TextBox;
        }

        private static bool IsWorldChoiceCameraControlKey(Key key)
        {
            return IsCameraKeyboardControlKey(key)
                || IsActionKey(key, GameKeyBindingAction.ResetCamera)
                || IsActionKey(key, GameKeyBindingAction.FullScreen);
        }

        private static bool IsCameraKeyboardControlKey(Key key)
        {
            return IsActionKey(key, GameKeyBindingAction.CameraPanUp)
                || IsActionKey(key, GameKeyBindingAction.CameraPanDown)
                || IsActionKey(key, GameKeyBindingAction.CameraPanLeft)
                || IsActionKey(key, GameKeyBindingAction.CameraPanRight)
                || IsActionKey(key, GameKeyBindingAction.CameraZoomIn)
                || IsActionKey(key, GameKeyBindingAction.CameraZoomOut)
                || IsFastModifierKey(key);
        }

        private bool HasActiveCameraKeyboardInput()
        {
            return IsKeyDownForAction(GameKeyBindingAction.CameraPanUp)
                || IsKeyDownForAction(GameKeyBindingAction.CameraPanDown)
                || IsKeyDownForAction(GameKeyBindingAction.CameraPanLeft)
                || IsKeyDownForAction(GameKeyBindingAction.CameraPanRight)
                || IsKeyDownForAction(GameKeyBindingAction.CameraZoomIn)
                || IsKeyDownForAction(GameKeyBindingAction.CameraZoomOut);
        }

        private static bool IsMouseAction(MouseButton button, GameKeyBindingAction action)
        {
            GameInputBinding binding = AppSettingsStore.Current.GetBinding(action);
            return binding.Kind == GameInputBindingKind.MouseButton && binding.MouseButton == button;
        }

        private static bool TryGetHudCardHotkeyIndex(Key key, out int cardIndex)
        {
            GameKeyBindingAction[] actions =
            [
                GameKeyBindingAction.QuickCard1,
                GameKeyBindingAction.QuickCard2,
                GameKeyBindingAction.QuickCard3,
                GameKeyBindingAction.QuickCard4,
                GameKeyBindingAction.QuickCard5,
                GameKeyBindingAction.QuickCard6,
                GameKeyBindingAction.QuickCard7,
                GameKeyBindingAction.QuickCard8,
                GameKeyBindingAction.QuickCard9,
                GameKeyBindingAction.QuickCard10
            ];

            cardIndex = -1;
            for (int i = 0; i < actions.Length; ++i)
            {
                if (IsActionKey(key, actions[i]))
                {
                    cardIndex = i;
                    break;
                }
            }

            if (cardIndex < 0)
            {
                cardIndex = key switch
                {
                    Key.NumPad1 => 0,
                    Key.NumPad2 => 1,
                    Key.NumPad3 => 2,
                    Key.NumPad4 => 3,
                    Key.NumPad5 => 4,
                    Key.NumPad6 => 5,
                    Key.NumPad7 => 6,
                    Key.NumPad8 => 7,
                    Key.NumPad9 => 8,
                    Key.NumPad0 => 9,
                    _ => -1
                };
            }

            return cardIndex >= 0;
        }

        // Mouse wheel zooming control
        private void Window_MouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (_saveLoadOverlayRoot != null)
            {
                e.Handled = true;
                return;
            }

            if (IsMenuActive && !HasActiveUiOverlay())
            {
                return;
            }

            if (HasActiveUiOverlay() && !HasActiveWorldChoiceOverlay())
            {
                e.Handled = true;
                return;
            }

            NotifyAutorollCameraControlUsed();
            _lastWheelCenter = Mouse.GetPosition(Overlay);
            _pendingWheelSteps += e.Delta / MouseWheelDeltaPerStep;

            BeginInteractionPerfMode();
            RestartInteractionPerfModeCooldown();
            UpdateCameraInputTimerState();

            e.Handled = true;
        }

        // Panning control variables
        private bool _isPanning = false;
        private Point _pan;

        // Panning mouse event handlers
        private void Window_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (_saveLoadOverlayRoot != null)
            {
                return;
            }

            if (IsMenuActive && !HasActiveUiOverlay())
            {
                return;
            }

            if (HasActiveUiOverlay() && !HasActiveWorldChoiceOverlay())
            {
                return;
            }
            // start panning on middle mouse button
            if (IsMouseAction(e.ChangedButton, GameKeyBindingAction.MouseCameraPan) && !_isPanning)
            {
                _isPanning = true;
                _pan = e.GetPosition(Overlay);
                Mouse.Capture(Overlay);
                RefreshGameCursor();
            }
        }
        private void Window_MouseMove(object sender, MouseEventArgs e)
        {
            if (_saveLoadOverlayRoot != null)
            {
                return;
            }

            Point curr = e.GetPosition(Overlay);
            _lastCursorScreenPosition = curr;
            _hasLastCursorScreenPosition = true;

            if (IsMenuActive && !HasActiveUiOverlay())
            {
                return;
            }

            if (HasActiveUiOverlay() && !HasActiveWorldChoiceOverlay())
            {
                if (_isPanning)
                {
                    _isPanning = false;
                    Mouse.Capture(null);
                    RestoreDefaultCursor();
                }

                return;
            }

            PublishLocalCursorPosition(curr);
            if (!_isPanning) return;

            // compute delta
            Vector delta = curr - _pan;
            _pan = curr;

            // apply delta
            NotifyAutorollCameraControlUsed();
            Pan(delta.X, delta.Y);
        }
        private void Window_MouseUp(object sender, MouseButtonEventArgs e)
        {
            if (_saveLoadOverlayRoot != null)
            {
                return;
            }

            if (IsMenuActive && !HasActiveUiOverlay())
            {
                return;
            }

            if (HasActiveUiOverlay() && !HasActiveWorldChoiceOverlay())
            {
                if (_isPanning)
                {
                    _isPanning = false;
                    Mouse.Capture(null);
                    RestoreDefaultCursor();
                }

                return;
            }
            if (_isPanning && IsMouseAction(e.ChangedButton, GameKeyBindingAction.MouseCameraPan))
            {
                _isPanning = false;
                Mouse.Capture(null);
                RestoreDefaultCursor();
            }
        }

        // toggle fullscreen (maximized + no chrome) and restore
        private WindowState _prevWindowState = WindowState.Normal;
        private ResizeMode _prevResizeMode = ResizeMode.CanResize;
        private WindowStyle _prevWindowStyle = WindowStyle.SingleBorderWindow;
        private bool _isFullScreen = false;

        public void ToggleFullScreen()
        {
            if (!_isFullScreen)
            {
                _prevWindowState = WindowState;
                _prevResizeMode = ResizeMode;
                _prevWindowStyle = WindowStyle;

                WindowStyle = WindowStyle.None;
                ResizeMode = ResizeMode.NoResize;
                WindowState = WindowState.Maximized;
                _isFullScreen = true;
            }
            else
            {
                WindowStyle = _prevWindowStyle;
                ResizeMode = _prevResizeMode;
                WindowState = _prevWindowState;
                _isFullScreen = false;
            }

            UpdateViewportCulling();
            ApplyHitTestMode();
        }

        private void MainWindow_Closed(object? sender, EventArgs e)
        {
            _cameraInputTimer.Stop();
            _interactionEndTimer.Stop();
            _interactionQualityRestoreTimer.Stop();
            EndInteractionPerfModeNow();

            _menuOverlayRenderer?.Dispose();
            _menuOverlayRenderer = null;
            _menuPresenter?.Dispose();
            _menuPresenter = null;

            if (_session != null)
            {
                _sessionManager.CloseSession(_session);
                _session = null;
            }

            if (_onlineLobbyClient != null)
            {
                LeaveOnlineLobbyAndDisposeAsync(_lastOnlineLobbySnapshot).GetAwaiter().GetResult();
            }

            SignalRMultiplayerServer.ShutdownSharedAsync().GetAwaiter().GetResult();
            _onlineSetupServer = null;

            Environment.Exit(0);
        }

        private void MainWindow_Closing(object? sender, CancelEventArgs e)
        {
            if (_allowWindowCloseWithoutSavePrompt || !ShouldWarnBeforeGameExit())
            {
                BeginDesktopShutdownWatchdog();
                return;
            }

            e.Cancel = true;
            RequestGameExit(CloseWithoutSavePrompt);
        }

        // Limits for camera movement
        private const double CAMERA_MIN_X = 0.0;
        private const double CAMERA_MIN_Y = 0.0;
        private const double MIN_ZOOM = 0.05;
        private const double MAX_ZOOM = 10.0;

        // Zoom and Pan methods for camera control
        public void Zoom(double zoomFactor, Point centerPoint)
        {
            // Ensure zoomFactor keeps zoom within limits
            if (WorldScale.ScaleX * zoomFactor < MIN_ZOOM || WorldScale.ScaleX * zoomFactor > MAX_ZOOM)
                return;

            BeginInteractionPerfMode();

            // Apply zoom
            WorldScale.ScaleX *= zoomFactor;
            WorldScale.ScaleY *= zoomFactor;

            WorldTranslate.X += (1 - zoomFactor) * (centerPoint.X - WorldTranslate.X);
            WorldTranslate.Y += (1 - zoomFactor) * (centerPoint.Y - WorldTranslate.Y);

            if (WorldTranslate.X > CAMERA_MIN_X)
            {
                WorldTranslate.X = CAMERA_MIN_X;
            }

            if (WorldTranslate.Y > CAMERA_MIN_Y)
            {
                WorldTranslate.Y = CAMERA_MIN_Y;
            }

            UpdateViewportCulling();
            RestartInteractionPerfModeCooldown();
            UpdateCursorPositionsAfterCameraChange();
        }

        public void Pan(double deltaX, double deltaY)
        {
            // Ensure camera does not move beyond minimum limits
            if (WorldTranslate.X + deltaX > CAMERA_MIN_X)
                deltaX = CAMERA_MIN_X - WorldTranslate.X;

            if (WorldTranslate.Y + deltaY > CAMERA_MIN_Y)
                deltaY = CAMERA_MIN_Y - WorldTranslate.Y;

            if (deltaX == 0 && deltaY == 0)
                return;

            BeginInteractionPerfMode();

            WorldTranslate.X += deltaX;
            WorldTranslate.Y += deltaY;

            UpdateViewportCulling();
            RestartInteractionPerfModeCooldown();
            UpdateCursorPositionsAfterCameraChange();
        }

        // Reset camera to default position
        public void ResetCamera()
        {
            WorldScale.ScaleX = 1.0;
            WorldScale.ScaleY = 1.0;
            WorldTranslate.X = CAMERA_MIN_X;
            WorldTranslate.Y = CAMERA_MIN_Y;
            UpdateViewportCulling();
            ApplyHitTestMode();
            UpdateCursorPositionsAfterCameraChange();
        }

        internal Point ScreenToWorld(Point screenPosition)
        {
            double scaleX = Math.Abs(WorldScale.ScaleX) < 0.000001 ? 1.0 : WorldScale.ScaleX;
            double scaleY = Math.Abs(WorldScale.ScaleY) < 0.000001 ? 1.0 : WorldScale.ScaleY;
            return new Point(
                (screenPosition.X - WorldTranslate.X) / scaleX,
                (screenPosition.Y - WorldTranslate.Y) / scaleY);
        }

        private void PublishLocalCursorPosition(Point screenPosition)
        {
            _session?.Renderer?.PublishLocalCursorPosition(ScreenToWorld(screenPosition));
        }

        private void UpdateCursorPositionsAfterCameraChange()
        {
            _session?.Renderer?.UpdateRemoteCursorScreenPositions();
            if (_session?.Renderer?.IsMultiplayerEnabled == true)
            {
                Point cursorPosition = _hasLastCursorScreenPosition
                    ? _lastCursorScreenPosition
                    : Mouse.GetPosition(Overlay);
                PublishLocalCursorPosition(cursorPosition);
            }
        }

        public void SuspendCameraInputForOverlay()
        {
            _keysDown.RemoveWhere(IsCameraKeyboardControlKey);
            _pendingWheelSteps = 0;
            _cameraInputTimer.Stop();
            _interactionEndTimer.Stop();
            _interactionQualityRestoreTimer.Stop();
            EndInteractionPerfModeNow();

            if (_isPanning)
            {
                _isPanning = false;
                Mouse.Capture(null);
                RestoreDefaultCursor();
            }
        }

        private bool TryFocusAdjacentActiveToken(int direction, bool selectToken)
        {
            if (_session?.Renderer == null)
            {
                return false;
            }

            Token? token;
            bool foundToken = selectToken
                ? _session.Renderer.TrySelectAdjacentActiveToken(direction, out token)
                : _session.Renderer.TryCycleFocusableActiveToken(direction, out token);
            if (!foundToken || token == null)
            {
                return false;
            }

            if (!_session.Renderer.TryGetVisibleTokenWorldBounds(token, out Rect worldBounds))
            {
                return false;
            }

            double targetScale = GetDetailFocusZoom();
            FocusCameraOnWorldRect(worldBounds, targetScale);
            return true;
        }

        private void FocusCameraOnSelectedBoardChange(Board? previousBoard)
        {
            if (_session?.Renderer == null || !_session.Renderer.TryGetSelectedButtonOriginBoard(out Board? currentBoard) || currentBoard == null)
            {
                return;
            }

            FocusCameraOnBoard(currentBoard, _session.Renderer.IsSelectedButtonOnPresentBoard(), forceCenter: false, fitToBoard: false);
        }

        public void FocusCameraOnBoardForInteraction(Board board)
        {
            FocusCameraOnBoard(board, allowZoomIn: true, forceCenter: true, fitToBoard: true);
        }

        public void FocusCameraOnWorldRectForInteraction(Rect worldBounds, double bottomInset = 0.0)
        {
            if (worldBounds.IsEmpty || worldBounds.Width <= 0.0 || worldBounds.Height <= 0.0)
            {
                return;
            }

            double targetScale = GetDetailFocusZoom();
            FocusCameraOnWorldRect(worldBounds, targetScale, bottomInset);
        }

        public Point WorldToScreen(Point worldPoint)
        {
            return new Point(
                worldPoint.X * WorldScale.ScaleX + WorldTranslate.X,
                worldPoint.Y * WorldScale.ScaleY + WorldTranslate.Y);
        }

        public void SetTokenMovementInteractionLock(bool isLocked)
        {
            if (_tokenMovementInteractionLocked == isLocked)
            {
                return;
            }

            _tokenMovementInteractionLocked = isLocked;

            if (isLocked)
            {
                _keysDown.Remove(Key.Enter);
                _keysDown.Remove(Key.Return);
            }

            ApplyHitTestMode();
        }

        private void FocusCameraOnBoard(Board board, bool allowZoomIn, bool forceCenter, bool fitToBoard)
        {
            if (_session?.Renderer == null || !_session.Renderer.TryGetBoardWorldBounds(board, out Rect worldBounds))
            {
                return;
            }

            if (!forceCenter && IsWorldRectFullyVisible(worldBounds))
            {
                return;
            }

            double targetScale;
            double bottomInset = fitToBoard ? GetBoardFocusBottomInset() : 0.0;
            if (fitToBoard)
            {
                double viewportWidth = Overlay.ActualWidth > 0 ? Overlay.ActualWidth : ActualWidth;
                double viewportHeight = Overlay.ActualHeight > 0 ? Overlay.ActualHeight : ActualHeight;
                if (viewportWidth <= 0 || viewportHeight <= 0 || worldBounds.Width <= 0 || worldBounds.Height <= 0)
                {
                    return;
                }

                double usableViewportHeight = Math.Max(1.0, viewportHeight - bottomInset);
                targetScale = Math.Clamp(
                    Math.Min(viewportWidth / worldBounds.Width, usableViewportHeight / worldBounds.Height)
                        * BoardFocusFitPadding
                        * AppSettingsStore.Current.BoardFocusZoomMultiplier,
                    MIN_ZOOM,
                    MAX_ZOOM);
            }
            else
            {
                targetScale = WorldScale.ScaleX;
                if (allowZoomIn)
                {
                    targetScale = Math.Clamp(Math.Max(WorldScale.ScaleX, GetBoardSelectionMinimumZoom()), MIN_ZOOM, MAX_ZOOM);
                }
            }

            if (IsCameraAlreadyFocusedOnWorldRect(worldBounds, targetScale, bottomInset))
            {
                return;
            }

            FocusCameraOnWorldRect(worldBounds, targetScale, bottomInset);
        }

        private bool IsWorldRectFullyVisible(Rect worldBounds)
        {
            double viewportWidth = Overlay.ActualWidth > 0 ? Overlay.ActualWidth : ActualWidth;
            double viewportHeight = Overlay.ActualHeight > 0 ? Overlay.ActualHeight : ActualHeight;
            if (viewportWidth <= 0 || viewportHeight <= 0)
            {
                return false;
            }

            double left = worldBounds.Left * WorldScale.ScaleX + WorldTranslate.X;
            double top = worldBounds.Top * WorldScale.ScaleY + WorldTranslate.Y;
            double right = worldBounds.Right * WorldScale.ScaleX + WorldTranslate.X;
            double bottom = worldBounds.Bottom * WorldScale.ScaleY + WorldTranslate.Y;

            return left >= 0
                && top >= 0
                && right <= viewportWidth
                && bottom <= viewportHeight;
        }

        private bool IsCameraAlreadyFocusedOnWorldRect(Rect worldBounds, double targetScale, double bottomInset)
        {
            double viewportWidth = Overlay.ActualWidth > 0 ? Overlay.ActualWidth : ActualWidth;
            double viewportHeight = Overlay.ActualHeight > 0 ? Overlay.ActualHeight : ActualHeight;
            if (viewportWidth <= 0 || viewportHeight <= 0)
            {
                return false;
            }

            double centerX = worldBounds.X + worldBounds.Width / 2.0;
            double centerY = worldBounds.Y + worldBounds.Height / 2.0;
            double viewportCenterX = viewportWidth / 2.0;
            double viewportCenterY = Math.Max(0.0, (viewportHeight - bottomInset) / 2.0);
            double targetTranslateX = Math.Min(CAMERA_MIN_X, viewportCenterX - centerX * targetScale);
            double targetTranslateY = Math.Min(CAMERA_MIN_Y, viewportCenterY - centerY * targetScale);

            return Math.Abs(WorldScale.ScaleX - targetScale) <= BoardFocusScaleSnapEpsilon
                && Math.Abs(WorldScale.ScaleY - targetScale) <= BoardFocusScaleSnapEpsilon
                && Math.Abs(WorldTranslate.X - targetTranslateX) <= BoardFocusTranslationSnapEpsilon
                && Math.Abs(WorldTranslate.Y - targetTranslateY) <= BoardFocusTranslationSnapEpsilon;
        }

        private void FocusCameraOnWorldRect(Rect worldBounds, double targetScale)
        {
            FocusCameraOnWorldRect(worldBounds, targetScale, 0.0);
        }

        private void FocusCameraOnWorldRect(Rect worldBounds, double targetScale, double bottomInset)
        {
            double viewportWidth = Overlay.ActualWidth > 0 ? Overlay.ActualWidth : ActualWidth;
            double viewportHeight = Overlay.ActualHeight > 0 ? Overlay.ActualHeight : ActualHeight;
            if (viewportWidth <= 0 || viewportHeight <= 0)
            {
                return;
            }

            double centerX = worldBounds.X + worldBounds.Width / 2.0;
            double centerY = worldBounds.Y + worldBounds.Height / 2.0;
            double viewportCenterX = viewportWidth / 2.0;
            double viewportCenterY = Math.Max(0.0, (viewportHeight - bottomInset) / 2.0);

            BeginInteractionPerfMode();

            _pendingWheelSteps = 0;
            WorldScale.ScaleX = targetScale;
            WorldScale.ScaleY = targetScale;
            WorldTranslate.X = Math.Min(CAMERA_MIN_X, viewportCenterX - centerX * targetScale);
            WorldTranslate.Y = Math.Min(CAMERA_MIN_Y, viewportCenterY - centerY * targetScale);

            UpdateViewportCulling();
            RestartInteractionPerfModeCooldown();
            UpdateCameraInputTimerState();
            UpdateCursorPositionsAfterCameraChange();
        }

        private double GetBoardFocusBottomInset()
        {
            double viewportHeight = Overlay.ActualHeight > 0 ? Overlay.ActualHeight : ActualHeight;
            if (viewportHeight <= 0)
            {
                return AppSettingsStore.Current.BoardFocusBottomInset;
            }

            return Math.Min(AppSettingsStore.Current.BoardFocusBottomInset, viewportHeight * BoardFocusBottomInsetViewportMaxRatio);
        }

        private static double GetDetailFocusZoom()
        {
            return Math.Clamp(AppSettingsStore.Current.DetailFocusZoom, MIN_ZOOM, MAX_ZOOM);
        }

        private static double GetBoardSelectionMinimumZoom()
        {
            return Math.Clamp(
                PresentBoardSelectionMinimumZoom * AppSettingsStore.Current.BoardFocusZoomMultiplier,
                MIN_ZOOM,
                MAX_ZOOM);
        }

        private void UpdateCameraInputTimerState()
        {
            if (HasActiveUiOverlay() && !HasActiveWorldChoiceOverlay())
            {
                _cameraInputTimer.Stop();
                return;
            }

            bool hasCameraInput = HasActiveCameraKeyboardInput() || Math.Abs(_pendingWheelSteps) >= WheelEpsilon;
            if (hasCameraInput)
            {
                if (!_cameraInputTimer.IsEnabled)
                {
                    _cameraInputTimer.Start();
                }
            }
            else
            {
                _cameraInputTimer.Stop();
            }
        }

        private void BeginInteractionPerfMode()
        {
            _interactionEndTimer.Stop();
            _interactionQualityRestoreTimer.Stop();

            if (HasActiveWorldChoiceOverlay())
            {
                _inInteractionPerfMode = true;
                RenderOptions.SetBitmapScalingMode(Viewport, BitmapScalingMode.HighQuality);
                Viewport.CacheMode = null;
                ApplyHitTestMode();
                return;
            }

            if (_inInteractionPerfMode)
            {
                return;
            }

            _inInteractionPerfMode = true;
            Viewport.CacheMode = null;
            RenderOptions.SetBitmapScalingMode(Viewport, BitmapScalingMode.LowQuality);
            ApplyHitTestMode();
        }

        private void RestartInteractionPerfModeCooldown()
        {
            _interactionEndTimer.Stop();
            _interactionEndTimer.Start();
        }

        private void BeginInteractionExitPhase()
        {
            _interactionEndTimer.Stop();
            if (!_inInteractionPerfMode)
            {
                return;
            }

            // Restore interactivity first; keep cache/low-quality briefly to avoid a hard stop hitch.
            ApplyHitTestMode(forceAsIdle: true);

            _interactionQualityRestoreTimer.Stop();
            _interactionQualityRestoreTimer.Start();
        }

        private void EndInteractionPerfModeFinal()
        {
            _interactionQualityRestoreTimer.Stop();
            if (!_inInteractionPerfMode)
            {
                return;
            }

            _inInteractionPerfMode = false;
            RenderOptions.SetBitmapScalingMode(Viewport, BitmapScalingMode.HighQuality);
            Viewport.CacheMode = null;
            ApplyHitTestMode();
        }

        private void EndInteractionPerfModeNow()
        {
            _inInteractionPerfMode = false;
            _pendingWheelSteps = 0;
            RenderOptions.SetBitmapScalingMode(Viewport, BitmapScalingMode.HighQuality);
            Viewport.CacheMode = null;
            ApplyHitTestMode();
        }

        private void PrewarmInteractionCache()
        {
            Viewport.CacheMode = null;
        }

        private void ApplyHitTestMode(bool forceAsIdle = false)
        {
            if (HasActiveWorldChoiceOverlay())
            {
                WorldButtonCanvas.IsHitTestVisible = false;
                TokenButtonCanvas.IsHitTestVisible = false;
                WorldPopupCanvas.IsHitTestVisible = false;
                ScreenUi.IsHitTestVisible = false;
                _session?.Renderer?.SetDetailHitTestingEnabled(false);
                return;
            }

            bool interactionActive = _inInteractionPerfMode && !forceAsIdle;
            if (interactionActive)
            {
                WorldButtonCanvas.IsHitTestVisible = false;
                TokenButtonCanvas.IsHitTestVisible = false;
                WorldPopupCanvas.IsHitTestVisible = false;
                _session?.Renderer?.SetDetailHitTestingEnabled(false);
                ScreenUi.IsHitTestVisible = true;
                return;
            }

            WorldButtonCanvas.IsHitTestVisible = true;
            WorldPopupCanvas.IsHitTestVisible = true;
            ScreenUi.IsHitTestVisible = true;

            bool zoomedOut = WorldScale.ScaleX <= BoardOnlyHitTestZoomThreshold;
            _session?.Renderer?.SetDetailHitTestingEnabled(!zoomedOut);

            // Token buttons are considered detail hit targets.
            TokenButtonCanvas.IsHitTestVisible = !zoomedOut;
        }

        private void UpdateViewportCulling()
        {
            if (_session?.Renderer is null)
            {
                return;
            }

            double width = Overlay.ActualWidth;
            double height = Overlay.ActualHeight;
            if (width <= 0 || height <= 0)
            {
                return;
            }

            double scaleX = WorldScale.ScaleX;
            double scaleY = WorldScale.ScaleY;
            if (Math.Abs(scaleX) < ViewportCullingScaleEpsilon || Math.Abs(scaleY) < ViewportCullingScaleEpsilon)
            {
                return;
            }

            double left = -WorldTranslate.X / scaleX;
            double top = -WorldTranslate.Y / scaleY;
            double right = (width - WorldTranslate.X) / scaleX;
            double bottom = (height - WorldTranslate.Y) / scaleY;

            double minX = Math.Min(left, right);
            double minY = Math.Min(top, bottom);
            double visibleWidth = Math.Abs(right - left);
            double visibleHeight = Math.Abs(bottom - top);

            if (visibleWidth <= 0 || visibleHeight <= 0)
            {
                return;
            }

            _session.Renderer.UpdateViewportCulling(new Rect(minX, minY, visibleWidth, visibleHeight));
        }
    }
}
