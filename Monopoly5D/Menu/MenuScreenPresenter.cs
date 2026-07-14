using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using static Monopoly5D.MenuScreenLayout;

namespace Monopoly5D
{
    internal sealed record LocalGameSetupPlayer(string Name, byte ColorIndex, string OnlineClientId = "");

    internal sealed record LocalGameSetupOptions(
        IReadOnlyList<LocalGameSetupPlayer> Players,
        bool RandomizePlayerOrder,
        bool HardBankruptcy,
        bool JailPresent,
        bool ForceAuctions,
        bool StrictPresence,
        byte WinCondition,
        int StartingCapital,
        int TravelCarryMoneyLimit,
        int TravelCarryCardLimit,
        string GameMode = SaveGameMetadata.LocalGameMode,
        string OnlineRoomCode = "");

    internal sealed class MenuScreenPresenter : IDisposable
    {
        private enum MenuScreenKind
        {
            Title,
            Setup,
            JoinOnline,
            Message
        }

        private enum SetupMode
        {
            Local,
            OnlineHost,
            OnlineGuest
        }

        private enum MenuNavigationTargetKind
        {
            Button,
            CheckBox,
            ComboBox,
            TextInput,
            RosterRow,
            RosterRemove,
            AddPlayer,
            RoomCode
        }

        private sealed record MenuNavigationTarget(
            string Id,
            MenuNavigationTargetKind Kind,
            GameButton? Button = null,
            FrameworkElement? FocusElement = null,
            Action? Select = null,
            Action? Activate = null,
            Func<bool>? IsEnabled = null);

        private static readonly FontFamily TextFontFamily = new("Segoe UI");
        private static readonly FontFamily SymbolFontFamily = new("Segoe UI Symbol");
        private static Brush MenuBackground = CreateSolidBrush(0, 0, 0);
        private static Brush BorderBlack = CreateSolidBrush(7, 11, 11);
        private static Brush BorderWhite = CreateSolidBrush(255, 255, 255);
        private static Brush LogoRed = CreateSolidBrush(237, 27, 36);
        private static Brush TimelineArrowBlue = CreateSolidBrush(74, 136, 226);
        private static Brush PlaceholderGray = CreateSolidBrush(190, 190, 190);
        private static Brush TextWhite = CreateSolidBrush(255, 255, 255);
        private static Brush ScrollThumbGray = CreateSolidBrush(82, 82, 82);
        private static Brush CheckGreen = CreateSolidBrush(44, 255, 0);
        private static Brush SetupControlWhite = CreateSolidBrush(250, 250, 250);
        private static Brush[] OnlineGreen = CreateBrushes((17, 176, 12), (35, 230, 18), (144, 255, 135));
        private static Brush[] LocalGold = CreateBrushes((206, 170, 0), (255, 211, 0), (255, 239, 108));
        private static Brush[] LoadOrange = CreateBrushes((207, 108, 0), (255, 149, 22), (255, 187, 94));
        private static Brush[] QuitRed = CreateBrushes((197, 42, 48), (255, 68, 74), (255, 135, 139));
        private static Brush[] HelpMagenta = CreateBrushes((161, 7, 175), (239, 20, 255), (255, 153, 255));
        private static Brush[] SettingsSilver = CreateBrushes((150, 150, 150), (210, 210, 210), (244, 244, 244));
        private static Brush[] StartCyan = CreateBrushes((17, 176, 189), (31, 222, 230), (140, 247, 252));
        private static Brush[] RosterRemoveRed = CreateBrushes((197, 42, 48), (255, 68, 74), (255, 135, 139));
        private static Brush[] TransparentButton = CreateTransparentBrushes();
        private static Brush[] OverlayCloseButton = CreateOverlayCloseButtonBrushes();
        private static Brush[] BankruptcyGray = CreateBrushes((104, 111, 118), (160, 167, 175), (216, 223, 230));
        private static Brush[][] PlayerBrushes = CreateClassicPlayerBrushes();
        private static GameVisualThemeKind? AppliedMenuThemeKind;

        private static readonly string[] WinConditionOptions =
        [
            "First Monopoly",
            "Third Monopoly",
            "Fifth Monopoly",
            "Tenth Monopoly",
            "Last Bankruptcy",
            "Richest by Year 2",
            "Richest by Year 3",
            "Richest by Year 4",
            "Richest by Year 6",
            "Richest by Year 8",
            "Richest by Year 10",
            "Endless"
        ];

        private static readonly int[] StartingCapitalOptions = [0, 500, 1000, 1500, 2000, 2500, 3000];
        private static readonly int[] TravelCarryMoneyOptions =
        [
            0,
            100,
            500,
            1000,
            2000,
            5000,
            GameState.UnlimitedPossessionCarryLimit
        ];
        private static readonly int[] TravelCarryCardOptions = [0, 1, 2, 3, 4, 5, GameState.UnlimitedPossessionCarryLimit];
        private const double RosterDragThreshold = 9.0;

        private readonly MainWindow _mainWindow;
        private readonly Action _showRules;
        private readonly Action _showSettings;
        private readonly Action<LocalGameSetupOptions> _startLocalGame;
        private readonly Func<string, Task<OnlineJoinResult>> _joinOnlineGame;
        private readonly Func<Task<IReadOnlyList<OnlineRunningGameSnapshot>>> _findExistingOnlineGames;
        private readonly Action<OnlineRunningGameSnapshot> _joinExistingOnlineGame;
        private readonly Action<OnlineLobbySnapshot, string?> _onlineLobbyChanged;
        private readonly Action<OnlineLobbySnapshot> _onlineLobbyLeft;
        private readonly Action _loadGame;
        private readonly Action _showTitleScreen;
        private readonly Action _quitGame;
        private readonly List<GameButton> _buttons = [];
        private readonly List<GameButton> _titleNavigationButtons = [];
        private readonly List<PlayerSetupEntry> _players = [];
        private readonly Dictionary<byte, GameButton> _colorButtons = [];
        private readonly byte[] _colorNavigationOrder = [0, 1, 7, 2, 4, 6, 3, 5];

        private Grid? _root;
        private Canvas? _setupCanvas;
        private Canvas? _rosterCanvas;
        private CheckBox? _randomizeOrderCheckBox;
        private CheckBox? _hardBankruptcyCheckBox;
        private CheckBox? _jailPresentCheckBox;
        private CheckBox? _forceAuctionsCheckBox;
        private CheckBox? _strictPresenceCheckBox;
        private ComboBox? _winConditionComboBox;
        private ComboBox? _startingCapitalComboBox;
        private ComboBox? _travelCarryMoneyComboBox;
        private ComboBox? _travelCarryCardComboBox;
        private GameButton? _setupExitButton;
        private GameButton? _setupRulesButton;
        private GameButton? _setupSettingsButton;
        private GameButton? _startGameButton;
        private GameButton? _onlineRoomNewButton;
        private GameButton? _onlineRoomToggleButton;
        private GameButton? _onlineRoomCopyButton;
        private GameButton? _joinCodeToggleButton;
        private GameButton? _joinButton;
        private GameButton? _joinExistingButton;
        private GameButton? _joinExitButton;
        private Border? _addPlayerSelectionBorder;
        private TextBlock? _onlineRoomCodeText;
        private TextBox? _joinCodeTextBox;
        private PasswordBox? _joinCodePasswordBox;
        private ScrollViewer? _joinExistingScrollViewer;
        private Border? _joinExistingScrollThumb;
        private int _selectedPlayerIndex;
        private MenuScreenKind _screenKind;
        private SetupMode _setupMode = SetupMode.Local;
        private OnlineLobbyRoom? _onlineRoom;
        private readonly string _onlineLocalClientId;
        private int _onlineLocalPlayerIndex;
        private bool _onlineRoomCodeVisible;
        private string _joinRoomCode = string.Empty;
        private bool _joinRoomCodeVisible;
        private bool _syncingJoinCodeInput;
        private int _rosterDragStartIndex = -1;
        private Point _rosterDragStartPoint;
        private bool _rosterDragMoved;
        private Canvas? _rosterDragRow;
        private bool _applyingOnlineLobbySnapshot;
        private string? _selectedMenuTargetId;
        private GameButton? _selectedMenuButton;
        private GameButton? _keyboardPressedMenuButton;
        private bool _disposed;

        public MenuScreenPresenter(
            MainWindow mainWindow,
            string onlineClientId,
            Action showRules,
            Action showSettings,
            Action<LocalGameSetupOptions> startLocalGame,
            Func<string, Task<OnlineJoinResult>> joinOnlineGame,
            Func<Task<IReadOnlyList<OnlineRunningGameSnapshot>>> findExistingOnlineGames,
            Action<OnlineRunningGameSnapshot> joinExistingOnlineGame,
            Action<OnlineLobbySnapshot, string?> onlineLobbyChanged,
            Action<OnlineLobbySnapshot> onlineLobbyLeft,
            Action loadGame,
            Action showTitleScreen,
            Action quitGame)
        {
            _mainWindow = mainWindow;
            _showRules = showRules;
            _showSettings = showSettings;
            _startLocalGame = startLocalGame;
            _joinOnlineGame = joinOnlineGame;
            _findExistingOnlineGames = findExistingOnlineGames;
            _joinExistingOnlineGame = joinExistingOnlineGame;
            _onlineLobbyChanged = onlineLobbyChanged;
            _onlineLobbyLeft = onlineLobbyLeft;
            _loadGame = loadGame;
            _showTitleScreen = showTitleScreen;
            _quitGame = quitGame;
            _onlineLocalClientId = string.IsNullOrWhiteSpace(onlineClientId)
                ? AppSettingsStore.GetOnlineClientId()
                : onlineClientId.Trim();
        }

        public bool IsVisible => _root != null;
        public string OnlineClientId => _onlineLocalClientId;

        public void ApplyOnlineLobbySnapshot(OnlineLobbySnapshot snapshot)
        {
            if (string.IsNullOrWhiteSpace(snapshot.RoomCode))
            {
                return;
            }

            _applyingOnlineLobbySnapshot = true;
            try
            {
                _setupMode = string.Equals(snapshot.HostClientId, _onlineLocalClientId, StringComparison.OrdinalIgnoreCase)
                    ? SetupMode.OnlineHost
                    : SetupMode.OnlineGuest;
                _onlineRoom = CreateRoomFromSnapshot(snapshot);
                int localIndex = snapshot.Slots.FindIndex(slot =>
                    string.Equals(slot.ClientId, _onlineLocalClientId, StringComparison.OrdinalIgnoreCase));
                if (_setupMode == SetupMode.OnlineGuest && localIndex < 0)
                {
                    // Kicks and lobby closures are delivered as explicit lobby messages.
                    // Ignore transient or stale snapshots that do not include this client
                    // rather than bouncing the guest back to the join screen.
                    return;
                }

                ApplyPlayersFromOnlineSnapshot(snapshot);
                _selectedPlayerIndex = Math.Clamp(_onlineLocalPlayerIndex, 0, Math.Max(0, _players.Count - 1));
                RenderSetupScreen();
            }
            finally
            {
                _applyingOnlineLobbySnapshot = false;
            }
        }

        public void ShowOnlineGuestSetupScreen(OnlineLobbySnapshot snapshot)
        {
            ApplyOnlineLobbySnapshot(snapshot);
        }

        public void RefreshCurrentScreen()
        {
            if (!IsVisible)
            {
                return;
            }

            if (_screenKind == MenuScreenKind.Setup)
            {
                RenderSetupScreen();
            }
            else if (_screenKind == MenuScreenKind.JoinOnline)
            {
                ShowJoinOnlineGameScreen();
            }
            else
            {
                ShowTitleScreen();
            }
        }

        public bool TryHandleKey(Key key, ModifierKeys modifiers, bool isRepeat)
        {
            if (!IsVisible)
            {
                return false;
            }

            if (Keyboard.FocusedElement is TextBox focusedTextBox && IsRosterNameBox(focusedTextBox))
            {
                if (key is Key.Enter or Key.Return or Key.Escape or Key.Tab)
                {
                    _root?.Focus();
                    Keyboard.Focus(_root);
                    SetSelectedMenuTarget($"roster:{_selectedPlayerIndex}");
                    return true;
                }

                return false;
            }

            if (_screenKind == MenuScreenKind.JoinOnline && IsJoinCodeInputFocused())
            {
                if (key is Key.Enter or Key.Return)
                {
                    TryJoinEnteredRoom();
                    return true;
                }

                if (key == Key.Escape)
                {
                    ShowTitleScreen();
                    return true;
                }

                return false;
            }

            if (Keyboard.FocusedElement is ComboBox focusedComboBox && focusedComboBox.IsDropDownOpen)
            {
                return false;
            }

            if (key == Key.F11)
            {
                return false;
            }

            if (key == Key.Escape)
            {
                if (_screenKind == MenuScreenKind.Setup)
                {
                    ExitSetupScreen();
                    return true;
                }

                if (_screenKind is MenuScreenKind.JoinOnline or MenuScreenKind.Message)
                {
                    ShowTitleScreen();
                    return true;
                }

                return false;
            }

            if (key is Key.Enter or Key.Return or Key.Space)
            {
                if (isRepeat)
                {
                    return true;
                }

                return ActivateSelectedMenuTarget();
            }

            if (_screenKind == MenuScreenKind.Setup
                && modifiers.HasFlag(ModifierKeys.Shift)
                && key is Key.W or Key.S)
            {
                if (isRepeat)
                {
                    return true;
                }

                return TryReorderSelectedRosterEntry(key == Key.W ? -1 : 1);
            }

            if (key is Key.A or Key.D or Key.W or Key.S)
            {
                if (isRepeat)
                {
                    return true;
                }

                int direction = key is Key.A or Key.W ? -1 : 1;
                int step = modifiers.HasFlag(ModifierKeys.Shift) ? 5 : 1;
                return MoveMenuSelection(direction, step);
            }

            if (_screenKind == MenuScreenKind.Setup && key is Key.Delete or Key.Back)
            {
                if (isRepeat)
                {
                    return true;
                }

                if (TryGetSelectedRosterIndex(out int index) && index > 0)
                {
                    RemovePlayerAt(index);
                    return true;
                }
            }

            return false;
        }

        public void EndKeyboardPress()
        {
            if (_keyboardPressedMenuButton == null)
            {
                return;
            }

            _keyboardPressedMenuButton.SetProgrammaticallyPressed(false);
            _keyboardPressedMenuButton = null;
        }

        public void ShowTitleScreen()
        {
            _showTitleScreen();
            RefreshMenuThemeBrushes();
            ClearVisuals();
            _screenKind = MenuScreenKind.Title;
            Grid root = CreateRoot();
            Canvas canvas = CreateDesignCanvas();

            AddTitleBackgroundArt(canvas);
            AddTitleLogo(canvas);
            AddTitleButtonRow(canvas, "Start Online Game", StartCyan, 0, 860.0, ShowOnlineHostSetupScreen);
            AddTitleButtonRow(canvas, "Join Online Game", OnlineGreen, 1, 895.0, ShowJoinOnlineGameScreen);
            AddTitleButtonRow(canvas, "Start Local Game", LocalGold, 2, 930.0, ShowSetupScreen);
            AddTitleButtonRow(canvas, "Load Game", LoadOrange, 3, 840.0, _loadGame);
            AddTitleButtonRow(canvas, "Quit Game", QuitRed, 4, 885.0, _quitGame);
            AddTitleBottomButtons(canvas);
            AddTitleLegalText(canvas);

            AddCanvasToRoot(root, canvas);
            _mainWindow.ScreenUi.Children.Clear();
            _mainWindow.ScreenUi.Visibility = Visibility.Visible;
            _mainWindow.ScreenUi.IsHitTestVisible = true;
            _mainWindow.ScreenUi.Children.Add(root);
            _root = root;
            SetSelectedMenuTarget("title:6");
        }

        private static void AddTitleBackgroundArt(Canvas canvas)
        {
            string imagePath = System.IO.Path.Combine(AppContext.BaseDirectory, TitleBackgroundImagePath);
            if (!File.Exists(imagePath))
            {
                return;
            }

            BitmapImage source = new();
            source.BeginInit();
            source.CacheOption = BitmapCacheOption.OnLoad;
            source.UriSource = new Uri(imagePath, UriKind.Absolute);
            source.EndInit();
            source.Freeze();

            Image art = new()
            {
                Source = source,
                Width = DesignWidth,
                Height = DesignHeight,
                Stretch = Stretch.UniformToFill,
                IsHitTestVisible = false
            };
            Canvas.SetLeft(art, 0.0);
            Canvas.SetTop(art, 0.0);
            canvas.Children.Add(art);
        }

        public void ShowSetupScreen()
        {
            bool shouldResetRoster = _setupMode != SetupMode.Local;
            _setupMode = SetupMode.Local;
            _onlineRoom = null;
            _onlineLocalPlayerIndex = 0;
            if (shouldResetRoster)
            {
                _players.Clear();
            }

            RenderSetupScreen();
        }

        public void ShowOnlineHostSetupScreen()
        {
            _setupMode = SetupMode.OnlineHost;
            _onlineRoom = OnlineLobbyService.CreateRoom(_onlineLocalClientId);
            _onlineLocalPlayerIndex = 0;
            _onlineRoomCodeVisible = false;
            _players.Clear();
            _players.Add(new PlayerSetupEntry
            {
                IsOnlineSlotAssigned = true,
                IsOnlineSlotConnected = true,
                OnlineClientId = _onlineLocalClientId
            });
            RenderSetupScreen();
        }

        public void ShowOnlineHostSetupScreenForReservedSave()
        {
            ShowOnlineHostSetupScreen();
        }

