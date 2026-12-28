using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics.Metrics;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using System.Windows.Shapes;
using System.Windows.Threading;
using System.Xml.Linq;

namespace Monopoly5D
{
    internal sealed partial class GameVisuals : IDisposable
    {
        // Reference to game state and window canvases
        private readonly GameState _state;
        private readonly GameEngine? _engine;
        private readonly MultiplayerContext _multiplayer;
        private MainWindow? _mainWindow;
        private readonly string[] _playerNames;
        private readonly byte[] _playerColorIndices;
        private readonly GameSelectionController _selectionController;
        private readonly SpaceBrushFactory _spaceBrushFactory;
        private readonly BoardVisualRegistry _boardVisualRegistry;
        private readonly BoardSurfaceRenderer _boardSurfaceRenderer;
        private readonly AppSettings _appSettings;
        private bool _preserveTokenPreviewsDuringRenderUpdate;

        // Random number generator
        private readonly Random _rng = new();

        public GameVisuals(GameState state, MainWindow mainWindow, byte[] colors, string[] names, GameVisualThemeKind themeKind = GameVisualThemeKind.Classic, GameVisualLayout? layout = null, GameEngine? engine = null, MultiplayerContext? multiplayer = null)
        {
            _state = state;
            _engine = engine;
            _multiplayer = multiplayer ?? new MultiplayerContext();
            _mainWindow = mainWindow;
            _playerNames = [.. names];
            _playerColorIndices = [.. colors];
            _appSettings = AppSettingsStore.Current;
            _selectionController = new GameSelectionController(this, _state);
            _selectionController.KeyboardSelectionNavigationEnabled = _appSettings.KeyboardSelectionNavigationEnabled;
            _eventLogHudHidden = !_appSettings.EventLogHudVisible;

            _layout = (layout ?? GameVisualLayout.CreateClassic(_state.BoardSize, names.Length, _rng)).Clone();
            _layout.Validate(_state.BoardSize, names.Length);
            GameVisualThemeKind effectiveThemeKind = themeKind == GameVisualThemeKind.Classic
                ? _appSettings.VisualTheme
                : themeKind;
            _theme = new GameVisualTheme(_layout, colors, names, effectiveThemeKind, PixelsPerDip);

            _timelineVisuals = new TimelineVisualRenderer(this);
            _spaceBrushFactory = new SpaceBrushFactory(_state, _layout, _theme, PixelsPerDip);
            _boardVisualRegistry = new BoardVisualRegistry(_mainWindow, _layout);
            _bankVisuals = new BankVisualRenderer(this);
            _boardSurfaceRenderer = new BoardSurfaceRenderer(_layout, _theme, _spaceBrushFactory, _boardVisualRegistry, PixelsPerDip, HandleBoardButtonClicked, HandleSpaceButtonClicked, RegisterSelectableButton);
            _tokenVisualsRenderer = new TokenVisualRenderer(this);
            _boardDeactivationRenderer = new BoardDeactivationRenderer(this);

            _state.TokenUpdated += UpdateTokenVisuals;
            _state.MoneyChanged += UpdateBankVisuals;
            _state.CardsChanged += UpdateBankVisuals;
            _state.CardsChanged += HandleCardsChanged;
            _state.PropertyChanged += UpdateSpaceVisuals;
            _state.TimelineUpdated += UpdateTimelineVisuals;
            _state.PlayerTurnChanged += HandlePlayerTurnChanged;
            _state.ActiveTokensChanged += HandleActiveTokensChanged;
            _state.GameEndedChanged += HandleGameEndedChanged;
            _state.EventLog.EntryAdded += HandleEventLogEntryAdded;
            _multiplayer.Changed += HandleMultiplayerContextChanged;
            _multiplayer.RemoteCursorChanged += HandleRemoteCursorChanged;
        }

        public void Dispose()
        {
            ClearWorldChoiceOverlay(force: true);
            ClearActiveArmageddonDisplays();
            TryCloseActiveUiOverlay(UiOverlayCloseReason.OwnerDisposed);
            DisposeScreenHud();
            ClearSelectableButtonState();
            _state.TokenUpdated -= UpdateTokenVisuals;
            _state.MoneyChanged -= UpdateBankVisuals;
            _state.CardsChanged -= UpdateBankVisuals;
            _state.CardsChanged -= HandleCardsChanged;
            _state.PropertyChanged -= UpdateSpaceVisuals;
            _state.TimelineUpdated -= UpdateTimelineVisuals;
            _state.PlayerTurnChanged -= HandlePlayerTurnChanged;
            _state.ActiveTokensChanged -= HandleActiveTokensChanged;
            _state.GameEndedChanged -= HandleGameEndedChanged;
            _state.EventLog.EntryAdded -= HandleEventLogEntryAdded;
            _multiplayer.Changed -= HandleMultiplayerContextChanged;
            _multiplayer.RemoteCursorChanged -= HandleRemoteCursorChanged;
            ClearRemoteCursorVisuals();
        }

