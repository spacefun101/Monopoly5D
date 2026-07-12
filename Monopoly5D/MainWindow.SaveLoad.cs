using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using static Monopoly5D.SaveLoadScreenLayout;

namespace Monopoly5D
{
    public partial class MainWindow
    {
        private Grid? _saveLoadOverlayRoot;
        private int? _currentSaveSlot;
        private string _currentSaveMode = SaveGameMetadata.LocalGameMode;
        private string _currentOnlineSessionId = string.Empty;
        private string _currentOnlineJoinCode = string.Empty;
        private string _currentOnlineHostClientId = string.Empty;
        private string[] _currentOnlinePlayerClientIds = [];
        private int? _pendingInitialSaveSlot;
        private string? _pendingInitialSaveName;
        private string? _pendingInitialSaveMode;
        private bool _saveLoadIsSaveMode;
        private int? _saveLoadSelectedSlot;
        private bool _returnToSettingsAfterSaveAs;
        private DateTime _gameRunStartedUtc = DateTime.UtcNow;
        private double _elapsedSecondsBeforeCurrentRun;
        private DateTime? _lastSessionSaveUtc;
        private bool _autosaveQueued;
        private bool _allowWindowCloseWithoutSavePrompt;
        private Grid? _unsavedExitPromptRoot;
        private Func<Task>? _exitAfterSaveAsAction;
        private const double ExitSaveWarningThresholdMinutes = 5.0;
        private static readonly TimeSpan ExitSaveWarningThreshold = TimeSpan.FromMinutes(ExitSaveWarningThresholdMinutes);

        private void ShowLoadSlotMenu()
        {
            _saveLoadSelectedSlot = null;
            ShowSaveLoadSlotMenu(isSaveMode: false);
        }

        private void ShowSaveSlotMenu(bool returnToSettingsAfterSave = false)
        {
            _saveLoadSelectedSlot = null;
            _returnToSettingsAfterSaveAs = returnToSettingsAfterSave;
            ShowSaveLoadSlotMenu(isSaveMode: true);
        }

        private void ShowSaveSlotMenuFromSettings()
        {
            _session?.Renderer?.TryCloseActiveUiOverlay(UiOverlayCloseReason.Programmatic);
            ShowSaveSlotMenu(returnToSettingsAfterSave: true);
        }

        private void SaveCurrentSessionOrOpenSaveAs()
        {
            if (_session == null)
            {
                return;
            }
            if (_session.Renderer?.CanSaveOrLoad == false)
            {
                return;
            }

            if (!_currentSaveSlot.HasValue)
            {
                _session.Renderer?.TryCloseActiveUiOverlay(UiOverlayCloseReason.Programmatic);
                _returnToSettingsAfterSaveAs = false;
                ShowSaveSlotMenu();
                return;
            }

            SaveSlotInfo slot = SaveSlotService.GetSlot(_currentSaveSlot.Value);
            string saveName = slot.Metadata?.SaveName ?? $"Save Slot {_currentSaveSlot.Value}";
            SaveToSlot(_currentSaveSlot.Value, saveName);
        }

        private void RequestGameExit(Action exitAction)
        {
            RequestGameExit(() =>
            {
                exitAction();
                return Task.CompletedTask;
            });
        }

        private async void RequestGameExit(Func<Task> exitAction)
        {
            if (ShouldWarnBeforeGameExit())
            {
                ShowUnsavedGameExitPrompt(exitAction);
                return;
            }

            _session?.Renderer?.TryCloseActiveUiOverlay(UiOverlayCloseReason.Programmatic);
            _menuOverlayRenderer?.TryCloseActiveUiOverlay(UiOverlayCloseReason.Programmatic);
            await exitAction();
        }

        private bool ShouldWarnBeforeGameExit()
        {
            if (_session == null)
            {
                return false;
            }

            if (_session.Renderer?.CanSaveOrLoad == false)
            {
                return false;
            }

            if (!_currentSaveSlot.HasValue || !_lastSessionSaveUtc.HasValue)
            {
                return true;
            }

            return DateTime.UtcNow - _lastSessionSaveUtc.Value > ExitSaveWarningThreshold;
        }

        private void ShowUnsavedGameExitPrompt(Func<Task> exitAction)
        {
            if (_unsavedExitPromptRoot != null)
            {
                return;
            }

            Overlay.Visibility = Visibility.Visible;
            Overlay.IsHitTestVisible = true;

            Grid prompt = CreatePromptBackdrop();
            prompt.Focusable = true;
            _unsavedExitPromptRoot = prompt;

            void RemovePrompt()
            {
                if (_unsavedExitPromptRoot != null)
                {
                    Overlay.Children.Remove(_unsavedExitPromptRoot);
                    _unsavedExitPromptRoot = null;
                }
            }

            void Cancel()
            {
                RemovePrompt();
            }

            async void QuitWithoutSaving()
            {
                RemovePrompt();
                _session?.Renderer?.TryCloseActiveUiOverlay(UiOverlayCloseReason.Programmatic);
                _menuOverlayRenderer?.TryCloseActiveUiOverlay(UiOverlayCloseReason.Programmatic);
                await exitAction();
            }

            async void SaveThenQuit()
            {
                RemovePrompt();
                if (_currentSaveSlot.HasValue)
                {
                    SaveCurrentSessionToCurrentSlot();
                    _session?.Renderer?.TryCloseActiveUiOverlay(UiOverlayCloseReason.Programmatic);
                    _menuOverlayRenderer?.TryCloseActiveUiOverlay(UiOverlayCloseReason.Programmatic);
                    await exitAction();
                    return;
                }

                _exitAfterSaveAsAction = exitAction;
                _session?.Renderer?.TryCloseActiveUiOverlay(UiOverlayCloseReason.Programmatic);
                _menuOverlayRenderer?.TryCloseActiveUiOverlay(UiOverlayCloseReason.Programmatic);
                _returnToSettingsAfterSaveAs = false;
                ShowSaveSlotMenu();
            }

            prompt.PreviewKeyDown += (_, e) =>
            {
                if (e.Key == Key.Escape)
                {
                    Cancel();
                    e.Handled = true;
                }
                else if (e.Key == Key.Enter)
                {
                    SaveThenQuit();
                    e.Handled = true;
                }
            };

            Border panel = CreatePromptPanel(UnsavedExitPromptWidth, UnsavedExitPromptHeight);
            StackPanel stack = new()
            {
                Margin = new Thickness(PromptStackMargin),
                VerticalAlignment = VerticalAlignment.Center
            };

            stack.Children.Add(CreatePromptText("Unsaved Game", UnsavedExitTitleFontSize, FontWeights.Bold, TextAlignment.Center));
            stack.Children.Add(CreatePromptText(GetExitSaveWarningMessage(), UnsavedExitMessageFontSize, FontWeights.Normal, TextAlignment.Center));

            StackPanel buttons = new()
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0.0, UnsavedExitButtonTopMargin, 0.0, 0.0)
            };
            buttons.Children.Add(CreatePromptButton("Save then Quit", SaveThenQuit, width: UnsavedExitSaveButtonWidth));
            buttons.Children.Add(CreatePromptButton("Don't Save", QuitWithoutSaving, width: UnsavedExitDontSaveButtonWidth));
            buttons.Children.Add(CreatePromptButton("Cancel", Cancel, width: UnsavedExitCancelButtonWidth));