        private void RenderSetupScreen()
        {
            RefreshMenuThemeBrushes();
            ClearVisuals();
            _screenKind = MenuScreenKind.Setup;
            EnsureInitialRoster();

            Grid root = CreateRoot();
            Canvas canvas = CreateDesignCanvas();
            _setupCanvas = canvas;

            BuildGameRulesPanel(canvas);
            BuildRosterPanel(canvas);
            BuildColorChooserPanel(canvas);
            if (IsOnlineSetup)
            {
                BuildOnlineRoomCodePanel(canvas);
            }
            BuildSetupStartButton(canvas);
            RefreshSetupState();
            SyncOnlineRoomSlotsFromRoster();

            AddCanvasToRoot(root, canvas);
            _mainWindow.ScreenUi.Children.Clear();
            _mainWindow.ScreenUi.Visibility = Visibility.Visible;
            _mainWindow.ScreenUi.IsHitTestVisible = true;
            _mainWindow.ScreenUi.Children.Add(root);
            _root = root;
            SelectDefaultSetupTarget();
        }

        public void ShowJoinOnlineGameScreen()
        {
            RefreshMenuThemeBrushes();
            ClearVisuals();
            _screenKind = MenuScreenKind.JoinOnline;

            Grid root = CreateRoot();
            Canvas canvas = CreateDesignCanvas();

            TextBlock title = new()
            {
                Text = "Enter room code",
                FontFamily = TextFontFamily,
                FontSize = JoinScreenTitleFontSize,
                Foreground = TextWhite,
                TextAlignment = TextAlignment.Center,
                Width = JoinScreenTitleWidth,
                IsHitTestVisible = false
            };
            Canvas.SetLeft(title, (DesignWidth - JoinScreenTitleWidth) / 2.0);
            Canvas.SetTop(title, JoinScreenTitleTop);
            canvas.Children.Add(title);

            Border codeBorder = new()
            {
                Width = JoinCodeBoxWidth,
                Height = JoinCodeBoxHeight,
                BorderBrush = BorderWhite,
                BorderThickness = new Thickness(JoinCodeBoxBorderThickness),
                CornerRadius = new CornerRadius(JoinCodeBoxRadius),
                Background = MenuBackground
            };
            Canvas.SetLeft(codeBorder, JoinCodeBoxLeft);
            Canvas.SetTop(codeBorder, JoinCodeBoxTop);
            canvas.Children.Add(codeBorder);

            _joinCodeTextBox = CreateJoinCodeTextBox();
            _joinCodePasswordBox = CreateJoinCodePasswordBox();
            _joinCodeTextBox.Visibility = _joinRoomCodeVisible ? Visibility.Visible : Visibility.Collapsed;
            _joinCodePasswordBox.Visibility = _joinRoomCodeVisible ? Visibility.Collapsed : Visibility.Visible;
            Canvas.SetLeft(_joinCodeTextBox, JoinCodeBoxLeft + 22.0);
            Canvas.SetTop(_joinCodeTextBox, JoinCodeBoxTop + 24.0);
            Canvas.SetLeft(_joinCodePasswordBox, JoinCodeBoxLeft + 22.0);
            Canvas.SetTop(_joinCodePasswordBox, JoinCodeBoxTop + 24.0);
            canvas.Children.Add(_joinCodeTextBox);
            canvas.Children.Add(_joinCodePasswordBox);

            _joinCodeToggleButton = CreateRoundedButton(_joinRoomCodeVisible ? "Hide" : "Show", TransparentButton, JoinSmallButtonWidth, JoinSmallButtonHeight, JoinSmallButtonFontSize, JoinSmallButtonRadius, BorderWhite, TextWhite);
            _joinCodeToggleButton.Clicked += _ =>
            {
                _joinRoomCodeVisible = !_joinRoomCodeVisible;
                ShowJoinOnlineGameScreen();
            };
            PlaceButton(canvas, _joinCodeToggleButton, JoinShowButtonLeft, JoinSmallButtonTop);

            _joinButton = CreateRoundedButton("Join!", TransparentButton, JoinSmallButtonWidth, JoinSmallButtonHeight, JoinSmallButtonFontSize, JoinSmallButtonRadius, BorderWhite, TextWhite);
            _joinButton.Clicked += _ => TryJoinEnteredRoom();
            PlaceButton(canvas, _joinButton, JoinButtonLeft, JoinSmallButtonTop);

            _joinExistingButton = CreateRoundedButton("Join existing game", TransparentButton, JoinExistingButtonWidth, JoinExistingButtonHeight, JoinExistingButtonFontSize, JoinSmallButtonRadius, BorderWhite, TextWhite);
            _joinExistingButton.Clicked += _ => ShowJoinExistingGameScreen();
            PlaceButton(canvas, _joinExistingButton, JoinExistingButtonLeft, JoinExistingButtonTop);

            _joinExitButton = CreateOverlayStyleCloseButton();
            _joinExitButton.Clicked += _ => ShowTitleScreen();
            PlaceButton(canvas, _joinExitButton, JoinExitButtonLeft, JoinExitButtonTop);

            AddCanvasToRoot(root, canvas);
            _mainWindow.ScreenUi.Children.Clear();
            _mainWindow.ScreenUi.Visibility = Visibility.Visible;
            _mainWindow.ScreenUi.IsHitTestVisible = true;
            _mainWindow.ScreenUi.Children.Add(root);
            _root = root;
            SetSelectedMenuTarget("join:code");
            FocusJoinCodeInput();
        }

        public void ShowOnlineKickedScreen()
        {
            ShowJoinResultMessage("Kicked", "You were kicked from the online game.", [("Ok", ShowTitleScreen)]);
        }

        public void ShowOnlineDisconnectedScreen()
        {
            ShowJoinResultMessage("Disconnected", "You were disconnected from the online game.", [("Ok", ShowTitleScreen)]);
        }

        public void ShowOnlineLobbyClosedScreen()
        {
            ShowJoinResultMessage("Lobby Closed", "The host closed the online lobby.", [("Ok", ShowTitleScreen)]);
        }

        public void ShowOnlineGameHostLeftScreen()
        {
            ShowJoinResultMessage("Host Left", "The host left the online game.", [("Ok", ShowTitleScreen)]);
        }

        public void ShowOnlineJoinRejectedScreen()
        {
            ShowJoinResultMessage(
                "Cannot Join",
                "This online game is full or does not contain a player slot you can use.",
                [("Ok", ShowJoinOnlineGameScreen)]);
        }

        public void ShowClaimAbandonedPlayerScreen(
            OnlineRunningGameSnapshot runningGame,
            IReadOnlyList<int> claimableSlots,
            Action<OnlineRunningGameSnapshot, int> claimSlot)
        {
            RefreshMenuThemeBrushes();
            ClearVisuals();
            _screenKind = MenuScreenKind.Message;

            Grid root = CreateRoot();
            Canvas canvas = CreateDesignCanvas();

            TextBlock title = new()
            {
                Text = "Choose Player",
                FontFamily = TextFontFamily,
                FontSize = 72.0,
                FontWeight = FontWeights.Bold,
                Foreground = TextWhite,
                Width = DesignWidth,
                TextAlignment = TextAlignment.Center,
                IsHitTestVisible = false
            };
            Canvas.SetTop(title, 170.0);
            canvas.Children.Add(title);

            TextBlock message = new()
            {
                Text = "Several abandoned player slots are available. Choose one to claim.",
                FontFamily = TextFontFamily,
                FontSize = 32.0,
                Foreground = TextWhite,
                Width = 980.0,
                TextAlignment = TextAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
                IsHitTestVisible = false
            };
            Canvas.SetLeft(message, (DesignWidth - message.Width) / 2.0);
            Canvas.SetTop(message, 265.0);
            canvas.Children.Add(message);

            bool compactRows = claimableSlots.Count > 6;
            double buttonWidth = 560.0;
            double buttonHeight = compactRows ? 54.0 : 66.0;
            double buttonFontSize = compactRows ? 24.0 : 30.0;
            double gap = compactRows ? 9.0 : 14.0;
            double totalHeight = claimableSlots.Count * buttonHeight + Math.Max(0, claimableSlots.Count - 1) * gap;
            double top = Math.Max(335.0, (DesignHeight - totalHeight) / 2.0);
            double left = (DesignWidth - buttonWidth) / 2.0;
            for (int i = 0; i < claimableSlots.Count; ++i)
            {
                int slotIndex = claimableSlots[i];
                if (slotIndex < 0 || slotIndex >= runningGame.Slots.Count)
                {
                    continue;
                }

                OnlineLobbySlotSnapshot slot = runningGame.Slots[slotIndex];
                string name = string.IsNullOrWhiteSpace(slot.Name) ? $"Player{slotIndex + 1}" : slot.Name.Trim();
                GameButton button = CreateRoundedButton(
                    name,
                    TransparentButton,
                    buttonWidth,
                    buttonHeight,
                    buttonFontSize,
                    JoinSmallButtonRadius,
                    BorderWhite,
                    TextWhite);
                button.Clicked += _ => claimSlot(runningGame, slotIndex);
                _buttons.Add(button);
                _titleNavigationButtons.Add(button);
                PlaceButton(canvas, button, left, top + i * (buttonHeight + gap));

                Ellipse colorDot = new()
                {
                    Width = 38.0,
                    Height = 38.0,
                    Fill = GetRunningGamePlayerBrush(slot.ColorIndex),
                    Stroke = BorderWhite,
                    StrokeThickness = 2.0,
                    IsHitTestVisible = false
                };
                Canvas.SetLeft(colorDot, left + 22.0);
                Canvas.SetTop(colorDot, top + i * (buttonHeight + gap) + (buttonHeight - colorDot.Height) / 2.0);
                canvas.Children.Add(colorDot);
            }

            GameButton cancelButton = CreateRoundedButton(
                "Cancel",
                TransparentButton,
                JoinPromptButtonWidth,
                JoinPromptButtonHeight,
                JoinSmallButtonFontSize,
                JoinSmallButtonRadius,
                BorderWhite,
                TextWhite);
            cancelButton.Clicked += _ => ShowJoinOnlineGameScreen();
            _buttons.Add(cancelButton);
            _titleNavigationButtons.Add(cancelButton);
            PlaceButton(canvas, cancelButton, (DesignWidth - JoinPromptButtonWidth) / 2.0, 910.0);

            AddCanvasToRoot(root, canvas);
            _mainWindow.ScreenUi.Children.Clear();
            _mainWindow.ScreenUi.Visibility = Visibility.Visible;
            _mainWindow.ScreenUi.IsHitTestVisible = true;
            _mainWindow.ScreenUi.Children.Add(root);
            _root = root;
            SelectFirstMenuTarget();
        }

        public void Clear()
        {
            ClearVisuals();
            _players.Clear();
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            Clear();
        }

        private void AddTitleLogo(Canvas canvas)
        {
            Border logoBorder = new()
            {
                Width = TitleLogoWidth,
                Height = TitleLogoHeight,
                Background = LogoRed,
                BorderBrush = BorderWhite,
                BorderThickness = new Thickness(TitleLogoBorderThickness),
                CornerRadius = new CornerRadius(TitleLogoCornerRadius)
            };
            Canvas.SetLeft(logoBorder, TitleLogoLeft);
            Canvas.SetTop(logoBorder, TitleLogoTop);
            canvas.Children.Add(logoBorder);

            TextBlock title = new()
            {
                Text = "5D MONOPOLY",
                FontFamily = TextFontFamily,
                FontSize = TitleLogoMainFontSize,
                FontWeight = FontWeights.Bold,
                Foreground = TextWhite,
                Width = TitleLogoWidth,
                TextAlignment = TextAlignment.Center,
                IsHitTestVisible = false
            };
            Canvas.SetLeft(title, TitleLogoLeft);
            Canvas.SetTop(title, TitleLogoTop + TitleLogoMainTextTop);
            canvas.Children.Add(title);

            TextBlock subtitle = new()
            {
                Text = "with Multiverse Time Travel",
                FontFamily = TextFontFamily,
                FontSize = TitleLogoSubtitleFontSize,
                FontWeight = FontWeights.Bold,
                Foreground = TextWhite,
                Width = TitleLogoWidth,
                TextAlignment = TextAlignment.Center,
                IsHitTestVisible = false
            };
            Canvas.SetLeft(subtitle, TitleLogoLeft);
            Canvas.SetTop(subtitle, TitleLogoTop + TitleLogoSubtitleTextTop);
            canvas.Children.Add(subtitle);
        }

        private void AddTitleButtonRow(Canvas canvas, string text, Brush[] brushes, int row, double arrowWidth, Action? onClick, bool isDeactivated = false)
        {
            double y = TitleButtonTop + row * TitleButtonSpacing;
            Polygon arrow = CreateTimelineArrow(arrowWidth, TitleArrowHeight);
            Canvas.SetLeft(arrow, TitleArrowLeft);
            Canvas.SetTop(arrow, y + (TitleButtonHeight - TitleArrowHeight) / 2.0);
            canvas.Children.Add(arrow);

            GameButton button = CreateRoundedButton(text, brushes, TitleButtonWidth, TitleButtonHeight, TitleButtonFontSize, TitleButtonRadius);
            if (onClick != null)
            {
                button.Clicked += _ => onClick();
            }
            button.IsDeactivated = isDeactivated;
            _titleNavigationButtons.Add(button);
            PlaceButton(canvas, button, TitleButtonLeft, y);
        }

        private void AddTitleBottomButtons(Canvas canvas)
        {
            Polygon arrow = CreateTimelineArrow(850.0, TitleArrowHeight);
            Canvas.SetLeft(arrow, TitleArrowLeft);
            Canvas.SetTop(arrow, TitleHelpButtonTop + (TitleCircleButtonSize - TitleArrowHeight) / 2.0);
            canvas.Children.Add(arrow);

            GameButton rules = CreateCircleButton("?", HelpMagenta, TitleCircleButtonSize, TitleCircleGlyphFontSize, TextFontFamily, BorderBlack);
            rules.Clicked += _ => _showRules();
            _titleNavigationButtons.Add(rules);
            PlaceButton(canvas, rules, TitleHelpButtonLeft, TitleHelpButtonTop);

            GameButton settings = CreateCircleButton("\u2699", SettingsSilver, TitleCircleButtonSize, TitleCircleGlyphFontSize, SymbolFontFamily, BorderBlack);
            settings.Clicked += _ => _showSettings();
            _titleNavigationButtons.Add(settings);
            PlaceButton(canvas, settings, TitleSettingsButtonLeft, TitleHelpButtonTop);
        }

        private static void AddTitleLegalText(Canvas canvas)
        {
            TextBlock legal = new()
            {
                Text = TitleLegalText,
                FontFamily = TextFontFamily,
                FontSize = TitleLegalFontSize,
                Foreground = TextWhite,
                Opacity = TitleLegalOpacity,
                Width = TitleLegalWidth,
                TextWrapping = TextWrapping.NoWrap,
                TextTrimming = TextTrimming.CharacterEllipsis,
                IsHitTestVisible = false
            };
            Canvas.SetLeft(legal, TitleLegalLeft);
            Canvas.SetTop(legal, TitleLegalTop);
            canvas.Children.Add(legal);
        }