        private double BankMoneyDeltaFontSize { get; } = 16.0;
        private TimeSpan BankMoneyDeltaFadeDuration { get; } = TimeSpan.FromSeconds(3.0);
        private double PixelsPerDip => GameVisualDrawingHelpers.GetPixelsPerDip(_mainWindow);
        private double CurrentUIScale => _appSettings.UIScale;

        private double GetFitAwareUIScale(
            double availableWidth,
            double availableHeight,
            double designWidth,
            double designHeight,
            double minimumScale = 0.25)
        {
            double uiScale = Math.Max(0.05, CurrentUIScale);
            if (availableWidth <= 0.0 || availableHeight <= 0.0 || designWidth <= 0.0 || designHeight <= 0.0)
            {
                return uiScale;
            }

            double fitScale = Math.Min(availableWidth / designWidth, availableHeight / designHeight);
            if (double.IsNaN(fitScale) || double.IsInfinity(fitScale) || fitScale <= 0.0)
            {
                return uiScale;
            }

            return Math.Max(minimumScale, Math.Min(uiScale, fitScale));
        }

        private double GetFitAwareOverlayUIScale(
            FrameworkElement? overlay,
            double designWidth,
            double designHeight,
            double minimumScale = 0.25)
        {
            double availableWidth = overlay?.ActualWidth ?? 0.0;
            double availableHeight = overlay?.ActualHeight ?? 0.0;
            if ((availableWidth <= 0.0 || availableHeight <= 0.0) && _mainWindow != null)
            {
                availableWidth = Math.Max(availableWidth, _mainWindow.Overlay.ActualWidth);
                availableHeight = Math.Max(availableHeight, _mainWindow.Overlay.ActualHeight);
            }

            return GetFitAwareUIScale(availableWidth, availableHeight, designWidth, designHeight, minimumScale);
        }

        private const double DeactivatedBoardRasterScale = 1.0;
        // Updates the visuals of a timeline
        public void UpdateTimelineVisuals(Timeline timeline)
        {
            _timelineVisuals.UpdateTimelineVisuals(timeline);
            RefreshScreenHud();
        }

        // Draws a new board on the screen
        public void DrawBoard(Board board)
        {
            _timelineVisuals.DrawTimelineConnector(board);
            _boardSurfaceRenderer.DrawBoardSurface(board);
            CreateBankButtons(board);
        }

        // Render all existing timelines/boards/tokens (used after loading a save)
        public void RenderCurrentState()
        {
            RenderCurrentState(preserveActiveOverlays: false, progress: null);
        }

        public void RenderCurrentState(IProgress<double>? progress)
        {
            RenderCurrentState(preserveActiveOverlays: false, progress);
        }

        public void RenderCurrentStatePreservingActiveOverlays()
        {
            RenderCurrentState(preserveActiveOverlays: true, progress: null);
        }

        internal void ApplySnapshotRestoreChanges(SnapshotRestoreChanges changes)
        {
            if (changes.RequiresFullRender)
            {
                RenderCurrentStatePreservingActiveOverlays();
                return;
            }

            _preserveTokenPreviewsDuringRenderUpdate = true;
            try
            {
                foreach (Token token in changes.RemovedTokenVisuals)
                {
                    _tokenVisualsRenderer.RemoveToken(token, preservePersistentRollPreview: true);
                }

                foreach (Token token in changes.UpdatedTokenVisuals)
                {
                    _tokenVisualsRenderer.UpdateTokenVisuals(token, preservePersistentRollPreview: true);
                }

                foreach (Timeline timeline in changes.TimelineVisuals.OrderBy(timeline => timeline.Dimension))
                {
                    _timelineVisuals.UpdateTimelineVisuals(timeline);
                }

                foreach (KeyValuePair<Board, HashSet<byte>> pair in changes.SpaceVisuals)
                {
                    foreach (byte spaceIndex in pair.Value)
                    {
                        UpdateSpaceVisuals(pair.Key, spaceIndex);
                    }
                }

                foreach (KeyValuePair<Board, HashSet<byte>> pair in changes.BankVisuals)
                {
                    foreach (byte playerId in pair.Value)
                    {
                        UpdateBankVisuals(pair.Key, playerId);
                    }
                }

                if (changes.RefreshHud)
                {
                    RefreshScreenHud();
                }
                else
                {
                    RefreshHudActionStates();
                }

                _tokenVisualsRenderer.RestorePersistentPreviews();
                if (_boardVisualRegistry.HasCullWorldRect)
                {
                    UpdateViewportCulling(_boardVisualRegistry.CullWorldRect);
                }
            }
            finally
            {
                _preserveTokenPreviewsDuringRenderUpdate = false;
            }
        }