            stack.Children.Add(buttons);
            panel.Child = stack;
            AddPromptPanel(prompt, panel);
            Overlay.Children.Add(prompt);
            Keyboard.Focus(prompt);
        }

        private string GetExitSaveWarningMessage()
        {
            if (!_currentSaveSlot.HasValue || !_lastSessionSaveUtc.HasValue)
            {
                return "This game has not been saved to a slot yet. Save before quitting?";
            }

            TimeSpan age = DateTime.UtcNow - _lastSessionSaveUtc.Value;
            return $"The last save was {FormatSaveAge(age)} ago. Save again before quitting?";
        }

        private static string FormatSaveAge(TimeSpan age)
        {
            if (age.TotalMinutes < 1.0)
            {
                return "less than 1 minute";
            }

            if (age.TotalHours < 1.0)
            {
                int minutes = Math.Max(1, (int)Math.Floor(age.TotalMinutes));
                return minutes == 1 ? "1 minute" : $"{minutes} minutes";
            }

            int hours = Math.Max(1, (int)Math.Floor(age.TotalHours));
            int extraMinutes = Math.Max(0, age.Minutes);
            return extraMinutes == 0
                ? (hours == 1 ? "1 hour" : $"{hours} hours")
                : $"{hours}h {extraMinutes}m";
        }

        private void SaveCurrentSessionToCurrentSlot()
        {
            if (_session?.Renderer?.CanSaveOrLoad == false)
            {
                return;
            }

            if (!_currentSaveSlot.HasValue)
            {
                return;
            }

            SaveSlotInfo slot = SaveSlotService.GetSlot(_currentSaveSlot.Value);
            string saveName = slot.Metadata?.SaveName ?? $"Save Slot {_currentSaveSlot.Value}";
            SaveToSlot(_currentSaveSlot.Value, saveName);
        }

        private void LoadSessionFromSlot(int slotNumber, SaveGameMetadata? metadata, IProgress<double>? progress = null)
        {
            progress?.Report(0.02);
            StopAutosaveTracking();
            _session?.Renderer?.TryCloseActiveUiOverlay(UiOverlayCloseReason.Programmatic);
            _menuOverlayRenderer?.TryCloseActiveUiOverlay(UiOverlayCloseReason.Programmatic);
            _menuOverlayRenderer?.Dispose();
            _menuOverlayRenderer = null;
            _menuPresenter?.Dispose();
            _menuPresenter = null;
            ScreenUi.Children.Clear();

            if (_session != null)
            {
                _sessionManager.CloseSession(_session);
                _session = null;
            }

            progress?.Report(0.08);
            IProgress<double>? loadProgress = progress == null ? null : MapLoadingProgress(progress, 0.08, 0.46);
            _session = SaveSlotService.LoadSlot(slotNumber, loadProgress);
            progress?.Report(0.48);
            AttachMultiplayerSnapshotMetadataHandler(_session);
            ApplyLoadedPlayerMetadata(_session.State, metadata);
            _currentSaveMode = string.IsNullOrWhiteSpace(metadata?.GameMode)
                ? SaveGameMetadata.LocalGameMode
                : metadata.GameMode;
            ApplyLoadedOnlineMetadata(_session.State, metadata);
            BeginGameRunTracking(slotNumber, metadata?.TimePlayedSeconds ?? 0.0);
            progress?.Report(0.50);
            ResetCamera();
            ApplyWindowThemeBackground();
            progress?.Report(0.52);
            IProgress<double>? renderProgress = progress == null ? null : MapLoadingProgress(progress, 0.52, 0.94);
            _session.AttachRenderer(this, _playerColors, _playerNames, AppSettingsStore.Current.VisualTheme, renderProgress: renderProgress);
            if (_session.Renderer != null)
            {
                WireRendererRequests(_session.Renderer);
            }

            progress?.Report(0.94);
            RefreshGameCursor();
            _lastWheelCenter = new Point(Overlay.ActualWidth / 2, Overlay.ActualHeight / 2);
            UpdateViewportCulling();
            ApplyHitTestMode();
            PrewarmInteractionCache();
            if (string.Equals(_currentSaveMode, SaveGameMetadata.OnlineGameMode, StringComparison.OrdinalIgnoreCase))
            {
                _ = StartLoadedOnlineHostAsync(metadata);
            }

            progress?.Report(0.98);
        }

        private void BeginGameRunTracking(int? slotNumber, double elapsedSecondsBeforeRun)
        {
            _currentSaveSlot = slotNumber;
            _elapsedSecondsBeforeCurrentRun = Math.Max(0.0, elapsedSecondsBeforeRun);
            _gameRunStartedUtc = DateTime.UtcNow;
            _lastSessionSaveUtc = GetInitialLastSaveUtc(slotNumber);
            AttachAutosaveTracking();
        }

        private static DateTime? GetInitialLastSaveUtc(int? slotNumber)
        {
            if (!slotNumber.HasValue)
            {
                return null;
            }

            SaveGameMetadata? metadata = SaveSlotService.GetSlot(slotNumber.Value).Metadata;
            if (metadata == null)
            {
                return null;
            }

            return DateTime.UtcNow;
        }

        private void ClearPendingInitialSaveSlot()
        {
            _pendingInitialSaveSlot = null;
            _pendingInitialSaveName = null;
            _pendingInitialSaveMode = null;
        }

        private void AttachAutosaveTracking()
        {
            if (_session == null)
            {
                return;
            }
            if (_session.Renderer?.CanUseAutosave == false)
            {
                return;
            }

            _session.State.PlayerTurnChanged -= HandlePlayerTurnChangedForAutosave;
            _session.State.PlayerTurnChanged += HandlePlayerTurnChangedForAutosave;
        }

        private void StopAutosaveTracking()
        {
            if (_session != null)
            {
                _session.State.PlayerTurnChanged -= HandlePlayerTurnChangedForAutosave;
            }

            _autosaveQueued = false;
        }

        private void HandlePlayerTurnChangedForAutosave(byte _)
        {
            if (!AppSettingsStore.Current.AutosaveAfterTurn
                || !_currentSaveSlot.HasValue
                || _session == null
                || _session.Renderer?.CanUseAutosave == false
                || _autosaveQueued)
            {
                return;
            }

            _autosaveQueued = true;
            Dispatcher.BeginInvoke(new Action(() =>
            {
                _autosaveQueued = false;
                if (AppSettingsStore.Current.AutosaveAfterTurn
                    && _currentSaveSlot.HasValue
                    && _session != null
                    && _session.Renderer?.CanUseAutosave != false)
                {
                    SaveCurrentSessionOrOpenSaveAs();
                }
            }), System.Windows.Threading.DispatcherPriority.Background);
        }

        private void ApplyLoadedPlayerMetadata(GameState state, SaveGameMetadata? metadata)
        {
            int playerCount = state.NPlayers;
            string[] names = new string[playerCount];
            byte[] colors = new byte[playerCount];
            for (byte i = 0; i < playerCount; ++i)
            {
                names[i] = metadata?.PlayerNames != null && i < metadata.PlayerNames.Length && !string.IsNullOrWhiteSpace(metadata.PlayerNames[i])
                    ? metadata.PlayerNames[i]
                    : state.GetPlayerName(i);
                colors[i] = metadata?.PlayerColors != null && i < metadata.PlayerColors.Length
                    ? metadata.PlayerColors[i]
                    : (byte)(i % 8);
            }

            _playerNames = names;
            _playerColors = colors;
            state.SetPlayerNames(names);
        }

        private void ApplyLoadedOnlineMetadata(GameState state, SaveGameMetadata? metadata)
        {
            if (metadata == null
                || !string.Equals(metadata.GameMode, SaveGameMetadata.OnlineGameMode, StringComparison.OrdinalIgnoreCase))
            {
                ClearCurrentOnlineSessionCodes();
                return;
            }

            string localClientId = AppSettingsStore.GetOnlineClientId();
            AssignFreshOnlineSessionCode();

            _currentOnlineHostClientId = string.IsNullOrWhiteSpace(metadata.OnlineHostClientId)
                ? localClientId
                : metadata.OnlineHostClientId.Trim();

            _currentOnlinePlayerClientIds = new string[state.NPlayers];
            for (int i = 0; i < _currentOnlinePlayerClientIds.Length; ++i)
            {
                _currentOnlinePlayerClientIds[i] = metadata.OnlinePlayerClientIds != null
                    && i < metadata.OnlinePlayerClientIds.Length
                    && !string.IsNullOrWhiteSpace(metadata.OnlinePlayerClientIds[i])
                        ? metadata.OnlinePlayerClientIds[i].Trim()
                        : string.Empty;
            }

            if (!_currentOnlinePlayerClientIds.Any(id => string.Equals(id, _currentOnlineHostClientId, StringComparison.OrdinalIgnoreCase))
                && _currentOnlinePlayerClientIds.Length > 0)
            {
                _currentOnlinePlayerClientIds[0] = _currentOnlineHostClientId;
            }
        }

        private void ClearCurrentOnlineSessionCodes()
        {
            _currentOnlineSessionId = string.Empty;
            _currentOnlineJoinCode = string.Empty;
            _currentOnlineHostClientId = string.Empty;
            _currentOnlinePlayerClientIds = [];
        }

        private void AssignFreshOnlineSessionCode()
        {
            string code = NormalizeMultiplayerRoomCode(OnlineLobbyService.GenerateUnusedRoomCode());
            _currentOnlineSessionId = code;
            _currentOnlineJoinCode = code;
        }

        private async Task AssignFreshOnlineSessionCodeAsync(string serverUrl)
        {
            for (int attempt = 0; attempt < 20; ++attempt)
            {
                string code = NormalizeMultiplayerRoomCode(OnlineLobbyService.GenerateUnusedRoomCode());
                OnlineRunningGameProbeResult result = await ProbeOnlineRunningGameByCodeAsync(serverUrl, code);
                if (result.Result == OnlineJoinResult.NotFound
                    || result.Result == OnlineJoinResult.ConnectionFailed)
                {
                    _currentOnlineSessionId = code;
                    _currentOnlineJoinCode = code;
                    return;
                }
            }

            AssignFreshOnlineSessionCode();
        }

        private void ShowSaveLoadSlotMenu(bool isSaveMode)
        {
            if (_session?.Renderer?.CanSaveOrLoad == false)
            {
                return;
            }

            CloseSaveLoadSlotMenu();
            _saveLoadIsSaveMode = isSaveMode;
            Overlay.Visibility = Visibility.Visible;
            Overlay.IsHitTestVisible = true;

            bool light = AppSettingsStore.Current.VisualTheme == GameVisualThemeKind.Light;
            Brush background = light ? Brushes.White : Brushes.Black;
            Brush foreground = light ? Brushes.Black : Brushes.White;
            Brush muted = new SolidColorBrush(light ? Color.FromRgb(100, 100, 100) : Color.FromRgb(195, 195, 195));
            Brush border = foreground;

            Grid root = new()
            {
                Background = background,
                Focusable = true
            };
            root.PreviewKeyDown += (_, e) =>
            {
                if (!HasSaveLoadPromptOpen())
                {
                    HandleSaveLoadKeyDown(e);
                }
            };

            Viewbox viewbox = new()
            {
                Stretch = Stretch.Uniform,
                StretchDirection = StretchDirection.Both,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Child = BuildSaveLoadCanvas(isSaveMode, foreground, muted, border)
            };
            root.Children.Add(viewbox);

            Overlay.Children.Add(root);
            _saveLoadOverlayRoot = root;
            Keyboard.Focus(root);
        }

        private bool HasSaveLoadPromptOpen()
        {
            return _saveLoadOverlayRoot != null && _saveLoadOverlayRoot.Children.Count > 1;
        }

        private void HandleSaveLoadKeyDown(KeyEventArgs e)
        {
            switch (e.Key)
            {
                case Key.Escape:
                    _exitAfterSaveAsAction = null;
                    CloseSaveLoadSlotMenu();
                    if (_saveLoadIsSaveMode && _returnToSettingsAfterSaveAs)
                    {
                        _returnToSettingsAfterSaveAs = false;
                        _session?.Renderer?.ShowSettingsOverlay();
                    }

                    e.Handled = true;
                    return;
                case Key.W:
                case Key.A:
                case Key.Up:
                case Key.Left:
                    MoveSaveLoadSelection(-1);
                    e.Handled = true;
                    return;
                case Key.S:
                case Key.D:
                case Key.Down:
                case Key.Right:
                    MoveSaveLoadSelection(1);
                    e.Handled = true;
                    return;
                case Key.Enter:
                case Key.Space:
                    ActivateSelectedSaveLoadSlot();
                    e.Handled = true;
                    return;
                case Key.Delete:
                case Key.Back:
                    DeleteSelectedSaveLoadSlot();
                    e.Handled = true;
                    return;
            }

            int? slotNumber = GetSaveLoadSlotNumberFromKey(e.Key);
            if (slotNumber.HasValue)
            {
                _saveLoadSelectedSlot = slotNumber.Value;
                ShowSaveLoadSlotMenu(_saveLoadIsSaveMode);
                e.Handled = true;
            }
        }

        private static int? GetSaveLoadSlotNumberFromKey(Key key)
        {
            if (key is >= Key.D1 and <= Key.D8)
            {
                return key - Key.D0;
            }

            if (key is >= Key.NumPad1 and <= Key.NumPad8)
            {
                return key - Key.NumPad0;
            }

            return null;
        }

        private void MoveSaveLoadSelection(int direction)
        {
            int current = _saveLoadSelectedSlot ?? (direction > 0 ? 0 : SaveSlotService.SlotCount + 1);
            int next = current + Math.Sign(direction);
            if (next < 1)
            {
                next = SaveSlotService.SlotCount;
            }
            else if (next > SaveSlotService.SlotCount)
            {
                next = 1;
            }

            _saveLoadSelectedSlot = next;
            ShowSaveLoadSlotMenu(_saveLoadIsSaveMode);
        }

        private void ActivateSelectedSaveLoadSlot()
        {
            if (!_saveLoadSelectedSlot.HasValue)
            {
                MoveSaveLoadSelection(1);
                return;
            }

            SaveSlotInfo slot = SaveSlotService.GetSlot(_saveLoadSelectedSlot.Value);
            if (_saveLoadIsSaveMode)
            {
                BeginSaveToSlot(slot);
            }
            else if (slot.Exists)
            {
                LoadFromSlot(slot.SlotNumber);
            }
            else
            {
                ShowNewGameFromEmptySlotPrompt(slot);
            }
        }

        private void DeleteSelectedSaveLoadSlot()
        {
            if (!_saveLoadSelectedSlot.HasValue)
            {
                return;
            }

            SaveSlotInfo slot = SaveSlotService.GetSlot(_saveLoadSelectedSlot.Value);
            if (slot.Exists)
            {
                ConfirmDeleteSaveSlot(slot, _saveLoadIsSaveMode);
            }
        }

        private Canvas BuildSaveLoadCanvas(bool isSaveMode, Brush foreground, Brush muted, Brush border)
        {
            Canvas canvas = new()
            {
                Width = SaveLoadDesignWidth,
                Height = SaveLoadDesignHeight
            };

            TextBlock title = new()
            {
                Text = isSaveMode ? "Save\nGame" : "Load\nGame",
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = TitleFontSize,
                FontWeight = FontWeights.Bold,
                Foreground = foreground,
                LineHeight = TitleLineHeight,
                TextAlignment = TextAlignment.Center,
                Width = SaveLoadLeftWidth
            };
            Canvas.SetLeft(title, 0.0);
            Canvas.SetTop(title, TitleTop);
            canvas.Children.Add(title);

            TextBlock instructions = new()
            {
                Text = isSaveMode
                    ? "Click an empty\nslot to save.\nClick a filled slot\nto overwrite.\nClick the large x\nat the bottom to\ncancel."
                    : "Click on a saved\ngame to continue\nit. Click on the x\nto delete a save.\nClick the large x\nat the bottom to\nexit.",
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = InstructionsFontSize,
                Foreground = foreground,
                LineHeight = InstructionsLineHeight,
                TextAlignment = TextAlignment.Left,
                Width = SaveLoadLeftWidth - InstructionsRightInset
            };
            Canvas.SetLeft(instructions, InstructionsLeft);
            Canvas.SetTop(instructions, InstructionsTop);
            canvas.Children.Add(instructions);

            FrameworkElement closeButton = CreateSaveLoadCloseButton(foreground);
            Canvas.SetLeft(closeButton, LargeCloseButtonLeft);
            Canvas.SetTop(closeButton, LargeCloseButtonTop);
            canvas.Children.Add(closeButton);

            foreach (SaveSlotInfo slot in SaveSlotService.GetSlots())
            {
                FrameworkElement row = CreateSaveSlotRow(slot, isSaveMode, foreground, muted, border);
                Canvas.SetLeft(row, SaveLoadSlotLeft);
                Canvas.SetTop(row, SaveLoadSlotTop + (slot.SlotNumber - 1) * (SaveLoadSlotHeight + SaveLoadSlotGap));
                canvas.Children.Add(row);
            }

            return canvas;
        }

        private FrameworkElement CreateSaveLoadCloseButton(Brush foreground)
        {
            Grid button = new()
            {
                Width = LargeCloseButtonSize,
                Height = LargeCloseButtonSize,
                Cursor = Cursors.Hand
            };

            Ellipse outline = new()
            {
                Stroke = foreground,
                StrokeThickness = LargeCloseButtonStrokeThickness,
                Fill = Brushes.Transparent
            };
            button.Children.Add(outline);

            TextBlock glyph = new()
            {
                Text = "\u00D7",
                FontFamily = new FontFamily("Segoe UI Symbol"),
                FontSize = LargeCloseGlyphFontSize,
                FontWeight = FontWeights.Bold,
                Foreground = foreground,
                TextAlignment = TextAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0.0, LargeCloseGlyphTopNudge, 0.0, 0.0)
            };
            button.Children.Add(glyph);
            button.MouseLeftButtonDown += (_, e) =>
            {
                _exitAfterSaveAsAction = null;
                CloseSaveLoadSlotMenu();
                e.Handled = true;
            };
            return button;
        }

        private FrameworkElement CreateSaveSlotRow(SaveSlotInfo slot, bool isSaveMode, Brush foreground, Brush muted, Brush border)
        {
            Grid row = new()
            {
                Width = SaveLoadSlotWidth,
                Height = SaveLoadSlotHeight,
                Cursor = Cursors.Hand
            };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(SlotNumberColumnWidth) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(SlotNameColumnWidth) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(SlotPlayersColumnWidth) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(SlotInfoColumnWidth) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(SlotDeleteColumnWidth) });

            Border frame = new()
            {
                BorderBrush = slot.SlotNumber == _saveLoadSelectedSlot ? Brushes.Gold : border,
                BorderThickness = slot.SlotNumber == _saveLoadSelectedSlot ? new Thickness(SlotSelectedBorderThickness) : new Thickness(SlotBorderThickness),
                CornerRadius = new CornerRadius(SaveLoadSlotCornerRadius),
                Background = Brushes.Transparent
            };
            Grid.SetColumnSpan(frame, 5);
            row.Children.Add(frame);

            TextBlock number = new()
            {
                Text = $"{slot.SlotNumber}.",
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = SlotNumberFontSize,
                Foreground = foreground,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            row.Children.Add(number);

            TextBlock name = new()
            {
                Text = slot.Exists ? GetSlotDisplayName(slot) : "No Saved Game",
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = slot.Exists ? SlotNameFontSize : EmptySlotNameFontSize,
                FontStyle = slot.Exists ? FontStyles.Normal : FontStyles.Italic,
                Foreground = slot.Exists ? foreground : muted,
                TextDecorations = TextDecorations.Underline,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(SlotNameHorizontalMargin, 0.0, SlotNameHorizontalMargin, 0.0)
            };
            Grid.SetColumn(name, 1);
            row.Children.Add(name);

            if (slot.Exists && slot.Metadata != null)
            {
                FrameworkElement players = CreateSlotPlayerList(slot.Metadata, foreground);
                Grid.SetColumn(players, 2);
                row.Children.Add(players);

                TextBlock info = new()
                {
                    Text = $"{FormatGameMode(slot.Metadata.GameMode)}\n{FormatSlotDate(slot.Metadata.UpdatedUtc)}\nTime Played: {FormatDuration(slot.Metadata.TimePlayedSeconds)}\nSize: {FormatBytes(slot.SizeBytes)}",
                    FontFamily = new FontFamily("Segoe UI"),
                    FontSize = SlotInfoFontSize,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = foreground,
                    LineHeight = SlotInfoLineHeight,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0.0, 0.0, SlotInfoRightMargin, 0.0)
                };
                Grid.SetColumn(info, 3);
                row.Children.Add(info);

                TextBlock delete = new()
                {
                    Text = "\u00D7",
                    FontFamily = new FontFamily("Segoe UI Symbol"),
                    FontSize = SlotDeleteGlyphFontSize,
                    FontWeight = FontWeights.Bold,
                    Foreground = foreground,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0.0, SlotDeleteGlyphTopNudge, 0.0, 0.0),
                    Cursor = Cursors.Hand
                };
                delete.MouseLeftButtonDown += (_, e) =>
                {
                    ConfirmDeleteSaveSlot(slot, isSaveMode);
                    e.Handled = true;
                };
                Grid.SetColumn(delete, 4);
                row.Children.Add(delete);
            }

            row.MouseLeftButtonDown += (_, e) =>
            {
                if (isSaveMode)
                {
                    BeginSaveToSlot(slot);
                    e.Handled = true;
                    return;
                }

                if (slot.Exists)
                {
                    LoadFromSlot(slot.SlotNumber);
                    e.Handled = true;
                }
                else
                {
                    ShowNewGameFromEmptySlotPrompt(slot);
                    e.Handled = true;
                }
            };

            return row;
        }

        private void ShowNewGameFromEmptySlotPrompt(SaveSlotInfo slot)
        {
            if (_saveLoadOverlayRoot == null)
            {
                return;
            }

            Grid prompt = CreatePromptBackdrop();
            Border panel = CreatePromptPanel(NewGamePromptWidth, NewGamePromptHeight);
            StackPanel stack = new()
            {
                Margin = new Thickness(PromptStackMargin),
                VerticalAlignment = VerticalAlignment.Center
            };

            TextBlock title = CreatePromptText($"New Game in Slot {slot.SlotNumber}", PromptTitleFontSize, FontWeights.Bold, TextAlignment.Center);
            TextBox input = new()
            {
                Text = $"Save Slot {slot.SlotNumber}",
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = PromptInputFontSize,
                MaxLength = PromptInputMaxLength,
                Margin = new Thickness(0.0, NewGameInputTopMargin, 0.0, NewGameInputBottomMargin),
                Padding = new Thickness(PromptInputHorizontalPadding, PromptInputVerticalPadding, PromptInputHorizontalPadding, PromptInputVerticalPadding)
            };

            void Cancel()
            {
                _saveLoadOverlayRoot?.Children.Remove(prompt);
            }

            void StartLocal()
            {
                string saveName = string.IsNullOrWhiteSpace(input.Text) ? $"Save Slot {slot.SlotNumber}" : input.Text.Trim();
                BeginPendingLocalSetupFromSlot(slot.SlotNumber, saveName);
            }

            void StartOnline()
            {
                string saveName = string.IsNullOrWhiteSpace(input.Text) ? $"Save Slot {slot.SlotNumber}" : input.Text.Trim();
                BeginPendingOnlineSetupFromSlot(slot.SlotNumber, saveName);
            }

            input.KeyDown += (_, e) =>
            {
                if (e.Key == Key.Enter)
                {
                    StartLocal();
                    e.Handled = true;
                }
                else if (e.Key == Key.Escape)
                {
                    Cancel();
                    e.Handled = true;
                }
            };

            StackPanel buttons = new()
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            buttons.Children.Add(CreatePromptButton("Cancel", Cancel, width: NewGameCancelButtonWidth));
            buttons.Children.Add(CreatePromptButton("Start Local Game", StartLocal, width: NewGameLocalButtonWidth));
            buttons.Children.Add(CreatePromptButton("Start Online Game", StartOnline, width: NewGameOnlineButtonWidth));

            stack.Children.Add(title);
            stack.Children.Add(input);
            stack.Children.Add(buttons);
            panel.Child = stack;
            AddPromptPanel(prompt, panel);
            _saveLoadOverlayRoot.Children.Add(prompt);
            input.SelectAll();
            Keyboard.Focus(input);
        }

        private void BeginPendingLocalSetupFromSlot(int slotNumber, string saveName)
        {
            _pendingInitialSaveSlot = slotNumber;
            _pendingInitialSaveName = saveName;
            _pendingInitialSaveMode = SaveGameMetadata.LocalGameMode;
            CloseSaveLoadSlotMenu();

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
            _menuPresenter.ShowSetupScreen();
        }

        private void BeginPendingOnlineSetupFromSlot(int slotNumber, string saveName)
        {
            _pendingInitialSaveSlot = slotNumber;
            _pendingInitialSaveName = saveName;
            _pendingInitialSaveMode = SaveGameMetadata.OnlineGameMode;
            CloseSaveLoadSlotMenu();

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
            _menuPresenter.ShowOnlineHostSetupScreenForReservedSave();
        }

        private void ConfirmDeleteSaveSlot(SaveSlotInfo slot, bool isSaveMode)
        {
            ShowSaveLoadConfirmation(
                "Delete Save?",
                $"Delete \"{GetSlotDisplayName(slot)}\" from slot {slot.SlotNumber}? This cannot be undone.",
                "Delete",
                () =>
                {
                    SaveSlotService.DeleteSlot(slot.SlotNumber);
                    if (_currentSaveSlot == slot.SlotNumber)
                    {
                        _currentSaveSlot = null;
                        _lastSessionSaveUtc = null;
                    }

                    ShowSaveLoadSlotMenu(isSaveMode);
                });
        }

        private FrameworkElement CreateSlotPlayerList(SaveGameMetadata metadata, Brush foreground)
        {
            Canvas canvas = new()
            {
                Width = SlotPlayerListWidth,
                Height = SaveLoadSlotHeight
            };

            int count = Math.Min(metadata.PlayerNames.Length, metadata.PlayerColors.Length);
            int perColumn = count <= SlotPlayerSingleColumnMaxCount
                ? Math.Max(1, count)
                : SlotPlayerSingleColumnMaxCount;
            for (int i = 0; i < count; ++i)
            {
                int column = count <= SlotPlayerSingleColumnMaxCount ? 1 : i / perColumn;
                int row = count <= SlotPlayerSingleColumnMaxCount ? i : i % perColumn;
                double x = column == 0 ? 0.0 : SlotPlayerListColumnGap;
                double y = SlotPlayerListTop + row * SlotPlayerListRowGap;

                Ellipse dot = new()
                {
                    Width = SlotPlayerDotSize,
                    Height = SlotPlayerDotSize,
                    Stroke = foreground,
                    StrokeThickness = SlotPlayerDotStrokeThickness,
                    Fill = CreateSaveSlotPlayerBrush(metadata.PlayerColors[i])
                };
                Canvas.SetLeft(dot, x);
                Canvas.SetTop(dot, y + SlotPlayerDotTopNudge);
                canvas.Children.Add(dot);

                TextBlock name = new()
                {
                    Text = metadata.PlayerNames[i],
                    FontFamily = new FontFamily("Segoe UI"),
                    FontSize = SlotPlayerNameFontSize,
                    Foreground = foreground,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    Width = SlotPlayerNameWidth
                };
                Canvas.SetLeft(name, x + SlotPlayerNameLeftGap);
                Canvas.SetTop(name, y);
                canvas.Children.Add(name);
            }

            return canvas;
        }

        private void BeginSaveToSlot(SaveSlotInfo slot)
        {
            if (_session == null)
            {
                return;
            }

            if (slot.Exists)
            {
                ShowSaveLoadConfirmation(
                    "Overwrite Save?",
                    $"Overwrite \"{GetSlotDisplayName(slot)}\" in slot {slot.SlotNumber}? The old save will be lost.",
                    "Overwrite",
                    () => ShowSaveNamePrompt(slot));
                return;
            }

            ShowSaveNamePrompt(slot);
        }

        private void ShowSaveNamePrompt(SaveSlotInfo slot)
        {
            if (_saveLoadOverlayRoot == null)
            {
                return;
            }

            Grid prompt = CreatePromptBackdrop();
            Border panel = CreatePromptPanel(SaveNamePromptWidth, SaveNamePromptHeight);
            StackPanel stack = new()
            {
                Margin = new Thickness(PromptStackMargin),
                VerticalAlignment = VerticalAlignment.Center
            };

            TextBlock title = CreatePromptText("Name Save", PromptTitleFontSize, FontWeights.Bold, TextAlignment.Center);
            TextBox input = new()
            {
                Text = slot.Metadata?.SaveName ?? $"Save Slot {slot.SlotNumber}",
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = PromptInputFontSize,
                MaxLength = PromptInputMaxLength,
                Margin = new Thickness(0.0, SaveNameInputVerticalMargin, 0.0, SaveNameInputVerticalMargin),
                Padding = new Thickness(PromptInputHorizontalPadding, PromptInputVerticalPadding, PromptInputHorizontalPadding, PromptInputVerticalPadding)
            };

            void Cancel()
            {
                _saveLoadOverlayRoot?.Children.Remove(prompt);
            }

            async void Save()
            {
                string saveName = string.IsNullOrWhiteSpace(input.Text) ? $"Save Slot {slot.SlotNumber}" : input.Text.Trim();
                SaveToSlot(slot.SlotNumber, saveName);
                if (_exitAfterSaveAsAction != null)
                {
                    Func<Task> exitAction = _exitAfterSaveAsAction;
                    _exitAfterSaveAsAction = null;
                    CloseSaveLoadSlotMenu();
                    await exitAction();
                    return;
                }

                if (_returnToSettingsAfterSaveAs)
                {
                    _returnToSettingsAfterSaveAs = false;
                    CloseSaveLoadSlotMenu();
                    _session?.Renderer?.ShowSettingsOverlay();
                }
                else
                {
                    ShowSaveLoadSlotMenu(isSaveMode: true);
                }
            }

            input.KeyDown += (_, e) =>
            {
                if (e.Key == Key.Enter)
                {
                    Save();
                    e.Handled = true;
                }
                else if (e.Key == Key.Escape)
                {
                    Cancel();
                    e.Handled = true;
                }
            };

            StackPanel buttons = new()
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            buttons.Children.Add(CreatePromptButton("Cancel", Cancel));
            buttons.Children.Add(CreatePromptButton("Save", Save));

            stack.Children.Add(title);
            stack.Children.Add(input);
            stack.Children.Add(buttons);
            panel.Child = stack;
            AddPromptPanel(prompt, panel);
            _saveLoadOverlayRoot.Children.Add(prompt);
            input.SelectAll();
            Keyboard.Focus(input);
        }

        private void ShowSaveLoadConfirmation(string title, string message, string confirmLabel, Action onConfirm)
        {
            if (_saveLoadOverlayRoot == null)
            {
                return;
            }

            Grid prompt = CreatePromptBackdrop();
            void Cancel()
            {
                _saveLoadOverlayRoot?.Children.Remove(prompt);
            }

            void Confirm()
            {
                _saveLoadOverlayRoot?.Children.Remove(prompt);
                onConfirm();
            }

            prompt.PreviewKeyDown += (_, e) =>
            {
                if (e.Key == Key.Escape)
                {
                    Cancel();
                    e.Handled = true;
                }
                else if (e.Key == Key.Enter)
                {
                    Confirm();
                    e.Handled = true;
                }
            };

            Border panel = CreatePromptPanel(ConfirmationPromptWidth, ConfirmationPromptHeight);
            StackPanel stack = new()
            {
                Margin = new Thickness(PromptStackMargin),
                VerticalAlignment = VerticalAlignment.Center
            };

            stack.Children.Add(CreatePromptText(title, PromptTitleFontSize, FontWeights.Bold, TextAlignment.Center));
            stack.Children.Add(CreatePromptText(message, ConfirmationMessageFontSize, FontWeights.Normal, TextAlignment.Center));

            StackPanel buttons = new()
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0.0, ConfirmationButtonTopMargin, 0.0, 0.0)
            };
            buttons.Children.Add(CreatePromptButton("Cancel", Cancel));
            buttons.Children.Add(CreatePromptButton(confirmLabel, Confirm));

            stack.Children.Add(buttons);
            panel.Child = stack;
            AddPromptPanel(prompt, panel);
            _saveLoadOverlayRoot.Children.Add(prompt);
        }

        private Grid CreatePromptBackdrop()
        {
            Grid prompt = new()
            {
                Background = new SolidColorBrush(Color.FromArgb(
                    PromptBackdropAlpha,
                    PromptBackdropColorChannel,
                    PromptBackdropColorChannel,
                    PromptBackdropColorChannel))
            };
            Panel.SetZIndex(prompt, PromptBackdropZIndex);
            return prompt;
        }

        private Border CreatePromptPanel(double width, double height)
        {
            bool light = AppSettingsStore.Current.VisualTheme == GameVisualThemeKind.Light;
            Brush foreground = light ? Brushes.Black : Brushes.White;
            Brush background = light ? Brushes.White : Brushes.Black;
            return new Border
            {
                Width = width,
                Height = height,
                Background = background,
                BorderBrush = foreground,
                BorderThickness = new Thickness(PromptPanelBorderThickness),
                CornerRadius = new CornerRadius(PromptPanelCornerRadius),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
        }

        private void AddPromptPanel(Grid prompt, Border panel)
        {
            SizeChangedEventHandler? sizeChangedHandler = null;

            void UpdateScale()
            {
                double availableWidth = Math.Max(0.0, prompt.ActualWidth - 2.0 * PromptFitMargin);
                double availableHeight = Math.Max(0.0, prompt.ActualHeight - 2.0 * PromptFitMargin);
                double uiScale = Math.Max(0.05, AppSettingsStore.Current.UIScale);
                double fitScale = uiScale;
                if (availableWidth > 0.0 && availableHeight > 0.0 && panel.Width > 0.0 && panel.Height > 0.0)
                {
                    fitScale = Math.Min(availableWidth / panel.Width, availableHeight / panel.Height);
                }

                if (double.IsNaN(fitScale) || double.IsInfinity(fitScale) || fitScale <= 0.0)
                {
                    fitScale = uiScale;
                }

                double scale = Math.Max(PromptMinimumScale, Math.Min(uiScale, fitScale));
                panel.LayoutTransform = new ScaleTransform(scale, scale);
            }

            sizeChangedHandler = (_, _) => UpdateScale();
            prompt.SizeChanged += sizeChangedHandler;
            panel.Unloaded += (_, _) =>
            {
                if (sizeChangedHandler != null)
                {
                    prompt.SizeChanged -= sizeChangedHandler;
                    sizeChangedHandler = null;
                }
            };

            prompt.Children.Add(panel);
            UpdateScale();
        }

        private TextBlock CreatePromptText(string text, double fontSize, FontWeight weight, TextAlignment alignment)
        {
            bool light = AppSettingsStore.Current.VisualTheme == GameVisualThemeKind.Light;
            return new TextBlock
            {
                Text = text,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = fontSize,
                FontWeight = weight,
                Foreground = light ? Brushes.Black : Brushes.White,
                TextAlignment = alignment,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0.0, PromptTextVerticalMargin, 0.0, PromptTextVerticalMargin)
            };
        }

        private FrameworkElement CreatePromptButton(string text, Action onClick, double width = PromptButtonDefaultWidth, bool isEnabled = true)
        {
            bool light = AppSettingsStore.Current.VisualTheme == GameVisualThemeKind.Light;
            Brush foreground = light ? Brushes.Black : Brushes.White;
            Border button = new()
            {
                Width = width,
                Height = PromptButtonHeight,
                BorderBrush = isEnabled ? foreground : Brushes.Gray,
                BorderThickness = new Thickness(PromptButtonBorderThickness),
                CornerRadius = new CornerRadius(PromptButtonCornerRadius),
                Background = Brushes.Transparent,
                Margin = new Thickness(PromptButtonHorizontalMargin, 0.0, PromptButtonHorizontalMargin, 0.0),
                Cursor = isEnabled ? Cursors.Hand : Cursors.Arrow,
                Opacity = isEnabled ? 1.0 : DisabledPromptButtonOpacity,
                Child = new TextBlock
                {
                    Text = text,
                    FontFamily = new FontFamily("Segoe UI"),
                    FontSize = PromptButtonFontSize,
                    Foreground = isEnabled ? foreground : Brushes.Gray,
                    TextAlignment = TextAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            };
            button.MouseLeftButtonDown += (_, e) =>
            {
                if (isEnabled)
                {
                    onClick();
                }

                e.Handled = true;
            };
            return button;
        }

        private void CloseSaveLoadSlotMenu()
        {
            if (_saveLoadOverlayRoot != null)
            {
                Overlay.Children.Remove(_saveLoadOverlayRoot);
                _saveLoadOverlayRoot = null;
            }
        }

        private void SaveToSlot(int slotNumber, string saveName)
        {
            if (_session == null)
            {
                return;
            }

            double elapsedSeconds = GetCurrentGameElapsedSeconds();
            bool onlineMode = string.Equals(_currentSaveMode, SaveGameMetadata.OnlineGameMode, StringComparison.OrdinalIgnoreCase);
            SaveSlotService.SaveToSlot(
                _session,
                slotNumber,
                saveName,
                GetActivePlayerColors(),
                GetActivePlayerNames(),
                elapsedSeconds,
                _currentSaveMode,
                onlineMode ? string.Empty : _currentOnlineSessionId,
                _currentOnlineHostClientId,
                _currentOnlinePlayerClientIds);

            _currentSaveSlot = slotNumber;
            _elapsedSecondsBeforeCurrentRun = elapsedSeconds;
            _gameRunStartedUtc = DateTime.UtcNow;
            _lastSessionSaveUtc = _gameRunStartedUtc;
            if (string.Equals(_currentSaveMode, SaveGameMetadata.OnlineGameMode, StringComparison.OrdinalIgnoreCase))
            {
                _ = RegisterCurrentOnlineRunningGameAsync();
            }
        }

        private void LoadFromSlot(int slotNumber)
        {
            SaveSlotInfo slot = SaveSlotService.GetSlot(slotNumber);
            if (!slot.Exists)
            {
                return;
            }

            SaveGameMetadata? metadata = slot.Metadata ?? GamePersistence.ReadMetadata(slot.Path);
            CloseSaveLoadSlotMenu();
            RunWithLoadingScreen("Loading game...", progress => LoadSessionFromSlot(slotNumber, metadata, progress));
        }

        private string[] GetActivePlayerNames()
        {
            if (_session == null)
            {
                return [.. _playerNames];
            }

            string[] names = new string[_session.State.NPlayers];
            for (byte i = 0; i < names.Length; ++i)
            {
                names[i] = i < _playerNames.Length && !string.IsNullOrWhiteSpace(_playerNames[i])
                    ? _playerNames[i]
                    : _session.State.GetPlayerName(i);
            }

            return names;
        }

        private byte[] GetActivePlayerColors()
        {
            int count = _session?.State.NPlayers ?? _playerColors.Length;
            byte[] colors = new byte[count];
            for (int i = 0; i < colors.Length; ++i)
            {
                colors[i] = i < _playerColors.Length ? _playerColors[i] : (byte)(i % 8);
            }

            return colors;
        }

        private double GetCurrentGameElapsedSeconds()
        {
            return Math.Max(0.0, _elapsedSecondsBeforeCurrentRun + (DateTime.UtcNow - _gameRunStartedUtc).TotalSeconds);
        }

        private static string GetSlotDisplayName(SaveSlotInfo slot)
        {
            return string.IsNullOrWhiteSpace(slot.Metadata?.SaveName)
                ? $"Save Slot {slot.SlotNumber}"
                : slot.Metadata!.SaveName;
        }

        private static string FormatSlotDate(DateTime utc)
        {
            DateTime local = utc.Kind == DateTimeKind.Local ? utc : utc.ToLocalTime();
            return local.ToString("MMMM d, yyyy, H:mm", CultureInfo.CurrentCulture);
        }

        private static string FormatGameMode(string? mode)
        {
            return string.Equals(mode, SaveGameMetadata.OnlineGameMode, StringComparison.OrdinalIgnoreCase)
                ? SaveGameMetadata.OnlineGameMode
                : SaveGameMetadata.LocalGameMode;
        }

        private static string FormatDuration(double seconds)
        {
            TimeSpan time = TimeSpan.FromSeconds(Math.Max(0.0, seconds));
            return $"{(int)time.TotalHours}:{time.Minutes:00}:{time.Seconds:00}";
        }

        private static string FormatBytes(long bytes)
        {
            string[] units = ["B", "kB", "MB", "GB"];
            double value = Math.Max(0L, bytes);
            int unit = 0;
            while (value >= 1000.0 && unit < units.Length - 1)
            {
                value /= 1000.0;
                ++unit;
            }

            return unit == 0 ? $"{value:0} {units[unit]}" : $"{value:0.#} {units[unit]}";
        }

        private static Brush CreateSaveSlotPlayerBrush(byte colorIndex)
        {
            return GameVisualTheme.CreateThemedPlayerBrush(colorIndex, AppSettingsStore.Current.VisualTheme);
        }
    }
}