        private void BuildGameRulesPanel(Canvas canvas)
        {
            Border panel = CreateOutlinePanel(RulesPanelWidth, RulesPanelHeight, SetupPanelCornerRadius);
            Canvas.SetLeft(panel, RulesPanelLeft);
            Canvas.SetTop(panel, RulesPanelTop);
            canvas.Children.Add(panel);

            canvas.Children.Add(CreateText("Gamerules", SetupPanelTitleFontSize, FontWeights.Normal, TextWhite, RulesPanelLeft + RulesTitleLeft, RulesPanelTop + RulesTitleTop));

            _randomizeOrderCheckBox = CreateSetupCheckBox("Randomize Order", isChecked: true);
            _randomizeOrderCheckBox.IsChecked = _onlineRoom?.RandomizePlayerOrder ?? true;
            _randomizeOrderCheckBox.IsEnabled = CanEditGameRules;
            Canvas.SetLeft(_randomizeOrderCheckBox, RulesPanelLeft + RulesContentLeft);
            Canvas.SetTop(_randomizeOrderCheckBox, RulesPanelTop + RulesFirstControlTop);
            canvas.Children.Add(_randomizeOrderCheckBox);

            _hardBankruptcyCheckBox = CreateSetupCheckBox("Hard Bankruptcies", isChecked: false);
            _hardBankruptcyCheckBox.IsChecked = _onlineRoom?.HardBankruptcy ?? false;
            _hardBankruptcyCheckBox.IsEnabled = CanEditGameRules;
            Canvas.SetLeft(_hardBankruptcyCheckBox, RulesPanelLeft + RulesContentLeft);
            Canvas.SetTop(_hardBankruptcyCheckBox, RulesPanelTop + RulesFirstControlTop + RulesControlSpacing);
            canvas.Children.Add(_hardBankruptcyCheckBox);

            _jailPresentCheckBox = CreateSetupCheckBox("Jail Present", isChecked: true);
            _jailPresentCheckBox.IsChecked = _onlineRoom?.JailPresent ?? true;
            _jailPresentCheckBox.IsEnabled = CanEditGameRules;
            Canvas.SetLeft(_jailPresentCheckBox, RulesPanelLeft + RulesContentLeft);
            Canvas.SetTop(_jailPresentCheckBox, RulesPanelTop + RulesFirstControlTop + 2.0 * RulesControlSpacing);
            canvas.Children.Add(_jailPresentCheckBox);

            _forceAuctionsCheckBox = CreateSetupCheckBox("Force Auctions", isChecked: false);
            _forceAuctionsCheckBox.IsChecked = _onlineRoom?.ForceAuctions ?? false;
            _forceAuctionsCheckBox.IsEnabled = CanEditGameRules;
            Canvas.SetLeft(_forceAuctionsCheckBox, RulesPanelLeft + RulesContentLeft);
            Canvas.SetTop(_forceAuctionsCheckBox, RulesPanelTop + RulesFirstControlTop + 3.0 * RulesControlSpacing);
            canvas.Children.Add(_forceAuctionsCheckBox);

            _strictPresenceCheckBox = CreateSetupCheckBox("Strict Presence", isChecked: true);
            _strictPresenceCheckBox.IsChecked = _onlineRoom?.StrictPresence ?? true;
            _strictPresenceCheckBox.IsEnabled = CanEditGameRules;
            Canvas.SetLeft(_strictPresenceCheckBox, RulesPanelLeft + RulesContentLeft);
            Canvas.SetTop(_strictPresenceCheckBox, RulesPanelTop + RulesFirstControlTop + 4.0 * RulesControlSpacing);
            canvas.Children.Add(_strictPresenceCheckBox);

            canvas.Children.Add(CreateText("Win Condition:", SetupSmallTextFontSize, FontWeights.Normal, TextWhite, RulesPanelLeft + RulesOptionLabelLeft, RulesPanelTop + RulesWinConditionLabelTop));
            _winConditionComboBox = CreateSetupComboBox(WinConditionOptions);
            _winConditionComboBox.SelectedIndex = Math.Clamp(_onlineRoom?.WinCondition ?? 0, 0, WinConditionOptions.Length - 1);
            _winConditionComboBox.IsEnabled = CanEditGameRules;
            Canvas.SetLeft(_winConditionComboBox, RulesPanelLeft + RulesOptionComboLeft);
            Canvas.SetTop(_winConditionComboBox, RulesPanelTop + RulesWinConditionComboTop);
            canvas.Children.Add(_winConditionComboBox);

            canvas.Children.Add(CreateText("Starting Capital:", SetupSmallTextFontSize, FontWeights.Normal, TextWhite, RulesPanelLeft + RulesOptionLabelLeft, RulesPanelTop + RulesStartingCapitalLabelTop));
            _startingCapitalComboBox = CreateSetupComboBox(StartingCapitalOptions.Select(static value => $"${value}"));
            _startingCapitalComboBox.SelectedIndex = GetOptionIndex(StartingCapitalOptions, _onlineRoom?.StartingCapital ?? 1500, 1500);
            _startingCapitalComboBox.IsEnabled = CanEditGameRules;
            Canvas.SetLeft(_startingCapitalComboBox, RulesPanelLeft + RulesOptionComboLeft);
            Canvas.SetTop(_startingCapitalComboBox, RulesPanelTop + RulesStartingCapitalComboTop);
            canvas.Children.Add(_startingCapitalComboBox);

            canvas.Children.Add(CreateText("Travel Money:", SetupSmallTextFontSize, FontWeights.Normal, TextWhite, RulesPanelLeft + RulesOptionLabelLeft, RulesPanelTop + RulesTravelMoneyLabelTop));
            _travelCarryMoneyComboBox = CreateSetupComboBox(TravelCarryMoneyOptions.Select(FormatTravelCarryMoneyOption));
            _travelCarryMoneyComboBox.SelectedIndex = GetOptionIndex(TravelCarryMoneyOptions, _onlineRoom?.TravelCarryMoneyLimit ?? 1000, 1000);
            _travelCarryMoneyComboBox.IsEnabled = CanEditGameRules;
            Canvas.SetLeft(_travelCarryMoneyComboBox, RulesPanelLeft + RulesOptionComboLeft);
            Canvas.SetTop(_travelCarryMoneyComboBox, RulesPanelTop + RulesTravelMoneyComboTop);
            canvas.Children.Add(_travelCarryMoneyComboBox);

            canvas.Children.Add(CreateText("Travel Cards:", SetupSmallTextFontSize, FontWeights.Normal, TextWhite, RulesPanelLeft + RulesOptionLabelLeft, RulesPanelTop + RulesTravelCardsLabelTop));
            _travelCarryCardComboBox = CreateSetupComboBox(TravelCarryCardOptions.Select(FormatTravelCarryCardOption));
            _travelCarryCardComboBox.SelectedIndex = GetOptionIndex(TravelCarryCardOptions, _onlineRoom?.TravelCarryCardLimit ?? 3, 3);
            _travelCarryCardComboBox.IsEnabled = CanEditGameRules;
            Canvas.SetLeft(_travelCarryCardComboBox, RulesPanelLeft + RulesOptionComboLeft);
            Canvas.SetTop(_travelCarryCardComboBox, RulesPanelTop + RulesTravelCardsComboTop);
            canvas.Children.Add(_travelCarryCardComboBox);

            GameButton exit = CreateCircleButton("\u00D7", QuitRed, RulesBottomButtonSize, RulesBottomGlyphFontSize, SymbolFontFamily);
            exit.Clicked += _ => ExitSetupScreen();
            _setupExitButton = exit;
            PlaceButton(canvas, exit, RulesPanelLeft + 6.0, RulesExitTop);

            GameButton rules = CreateCircleButton("?", HelpMagenta, RulesBottomButtonSize, RulesBottomGlyphFontSize, TextFontFamily);
            rules.Clicked += _ => _showRules();
            _setupRulesButton = rules;
            PlaceButton(canvas, rules, RulesPanelLeft + 6.0 + RulesBottomButtonSize + RulesBottomButtonSpacing, RulesExitTop);

            GameButton settings = CreateCircleButton("\u2699", SettingsSilver, RulesBottomButtonSize, RulesBottomGlyphFontSize, SymbolFontFamily);
            settings.Clicked += _ => _showSettings();
            _setupSettingsButton = settings;
            PlaceButton(canvas, settings, RulesPanelLeft + 6.0 + 2.0 * (RulesBottomButtonSize + RulesBottomButtonSpacing), RulesExitTop);

            AttachGameRuleSyncHandlers();
        }

        private void BuildRosterPanel(Canvas canvas)
        {
            _rosterCanvas = new Canvas
            {
                Width = RosterWidth,
                Height = 1020.0,
                Background = Brushes.Transparent
            };
            Canvas.SetLeft(_rosterCanvas, RosterLeft);
            Canvas.SetTop(_rosterCanvas, RosterTop);
            canvas.Children.Add(_rosterCanvas);
            RebuildRosterRows();
        }

        private void BuildColorChooserPanel(Canvas canvas)
        {
            Border panel = CreateOutlinePanel(ColorPanelWidth, ColorPanelHeight, SetupPanelCornerRadius);
            Canvas.SetLeft(panel, ColorPanelLeft);
            Canvas.SetTop(panel, ColorPanelTop);
            canvas.Children.Add(panel);

            TextBlock title = new()
            {
                Text = "Choose a\nColor",
                FontFamily = TextFontFamily,
                FontSize = ColorPanelTitleFontSize,
                FontWeight = FontWeights.Normal,
                Foreground = TextWhite,
                TextAlignment = TextAlignment.Center,
                LineHeight = 82.0,
                Width = ColorPanelWidth,
                IsHitTestVisible = false
            };
            Canvas.SetLeft(title, ColorPanelLeft);
            Canvas.SetTop(title, ColorPanelTop + ColorPanelTitleTop);
            canvas.Children.Add(title);

            (double X, double Y)[] positions =
            [
                (20.0, 184.0),
                (160.0, 276.0),
                (300.0, 184.0),
                (20.0, 366.0),
                (160.0, 458.0),
                (300.0, 366.0),
                (20.0, 548.0),
                (300.0, 548.0)
            ];
            _colorButtons.Clear();
            for (byte positionIndex = 0; positionIndex < _colorNavigationOrder.Length; ++positionIndex)
            {
                byte color = _colorNavigationOrder[positionIndex];
                GameButton button = CreateColorButton(color);
                button.Tag = color;
                button.Clicked += tag =>
                {
                    if (tag is byte colorIndex)
                    {
                        AssignSelectedPlayerColor(colorIndex);
                    }
                };

                _colorButtons[color] = button;
                PlaceButton(canvas, button, ColorPanelLeft + positions[positionIndex].X, ColorPanelTop + positions[positionIndex].Y);
            }
        }

        private void BuildSetupStartButton(Canvas canvas)
        {
            double top = IsOnlineSetup ? OnlineSetupStartButtonTop : SetupStartButtonTop;
            double height = IsOnlineSetup ? OnlineSetupStartButtonHeight : SetupStartButtonHeight;
            double fontSize = IsOnlineSetup ? OnlineSetupStartButtonFontSize : SetupStartButtonFontSize;
            string text = IsOnlineSetup ? "Start Game" : "Start\nGame";
            GameButton startButton = CreateRoundedButton(text, StartCyan, SetupStartButtonWidth, height, fontSize, SetupStartButtonRadius);
            startButton.Clicked += _ => TryStartConfiguredGame();
            _startGameButton = startButton;
            PlaceButton(canvas, startButton, SetupStartButtonLeft, top);
        }

        private void BuildOnlineRoomCodePanel(Canvas canvas)
        {
            if (_onlineRoom == null)
            {
                return;
            }

            _onlineRoomNewButton = CreateRoundedButton("New", TransparentButton, OnlineRoomButtonWidth, OnlineRoomButtonHeight, OnlineRoomButtonFontSize, OnlineRoomButtonRadius, BorderWhite, TextWhite);
            _onlineRoomNewButton.IsDeactivated = _setupMode != SetupMode.OnlineHost;
            _onlineRoomNewButton.Clicked += _ =>
            {
                if (_setupMode == SetupMode.OnlineHost && _onlineRoom != null)
                {
                    string oldRoomCode = _onlineRoom.RoomCode;
                    OnlineLobbyService.ChangeRoomCode(_onlineRoom);
                    RefreshOnlineRoomCodeVisual();
                    PublishOnlineLobbySnapshot(oldRoomCode);
                }
            };
            PlaceButton(canvas, _onlineRoomNewButton, OnlineRoomButtonLeft, OnlineRoomButtonTop);

            _onlineRoomToggleButton = CreateRoundedButton(_onlineRoomCodeVisible ? "Hide" : "Show", TransparentButton, OnlineRoomButtonWidth, OnlineRoomButtonHeight, OnlineRoomButtonFontSize, OnlineRoomButtonRadius, BorderWhite, TextWhite);
            _onlineRoomToggleButton.Clicked += _ =>
            {
                _onlineRoomCodeVisible = !_onlineRoomCodeVisible;
                RefreshOnlineRoomCodeVisual();
            };
            PlaceButton(canvas, _onlineRoomToggleButton, OnlineRoomButtonLeft, OnlineRoomButtonTop + OnlineRoomButtonHeight + OnlineRoomButtonSpacing);

            _onlineRoomCopyButton = CreateRoundedButton("Copy", TransparentButton, OnlineRoomButtonWidth, OnlineRoomButtonHeight, OnlineRoomButtonFontSize, OnlineRoomButtonRadius, BorderWhite, TextWhite);
            _onlineRoomCopyButton.Clicked += _ =>
            {
                try
                {
                    Clipboard.SetText(_onlineRoom.RoomCode);
                }
                catch
                {
                    // Clipboard access can fail if another process has it locked; the button should fail quietly.
                }
            };
            PlaceButton(canvas, _onlineRoomCopyButton, OnlineRoomButtonLeft, OnlineRoomButtonTop + 2.0 * (OnlineRoomButtonHeight + OnlineRoomButtonSpacing));

            TextBlock label = new()
            {
                Text = "Room Code",
                FontFamily = TextFontFamily,
                FontSize = OnlineRoomLabelFontSize,
                Foreground = TextWhite,
                TextAlignment = TextAlignment.Center,
                Width = OnlineRoomLabelWidth,
                IsHitTestVisible = false
            };
            Canvas.SetLeft(label, OnlineRoomLabelLeft);
            Canvas.SetTop(label, OnlineRoomLabelTop);
            canvas.Children.Add(label);

            Border codeBox = new()
            {
                Width = OnlineRoomCodeWidth,
                Height = OnlineRoomCodeHeight,
                BorderBrush = BorderWhite,
                BorderThickness = new Thickness(OnlineRoomCodeBorderThickness),
                CornerRadius = new CornerRadius(OnlineRoomCodeRadius),
                Background = MenuBackground,
                IsHitTestVisible = false
            };
            Canvas.SetLeft(codeBox, OnlineRoomCodeLeft);
            Canvas.SetTop(codeBox, OnlineRoomCodeTop);
            canvas.Children.Add(codeBox);

            _onlineRoomCodeText = new TextBlock
            {
                FontFamily = TextFontFamily,
                FontSize = OnlineRoomCodeFontSize,
                FontWeight = FontWeights.Bold,
                Foreground = TextWhite,
                TextAlignment = TextAlignment.Center,
                Width = OnlineRoomCodeWidth,
                Height = OnlineRoomCodeHeight,
                LineHeight = OnlineRoomCodeFontSize * 1.18,
                IsHitTestVisible = false
            };
            Canvas.SetLeft(_onlineRoomCodeText, OnlineRoomCodeLeft);
            Canvas.SetTop(_onlineRoomCodeText, OnlineRoomCodeTop + 8.0);
            canvas.Children.Add(_onlineRoomCodeText);
            RefreshOnlineRoomCodeVisual();
        }

        private void RebuildRosterRows()
        {
            if (_rosterCanvas == null)
            {
                return;
            }

            ClearRosterRowButtons();
            _rosterCanvas.Children.Clear();
            _addPlayerSelectionBorder = null;

            for (int i = 0; i < _players.Count; ++i)
            {
                AddRosterRow(_rosterCanvas, i, _players[i]);
            }

            if (CanManageRoster && _players.Count < 8)
            {
                AddRosterAddButton(_rosterCanvas);
            }

            RefreshRosterSelection();
            RefreshColorButtonStates();
            RefreshStartButtonState();
            RefreshMenuSelection();
        }

        private void AddRosterRow(Canvas canvas, int index, PlayerSetupEntry entry)
        {
            double y = index * (RosterRowHeight + RosterRowSpacing);
            Canvas row = new()
            {
                Width = RosterWidth,
                Height = RosterRowHeight,
                Background = Brushes.Transparent,
                Cursor = CanReorderRoster && entry.IsOnlineSlotAssigned ? Cursors.SizeAll : Cursors.Arrow
            };
            row.MouseLeftButtonDown += (_, e) => HandleRosterRowMouseDown(index, row, e);
            row.MouseMove += (_, e) => HandleRosterRowMouseMove(row, e);
            row.MouseLeftButtonUp += (_, e) => HandleRosterRowMouseUp(index, row, e);
            row.LostMouseCapture += (_, _) => ResetRosterDrag();

            Border selectedHighlight = new()
            {
                Width = RosterWidth - 56.0,
                Height = RosterRowHeight - 18.0,
                CornerRadius = new CornerRadius(22.0),
                BorderBrush = BorderWhite,
                BorderThickness = new Thickness(0.0),
                Background = Brushes.Transparent,
                IsHitTestVisible = false
            };
            Canvas.SetTop(selectedHighlight, (RosterRowHeight - selectedHighlight.Height) / 2.0);
            row.Children.Add(selectedHighlight);
            entry.SelectionBorder = selectedHighlight;

            if (CanManageRoster && index > 0)
            {
                GameButton remove = CreateGlyphButton("\u00D7", RosterRemoveSize, RosterRemoveSize, RosterAddFontSize, TransparentButton, SymbolFontFamily, TextWhite);
                remove.Clicked += _ =>
                {
                    RemovePlayerAt(index);
                };
                entry.RemoveButton = remove;
                Canvas.SetLeft(remove.Visual, RosterRemoveLeft);
                Canvas.SetTop(remove.Visual, RosterRemoveTop);
                row.Children.Add(remove.Visual);
                _buttons.Add(remove);
            }

            Ellipse colorPreview = new()
            {
                Width = RosterColorSize,
                Height = RosterColorSize,
                Fill = GetEntryFill(entry),
                Stroke = BorderWhite,
                StrokeThickness = 4.0,
                IsHitTestVisible = false
            };
            Canvas.SetLeft(colorPreview, RosterColorLeft);
            Canvas.SetTop(colorPreview, (RosterRowHeight - RosterColorSize) / 2.0);
            row.Children.Add(colorPreview);
            entry.ColorPreview = colorPreview;

            Grid nameHost = CreateNameEditor(entry, index);
            Canvas.SetLeft(nameHost, RosterNameLeft);
            Canvas.SetTop(nameHost, RosterNameTop);
            row.Children.Add(nameHost);

            Canvas.SetTop(row, y);
            canvas.Children.Add(row);
        }

        private void HandleRosterRowMouseDown(int index, Canvas row, MouseButtonEventArgs e)
        {
            if (IsMouseEventFromTextBox(e.OriginalSource))
            {
                SelectPlayer(index);
                return;
            }

            if (!CanReorderRoster || !_players[index].IsOnlineSlotAssigned)
            {
                SelectPlayer(index);
                return;
            }

            _rosterDragStartIndex = index;
            _rosterDragStartPoint = e.GetPosition(_rosterCanvas ?? row);
            _rosterDragMoved = false;
            _rosterDragRow = row;
            row.CaptureMouse();
            e.Handled = true;
        }

        private void HandleRosterRowMouseMove(Canvas row, MouseEventArgs e)
        {
            if (!ReferenceEquals(row, _rosterDragRow) || _rosterDragStartIndex < 0)
            {
                return;
            }

            Point current = e.GetPosition(_rosterCanvas ?? row);
            if (Math.Abs(current.Y - _rosterDragStartPoint.Y) >= RosterDragThreshold)
            {
                _rosterDragMoved = true;
            }
        }

        private void HandleRosterRowMouseUp(int index, Canvas row, MouseButtonEventArgs e)
        {
            if (!ReferenceEquals(row, _rosterDragRow) || _rosterDragStartIndex < 0)
            {
                return;
            }

            int startIndex = _rosterDragStartIndex;
            bool moved = _rosterDragMoved;
            Point releasePoint = e.GetPosition(_rosterCanvas ?? row);
            if (row.IsMouseCaptured)
            {
                row.ReleaseMouseCapture();
            }

            ResetRosterDrag();

            if (moved)
            {
                MoveRosterEntry(startIndex, GetRosterIndexFromPoint(releasePoint));
            }
            else
            {
                SelectPlayer(index);
            }

            e.Handled = true;
        }