        private void RenderCurrentState(bool preserveActiveOverlays, IProgress<double>? progress)
        {
            ReportRenderProgress(progress, 0.02);
            if (preserveActiveOverlays)
            {
                ClearWorldSelectableButtonState();
            }
            else
            {
                ClearWorldChoiceOverlay(force: true);
                ClearActiveArmageddonDisplays();
                TryCloseActiveUiOverlay(UiOverlayCloseReason.RenderReset);
                ClearSelectableButtonState();
            }

            _mainWindow?.WorldGraphicsCanvas.Children.Clear();
            _mainWindow?.WorldButtonCanvas.Children.Clear();
            _mainWindow?.TokenGraphicsCanvas.Children.Clear();
            _mainWindow?.TokenButtonCanvas.Children.Clear();
            _mainWindow?.WorldTransientCanvas.Children.Clear();
            if (!preserveActiveOverlays)
            {
                _mainWindow?.WorldPopupCanvas.Children.Clear();
                _mainWindow?.WorldChoiceCanvas.Children.Clear();
            }

            _tokenVisualsRenderer.ClearVisualState(preservePersistentRollPreview: preserveActiveOverlays);
            _boardVisualRegistry.ClearVisualState();
            _bankVisuals.ClearVisualState();
            _timelineVisuals.ClearVisualState();
            ReportRenderProgress(progress, 0.10);

            int totalBoards = 0;
            int totalTokens = 0;
            int totalTimelines = Math.Max(1, _state.Timelines.Count);
            foreach (Timeline timeline in _state.Timelines)
            {
                totalBoards += timeline.Boards.Count;
                if (timeline.Boards.Count > 0)
                {
                    totalTokens += timeline.Boards[^1].Tokens.Count;
                }
            }

            totalBoards = Math.Max(1, totalBoards);
            totalTokens = Math.Max(1, totalTokens);
            int renderedBoards = 0;
            int renderedTokens = 0;
            int renderedTimelineChrome = 0;
            foreach (Timeline timeline in _state.Timelines)
            {
                for (int i = 0; i < timeline.Boards.Count; ++i)
                {
                    if (i > 0)
                    {
                        DeactivateBoard(timeline.Boards[i - 1]);
                    }

                    DrawBoard(timeline.Boards[i]);
                    ++renderedBoards;
                    ReportRenderProgress(progress, InterpolateRenderProgress(0.10, 0.68, renderedBoards / (double)totalBoards));
                }
            }

            foreach (Timeline timeline in _state.Timelines)
            {
                if (timeline.Boards.Count == 0)
                {
                    continue;
                }

                Board latest = timeline.Boards[^1];
                foreach (Token token in latest.Tokens)
                {
                    UpdateTokenVisuals(token);
                    ++renderedTokens;
                    ReportRenderProgress(progress, InterpolateRenderProgress(0.68, 0.82, renderedTokens / (double)totalTokens));
                }
            }

            ReportRenderProgress(progress, 0.82);

            foreach (Timeline timeline in _state.Timelines)
            {
                _timelineVisuals.DrawTimelineContinuationArrow(timeline);
                _timelineVisuals.DrawTimelineBranchLabel(timeline);
                _timelineVisuals.DrawFrozenTimelineBorder(timeline);
                ++renderedTimelineChrome;
                ReportRenderProgress(progress, InterpolateRenderProgress(0.82, 0.94, renderedTimelineChrome / (double)totalTimelines));
            }

            RebuildScreenHud();
            _tokenVisualsRenderer.RestorePersistentPreviews();
            ReportRenderProgress(progress, 0.98);
            if (_boardVisualRegistry.HasCullWorldRect)
            {
                UpdateViewportCulling(_boardVisualRegistry.CullWorldRect);
            }

            ReportRenderProgress(progress, 1.0);
        }

        private static void ReportRenderProgress(IProgress<double>? progress, double value)
        {
            progress?.Report(Math.Clamp(value, 0.0, 1.0));
        }

        private static double InterpolateRenderProgress(double start, double end, double amount)
        {
            return start + ((end - start) * Math.Clamp(amount, 0.0, 1.0));
        }