        private void ResetRosterDrag()
        {
            _rosterDragStartIndex = -1;
            _rosterDragMoved = false;
            _rosterDragRow = null;
        }

        private int GetRosterIndexFromPoint(Point point)
        {
            if (_players.Count == 0)
            {
                return 0;
            }

            double stride = RosterRowHeight + RosterRowSpacing;
            int index = (int)Math.Round(point.Y / stride);
            int maxIndex = _players.Count - 1;
            if (IsOnlineSetup)
            {
                maxIndex = Math.Max(0, GetOnlineAssignedSlotCount() - 1);
            }

            return Math.Clamp(index, 0, maxIndex);
        }

        private void MoveRosterEntry(int fromIndex, int toIndex)
        {
            if (!CanReorderRoster
                || fromIndex < 0
                || fromIndex >= _players.Count
                || !_players[fromIndex].IsOnlineSlotAssigned
                || toIndex < 0
                || toIndex >= _players.Count
                || fromIndex == toIndex)
            {
                return;
            }

            PlayerSetupEntry moved = _players[fromIndex];
            _players.RemoveAt(fromIndex);
            if (IsOnlineSetup)
            {
                toIndex = Math.Clamp(toIndex, 0, Math.Max(0, GetOnlineAssignedSlotCount()));
            }

            _players.Insert(toIndex, moved);
            NormalizeOnlineRosterEntries();
            RefreshOnlineLocalPlayerIndexFromRoster();
            int movedIndex = Math.Max(0, _players.IndexOf(moved));
            _selectedPlayerIndex = movedIndex;
            _selectedMenuTargetId = $"roster:{movedIndex}";
            SyncOnlineRoomSlotsFromRoster();
            RebuildRosterRows();
        }

        private void RefreshOnlineLocalPlayerIndexFromRoster()
        {
            if (!IsOnlineSetup)
            {
                return;
            }

            int index = _players.FindIndex(player =>
                string.Equals(player.OnlineClientId, _onlineLocalClientId, StringComparison.OrdinalIgnoreCase));
            _onlineLocalPlayerIndex = index >= 0 ? index : Math.Clamp(_onlineLocalPlayerIndex, 0, Math.Max(0, _players.Count - 1));
        }

        private static bool IsMouseEventFromTextBox(object source)
        {
            DependencyObject? current = source as DependencyObject;
            while (current != null)
            {
                if (current is TextBox)
                {
                    return true;
                }

                current = VisualTreeHelper.GetParent(current);
            }

            return false;
        }

        private void AddRosterAddButton(Canvas canvas)
        {
            double y = _players.Count * (RosterRowHeight + RosterRowSpacing) + RosterAddTopPadding;

            Canvas row = new()
            {
                Width = RosterWidth,
                Height = RosterRowHeight,
                Background = Brushes.Transparent,
                Cursor = Cursors.Hand
            };

            Border selectedHighlight = new()
            {
                Width = RosterWidth - 56.0,
                Height = RosterRowHeight - 18.0,
                CornerRadius = new CornerRadius(22.0),
                BorderBrush = BorderWhite,
                BorderThickness = new Thickness(3.0),
                Background = Brushes.Transparent,
                Opacity = 0.0,
                IsHitTestVisible = false
            };
            Canvas.SetTop(selectedHighlight, (RosterRowHeight - selectedHighlight.Height) / 2.0);
            row.Children.Add(selectedHighlight);
            _addPlayerSelectionBorder = selectedHighlight;

            row.MouseLeftButtonDown += (_, e) =>
            {
                AddPlayer();
                e.Handled = true;
            };

            TextBlock plus = new()
            {
                Text = "+",
                FontFamily = TextFontFamily,
                FontSize = RosterAddFontSize,
                Foreground = TextWhite,
                IsHitTestVisible = false
            };
            Canvas.SetLeft(plus, RosterAddGlyphLeft);
            Canvas.SetTop(plus, 12.0);
            row.Children.Add(plus);

            TextBlock label = new()
            {
                Text = "Add Player",
                FontFamily = TextFontFamily,
                FontSize = RosterAddFontSize,
                Foreground = TextWhite,
                IsHitTestVisible = false
            };
            Canvas.SetLeft(label, RosterAddTextLeft);
            Canvas.SetTop(label, 12.0);
            row.Children.Add(label);

            Canvas.SetTop(row, y);
            canvas.Children.Add(row);
        }

        private Grid CreateNameEditor(PlayerSetupEntry entry, int index)
        {
            Grid host = new()
            {
                Width = RosterNameWidth,
                Height = RosterNameHeight,
                Background = Brushes.Transparent
            };

            if (IsOnlineSetup && !entry.IsOnlineSlotAssigned)
            {
                TextBlock waiting = new()
                {
                    Text = "Waiting for player",
                    FontFamily = TextFontFamily,
                    FontSize = RosterNameFontSize * 0.82,
                    FontStyle = FontStyles.Italic,
                    Foreground = PlaceholderGray,
                    TextDecorations = TextDecorations.Underline,
                    VerticalAlignment = VerticalAlignment.Center,
                    IsHitTestVisible = false
                };
                host.Children.Add(waiting);
                entry.Placeholder = waiting;
                return host;
            }

            bool canEditName = CanEditRosterEntry(index);

            TextBox textBox = new()
            {
                Text = entry.Name,
                MaxLength = 30,
                FontFamily = TextFontFamily,
                FontSize = RosterNameFontSize,
                FontWeight = FontWeights.Normal,
                Foreground = TextWhite,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0.0),
                CaretBrush = TextWhite,
                TextDecorations = TextDecorations.Underline,
                Padding = new Thickness(0.0),
                VerticalContentAlignment = VerticalAlignment.Center,
                IsReadOnly = !canEditName,
                IsHitTestVisible = canEditName,
                Cursor = canEditName ? Cursors.IBeam : Cursors.Arrow
            };

            TextBlock placeholder = new()
            {
                Text = CanShowEnterNamePlaceholder(index) ? "Enter name" : string.Empty,
                FontFamily = TextFontFamily,
                FontSize = RosterNameFontSize,
                FontStyle = FontStyles.Italic,
                Foreground = PlaceholderGray,
                TextDecorations = TextDecorations.Underline,
                IsHitTestVisible = false,
                VerticalAlignment = VerticalAlignment.Center
            };

            textBox.GotKeyboardFocus += (_, _) =>
            {
                if (canEditName)
                {
                    SelectPlayer(index);
                }
            };
            textBox.TextChanged += (_, _) =>
            {
                entry.Name = textBox.Text;
                placeholder.Visibility = string.IsNullOrWhiteSpace(textBox.Text) && CanShowEnterNamePlaceholder(index)
                    ? Visibility.Visible
                    : Visibility.Collapsed;
                RefreshStartButtonState(preserveRosterNameFocus: true);
                SyncOnlineRoomSlotsFromRoster();
            };
            placeholder.Visibility = string.IsNullOrWhiteSpace(entry.Name) && CanShowEnterNamePlaceholder(index)
                ? Visibility.Visible
                : Visibility.Collapsed;

            host.Children.Add(textBox);
            host.Children.Add(placeholder);
            entry.NameBox = textBox;
            entry.Placeholder = placeholder;
            return host;
        }

        private void AddPlayer()
        {
            if (!CanManageRoster || _players.Count >= 8)
            {
                return;
            }

            _players.Add(new PlayerSetupEntry
            {
                IsOnlineSlotAssigned = !IsOnlineSetup,
                IsOnlineSlotConnected = !IsOnlineSetup
            });
            NormalizeOnlineRosterEntries();
            RefreshOnlineLocalPlayerIndexFromRoster();
            _selectedPlayerIndex = IsOnlineSetup ? _onlineLocalPlayerIndex : _players.Count - 1;
            _selectedMenuTargetId = $"roster:{_selectedPlayerIndex}";
            SyncOnlineRoomSlotsFromRoster();
            RebuildRosterRows();
        }

        private void SelectPlayer(int index)
        {
            if (index < 0 || index >= _players.Count)
            {
                return;
            }

            if (!CanSelectRosterEntry(index))
            {
                return;
            }

            _selectedPlayerIndex = index;
            RefreshRosterSelection();
            RefreshColorButtonStates();
        }

        private void AssignSelectedPlayerColor(byte colorIndex)
        {
            int targetPlayerIndex = GetColorEditTargetIndex();
            if (targetPlayerIndex < 0 || targetPlayerIndex >= _players.Count)
            {
                return;
            }

            if (!CanEditRosterEntry(targetPlayerIndex))
            {
                return;
            }

            if (IsColorUsedByOther(colorIndex, targetPlayerIndex))
            {
                return;
            }

            PlayerSetupEntry entry = _players[targetPlayerIndex];
            entry.ColorIndex = entry.ColorIndex == colorIndex ? null : colorIndex;
            if (entry.ColorPreview != null)
            {
                entry.ColorPreview.Fill = GetEntryFill(entry);
            }

            RefreshColorButtonStates();
            RefreshStartButtonState(preserveMenuSelection: true);
            SyncOnlineRoomSlotsFromRoster();
        }

        private void RefreshSetupState()
        {
            RefreshRosterSelection();
            RefreshColorButtonStates();
            RefreshOnlineRoomCodeVisual();
            RefreshStartButtonState();
        }

        private void RefreshOnlineRoomCodeVisual()
        {
            if (_onlineRoom == null)
            {
                return;
            }

            if (_onlineRoomCodeText != null)
            {
                _onlineRoomCodeText.Text = _onlineRoomCodeVisible
                    ? _onlineRoom.RoomCode
                    : new string('*', _onlineRoom.RoomCode.Length);
            }

            _onlineRoomToggleButton?.SetText(0, _onlineRoomCodeVisible ? "Hide" : "Show");
            if (_onlineRoomNewButton != null)
            {
                _onlineRoomNewButton.IsDeactivated = _setupMode != SetupMode.OnlineHost;
            }
        }

        private void RefreshRosterSelection()
        {
            for (int i = 0; i < _players.Count; ++i)
            {
                Border? selectionBorder = _players[i].SelectionBorder;
                if (selectionBorder != null)
                {
                    selectionBorder.BorderThickness = new Thickness(i == _selectedPlayerIndex ? 3.0 : 0.0);
                    selectionBorder.Opacity = i == _selectedPlayerIndex ? 0.45 : 0.0;
                }

                Ellipse? colorPreview = _players[i].ColorPreview;
                if (colorPreview != null)
                {
                    colorPreview.StrokeThickness = i == _selectedPlayerIndex ? 7.0 : 4.0;
                }
            }
        }

        private void RefreshColorButtonStates()
        {
            int targetPlayerIndex = GetColorEditTargetIndex();
            bool canEditSelectedColor = CanEditRosterEntry(targetPlayerIndex);
            foreach ((byte color, GameButton button) in _colorButtons)
            {
                button.IsDeactivated = !canEditSelectedColor || IsColorUsedByOther(color, targetPlayerIndex);
            }
        }

        private void RefreshStartButtonState(bool preserveRosterNameFocus = false, bool preserveMenuSelection = false)
        {
            if (_startGameButton == null)
            {
                return;
            }

            IReadOnlyList<PlayerSetupEntry> eligiblePlayers = GetStartableSetupPlayers();
            bool canStart = CanStartGameFromCurrentSetup
                && eligiblePlayers.Count > 1
                && eligiblePlayers.Select((player, index) => IsStartableSetupPlayerReady(player, index)).All(static ready => ready);
            _startGameButton.IsDeactivated = !canStart;
            if (preserveRosterNameFocus
                && Keyboard.FocusedElement is TextBox focusedTextBox
                && IsRosterNameBox(focusedTextBox))
            {
                return;
            }

            if (preserveMenuSelection)
            {
                return;
            }

            RefreshMenuSelection();
        }

        private void TryStartConfiguredGame()
        {
            IReadOnlyList<PlayerSetupEntry> eligiblePlayers = GetStartableSetupPlayers();
            if (!CanStartGameFromCurrentSetup
                || eligiblePlayers.Count <= 1
                || eligiblePlayers.Select((player, index) => IsStartableSetupPlayerReady(player, index)).Any(static ready => !ready))
            {
                RefreshStartButtonState();
                return;
            }

            List<LocalGameSetupPlayer> players = [];
            HashSet<byte> usedColors = [];
            foreach (PlayerSetupEntry player in eligiblePlayers)
            {
                byte colorIndex = player.ColorIndex ?? GetFallbackOnlineSlotColor(usedColors);
                usedColors.Add(colorIndex);
                string name = string.IsNullOrWhiteSpace(player.Name)
                    ? $"Player{players.Count + 1}"
                    : player.Name.Trim();
                players.Add(new LocalGameSetupPlayer(name, colorIndex, player.OnlineClientId));
            }

            LocalGameSetupOptions options = new(
                players,
                _randomizeOrderCheckBox?.IsChecked == true,
                _hardBankruptcyCheckBox?.IsChecked == true,
                _jailPresentCheckBox?.IsChecked != false,
                _forceAuctionsCheckBox?.IsChecked == true,
                _strictPresenceCheckBox?.IsChecked != false,
                (byte)Math.Max(0, _winConditionComboBox?.SelectedIndex ?? 0),
                GetSelectedStartingCapital(),
                GetSelectedTravelCarryMoneyLimit(),
                GetSelectedTravelCarryCardLimit(),
                IsOnlineSetup ? SaveGameMetadata.OnlineGameMode : SaveGameMetadata.LocalGameMode,
                _onlineRoom?.RoomCode ?? string.Empty);

            _startLocalGame(options);
        }

        private int GetSelectedStartingCapital()
        {
            int index = _startingCapitalComboBox?.SelectedIndex ?? Array.IndexOf(StartingCapitalOptions, 1500);
            if (index < 0 || index >= StartingCapitalOptions.Length)
            {
                return 1500;
            }

            return StartingCapitalOptions[index];
        }

        private static int GetOptionIndex(int[] options, int value, int fallback)
        {
            int index = Array.IndexOf(options, value);
            if (index >= 0)
            {
                return index;
            }

            int fallbackIndex = Array.IndexOf(options, fallback);
            return Math.Max(0, fallbackIndex);
        }

        private void AttachGameRuleSyncHandlers()
        {
            if (!IsOnlineSetup)
            {
                return;
            }

            RoutedEventHandler checkChanged = (_, _) => SyncOnlineRoomSlotsFromRoster();
            SelectionChangedEventHandler selectionChanged = (_, _) => SyncOnlineRoomSlotsFromRoster();

            if (_randomizeOrderCheckBox != null)
            {
                _randomizeOrderCheckBox.Checked += checkChanged;
                _randomizeOrderCheckBox.Unchecked += checkChanged;
            }

            if (_hardBankruptcyCheckBox != null)
            {
                _hardBankruptcyCheckBox.Checked += checkChanged;
                _hardBankruptcyCheckBox.Unchecked += checkChanged;
            }

            if (_jailPresentCheckBox != null)
            {
                _jailPresentCheckBox.Checked += checkChanged;
                _jailPresentCheckBox.Unchecked += checkChanged;
            }

            if (_forceAuctionsCheckBox != null)
            {
                _forceAuctionsCheckBox.Checked += checkChanged;
                _forceAuctionsCheckBox.Unchecked += checkChanged;
            }

            if (_strictPresenceCheckBox != null)
            {
                _strictPresenceCheckBox.Checked += checkChanged;
                _strictPresenceCheckBox.Unchecked += checkChanged;
            }

            if (_winConditionComboBox != null)
            {
                _winConditionComboBox.SelectionChanged += selectionChanged;
            }

            if (_startingCapitalComboBox != null)
            {
                _startingCapitalComboBox.SelectionChanged += selectionChanged;
            }

            if (_travelCarryMoneyComboBox != null)
            {
                _travelCarryMoneyComboBox.SelectionChanged += selectionChanged;
            }

            if (_travelCarryCardComboBox != null)
            {
                _travelCarryCardComboBox.SelectionChanged += selectionChanged;
            }
        }

        private int GetSelectedTravelCarryMoneyLimit()
        {
            int index = _travelCarryMoneyComboBox?.SelectedIndex ?? Array.IndexOf(TravelCarryMoneyOptions, 1000);
            if (index < 0 || index >= TravelCarryMoneyOptions.Length)
            {
                return 1000;
            }

            return TravelCarryMoneyOptions[index];
        }

        private int GetSelectedTravelCarryCardLimit()
        {
            int index = _travelCarryCardComboBox?.SelectedIndex ?? Array.IndexOf(TravelCarryCardOptions, 3);
            if (index < 0 || index >= TravelCarryCardOptions.Length)
            {
                return 3;
            }

            return TravelCarryCardOptions[index];
        }

        private static string FormatTravelCarryMoneyOption(int value)
        {
            return value == GameState.UnlimitedPossessionCarryLimit ? "Unlimited" : $"${value}";
        }

        private static string FormatTravelCarryCardOption(int value)
        {
            return value == GameState.UnlimitedPossessionCarryLimit ? "Unlimited" : value.ToString();
        }

        private bool IsOnlineSetup => _setupMode is SetupMode.OnlineHost or SetupMode.OnlineGuest;

        private bool CanEditGameRules => _setupMode != SetupMode.OnlineGuest;

        private bool CanManageRoster => _setupMode is SetupMode.Local or SetupMode.OnlineHost;

        private bool CanReorderRoster => _setupMode == SetupMode.OnlineHost && GetOnlineAssignedSlotCount() > 1;

        private bool CanStartGameFromCurrentSetup => _setupMode is SetupMode.Local or SetupMode.OnlineHost;

        private int GetColorEditTargetIndex()
        {
            return _setupMode == SetupMode.OnlineHost
                ? _onlineLocalPlayerIndex
                : _selectedPlayerIndex;
        }

        private bool CanSelectRosterEntry(int index)
        {
            if (index < 0 || index >= _players.Count)
            {
                return false;
            }

            return _setupMode switch
            {
                SetupMode.Local => true,
                SetupMode.OnlineHost => _players[index].IsOnlineSlotAssigned,
                SetupMode.OnlineGuest => index == _onlineLocalPlayerIndex && _players[index].IsOnlineSlotAssigned,
                _ => false
            };
        }

        private bool CanEditRosterEntry(int index)
        {
            if (index < 0 || index >= _players.Count)
            {
                return false;
            }

            if (_setupMode == SetupMode.Local)
            {
                return true;
            }

            return index == _onlineLocalPlayerIndex && _players[index].IsOnlineSlotAssigned;
        }

        private bool CanShowEnterNamePlaceholder(int index)
        {
            return _setupMode == SetupMode.Local || CanEditRosterEntry(index);
        }

        private IReadOnlyList<PlayerSetupEntry> GetEligibleSetupPlayers()
        {
            return IsOnlineSetup
                ? [.. _players.Where(static player => player.IsOnlineSlotAssigned)]
                : _players;
        }

        private IReadOnlyList<PlayerSetupEntry> GetStartableSetupPlayers()
        {
            return IsOnlineSetup
                ? [.. _players.Where(static player => player.IsOnlineSlotAssigned && player.IsOnlineSlotConnected)]
                : GetEligibleSetupPlayers();
        }

        private bool IsStartableSetupPlayerReady(PlayerSetupEntry player, int index)
        {
            return player.ColorIndex.HasValue && !string.IsNullOrWhiteSpace(player.Name);
        }

        private byte GetFallbackOnlineSlotColor(HashSet<byte> usedColors)
        {
            foreach (byte color in _colorNavigationOrder)
            {
                if (!usedColors.Contains(color))
                {
                    return color;
                }
            }

            return (byte)(usedColors.Count % 8);
        }

        private bool IsColorUsedByOther(byte colorIndex, int selectedIndex)
        {
            for (int i = 0; i < _players.Count; ++i)
            {
                if (i != selectedIndex && _players[i].IsSetupPlayerCounted && _players[i].ColorIndex == colorIndex)
                {
                    return true;
                }
            }

            return false;
        }

        private Brush GetEntryFill(PlayerSetupEntry entry)
        {
            return entry.ColorIndex.HasValue ? PlayerBrushes[entry.ColorIndex.Value][1] : BankruptcyGray[1];
        }

        private int GetOnlineAssignedSlotCount()
        {
            return _players.Count(static player => player.IsOnlineSlotAssigned);
        }

        private void EnsureInitialRoster()
        {
            if (_players.Count == 0)
            {
                _players.Add(new PlayerSetupEntry
                {
                    IsOnlineSlotAssigned = !IsOnlineSetup || _setupMode == SetupMode.OnlineHost,
                    IsOnlineSlotConnected = !IsOnlineSetup || _setupMode == SetupMode.OnlineHost,
                    OnlineClientId = IsOnlineSetup ? _onlineLocalClientId : string.Empty
                });
                _selectedPlayerIndex = 0;
            }
        }

        private void SyncOnlineRoomSlotsFromRoster()
        {
            if (!IsOnlineSetup || _onlineRoom == null)
            {
                return;
            }

            NormalizeOnlineRosterEntries();
            RefreshOnlineLocalPlayerIndexFromRoster();
            WriteOnlineRoomSlotsFromRoster();

            _onlineRoom.RandomizePlayerOrder = _randomizeOrderCheckBox?.IsChecked == true;
            _onlineRoom.HardBankruptcy = _hardBankruptcyCheckBox?.IsChecked == true;
            _onlineRoom.JailPresent = _jailPresentCheckBox?.IsChecked != false;
            _onlineRoom.ForceAuctions = _forceAuctionsCheckBox?.IsChecked == true;
            _onlineRoom.StrictPresence = _strictPresenceCheckBox?.IsChecked != false;
            _onlineRoom.WinCondition = (byte)Math.Max(0, _winConditionComboBox?.SelectedIndex ?? 0);
            _onlineRoom.StartingCapital = GetSelectedStartingCapital();
            _onlineRoom.TravelCarryMoneyLimit = GetSelectedTravelCarryMoneyLimit();
            _onlineRoom.TravelCarryCardLimit = GetSelectedTravelCarryCardLimit();
            OnlineLobbyService.RegisterRoom(_onlineRoom);
            if (!_applyingOnlineLobbySnapshot)
            {
                PublishOnlineLobbySnapshot(oldRoomCode: null);
            }
        }

        private void PublishOnlineLobbySnapshot(string? oldRoomCode)
        {
            if (_onlineRoom == null)
            {
                return;
            }

            _onlineLobbyChanged(BuildOnlineLobbySnapshot(), oldRoomCode);
        }

        private OnlineLobbySnapshot BuildOnlineLobbySnapshot()
        {
            if (_onlineRoom == null)
            {
                throw new InvalidOperationException("There is no online room to publish.");
            }

            return new OnlineLobbySnapshot
            {
                RoomCode = _onlineRoom.RoomCode,
                HostClientId = _onlineRoom.HostClientId,
                RandomizePlayerOrder = _onlineRoom.RandomizePlayerOrder,
                HardBankruptcy = _onlineRoom.HardBankruptcy,
                JailPresent = _onlineRoom.JailPresent,
                ForceAuctions = _onlineRoom.ForceAuctions,
                StrictPresence = _onlineRoom.StrictPresence,
                WinCondition = _onlineRoom.WinCondition,
                StartingCapital = _onlineRoom.StartingCapital,
                TravelCarryMoneyLimit = _onlineRoom.TravelCarryMoneyLimit,
                TravelCarryCardLimit = _onlineRoom.TravelCarryCardLimit,
                Slots = [.. _onlineRoom.Slots.Select(static slot => new OnlineLobbySlotSnapshot
                {
                    IsAssigned = slot.IsAssigned,
                    IsConnected = slot.IsConnected,
                    ClientId = slot.ClientId,
                    Name = slot.Name,
                    ColorIndex = slot.ColorIndex
                })]
            };
        }

        private void ApplyPlayersFromOnlineSnapshot(OnlineLobbySnapshot snapshot)
        {
            _players.Clear();
            foreach (OnlineLobbySlotSnapshot slot in snapshot.Slots)
            {
                _players.Add(new PlayerSetupEntry
                {
                    Name = slot.Name,
                    ColorIndex = slot.ColorIndex,
                    IsOnlineSlotAssigned = slot.IsAssigned,
                    IsOnlineSlotConnected = slot.IsConnected,
                    OnlineClientId = slot.ClientId
                });
            }

            NormalizeOnlineRosterEntries();
            RefreshOnlineLocalPlayerIndexFromRoster();
        }

        private void NormalizeOnlineRosterEntries()
        {
            if (!IsOnlineSetup || _players.Count <= 1)
            {
                return;
            }

            List<PlayerSetupEntry> normalized =
            [
                .. _players.Where(static player => player.IsOnlineSlotAssigned),
                .. _players.Where(static player => !player.IsOnlineSlotAssigned)
            ];
            _players.Clear();
            _players.AddRange(normalized);
        }

        private void WriteOnlineRoomSlotsFromRoster()
        {
            if (_onlineRoom == null)
            {
                return;
            }

            _onlineRoom.Slots.Clear();
            foreach (PlayerSetupEntry player in _players)
            {
                _onlineRoom.Slots.Add(new OnlineLobbySlot
                {
                    IsAssigned = player.IsOnlineSlotAssigned,
                    IsConnected = player.IsOnlineSlotConnected,
                    ClientId = player.OnlineClientId,
                    Name = player.Name,
                    ColorIndex = player.ColorIndex
                });
            }
        }

        private static OnlineLobbyRoom CreateRoomFromSnapshot(OnlineLobbySnapshot snapshot)
        {
            OnlineLobbyRoom room = new(snapshot.RoomCode, snapshot.HostClientId)
            {
                RandomizePlayerOrder = snapshot.RandomizePlayerOrder,
                HardBankruptcy = snapshot.HardBankruptcy,
                JailPresent = snapshot.JailPresent,
                ForceAuctions = snapshot.ForceAuctions,
                StrictPresence = snapshot.StrictPresence,
                WinCondition = snapshot.WinCondition,
                StartingCapital = snapshot.StartingCapital,
                TravelCarryMoneyLimit = snapshot.TravelCarryMoneyLimit,
                TravelCarryCardLimit = snapshot.TravelCarryCardLimit
            };
            room.Slots.Clear();
            foreach (OnlineLobbySlotSnapshot slot in snapshot.Slots)
            {
                room.Slots.Add(new OnlineLobbySlot
                {
                    IsAssigned = slot.IsAssigned,
                    IsConnected = slot.IsConnected,
                    ClientId = slot.ClientId,
                    Name = slot.Name,
                    ColorIndex = slot.ColorIndex
                });
            }

            return room;
        }

        private void ClearVisuals()
        {
            EndKeyboardPress();
            ClearSelectedMenuButton();
            ClearRosterRowButtons();
            foreach (GameButton button in _buttons)
            {
                button.Dispose();
            }

            _buttons.Clear();
            _titleNavigationButtons.Clear();
            _colorButtons.Clear();
            _root = null;
            _setupCanvas = null;
            _rosterCanvas = null;
            _randomizeOrderCheckBox = null;
            _hardBankruptcyCheckBox = null;
            _jailPresentCheckBox = null;
            _forceAuctionsCheckBox = null;
            _strictPresenceCheckBox = null;
            _winConditionComboBox = null;
            _startingCapitalComboBox = null;
            _travelCarryMoneyComboBox = null;
            _travelCarryCardComboBox = null;
            _setupExitButton = null;
            _setupRulesButton = null;
            _setupSettingsButton = null;
            _startGameButton = null;
            _onlineRoomNewButton = null;
            _onlineRoomToggleButton = null;
            _onlineRoomCopyButton = null;
            _joinCodeToggleButton = null;
            _joinButton = null;
            _joinExistingButton = null;
            _joinExitButton = null;
            _addPlayerSelectionBorder = null;
            _onlineRoomCodeText = null;
            _joinCodeTextBox = null;
            _joinCodePasswordBox = null;
            _joinExistingScrollViewer = null;
            _joinExistingScrollThumb = null;
            _selectedMenuTargetId = null;
            _mainWindow.ScreenUi.Children.Clear();
        }

        private List<MenuNavigationTarget> BuildMenuNavigationTargets()
        {
            List<MenuNavigationTarget> targets = [];
            if (_screenKind == MenuScreenKind.Title)
            {
                for (int i = 0; i < _titleNavigationButtons.Count; ++i)
                {
                    GameButton button = _titleNavigationButtons[i];
                    targets.Add(new MenuNavigationTarget(
                        $"title:{i}",
                        MenuNavigationTargetKind.Button,
                        Button: button,
                        Activate: () => ActivateMenuButton(button),
                        IsEnabled: () => !button.IsDeactivated));
                }

                return targets;
            }

            if (_screenKind == MenuScreenKind.Message)
            {
                for (int i = 0; i < _titleNavigationButtons.Count; ++i)
                {
                    GameButton button = _titleNavigationButtons[i];
                    targets.Add(new MenuNavigationTarget(
                        $"message:{i}",
                        MenuNavigationTargetKind.Button,
                        Button: button,
                        Activate: () => ActivateMenuButton(button),
                        IsEnabled: () => !button.IsDeactivated));
                }

                return targets;
            }

            if (_screenKind == MenuScreenKind.JoinOnline)
            {
                FrameworkElement? input = _joinRoomCodeVisible
                    ? _joinCodeTextBox
                    : _joinCodePasswordBox;
                if (input != null)
                {
                    targets.Add(new MenuNavigationTarget(
                        "join:code",
                        MenuNavigationTargetKind.TextInput,
                        FocusElement: input,
                        Activate: FocusJoinCodeInput));
                }

                AddButtonTarget(targets, "join:show", _joinCodeToggleButton);
                AddButtonTarget(targets, "join:join", _joinButton);
                AddButtonTarget(targets, "join:existing", _joinExistingButton);
                AddButtonTarget(targets, "join:exit", _joinExitButton);
                return targets;
            }

            AddCheckBoxTarget(targets, "rules:randomize", _randomizeOrderCheckBox);
            AddCheckBoxTarget(targets, "rules:bankruptcy", _hardBankruptcyCheckBox);
            AddCheckBoxTarget(targets, "rules:jail-present", _jailPresentCheckBox);
            AddCheckBoxTarget(targets, "rules:force-auctions", _forceAuctionsCheckBox);
            AddCheckBoxTarget(targets, "rules:strict-presence", _strictPresenceCheckBox);
            AddComboBoxTarget(targets, "rules:win", _winConditionComboBox);
            AddComboBoxTarget(targets, "rules:capital", _startingCapitalComboBox);
            AddComboBoxTarget(targets, "rules:travel-money", _travelCarryMoneyComboBox);
            AddComboBoxTarget(targets, "rules:travel-cards", _travelCarryCardComboBox);
            AddButtonTarget(targets, "rules:exit", _setupExitButton);
            AddButtonTarget(targets, "rules:help", _setupRulesButton);
            AddButtonTarget(targets, "rules:settings", _setupSettingsButton);

            for (int i = 0; i < _players.Count; ++i)
            {
                int playerIndex = i;
                if (CanSelectRosterEntry(playerIndex))
                {
                    targets.Add(new MenuNavigationTarget(
                        $"roster:{playerIndex}",
                        MenuNavigationTargetKind.RosterRow,
                        Select: () => SelectPlayer(playerIndex),
                        Activate: () => FocusRosterName(playerIndex)));
                }

                GameButton? removeButton = _players[i].RemoveButton;
                if (removeButton != null)
                {
                    targets.Add(new MenuNavigationTarget(
                        $"roster-remove:{playerIndex}",
                        MenuNavigationTargetKind.RosterRemove,
                        Button: removeButton,
                        Select: () => SelectPlayer(playerIndex),
                        Activate: () => RemovePlayerAt(playerIndex),
                        IsEnabled: () => playerIndex > 0 && playerIndex < _players.Count));
                }
            }

            if (CanManageRoster && _players.Count < 8)
            {
                targets.Add(new MenuNavigationTarget(
                    "roster:add",
                    MenuNavigationTargetKind.AddPlayer,
                    Activate: AddPlayer));
            }

            foreach (byte color in _colorNavigationOrder)
            {
                if (_colorButtons.TryGetValue(color, out GameButton? button))
                {
                    byte colorIndex = color;
                    targets.Add(new MenuNavigationTarget(
                        $"color:{colorIndex}",
                        MenuNavigationTargetKind.Button,
                        Button: button,
                        Activate: () => AssignSelectedPlayerColor(colorIndex),
                        IsEnabled: () => !button.IsDeactivated));
                }
            }

            if (IsOnlineSetup)
            {
                AddButtonTarget(targets, "room:new", _onlineRoomNewButton);
                AddButtonTarget(targets, "room:toggle", _onlineRoomToggleButton);
                AddButtonTarget(targets, "room:copy", _onlineRoomCopyButton);
            }

            AddButtonTarget(targets, "setup:start", _startGameButton);
            return targets;
        }

        private void AddCheckBoxTarget(List<MenuNavigationTarget> targets, string id, CheckBox? checkBox)
        {
            if (checkBox == null)
            {
                return;
            }

            targets.Add(new MenuNavigationTarget(
                id,
                MenuNavigationTargetKind.CheckBox,
                FocusElement: checkBox,
                Activate: () => checkBox.IsChecked = checkBox.IsChecked != true,
                IsEnabled: () => checkBox.IsEnabled));
        }

        private void AddComboBoxTarget(List<MenuNavigationTarget> targets, string id, ComboBox? comboBox)
        {
            if (comboBox == null)
            {
                return;
            }

            targets.Add(new MenuNavigationTarget(
                id,
                MenuNavigationTargetKind.ComboBox,
                FocusElement: comboBox,
                Activate: () =>
                {
                    Keyboard.Focus(comboBox);
                    comboBox.IsDropDownOpen = true;
                },
                IsEnabled: () => comboBox.IsEnabled));
        }

        private void AddButtonTarget(List<MenuNavigationTarget> targets, string id, GameButton? button)
        {
            if (button == null)
            {
                return;
            }

            targets.Add(new MenuNavigationTarget(
                id,
                MenuNavigationTargetKind.Button,
                Button: button,
                Activate: () => ActivateMenuButton(button),
                IsEnabled: () => !button.IsDeactivated));
        }

        private bool MoveMenuSelection(int direction, int step)
        {
            List<MenuNavigationTarget> targets = GetEnabledMenuTargets();
            if (targets.Count == 0)
            {
                return false;
            }

            int currentIndex = FindSelectedTargetIndex(targets);
            if (currentIndex < 0)
            {
                SelectMenuTarget(direction >= 0 ? targets[0] : targets[^1]);
                return true;
            }

            int nextIndex = currentIndex;
            for (int i = 0; i < Math.Max(1, step); ++i)
            {
                nextIndex = WrapIndex(nextIndex + direction, targets.Count);
            }

            SelectMenuTarget(targets[nextIndex]);
            return true;
        }

        private bool TryReorderSelectedRosterEntry(int direction)
        {
            if (!CanReorderRoster || !TryGetSelectedRosterIndex(out int index))
            {
                return false;
            }

            if (!_players[index].IsOnlineSlotAssigned)
            {
                return false;
            }

            int targetIndex = index + direction;
            if (targetIndex < 0 || targetIndex >= GetOnlineAssignedSlotCount())
            {
                return false;
            }

            MoveRosterEntry(index, targetIndex);
            return true;
        }

        private bool ActivateSelectedMenuTarget()
        {
            List<MenuNavigationTarget> targets = GetEnabledMenuTargets();
            if (targets.Count == 0)
            {
                return false;
            }

            int selectedIndex = FindSelectedTargetIndex(targets);
            if (selectedIndex < 0)
            {
                SelectMenuTarget(targets[0]);
                return true;
            }

            MenuNavigationTarget target = targets[selectedIndex];
            target.Activate?.Invoke();
            return true;
        }