        // Update the visuals for a given token
        public void UpdateTokenVisuals(Token token)
        {
            _tokenVisualsRenderer.UpdateTokenVisuals(token, _preserveTokenPreviewsDuringRenderUpdate);
        }

        public bool TryGetVisibleTokenWorldBounds(Token token, out Rect worldBounds)
        {
            worldBounds = Rect.Empty;

            if (token.Dimension < 0 || token.Dimension >= _state.Timelines.Count)
            {
                return false;
            }

            Timeline timeline = _state.Timelines[token.Dimension];
            if (timeline.Boards.Count == 0)
            {
                return false;
            }

            Board latestBoard = timeline.Boards[^1];
            if (token.GetBoard() != latestBoard)
            {
                return false;
            }

            (int boardX, int boardY) = GetRelativeBoardOrigin(token.Dimension, token.Month);
            (int tokenX, int tokenY) = GetRelativeTokenOrigin(token);
            int size = token.CanRoll ? ActiveTokenSize : InactiveTokenSize;

            worldBounds = new Rect(boardX + tokenX, boardY + tokenY, size, size);
            return true;
        }

        public bool TryGetBoardWorldBounds(Board board, out Rect worldBounds)
        {
            worldBounds = Rect.Empty;

            if (board.Dimension < 0 || board.Dimension >= _state.Timelines.Count)
            {
                return false;
            }

            (int boardX, int boardY) = GetRelativeBoardOrigin(board.Dimension, board.Month);
            worldBounds = new Rect(boardX, boardY, BoardSize, BoardSize);
            return true;
        }

        public void FocusCameraOnBoard(Board board)
        {
            _mainWindow?.FocusCameraOnBoardForInteraction(board);
        }

        public bool TryAnimateTokenAdvance(Token token, int distance, double speedPixelsPerSecond, bool animate, Action onCompleted)
        {
            return _tokenVisualsRenderer.TryAnimateTokenAdvance(
                token,
                distance,
                speedPixelsPerSecond,
                animate && _appSettings.TokenMovementAnimationsEnabled,
                lockInteraction: true,
                onCompleted);
        }

        public bool TryPreviewTokenAdvance(Token token, int distance, double speedPixelsPerSecond)
        {
            return _tokenVisualsRenderer.TryAnimateTokenAdvancePreview(
                token,
                distance,
                speedPixelsPerSecond,
                _appSettings.TokenMovementAnimationsEnabled,
                commitDestinationAfterPreview: IsMultiplayerGuest);
        }

        public void ShowTokenRollPreview(Token token, IReadOnlyList<int> dice, bool persistsThroughRender = false)
        {
            _tokenVisualsRenderer.ShowRollPreview(token, dice, persistsThroughRender);
        }

        public void ClearTokenRollPreview()
        {
            _tokenVisualsRenderer.ClearRollPreview();
        }

        public void ClearTokenRollPreview(
            int dimension,
            int month,
            byte playerId,
            BoardPosition position,
            int tokenIndex)
        {
            _tokenVisualsRenderer.ClearRollPreview(dimension, month, playerId, position, tokenIndex);
        }

        // Update the visuals for a given space on a board
        public void UpdateSpaceVisuals(Board board, byte spaceIndex)
        {
            if (!_boardVisualRegistry.TryGetSpaceButtons(board, out List<GameButton>? buttons) || buttons == null)
            {
                return;
            }

            GameButton button = buttons[spaceIndex];
            button.Pressed = _spaceBrushFactory.DrawSpace(board, spaceIndex, 0);
            button.Normal = _spaceBrushFactory.DrawSpace(board, spaceIndex, 1);
            button.Hover = _spaceBrushFactory.DrawSpace(board, spaceIndex, 2);
            button.Refresh();
        }

        public void UpdateBankVisuals(Board board, byte playerId)
        {
            _bankVisuals.UpdateBankVisuals(board, playerId);
            RefreshArmageddonDisplaysForMoneyChanged(board, playerId);
        }

        private void HandleCardsChanged(Board board, byte playerId)
        {
            RefreshScreenHud();
        }

        private void HandlePlayerTurnChanged(byte playerTurn)
        {
            _screenHudPresenter?.SelectCurrentPlayerTimeline();
            RefreshScreenHud();
            _mainWindow?.RefreshGameCursor();
        }

        private void HandleActiveTokensChanged()
        {
            RefreshLatestBoardTokenVisuals();
            _screenHudPresenter?.RefreshActionStates();
        }