        private List<MenuNavigationTarget> GetEnabledMenuTargets()
        {
            List<MenuNavigationTarget> targets = BuildMenuNavigationTargets();
            targets.RemoveAll(static target => target.IsEnabled?.Invoke() == false);
            return targets;
        }

        private void SelectFirstMenuTarget()
        {
            List<MenuNavigationTarget> targets = GetEnabledMenuTargets();
            if (targets.Count > 0)
            {
                SelectMenuTarget(targets[0]);
            }
        }

        private void SelectDefaultSetupTarget()
        {
            if (_screenKind == MenuScreenKind.Setup && _players.Count > 0)
            {
                int index = IsOnlineSetup
                    ? Math.Clamp(_onlineLocalPlayerIndex, 0, _players.Count - 1)
                    : Math.Clamp(_selectedPlayerIndex, 0, _players.Count - 1);

                if (!CanSelectRosterEntry(index))
                {
                    index = -1;
                    for (int i = 0; i < _players.Count; ++i)
                    {
                        if (CanSelectRosterEntry(i))
                        {
                            index = i;
                            break;
                        }
                    }
                }

                if (index >= 0)
                {
                    SelectMenuTarget(new MenuNavigationTarget(
                        $"roster:{index}",
                        MenuNavigationTargetKind.RosterRow,
                        Select: () => SelectPlayer(index),
                        Activate: () => FocusRosterName(index)));
                    return;
                }
            }

            SelectFirstMenuTarget();
        }

        private void SetSelectedMenuTarget(string targetId)
        {
            _selectedMenuTargetId = targetId;
            RefreshMenuSelection();
        }

        private void RefreshMenuSelection()
        {
            if (_root == null || string.IsNullOrEmpty(_selectedMenuTargetId))
            {
                return;
            }

            List<MenuNavigationTarget> targets = GetEnabledMenuTargets();
            int index = FindSelectedTargetIndex(targets);
            if (index >= 0)
            {
                SelectMenuTarget(targets[index]);
            }
            else if (targets.Count > 0)
            {
                SelectMenuTarget(targets[0]);
            }
        }

        private void SelectMenuTarget(MenuNavigationTarget target)
        {
            EndKeyboardPress();
            ClearSelectedMenuButton();
            if (_addPlayerSelectionBorder != null)
            {
                _addPlayerSelectionBorder.Opacity = 0.0;
            }

            _selectedMenuTargetId = target.Id;
            target.Select?.Invoke();

            if (target.Button != null)
            {
                SetSelectedMenuButton(target.Button);
            }
            else if (target.Kind == MenuNavigationTargetKind.AddPlayer && _addPlayerSelectionBorder != null)
            {
                _addPlayerSelectionBorder.Opacity = 0.45;
                Keyboard.Focus(_root);
            }
            else if (target.FocusElement != null)
            {
                Keyboard.Focus(target.FocusElement);
            }
            else
            {
                Keyboard.Focus(_root);
            }
        }

        private int FindSelectedTargetIndex(IReadOnlyList<MenuNavigationTarget> targets)
        {
            if (string.IsNullOrEmpty(_selectedMenuTargetId))
            {
                return -1;
            }

            for (int i = 0; i < targets.Count; ++i)
            {
                if (targets[i].Id == _selectedMenuTargetId)
                {
                    return i;
                }
            }

            return -1;
        }

        private void SetSelectedMenuButton(GameButton button)
        {
            _selectedMenuButton = button;
            button.IsSelected = true;
            button.Refresh();
            if (_joinExistingScrollViewer != null)
            {
                button.Visual.BringIntoView();
            }
        }

        private void ClearSelectedMenuButton()
        {
            if (_selectedMenuButton == null)
            {
                return;
            }

            _selectedMenuButton.IsSelected = false;
            _selectedMenuButton.Refresh();
            _selectedMenuButton = null;
        }

        private void ActivateMenuButton(GameButton button)
        {
            if (button.IsDeactivated)
            {
                return;
            }

            EndKeyboardPress();
            _keyboardPressedMenuButton = button;
            _keyboardPressedMenuButton.SetProgrammaticallyPressed(true);
            _keyboardPressedMenuButton.InvokeClick();
        }

        private bool IsRosterNameBox(TextBox textBox)
        {
            foreach (PlayerSetupEntry entry in _players)
            {
                if (ReferenceEquals(entry.NameBox, textBox))
                {
                    return true;
                }
            }

            return false;
        }

        private bool TryGetSelectedRosterIndex(out int index)
        {
            index = -1;
            string? id = _selectedMenuTargetId;
            if (string.IsNullOrWhiteSpace(id))
            {
                return false;
            }

            const string prefix = "roster:";
            if (!id.StartsWith(prefix, StringComparison.Ordinal))
            {
                return false;
            }

            return int.TryParse(id[prefix.Length..], out index)
                && index >= 0
                && index < _players.Count;
        }

        private void FocusRosterName(int index)
        {
            if (index < 0 || index >= _players.Count)
            {
                return;
            }

            if (!CanEditRosterEntry(index))
            {
                SelectPlayer(index);
                return;
            }

            SelectPlayer(index);
            TextBox? nameBox = _players[index].NameBox;
            if (nameBox == null)
            {
                return;
            }

            Keyboard.Focus(nameBox);
            nameBox.Focus();
            nameBox.SelectAll();
        }

        private void RemovePlayerAt(int index)
        {
            if (!CanManageRoster || index <= 0 || index >= _players.Count)
            {
                return;
            }

            if (IsOnlineSetup)
            {
                _players.RemoveAt(index);
                NormalizeOnlineRosterEntries();
                RefreshOnlineLocalPlayerIndexFromRoster();
                _selectedPlayerIndex = _onlineLocalPlayerIndex;
            }
            else
            {
                _players.RemoveAt(index);
                _selectedPlayerIndex = Math.Clamp(Math.Min(index, _players.Count - 1), 0, Math.Max(0, _players.Count - 1));
            }

            _selectedMenuTargetId = $"roster:{_selectedPlayerIndex}";
            SyncOnlineRoomSlotsFromRoster();
            RebuildRosterRows();
        }

        private void ExitSetupScreen()
        {
            if (IsOnlineSetup && _onlineRoom != null)
            {
                if (_setupMode == SetupMode.OnlineGuest)
                {
                    if (_onlineLocalPlayerIndex >= 0 && _onlineLocalPlayerIndex < _onlineRoom.Slots.Count)
                    {
                        OnlineLobbySlot slot = _onlineRoom.Slots[_onlineLocalPlayerIndex];
                        slot.IsAssigned = false;
                        slot.IsConnected = false;
                        slot.ClientId = string.Empty;
                        slot.Name = string.Empty;
                        slot.ColorIndex = null;
                    }

                    if (_onlineLocalPlayerIndex >= 0 && _onlineLocalPlayerIndex < _players.Count)
                    {
                        _players[_onlineLocalPlayerIndex] = new PlayerSetupEntry
                        {
                            IsOnlineSlotAssigned = false,
                            IsOnlineSlotConnected = false,
                            OnlineClientId = string.Empty
                        };
                        NormalizeOnlineRosterEntries();
                        RefreshOnlineLocalPlayerIndexFromRoster();
                        WriteOnlineRoomSlotsFromRoster();
                    }
                }

                _onlineLobbyLeft(BuildOnlineLobbySnapshot());
            }

            _setupMode = SetupMode.Local;
            _onlineRoom = null;
            _onlineLocalPlayerIndex = 0;
            ShowTitleScreen();
        }

        private void ClearRosterRowButtons()
        {
            foreach (PlayerSetupEntry entry in _players)
            {
                if (entry.RemoveButton == null)
                {
                    continue;
                }

                _buttons.Remove(entry.RemoveButton);
                entry.RemoveButton.Dispose();
                entry.RemoveButton = null;
            }
        }

        private static int WrapIndex(int index, int count)
        {
            return (index % count + count) % count;
        }

        private static Grid CreateRoot()
        {
            return new Grid
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch,
                Background = MenuBackground,
                Focusable = true
            };
        }

        private static Canvas CreateDesignCanvas()
        {
            return new Canvas
            {
                Width = DesignWidth,
                Height = DesignHeight,
                Background = MenuBackground
            };
        }

        private static void AddCanvasToRoot(Grid root, Canvas canvas)
        {
            Viewbox viewbox = new()
            {
                Stretch = Stretch.Uniform,
                StretchDirection = StretchDirection.Both,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Child = canvas
            };
            root.Children.Add(viewbox);
        }

        private static Border CreateOutlinePanel(double width, double height, double cornerRadius)
        {
            return new Border
            {
                Width = width,
                Height = height,
                Background = Brushes.Transparent,
                BorderBrush = BorderWhite,
                BorderThickness = new Thickness(SetupPanelBorderThickness),
                CornerRadius = new CornerRadius(cornerRadius)
            };
        }

        private static CheckBox CreateSetupCheckBox(string text, bool isChecked)
        {
            return new CheckBox
            {
                Content = text,
                IsChecked = isChecked,
                FontFamily = TextFontFamily,
                FontSize = SetupSmallTextFontSize,
                Foreground = TextWhite,
                Background = Brushes.Transparent,
                BorderBrush = BorderWhite,
                Template = CreateSetupCheckBoxTemplate()
            };
        }

        private static ControlTemplate CreateSetupCheckBoxTemplate()
        {
            FrameworkElementFactory root = new(typeof(StackPanel));
            root.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal);
            root.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);

            FrameworkElementFactory box = new(typeof(Grid));
            box.SetValue(FrameworkElement.WidthProperty, RulesCheckBoxSize);
            box.SetValue(FrameworkElement.HeightProperty, RulesCheckBoxSize);
            box.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            box.SetValue(FrameworkElement.MarginProperty, new Thickness(0.0, 0.0, RulesCheckContentGap, 0.0));

            FrameworkElementFactory border = new(typeof(Border));
            border.SetValue(Border.BorderBrushProperty, BorderWhite);
            border.SetValue(Border.BorderThicknessProperty, new Thickness(3.0));
            border.SetValue(Border.BackgroundProperty, Brushes.Transparent);
            box.AppendChild(border);

            FrameworkElementFactory glyph = new(typeof(TextBlock));
            glyph.Name = "CheckGlyph";
            glyph.SetValue(TextBlock.TextProperty, "\u2713");
            glyph.SetValue(TextBlock.FontFamilyProperty, SymbolFontFamily);
            glyph.SetValue(TextBlock.FontSizeProperty, RulesCheckGlyphFontSize);
            glyph.SetValue(TextBlock.FontWeightProperty, FontWeights.Bold);
            glyph.SetValue(TextBlock.ForegroundProperty, CheckGreen);
            glyph.SetValue(TextBlock.TextAlignmentProperty, TextAlignment.Center);
            glyph.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            glyph.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            glyph.SetValue(UIElement.VisibilityProperty, Visibility.Collapsed);
            box.AppendChild(glyph);
            root.AppendChild(box);

            FrameworkElementFactory content = new(typeof(ContentPresenter));
            content.SetValue(ContentPresenter.RecognizesAccessKeyProperty, true);
            content.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            root.AppendChild(content);

            ControlTemplate template = new(typeof(CheckBox))
            {
                VisualTree = root
            };

            Trigger checkedTrigger = new()
            {
                Property = ToggleButton.IsCheckedProperty,
                Value = true
            };
            checkedTrigger.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Visible, "CheckGlyph"));
            template.Triggers.Add(checkedTrigger);
            return template;
        }

        private static ComboBox CreateSetupComboBox(IEnumerable<string> items)
        {
            ComboBox comboBox = new()
            {
                Width = RulesComboWidth,
                Height = RulesComboHeight,
                FontFamily = TextFontFamily,
                FontSize = RulesComboFontSize,
                Foreground = BorderBlack,
                Background = SetupControlWhite,
                HorizontalContentAlignment = HorizontalAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center
            };

            foreach (string item in items)
            {
                comboBox.Items.Add(item);
            }

            return comboBox;
        }

        private TextBox CreateJoinCodeTextBox()
        {
            TextBox textBox = new()
            {
                Text = _joinRoomCode,
                Width = JoinCodeBoxWidth - 44.0,
                Height = JoinCodeBoxHeight - 48.0,
                MaxLength = 5,
                FontFamily = TextFontFamily,
                FontSize = JoinCodeBoxFontSize,
                FontWeight = FontWeights.Bold,
                Foreground = TextWhite,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0.0),
                CaretBrush = TextWhite,
                TextAlignment = TextAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center,
                CharacterCasing = CharacterCasing.Upper
            };
            textBox.TextChanged += (_, _) =>
            {
                if (_syncingJoinCodeInput)
                {
                    return;
                }

                _joinRoomCode = OnlineLobbyService.NormalizeRoomCode(textBox.Text);
                if (!string.Equals(textBox.Text, _joinRoomCode, StringComparison.Ordinal))
                {
                    _syncingJoinCodeInput = true;
                    textBox.Text = _joinRoomCode;
                    textBox.CaretIndex = textBox.Text.Length;
                    _syncingJoinCodeInput = false;
                }

                SyncJoinCodeInputs(textBox);
                textBox.CaretIndex = textBox.Text.Length;
            };
            textBox.KeyDown += (_, e) =>
            {
                if (e.Key is Key.Enter or Key.Return)
                {
                    TryJoinEnteredRoom();
                    e.Handled = true;
                }
            };
            return textBox;
        }

        private PasswordBox CreateJoinCodePasswordBox()
        {
            PasswordBox passwordBox = new()
            {
                Password = _joinRoomCode,
                Width = JoinCodeBoxWidth - 44.0,
                Height = JoinCodeBoxHeight - 48.0,
                MaxLength = 5,
                FontFamily = TextFontFamily,
                FontSize = JoinCodeBoxFontSize,
                FontWeight = FontWeights.Bold,
                Foreground = TextWhite,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0.0),
                CaretBrush = TextWhite,
                HorizontalContentAlignment = HorizontalAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center
            };
            passwordBox.PreviewMouseDown += (_, e) =>
            {
                e.Handled = true;
                FocusJoinCodeInput();
            };
            passwordBox.PreviewTextInput += (_, e) =>
            {
                AppendJoinCodeInput(e.Text);
                e.Handled = true;
            };
            passwordBox.PreviewKeyDown += (_, e) =>
            {
                if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control) && e.Key == Key.V)
                {
                    if (Clipboard.ContainsText())
                    {
                        AppendJoinCodeInput(Clipboard.GetText());
                    }

                    e.Handled = true;
                    return;
                }

                if (e.Key is Key.Back or Key.Delete)
                {
                    RemoveLastJoinCodeCharacter();
                    e.Handled = true;
                    return;
                }

                if (e.Key is Key.Left or Key.Right or Key.Up or Key.Down or Key.Home or Key.End)
                {
                    e.Handled = true;
                }
            };
            passwordBox.PasswordChanged += (_, _) =>
            {
                if (_syncingJoinCodeInput)
                {
                    return;
                }

                _joinRoomCode = OnlineLobbyService.NormalizeRoomCode(passwordBox.Password);
                if (!string.Equals(passwordBox.Password, _joinRoomCode, StringComparison.Ordinal))
                {
                    _syncingJoinCodeInput = true;
                    passwordBox.Password = _joinRoomCode;
                    _syncingJoinCodeInput = false;
                }

                SyncJoinCodeInputs(passwordBox);
            };
            passwordBox.KeyDown += (_, e) =>
            {
                if (e.Key is Key.Enter or Key.Return)
                {
                    TryJoinEnteredRoom();
                    e.Handled = true;
                }
            };
            return passwordBox;
        }

        private void SyncJoinCodeInputs(object? source)
        {
            if (_syncingJoinCodeInput)
            {
                return;
            }

            _syncingJoinCodeInput = true;
            if (!ReferenceEquals(source, _joinCodeTextBox) && _joinCodeTextBox != null)
            {
                _joinCodeTextBox.Text = _joinRoomCode;
                _joinCodeTextBox.CaretIndex = _joinCodeTextBox.Text.Length;
            }

            if (!ReferenceEquals(source, _joinCodePasswordBox) && _joinCodePasswordBox != null)
            {
                _joinCodePasswordBox.Password = _joinRoomCode;
            }

            _syncingJoinCodeInput = false;
        }

        private bool IsJoinCodeInputFocused()
        {
            return ReferenceEquals(Keyboard.FocusedElement, _joinCodeTextBox)
                || ReferenceEquals(Keyboard.FocusedElement, _joinCodePasswordBox);
        }

        private void FocusJoinCodeInput()
        {
            if (_joinRoomCodeVisible && _joinCodeTextBox != null)
            {
                Keyboard.Focus(_joinCodeTextBox);
                _joinCodeTextBox.Focus();
                _joinCodeTextBox.CaretIndex = _joinCodeTextBox.Text.Length;
                return;
            }

            if (_joinCodePasswordBox != null)
            {
                Keyboard.Focus(_joinCodePasswordBox);
                _joinCodePasswordBox.Focus();
            }
        }

        private async void TryJoinEnteredRoom()
        {
            try
            {
                string attemptedRoomCode = OnlineLobbyService.NormalizeRoomCode(_joinRoomCode);
                ClearJoinCodeInput();
                if (string.IsNullOrWhiteSpace(attemptedRoomCode))
                {
                    ShowJoinOnlineGameScreen();
                    return;
                }

                await TryJoinRoomCodeAsync(attemptedRoomCode);
            }
            catch
            {
                if (!_disposed)
                {
                    ShowJoinResultMessage(
                        "Join Failed",
                        "Unable to join that online room.",
                        [("Ok", ShowJoinOnlineGameScreen)]);
                }
            }
        }

        private async Task TryJoinRoomCodeAsync(string roomCode)
        {
            roomCode = OnlineLobbyService.NormalizeRoomCode(roomCode);
            if (string.IsNullOrWhiteSpace(roomCode))
            {
                ShowJoinOnlineGameScreen();
                return;
            }

            OnlineJoinResult result = await _joinOnlineGame(roomCode);
            if (result == OnlineJoinResult.NotFound)
            {
                ShowJoinOnlineGameScreen();
            }
            else if (result == OnlineJoinResult.Full)
            {
                ShowJoinResultMessage(
                    "Room Full",
                    "That room is full.",
                    [("Retry", () => _ = TryJoinRoomCodeAsync(roomCode)), ("Cancel", ShowTitleScreen)]);
            }
            else if (result == OnlineJoinResult.ConnectionFailed)
            {
                ShowJoinOnlineGameScreen();
            }
            else if (result == OnlineJoinResult.NotAllowed)
            {
                ShowOnlineJoinRejectedScreen();
            }
        }

        private void ClearJoinCodeInput()
        {
            _joinRoomCode = string.Empty;
            SyncJoinCodeInputs(source: null);
        }

        private void AppendJoinCodeInput(string text)
        {
            string normalized = OnlineLobbyService.NormalizeRoomCode(_joinRoomCode + text);
            if (string.Equals(normalized, _joinRoomCode, StringComparison.Ordinal))
            {
                SyncJoinCodeInputs(source: null);
                return;
            }

            _joinRoomCode = normalized;
            SyncJoinCodeInputs(source: null);
        }

        private void RemoveLastJoinCodeCharacter()
        {
            if (_joinRoomCode.Length > 0)
            {
                _joinRoomCode = _joinRoomCode[..^1];
            }

            SyncJoinCodeInputs(source: null);
        }

        private void ShowOnlineGuestSetupScreen(OnlineLobbyRoom room, int assignedSlotIndex)
        {
            _setupMode = SetupMode.OnlineGuest;
            _onlineRoom = room;
            _onlineLocalPlayerIndex = assignedSlotIndex;
            _onlineRoomCodeVisible = false;
            _players.Clear();
            for (int i = 0; i < room.Slots.Count; ++i)
            {
                OnlineLobbySlot slot = room.Slots[i];
                _players.Add(new PlayerSetupEntry
                {
                    IsOnlineSlotAssigned = slot.IsAssigned,
                    IsOnlineSlotConnected = slot.IsConnected,
                    OnlineClientId = slot.ClientId
                });
            }

            _selectedPlayerIndex = assignedSlotIndex;
            RenderSetupScreen();
        }

        private async void ShowJoinExistingGameScreen()
        {
            ShowJoinExistingSearchScreen();
            IReadOnlyList<OnlineRunningGameSnapshot> games;
            try
            {
                games = await _findExistingOnlineGames();
            }
            catch
            {
                ShowJoinResultMessage("Search Failed", "Unable to search for in-progress online games.", [("Ok", ShowJoinOnlineGameScreen)]);
                return;
            }

            if (_disposed)
            {
                return;
            }

            if (games.Count == 0)
            {
                ShowJoinResultMessage("No Active Games", "No in-progress online games were found for this device.", [("Ok", ShowJoinOnlineGameScreen)]);
                return;
            }

            ShowJoinExistingGameList(games);
        }

        private void ShowJoinExistingSearchScreen()
        {
            ShowJoinResultMessage("Searching", "Looking for active online games you can rejoin...", [("Cancel", ShowJoinOnlineGameScreen)]);
        }

        private void ShowJoinExistingGameList(IReadOnlyList<OnlineRunningGameSnapshot> games)
        {
            RefreshMenuThemeBrushes();
            ClearVisuals();
            _screenKind = MenuScreenKind.Message;

            Grid root = CreateRoot();
            Canvas canvas = CreateDesignCanvas();

            TextBlock title = CreateText(
                "Join\nExisting\nGame",
                JoinExistingTitleFontSize,
                FontWeights.Bold,
                TextWhite,
                0.0,
                JoinExistingTitleTop);
            title.Width = JoinExistingLeftWidth;
            title.LineHeight = JoinExistingTitleLineHeight;
            title.TextAlignment = TextAlignment.Center;
            canvas.Children.Add(title);

            TextBlock instructions = CreateText(
                "Choose an active\nonline game to\nrejoin.\n\nClick the large x\nto cancel.",
                JoinExistingInstructionsFontSize,
                FontWeights.Normal,
                TextWhite,
                JoinExistingInstructionsLeft,
                JoinExistingInstructionsTop);
            instructions.Width = JoinExistingInstructionsWidth;
            instructions.LineHeight = JoinExistingInstructionsLineHeight;
            instructions.TextWrapping = TextWrapping.Wrap;
            canvas.Children.Add(instructions);

            GameButton cancelButton = CreateJoinExistingCancelButton();
            cancelButton.Clicked += _ => ShowJoinOnlineGameScreen();
            PlaceButton(canvas, cancelButton, JoinExistingCancelLeft, JoinExistingCancelTop);

            double viewportHeight = JoinExistingVisibleRows * JoinExistingRowHeight
                + (JoinExistingVisibleRows - 1) * JoinExistingRowGap;
            double contentHeight = Math.Max(
                viewportHeight,
                games.Count * JoinExistingRowHeight + Math.Max(0, games.Count - 1) * JoinExistingRowGap);
            Canvas rowCanvas = new()
            {
                Width = JoinExistingRowWidth,
                Height = contentHeight,
                Background = Brushes.Transparent
            };

            _joinExistingScrollViewer = new ScrollViewer
            {
                Width = JoinExistingRowWidth,
                Height = viewportHeight,
                Content = rowCanvas,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
                Background = Brushes.Transparent,
                ClipToBounds = true
            };
            _joinExistingScrollViewer.ScrollChanged += (_, _) => UpdateJoinExistingScrollThumb();
            _joinExistingScrollViewer.Loaded += (_, _) => UpdateJoinExistingScrollThumb();
            _joinExistingScrollViewer.PreviewMouseWheel += (_, e) =>
            {
                _joinExistingScrollViewer.ScrollToVerticalOffset(
                    _joinExistingScrollViewer.VerticalOffset - Math.Sign(e.Delta) * JoinExistingScrollWheelAmount);
                e.Handled = true;
            };
            Canvas.SetLeft(_joinExistingScrollViewer, JoinExistingListLeft);
            Canvas.SetTop(_joinExistingScrollViewer, JoinExistingListTop);
            canvas.Children.Add(_joinExistingScrollViewer);

            for (int i = 0; i < games.Count; ++i)
            {
                OnlineRunningGameSnapshot game = games[i];
                double top = i * (JoinExistingRowHeight + JoinExistingRowGap);
                AddJoinExistingGameRow(rowCanvas, game, top);
            }

            _titleNavigationButtons.Add(cancelButton);

            _joinExistingScrollThumb = CreateJoinExistingScrollThumb();
            Canvas.SetLeft(_joinExistingScrollThumb, JoinExistingListLeft + JoinExistingRowWidth + JoinExistingScrollGap);
            Canvas.SetTop(_joinExistingScrollThumb, JoinExistingListTop);
            canvas.Children.Add(_joinExistingScrollThumb);
            RegisterJoinExistingScrollbarDrag(canvas);
            UpdateJoinExistingScrollThumb();

            AddCanvasToRoot(root, canvas);
            _mainWindow.ScreenUi.Children.Clear();
            _mainWindow.ScreenUi.Visibility = Visibility.Visible;
            _mainWindow.ScreenUi.IsHitTestVisible = true;
            _mainWindow.ScreenUi.Children.Add(root);
            _root = root;
            SelectFirstMenuTarget();
        }

        private void AddJoinExistingGameRow(Canvas rowCanvas, OnlineRunningGameSnapshot game, double top)
        {
            bool unnamed = string.IsNullOrWhiteSpace(game.SaveName);
            Rectangle shape = new()
            {
                Width = JoinExistingRowWidth,
                Height = JoinExistingRowHeight,
                RadiusX = JoinExistingRowCornerRadius,
                RadiusY = JoinExistingRowCornerRadius,
                Stroke = BorderWhite,
                StrokeThickness = JoinExistingRowBorderThickness,
                SnapsToDevicePixels = true
            };

            GameButton rowButton = new(shape, TransparentButton);
            rowButton.Clicked += _ => _joinExistingOnlineGame(game);
            _buttons.Add(rowButton);
            _titleNavigationButtons.Add(rowButton);
            PlaceButton(rowCanvas, rowButton, 0.0, top);

            TextBlock name = CreateText(
                GetRunningGameName(game),
                unnamed ? SaveLoadScreenLayout.EmptySlotNameFontSize : SaveLoadScreenLayout.SlotNameFontSize,
                FontWeights.Normal,
                unnamed ? PlaceholderGray : TextWhite,
                SaveLoadScreenLayout.SlotNameHorizontalMargin,
                top + (JoinExistingRowHeight - SaveLoadScreenLayout.SlotNameFontSize * 1.25) / 2.0);
            name.Width = JoinExistingNameColumnWidth - 2.0 * SaveLoadScreenLayout.SlotNameHorizontalMargin;
            name.FontStyle = unnamed ? FontStyles.Italic : FontStyles.Normal;
            name.TextTrimming = TextTrimming.CharacterEllipsis;
            name.TextDecorations = TextDecorations.Underline;
            rowCanvas.Children.Add(name);

            FrameworkElement roster = CreateRunningGameRosterVisual(game);
            Canvas.SetLeft(roster, JoinExistingNameColumnWidth);
            Canvas.SetTop(roster, top);
            rowCanvas.Children.Add(roster);

            TextBlock detail = CreateText(
                $"Online\n{FormatRunningGameUpdated(game.UpdatedUtc)}",
                SaveLoadScreenLayout.SlotInfoFontSize,
                FontWeights.SemiBold,
                TextWhite,
                JoinExistingNameColumnWidth + JoinExistingPlayersColumnWidth,
                top + (JoinExistingRowHeight - 2.0 * SaveLoadScreenLayout.SlotInfoLineHeight) / 2.0);
            detail.Width = JoinExistingInfoColumnWidth - SaveLoadScreenLayout.SlotInfoRightMargin;
            detail.LineHeight = SaveLoadScreenLayout.SlotInfoLineHeight;
            rowCanvas.Children.Add(detail);
        }

        private GameButton CreateJoinExistingCancelButton()
        {
            Ellipse shape = new()
            {
                Width = JoinExistingCancelSize,
                Height = JoinExistingCancelSize,
                Stroke = BorderWhite,
                StrokeThickness = JoinExistingCancelStrokeThickness,
                SnapsToDevicePixels = true
            };

            TextBlock label = new()
            {
                Text = "\u00D7",
                FontFamily = SymbolFontFamily,
                FontSize = JoinExistingCancelGlyphFontSize,
                FontWeight = FontWeights.Bold,
                Foreground = TextWhite,
                Margin = new Thickness(0.0, JoinExistingCancelGlyphTopNudge, 0.0, 0.0)
            };
            GameVisualDrawingHelpers.CenterText(label, JoinExistingCancelSize, JoinExistingCancelSize);

            GameButton button = new(shape, OverlayCloseButton, [label]);
            _buttons.Add(button);
            return button;
        }

        private static Canvas CreateRunningGameRosterVisual(OnlineRunningGameSnapshot game)
        {
            Canvas canvas = new()
            {
                Width = JoinExistingPlayersColumnWidth,
                Height = JoinExistingRowHeight,
                IsHitTestVisible = false
            };

            List<(OnlineLobbySlotSnapshot Slot, int Index)> assignedSlots =
            [
                .. game.Slots
                    .Select(static (slot, index) => (Slot: slot, Index: index))
                    .Where(static entry => entry.Slot.IsAssigned)
            ];

            if (assignedSlots.Count == 0)
            {
                TextBlock empty = new()
                {
                    Text = "No roster available",
                    FontFamily = TextFontFamily,
                    FontSize = SaveLoadScreenLayout.SlotPlayerNameFontSize,
                    FontStyle = FontStyles.Italic,
                    Foreground = PlaceholderGray,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    Width = canvas.Width
                };
                Canvas.SetTop(empty, JoinExistingEmptyRosterTop);
                canvas.Children.Add(empty);
                return canvas;
            }

            int perColumn = assignedSlots.Count <= SaveLoadScreenLayout.SlotPlayerSingleColumnMaxCount
                ? assignedSlots.Count
                : SaveLoadScreenLayout.SlotPlayerSingleColumnMaxCount;
            for (int i = 0; i < assignedSlots.Count; ++i)
            {
                (OnlineLobbySlotSnapshot slot, int index) = assignedSlots[i];
                int column = assignedSlots.Count <= SaveLoadScreenLayout.SlotPlayerSingleColumnMaxCount ? 0 : i / perColumn;
                int row = assignedSlots.Count <= SaveLoadScreenLayout.SlotPlayerSingleColumnMaxCount ? i : i % perColumn;
                double x = column * SaveLoadScreenLayout.SlotPlayerListColumnGap;
                double y = SaveLoadScreenLayout.SlotPlayerListTop + row * SaveLoadScreenLayout.SlotPlayerListRowGap;

                Ellipse dot = new()
                {
                    Width = SaveLoadScreenLayout.SlotPlayerDotSize,
                    Height = SaveLoadScreenLayout.SlotPlayerDotSize,
                    Stroke = BorderWhite,
                    StrokeThickness = SaveLoadScreenLayout.SlotPlayerDotStrokeThickness,
                    Fill = GetRunningGamePlayerBrush(slot.ColorIndex)
                };
                Canvas.SetLeft(dot, x);
                Canvas.SetTop(dot, y + SaveLoadScreenLayout.SlotPlayerDotTopNudge);
                canvas.Children.Add(dot);

                TextBlock name = new()
                {
                    Text = string.IsNullOrWhiteSpace(slot.Name) ? $"Player{index + 1}" : slot.Name.Trim(),
                    FontFamily = TextFontFamily,
                    FontSize = SaveLoadScreenLayout.SlotPlayerNameFontSize,
                    Foreground = TextWhite,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    Width = SaveLoadScreenLayout.SlotPlayerNameWidth
                };
                Canvas.SetLeft(name, x + SaveLoadScreenLayout.SlotPlayerNameLeftGap);
                Canvas.SetTop(name, y);
                canvas.Children.Add(name);
            }

            return canvas;
        }

        private static Brush GetRunningGamePlayerBrush(byte? colorIndex)
        {
            if (colorIndex.HasValue && colorIndex.Value < PlayerBrushes.Length)
            {
                return PlayerBrushes[colorIndex.Value][1];
            }

            return BankruptcyGray[1];
        }

        private static Border CreateJoinExistingScrollThumb()
        {
            return new Border
            {
                Width = JoinExistingScrollThumbWidth,
                Background = ScrollThumbGray,
                CornerRadius = new CornerRadius(JoinExistingScrollThumbCornerRadius),
                Visibility = Visibility.Collapsed
            };
        }

        private void RegisterJoinExistingScrollbarDrag(Canvas canvas)
        {
            if (_joinExistingScrollViewer == null || _joinExistingScrollThumb == null)
            {
                return;
            }

            bool dragging = false;
            double dragStartY = 0.0;
            double dragStartOffset = 0.0;
            _joinExistingScrollThumb.MouseLeftButtonDown += (_, e) =>
            {
                dragging = true;
                dragStartY = e.GetPosition(canvas).Y;
                dragStartOffset = _joinExistingScrollViewer.VerticalOffset;
                _joinExistingScrollThumb.CaptureMouse();
                e.Handled = true;
            };
            _joinExistingScrollThumb.MouseMove += (_, e) =>
            {
                if (!dragging)
                {
                    return;
                }

                double scrollableHeight = Math.Max(0.0, _joinExistingScrollViewer.ExtentHeight - _joinExistingScrollViewer.ViewportHeight);
                double trackTravel = Math.Max(1.0, _joinExistingScrollViewer.Height - _joinExistingScrollThumb.ActualHeight);
                double deltaY = e.GetPosition(canvas).Y - dragStartY;
                _joinExistingScrollViewer.ScrollToVerticalOffset(dragStartOffset + deltaY / trackTravel * scrollableHeight);
                e.Handled = true;
            };
            _joinExistingScrollThumb.MouseLeftButtonUp += (_, e) =>
            {
                dragging = false;
                _joinExistingScrollThumb.ReleaseMouseCapture();
                e.Handled = true;
            };
        }

        private void UpdateJoinExistingScrollThumb()
        {
            if (_joinExistingScrollViewer == null || _joinExistingScrollThumb == null)
            {
                return;
            }

            double scrollableHeight = Math.Max(0.0, _joinExistingScrollViewer.ExtentHeight - _joinExistingScrollViewer.ViewportHeight);
            if (scrollableHeight <= 0.0)
            {
                _joinExistingScrollThumb.Visibility = Visibility.Collapsed;
                return;
            }

            double trackHeight = _joinExistingScrollViewer.Height;
            double thumbHeight = Math.Max(
                JoinExistingScrollThumbMinHeight,
                trackHeight * _joinExistingScrollViewer.ViewportHeight / Math.Max(_joinExistingScrollViewer.ExtentHeight, 1.0));
            double thumbTravel = Math.Max(0.0, trackHeight - thumbHeight);
            double thumbTop = JoinExistingListTop + _joinExistingScrollViewer.VerticalOffset / scrollableHeight * thumbTravel;

            _joinExistingScrollThumb.Height = thumbHeight;
            Canvas.SetTop(_joinExistingScrollThumb, thumbTop);
            _joinExistingScrollThumb.Visibility = Visibility.Visible;
        }

        private static string GetRunningGameName(OnlineRunningGameSnapshot game)
        {
            return string.IsNullOrWhiteSpace(game.SaveName) ? "Unnamed Game" : game.SaveName.Trim();
        }

        private static string FormatRunningGameRoster(OnlineRunningGameSnapshot game)
        {
            string[] names =
            [
                .. game.Slots
                    .Where(static slot => slot.IsAssigned)
                    .Select(static (slot, index) => string.IsNullOrWhiteSpace(slot.Name) ? $"Player{index + 1}" : slot.Name.Trim())
            ];
            return names.Length == 0 ? "No roster available" : string.Join(", ", names);
        }

        private static string FormatRunningGameUpdated(DateTime utc)
        {
            DateTime local = utc.Kind == DateTimeKind.Local ? utc : utc.ToLocalTime();
            return $"Updated {local:g}";
        }

        private void ShowJoinResultMessage(string title, string message, IReadOnlyList<(string Text, Action Action)> buttons)
        {
            RefreshMenuThemeBrushes();
            ClearVisuals();
            _screenKind = MenuScreenKind.Message;

            Grid root = CreateRoot();
            Canvas canvas = CreateDesignCanvas();
            TextBlock titleBlock = new()
            {
                Text = title,
                FontFamily = TextFontFamily,
                FontSize = 72.0,
                FontWeight = FontWeights.Bold,
                Foreground = TextWhite,
                Width = DesignWidth,
                TextAlignment = TextAlignment.Center,
                IsHitTestVisible = false
            };
            Canvas.SetTop(titleBlock, 360.0);
            canvas.Children.Add(titleBlock);

            TextBlock messageBlock = new()
            {
                Text = message,
                FontFamily = TextFontFamily,
                FontSize = 34.0,
                Foreground = TextWhite,
                Width = 920.0,
                TextAlignment = TextAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
                IsHitTestVisible = false
            };
            Canvas.SetLeft(messageBlock, 500.0);
            Canvas.SetTop(messageBlock, 460.0);
            canvas.Children.Add(messageBlock);

            double totalWidth = buttons.Count * JoinPromptButtonWidth + Math.Max(0, buttons.Count - 1) * 30.0;
            double left = (DesignWidth - totalWidth) / 2.0;
            for (int i = 0; i < buttons.Count; ++i)
            {
                (string text, Action action) = buttons[i];
                GameButton button = CreateRoundedButton(text, TransparentButton, JoinPromptButtonWidth, JoinPromptButtonHeight, JoinSmallButtonFontSize, JoinSmallButtonRadius, BorderWhite, TextWhite);
                button.Clicked += _ => action();
                _titleNavigationButtons.Add(button);
                PlaceButton(canvas, button, left + i * (JoinPromptButtonWidth + 30.0), 590.0);
            }

            AddCanvasToRoot(root, canvas);
            _mainWindow.ScreenUi.Children.Clear();
            _mainWindow.ScreenUi.Visibility = Visibility.Visible;
            _mainWindow.ScreenUi.IsHitTestVisible = true;
            _mainWindow.ScreenUi.Children.Add(root);
            _root = root;
            SelectFirstMenuTarget();
        }

        private GameButton CreateRoundedButton(
            string text,
            Brush[] brushes,
            double width,
            double height,
            double fontSize,
            double radius,
            Brush? borderBrush = null,
            Brush? foreground = null)
        {
            Rectangle shape = new()
            {
                Width = width,
                Height = height,
                RadiusX = radius,
                RadiusY = radius,
                Stroke = borderBrush ?? BorderBlack,
                StrokeThickness = MenuButtonBorderThickness,
                SnapsToDevicePixels = true
            };

            TextBlock label = new()
            {
                Text = text,
                FontFamily = TextFontFamily,
                FontSize = fontSize,
                FontWeight = FontWeights.Bold,
                Foreground = foreground ?? BorderBlack,
                TextAlignment = TextAlignment.Center,
                LineHeight = fontSize * 1.25
            };
            GameVisualDrawingHelpers.CenterText(label, width, height);

            GameButton button = new(shape, brushes, [label]);
            _buttons.Add(button);
            return button;
        }

        private GameButton CreateCircleButton(string text, Brush[] brushes, double size, double fontSize, FontFamily fontFamily, Brush? borderBrush = null)
        {
            Ellipse shape = new()
            {
                Width = size,
                Height = size,
                Stroke = borderBrush ?? BorderWhite,
                StrokeThickness = MenuButtonBorderThickness,
                SnapsToDevicePixels = true
            };

            TextBlock label = new()
            {
                Text = text,
                FontFamily = fontFamily,
                FontSize = fontSize,
                FontWeight = FontWeights.Bold,
                Foreground = BorderBlack
            };
            GameVisualDrawingHelpers.CenterText(label, size, size);

            GameButton button = new(shape, brushes, [label]);
            _buttons.Add(button);
            return button;
        }

        private GameButton CreateOverlayStyleCloseButton()
        {
            Rectangle shape = new()
            {
                Width = JoinExitButtonSize,
                Height = JoinExitButtonSize,
                RadiusX = JoinExitButtonCornerRadius,
                RadiusY = JoinExitButtonCornerRadius,
                Stroke = BorderWhite,
                StrokeThickness = JoinExitButtonStrokeThickness,
                SnapsToDevicePixels = true
            };

            TextBlock label = new()
            {
                Text = "\u2573",
                FontFamily = SymbolFontFamily,
                FontSize = JoinExitButtonFontSize,
                FontWeight = FontWeights.Bold,
                Foreground = TextWhite
            };
            GameVisualDrawingHelpers.CenterText(label, JoinExitButtonSize, JoinExitButtonSize);

            GameButton button = new(shape, OverlayCloseButton, [label]);
            _buttons.Add(button);
            return button;
        }

        private GameButton CreateGlyphButton(string glyph, double width, double height, double fontSize, Brush[] brushes, FontFamily fontFamily, Brush foreground)
        {
            Rectangle shape = new()
            {
                Width = width,
                Height = height,
                Fill = Brushes.Transparent,
                StrokeThickness = 0.0
            };

            TextBlock label = new()
            {
                Text = glyph,
                FontFamily = fontFamily,
                FontSize = fontSize,
                FontWeight = FontWeights.Bold,
                Foreground = foreground
            };
            GameVisualDrawingHelpers.CenterText(label, width, height);

            return new GameButton(shape, brushes, [label]);
        }

        private GameButton CreateColorButton(byte colorIndex)
        {
            Ellipse shape = new()
            {
                Width = ColorButtonSize,
                Height = ColorButtonSize,
                Stroke = BorderWhite,
                StrokeThickness = ColorButtonBorderThickness,
                SnapsToDevicePixels = true
            };

            GameButton button = new(shape, PlayerBrushes[colorIndex]);
            _buttons.Add(button);
            return button;
        }

        private static Polygon CreateTimelineArrow(double width, double height)
        {
            double shaftTop = (height - TitleArrowShaftHeight) / 2.0;
            double shaftBottom = shaftTop + TitleArrowShaftHeight;
            double headStart = Math.Max(0.0, width - TitleArrowHeadWidth);
            return new Polygon
            {
                Fill = TimelineArrowBlue,
                Stroke = BorderBlack,
                StrokeThickness = TitleArrowBorderThickness,
                StrokeLineJoin = PenLineJoin.Round,
                Points =
                [
                    new Point(0.0, shaftTop),
                    new Point(headStart - TitleArrowButtonGap, shaftTop),
                    new Point(headStart - TitleArrowButtonGap, 0.0),
                    new Point(width, height / 2.0),
                    new Point(headStart - TitleArrowButtonGap, height),
                    new Point(headStart - TitleArrowButtonGap, shaftBottom),
                    new Point(0.0, shaftBottom)
                ],
                IsHitTestVisible = false
            };
        }

        private static TextBlock CreateText(string text, double fontSize, FontWeight fontWeight, Brush foreground, double left, double top)
        {
            TextBlock block = new()
            {
                Text = text,
                FontFamily = TextFontFamily,
                FontSize = fontSize,
                FontWeight = fontWeight,
                Foreground = foreground,
                IsHitTestVisible = false
            };
            Canvas.SetLeft(block, left);
            Canvas.SetTop(block, top);
            return block;
        }

        private static void PlaceButton(Canvas canvas, GameButton button, double left, double top)
        {
            Canvas.SetLeft(button.Visual, left);
            Canvas.SetTop(button.Visual, top);
            canvas.Children.Add(button.Visual);
        }

        private static void RefreshMenuThemeBrushes()
        {
            GameVisualThemeKind themeKind = AppSettingsStore.Current.VisualTheme;
            if (AppliedMenuThemeKind == themeKind)
            {
                return;
            }

            AppliedMenuThemeKind = themeKind;
            if (themeKind == GameVisualThemeKind.RedGreenColorblind)
            {
                ApplyRedGreenColorblindMenuPalette();
                return;
            }

            if (themeKind == GameVisualThemeKind.Light)
            {
                ApplyLightMenuPalette();
                return;
            }

            ApplyClassicMenuPalette();
        }

        private static void ApplyClassicMenuPalette()
        {
            MenuBackground = CreateSolidBrush(0, 0, 0);
            BorderBlack = CreateSolidBrush(7, 11, 11);
            BorderWhite = CreateSolidBrush(255, 255, 255);
            LogoRed = CreateSolidBrush(237, 27, 36);
            TimelineArrowBlue = CreateSolidBrush(74, 136, 226);
            PlaceholderGray = CreateSolidBrush(190, 190, 190);
            TextWhite = CreateSolidBrush(255, 255, 255);
            ScrollThumbGray = CreateSolidBrush(82, 82, 82);
            CheckGreen = CreateSolidBrush(44, 255, 0);
            SetupControlWhite = CreateSolidBrush(250, 250, 250);
            OnlineGreen = CreateBrushes((17, 176, 12), (35, 230, 18), (144, 255, 135));
            LocalGold = CreateBrushes((206, 170, 0), (255, 211, 0), (255, 239, 108));
            LoadOrange = CreateBrushes((207, 108, 0), (255, 149, 22), (255, 187, 94));
            QuitRed = CreateBrushes((197, 42, 48), (255, 68, 74), (255, 135, 139));
            HelpMagenta = CreateBrushes((161, 7, 175), (239, 20, 255), (255, 153, 255));
            SettingsSilver = CreateBrushes((150, 150, 150), (210, 210, 210), (244, 244, 244));
            StartCyan = CreateBrushes((17, 176, 189), (31, 222, 230), (140, 247, 252));
            RosterRemoveRed = CreateBrushes((197, 42, 48), (255, 68, 74), (255, 135, 139));
            TransparentButton = CreateTransparentBrushes();
            BankruptcyGray = CreateBrushes((104, 111, 118), (160, 167, 175), (216, 223, 230));
            PlayerBrushes = CreateClassicPlayerBrushes();
        }

        private static void ApplyRedGreenColorblindMenuPalette()
        {
            MenuBackground = CreateSolidBrush(0, 0, 0);
            BorderBlack = CreateSolidBrush(7, 11, 11);
            BorderWhite = CreateSolidBrush(255, 255, 255);
            LogoRed = CreateSolidBrush(213, 94, 0);
            TimelineArrowBlue = CreateSolidBrush(0, 114, 178);
            PlaceholderGray = CreateSolidBrush(190, 190, 190);
            TextWhite = CreateSolidBrush(255, 255, 255);
            ScrollThumbGray = CreateSolidBrush(82, 82, 82);
            CheckGreen = CreateSolidBrush(0, 158, 115);
            SetupControlWhite = CreateSolidBrush(250, 250, 250);
            OnlineGreen = CreateBrushes((0, 113, 82), (0, 158, 115), (125, 218, 192));
            LocalGold = CreateBrushes((181, 171, 45), (240, 228, 66), (249, 243, 153));
            LoadOrange = CreateBrushes((166, 114, 0), (230, 159, 0), (246, 207, 128));
            QuitRed = CreateBrushes((153, 68, 0), (213, 94, 0), (236, 166, 113));
            HelpMagenta = CreateBrushes((147, 87, 120), (204, 121, 167), (230, 188, 211));
            SettingsSilver = CreateBrushes((150, 150, 150), (210, 210, 210), (244, 244, 244));
            StartCyan = CreateBrushes((62, 130, 168), (86, 180, 233), (173, 224, 247));
            RosterRemoveRed = CreateBrushes((153, 68, 0), (213, 94, 0), (236, 166, 113));
            TransparentButton = CreateTransparentBrushes();
            BankruptcyGray = CreateBrushes((104, 111, 118), (160, 167, 175), (216, 223, 230));
            PlayerBrushes =
            [
                CreateBrushes((153, 68, 0), (213, 94, 0), (236, 166, 113)),
                CreateBrushes((166, 114, 0), (230, 159, 0), (246, 207, 128)),
                CreateBrushes((181, 171, 45), (240, 228, 66), (249, 243, 153)),
                CreateBrushes((0, 113, 82), (0, 158, 115), (125, 218, 192)),
                CreateBrushes((62, 130, 168), (86, 180, 233), (173, 224, 247)),
                CreateBrushes((0, 82, 128), (0, 114, 178), (115, 178, 216)),
                CreateBrushes((91, 53, 137), (126, 73, 190), (184, 157, 218)),
                CreateBrushes((147, 87, 120), (204, 121, 167), (230, 188, 211))
            ];
        }

        private static void ApplyLightMenuPalette()
        {
            MenuBackground = CreateSolidBrush(255, 255, 255);
            BorderBlack = CreateSolidBrush(0, 0, 0);
            BorderWhite = CreateSolidBrush(0, 0, 0);
            LogoRed = CreateSolidBrush(237, 27, 36);
            TimelineArrowBlue = CreateSolidBrush(74, 136, 226);
            PlaceholderGray = CreateSolidBrush(105, 105, 105);
            TextWhite = CreateSolidBrush(0, 0, 0);
            ScrollThumbGray = CreateSolidBrush(145, 145, 145);
            CheckGreen = CreateSolidBrush(31, 178, 90);
            SetupControlWhite = CreateSolidBrush(250, 250, 250);
            OnlineGreen = CreateBrushes((17, 176, 12), (35, 230, 18), (144, 255, 135));
            LocalGold = CreateBrushes((206, 170, 0), (255, 211, 0), (255, 239, 108));
            LoadOrange = CreateBrushes((207, 108, 0), (255, 149, 22), (255, 187, 94));
            QuitRed = CreateBrushes((197, 42, 48), (255, 68, 74), (255, 135, 139));
            HelpMagenta = CreateBrushes((161, 7, 175), (239, 20, 255), (255, 153, 255));
            SettingsSilver = CreateBrushes((150, 150, 150), (210, 210, 210), (244, 244, 244));
            StartCyan = CreateBrushes((17, 176, 189), (31, 222, 230), (140, 247, 252));
            RosterRemoveRed = CreateBrushes((197, 42, 48), (255, 68, 74), (255, 135, 139));
            TransparentButton = CreateTransparentBrushes();
            BankruptcyGray = CreateBrushes((104, 111, 118), (160, 167, 175), (216, 223, 230));
            PlayerBrushes = CreateClassicPlayerBrushes();
        }

        private static Brush[][] CreateClassicPlayerBrushes()
        {
            return
            [
                CreateBrushes((173, 3, 22), (230, 25, 50), (255, 130, 145)),
                CreateBrushes((171, 87, 6), (240, 118, 0), (255, 190, 126)),
                CreateBrushes((186, 157, 4), (248, 208, 0), (255, 237, 142)),
                CreateBrushes((21, 137, 8), (43, 228, 24), (165, 255, 155)),
                CreateBrushes((7, 130, 112), (0, 208, 178), (138, 255, 238)),
                CreateBrushes((14, 68, 120), (24, 137, 248), (120, 188, 255)),
                CreateBrushes((67, 8, 113), (158, 30, 255), (208, 147, 255)),
                CreateBrushes((138, 16, 122), (248, 20, 218), (255, 152, 241))
            ];
        }

        private static Brush CreateSolidBrush(byte r, byte g, byte b)
        {
            SolidColorBrush brush = new(Color.FromRgb(r, g, b));
            brush.Freeze();
            return brush;
        }

        private static Brush[] CreateBrushes((byte R, byte G, byte B) pressed, (byte R, byte G, byte B) normal, (byte R, byte G, byte B) hover)
        {
            Brush[] brushes =
            [
                CreateSolidBrush(pressed.R, pressed.G, pressed.B),
                CreateSolidBrush(normal.R, normal.G, normal.B),
                CreateSolidBrush(hover.R, hover.G, hover.B)
            ];
            return brushes;
        }

        private static Brush[] CreateTransparentBrushes()
        {
            Brush[] brushes =
            [
                new SolidColorBrush(Color.FromArgb(0, 255, 255, 255)),
                new SolidColorBrush(Color.FromArgb(0, 255, 255, 255)),
                new SolidColorBrush(Color.FromArgb(40, 255, 255, 255))
            ];

            foreach (Brush brush in brushes)
            {
                brush.Freeze();
            }

            return brushes;
        }

        private static Brush[] CreateOverlayCloseButtonBrushes()
        {
            Brush[] brushes =
            [
                new SolidColorBrush(Color.FromArgb(70, 255, 255, 255)),
                new SolidColorBrush(Color.FromArgb(0, 255, 255, 255)),
                new SolidColorBrush(Color.FromArgb(38, 255, 255, 255))
            ];

            foreach (Brush brush in brushes)
            {
                brush.Freeze();
            }

            return brushes;
        }

        private sealed class PlayerSetupEntry
        {
            public string Name { get; set; } = string.Empty;
            public byte? ColorIndex { get; set; }
            public bool IsOnlineSlotAssigned { get; set; } = true;
            public bool IsOnlineSlotConnected { get; set; } = true;
            public string OnlineClientId { get; set; } = string.Empty;
            public bool IsSetupPlayerCounted => IsOnlineSlotAssigned;
            public TextBox? NameBox { get; set; }
            public TextBlock? Placeholder { get; set; }
            public Ellipse? ColorPreview { get; set; }
            public Border? SelectionBorder { get; set; }
            public GameButton? RemoveButton { get; set; }
        }
    }
}