        private void RefreshLatestBoardTokenVisuals()
        {
            foreach (Timeline timeline in _state.Timelines)
            {
                if (timeline.Boards.Count == 0)
                {
                    continue;
                }

                foreach (Token token in timeline.Boards[^1].Tokens)
                {
                    UpdateTokenVisuals(token);
                }
            }
        }

        private void HandleGameEndedChanged()
        {
            _screenHudPresenter?.RefreshActionStates();
            if (_state.IsGameEnded)
            {
                StopActiveAuction();
                ShowGameOverOverlay();
            }
        }

        internal void RefreshHudActionStates()
        {
            _screenHudPresenter?.RefreshActionStates();
        }

        internal bool TryGetCurrentPlayerCursorColor(out Color color)
        {
            color = default;
            byte playerId = GetViewPlayerId();
            if (_state.NPlayers == 0 || playerId >= PlayerColors.Length)
            {
                return false;
            }

            if (PlayerColors[playerId][1] is SolidColorBrush brush)
            {
                color = brush.Color;
                return true;
            }

            return false;
        }

        internal bool IsMultiplayerEnabled => _multiplayer.IsEnabled;
        internal bool IsMultiplayerHost => _multiplayer.IsHost;
        internal bool IsMultiplayerGuest => _multiplayer.IsGuest;
        internal bool CanSaveOrLoad => _multiplayer.CanSaveOrLoad;
        internal bool CanUseAutosave => _multiplayer.CanUseAutosave;
        internal bool CanUseSecretCheatPasscode => _multiplayer.CanUseSecretCheatPasscode;
        internal bool CanKickMultiplayerPlayers => _multiplayer.CanKickPlayers;
        internal Dispatcher? UiDispatcher => _mainWindow?.Dispatcher;
        internal byte[] PlayerColorIndices => [.. _playerColorIndices];

        internal byte GetViewPlayerId()
        {
            return _multiplayer.GetViewPlayerId(_state);
        }

        internal bool IsLocalPlayersTurn()
        {
            return _multiplayer.IsLocalPlayersTurn(_state);
        }

        internal bool CanControlPlayer(byte playerId)
        {
            return _multiplayer.CanControlPlayer(playerId);
        }

        internal bool CanOpenCheatMenu()
        {
            return !_state.IsGameEnded && _multiplayer.CanOpenCheats();
        }

        internal bool TryGrantMultiplayerCheatAccess(byte playerId)
        {
            return _multiplayer.IsHost && _multiplayer.GrantCheatAccess(playerId);
        }

        internal bool TryKickMultiplayerPlayer(byte playerId)
        {
            if (_state.IsGameEnded || !CanKickMultiplayerPlayers || playerId == _multiplayer.LocalPlayerId || _engine == null)
            {
                return false;
            }

            _engine.Bankrupt(playerId);
            _multiplayer.SetPlayerConnected(playerId, isConnected: false);
            _engine.LogPlayerLeft(playerId);
            RefreshMultiplayerContext();
            return true;
        }

        internal void RefreshMultiplayerContext()
        {
            RefreshScreenHud();
            _activeSettingsMenuPresenter?.Rebuild();
            _mainWindow?.RefreshGameCursor();
            RefreshRemoteCursors();
        }

        internal void PublishLocalCursorPosition(Point worldPosition)
        {
            _multiplayer.PublishLocalCursor(worldPosition);
        }

        internal bool CanUseTurnActions()
        {
            return _multiplayer.IsLocalPlayersTurn(_state);
        }

        private void HandleMultiplayerContextChanged()
        {
            RefreshMultiplayerContext();
        }

        private void HandleRemoteCursorChanged(byte _)
        {
            RefreshRemoteCursors();
        }


        // Create buttons for the bank
        private void CreateBankButtons(Board board)
        {
            _bankVisuals.CreateBankButtons(board);
        }


        // Remove token visuals and button from the canvases
        private void RemoveToken(Token token)
        {
            _tokenVisualsRenderer.RemoveToken(token, _preserveTokenPreviewsDuringRenderUpdate);
        }

        // Deactivate all buttons on a board
        private void DeactivateBoard(Board board)
        {
            _boardDeactivationRenderer.DeactivateBoard(board);
        }


        // Collapse board visuals that are outside the visible world bounds.
        public void UpdateViewportCulling(Rect visibleWorldRect)
        {
            _boardVisualRegistry.UpdateViewportCulling(visibleWorldRect);
        }


        public void SetDetailHitTestingEnabled(bool enabled)
        {
            _boardVisualRegistry.SetDetailHitTestingEnabled(enabled);
        }

    }
}





