using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using System.Diagnostics;
using Monopoly5D.Trading;
using static Monopoly5D.ScreenHudLayout;

namespace Monopoly5D
{
    internal sealed partial class GameVisuals
    {
        private ScreenHudPresenter? _screenHudPresenter;
        private bool _pendingScreenHudRebuildAfterOverlayClose;
        private bool _waitingForChoiceSequence;

        private void RebuildScreenHud()
        {
            if (HasActiveUiOverlay || HasActiveWorldChoiceOverlay)
            {
                _pendingScreenHudRebuildAfterOverlayClose = true;
                DisposeScreenHud();
                SetPersistentHudLayerVisible(false);
                return;
            }

            if (!ShouldShowPersistentHud())
            {
                DisposeScreenHud();
                SetPersistentHudLayerVisible(false);
                return;
            }

            SetPersistentHudLayerVisible(true);
            _screenHudPresenter ??= new ScreenHudPresenter(this);
            _screenHudPresenter.Rebuild();
        }

        private void RefreshScreenHud()
        {
            if (HasActiveUiOverlay || HasActiveWorldChoiceOverlay)
            {
                _pendingScreenHudRebuildAfterOverlayClose = true;
                DisposeScreenHud();
                SetPersistentHudLayerVisible(false);
                return;
            }

            if (!ShouldShowPersistentHud())
            {
                DisposeScreenHud();
                SetPersistentHudLayerVisible(false);
                return;
            }

            SetPersistentHudLayerVisible(true);
            _screenHudPresenter ??= new ScreenHudPresenter(this);
            _screenHudPresenter.Refresh();
        }

        private void DisposeScreenHud()
        {
            _screenHudPresenter?.Dispose();
            _screenHudPresenter = null;
        }

        internal void RefreshHudVisibility()
        {
            if (ShouldShowPersistentHud())
            {
                RefreshScreenHud();
            }
            else
            {
                DisposeScreenHud();
                SetPersistentHudLayerVisible(false);
            }

            _mainWindow?.RefreshGameCursor();
        }

        internal void RefreshHudLayoutForWindowSize()
        {
            _screenHudPresenter?.RefreshLayoutScale();
        }

        private void RebuildDeferredScreenHudAfterOverlayClose(UiOverlayCloseReason reason)
        {
            if (reason == UiOverlayCloseReason.Replaced
                || !_pendingScreenHudRebuildAfterOverlayClose
                || HasActiveUiOverlay
                || HasActiveWorldChoiceOverlay)
            {
                return;
            }

            _pendingScreenHudRebuildAfterOverlayClose = false;
            RebuildScreenHud();
        }

        private bool ShouldShowPersistentHud()
        {
            return _engine != null
                && _state.NPlayers > 0
                && !_waitingForChoiceSequence
                && _appSettings.HudVisible;
        }

        internal void WaitForChoiceSequence()
        {
            _waitingForChoiceSequence = true;
            RefreshHudVisibility();
        }

        internal void CompleteChoiceSequence()
        {
            _waitingForChoiceSequence = false;
            RefreshHudVisibility();
        }

        private void SetPersistentHudLayerVisible(bool visible)
        {
            if (_mainWindow == null || _engine == null)
            {
                return;
            }

            _mainWindow.ScreenUi.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
            _mainWindow.ScreenUi.IsHitTestVisible = visible;
        }

        private sealed class ScreenHudPresenter : IDisposable
        {
            private static readonly FontFamily UiTextFontFamily = new("Segoe UI");
            private static readonly FontFamily UiSymbolFontFamily = new("Segoe UI Symbol");
            private static readonly Typeface UiTextTypeface = new(UiTextFontFamily, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
            private static readonly Typeface UiSymbolTypeface = new(UiSymbolFontFamily, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);

            private readonly GameVisuals _owner;
            private readonly Brush[] _transparentNavBrushes;
            private readonly Brush _timelineLabelBackdropBrush;
            private MainWindow? _mainWindow => _owner._mainWindow;
            private GameState _state => _owner._state;
            private Brush[][] PlayerColors => _owner.PlayerColors;
            private Brush[] CardWhite => _owner.CardWhite;
            private Brush[] SubmitCyan => _owner.SubmitCyan;
            private Brush[] TradeGreen => _owner.TradeGreen;
            private Brush[] TradeAcceptGreen => _owner.TradeAcceptGreen;
            private Brush[] TradeCounterYellow => _owner.TradeCounterYellow;
            private Brush[] TradeRejectRed => _owner.TradeRejectRed;
            private Brush[] PortfolioYellow => _owner.PortfolioYellow;
            private Brush[] AutorollOrange => _owner.AutorollOrange;
            private Brush[] HelpMagenta => _owner.HelpMagenta;
            private Brush[] SettingsSilver => _owner.SettingsSilver;
            private Brush[] LogoWhite => _owner.LogoWhite;
            private Brush BorderBlack => _owner.BorderBlack;
            private Brush EventLogBackdrop => _owner.EventLogBackdrop;
            private Brush EventLogSelectedBorder => _owner.EventLogSelectedBorder;
            private Brush InformationScrollThumb => _owner.InformationScrollThumb;

            private Grid? _root;
            private Rectangle? _turnIndicator;
            private Canvas? _leftCluster;
            private Canvas? _cardCanvas;
            private StackPanel? _actionRow;
            private StackPanel? _eventLogPanel;
            private Canvas? _chatLayer;
            private DispatcherTimer? _eventLogTimer;
            private PillLabelVisual? _timelineLabel;
            private CardRailPresenter? _cardRailPresenter;
            private readonly List<GameButton> _uiButtons = [];
            private readonly List<GameButton> _chatButtons = [];
            private readonly Dictionary<int, string> _chatDraftsByChannel = [];
            private GameButton? _leftArrowButton;
            private GameButton? _rightArrowButton;
            private GameButton? _submitButton;
            private GameButton? _tradeButton;
            private NotificationBadgeVisual? _tradeNotificationBadge;
            private GameButton? _portfolioButton;
            private GameButton? _autorollButton;
            private GameButton? _helpButton;
            private GameButton? _settingsButton;
            private GameButton? _chatMainButton;
            private int? _activeChatChannelKey;
            private int _focusedChatChannelIndex;
            private bool _chatMenuOpen;
            private bool _focusChatInputAfterRefresh;
            private TextBox? _chatTextBox;
            private ScrollViewer? _chatScrollViewer;
            private Border? _chatScrollThumb;
            private int _selectedTimelineIndex;
            private bool _suppressSelectedCardRestoreOnce;
            private bool _marketplaceEventsAttached;
            private bool _disposed;

            public ScreenHudPresenter(GameVisuals owner)
            {
                _owner = owner;
                _transparentNavBrushes = CreateTransparentNavBrushes(owner.UsesLightBackgrounds);
                _timelineLabelBackdropBrush = CreateTimelineLabelBackdropBrush(owner.UsesLightBackgrounds);
                _selectedTimelineIndex = _state.Timelines.FindIndex(timeline =>
                    !timeline.Ended && timeline.Boards.Count > 0
                    && timeline.Boards[^1].Tokens.Any(token => token.PlayerId == owner.GetViewPlayerId()));
                if (_selectedTimelineIndex < 0) _selectedTimelineIndex = 0;
            }

            public void Rebuild()
            {
                TeardownVisuals();
                Refresh();
            }

            public void Refresh()
            {
                if (_disposed || _mainWindow == null)
                {
                    return;
                }

                EnsureRoot();
                NormalizeSelectedTimelineIndex();
                RefreshTurnIndicator();
                ApplyHUDScale();
                RefreshActionStates();
                RebuildCardRail();
                RefreshEventLogHud();
                RefreshChatUi();
            }

            public void RefreshActionStates()
            {
                bool autorollWasSelected = ReferenceEquals(_owner.SelectedButton, _autorollButton);

                if (_submitButton != null)
                {
                    _submitButton.IsDeactivated = !CanSubmitTurn();
                }

                if (_autorollButton != null)
                {
                    _autorollButton.IsDeactivated = !CanAutoroll();
                }

                if (_tradeButton != null)
                {
                    _tradeButton.IsDeactivated = _state.IsGameEnded;
                }

                if (autorollWasSelected && _autorollButton?.IsDeactivated == true && _submitButton?.IsDeactivated == false)
                {
                    TrySelectButton(_submitButton);
                }

                RefreshTradeNotificationIndicator();
            }

            public void RefreshLayoutScale()
            {
                if (_disposed)
                {
                    return;
                }

                ApplyHUDScale();
            }

            public void Dispose()
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
                TeardownVisuals();
            }

            private void EnsureRoot()
            {
                if (_root != null
                    && _mainWindow != null
                    && !_mainWindow.ScreenUi.Children.Contains(_root))
                {
                    TeardownVisuals();
                }

                if (_root != null || _mainWindow == null)
                {
                    return;
                }

                _mainWindow.ScreenUi.Children.Clear();

                Grid root = new()
                {
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    VerticalAlignment = VerticalAlignment.Stretch
                };

                Rectangle turnIndicator = new()
                {
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    VerticalAlignment = VerticalAlignment.Bottom,
                    Height = TurnIndicatorHeight,
                    IsHitTestVisible = false
                };
                Panel.SetZIndex(turnIndicator, -10);
                root.Children.Add(turnIndicator);

                Canvas leftCluster = new()
                {
                    Width = LeftClusterWidth,
                    Height = LeftClusterHeight,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    VerticalAlignment = VerticalAlignment.Bottom,
                    Margin = new Thickness(HudLeftMargin, 0, 0, HudBottomMargin)
                };

                Canvas cardCanvas = new()
                {
                    Width = CardRailWidth,
                    Height = CardRailHeight
                };
                double cardRailLeft = ArrowButtonSize + ArrowGap;
                Canvas.SetLeft(cardCanvas, cardRailLeft);
                Canvas.SetTop(cardCanvas, 0.0);

                PillLabelVisual timelineLabel = new(
                    UiTextFontFamily,
                    TimelineLabelFontSize,
                    FontWeights.SemiBold,
                    LogoWhite[2],
                    [_transparentNavBrushes[0], _timelineLabelBackdropBrush, _transparentNavBrushes[2]],
                    TimelineLabelPillHorizontalPadding,
                    TimelineLabelPillVerticalPadding,
                    TimelineLabelPillCornerRadius);
                timelineLabel.Button.Clicked += _ => FocusSelectedTimeline();
                _owner.RegisterUiSelectableButton(timelineLabel.Button);
                _uiButtons.Add(timelineLabel.Button);
                cardCanvas.Children.Add(timelineLabel.Visual);

                GameButton leftArrow = CreateGlyphButton("\u25C0", ArrowButtonSize, ArrowButtonSize, ArrowGlyphFontSize, _transparentNavBrushes, UiSymbolFontFamily, LogoWhite[2]);
                leftArrow.Clicked += _ => ShiftSelectedTimeline(-1);
                PlaceCanvasButton(leftCluster, leftArrow, 0.0, ArrowButtonTop);

                GameButton rightArrow = CreateGlyphButton("\u25B6", ArrowButtonSize, ArrowButtonSize, ArrowGlyphFontSize, _transparentNavBrushes, UiSymbolFontFamily, LogoWhite[2]);
                rightArrow.Clicked += _ => ShiftSelectedTimeline(1);
                PlaceCanvasButton(leftCluster, rightArrow, cardRailLeft + CardRailWidth + ArrowGap, ArrowButtonTop);

                leftCluster.Children.Add(cardCanvas);
                root.Children.Add(leftCluster);

                StackPanel actionRow = new()
                {
                    Orientation = Orientation.Horizontal,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Bottom,
                    Margin = new Thickness(0, 0, HudRightMargin, HudBottomMargin)
                };

                GameButton submitButton = CreatePillButton(SubmitButtonText, SubmitCyan, ActionButtonWidth, ActionButtonHeight, ActionButtonFontSize);
                submitButton.Clicked += _ => _owner.HandleSubmitButtonClicked();
                GameButton tradeButton = CreatePillButton(TradeButtonText, TradeGreen, ActionButtonWidth, ActionButtonHeight, ActionButtonFontSize, useCanvasRoot: true);
                tradeButton.Clicked += _ => _owner.HandleTradeButtonClicked();
                NotificationBadgeVisual tradeNotificationBadge = CreateNotificationBadge();
                if (tradeButton.Visual is Canvas tradeCanvas)
                {
                    Canvas.SetLeft(tradeNotificationBadge.Visual, ActionButtonWidth - NotificationBadgeSize + TradeNotificationBadgeRightOverhang);
                    Canvas.SetTop(tradeNotificationBadge.Visual, -TradeNotificationBadgeTopOverhang);
                    Panel.SetZIndex(tradeNotificationBadge.Visual, 10);
                    tradeCanvas.Children.Add(tradeNotificationBadge.Visual);
                }

                GameButton portfolioButton = CreatePillButton(PortfolioButtonText, PortfolioYellow, ActionButtonWidth, ActionButtonHeight, ActionButtonFontSize);
                portfolioButton.Clicked += _ => _owner.HandlePortfolioButtonClicked();
                GameButton autorollButton = CreatePillButton(AutorollButtonText, AutorollOrange, ActionButtonWidth, ActionButtonHeight, ActionButtonFontSize);
                autorollButton.Clicked += _ => _owner.HandleAutorollButtonClicked();
                GameButton rulesButton = CreateCircleButton(HelpButtonText, HelpMagenta, ActionCircleSize, HelpButtonFontSize, UiTextTypeface, BorderBlack);
                rulesButton.Clicked += _ => _owner.ShowRulesOverlay();
                GameButton settingsButton = CreateCircleButton(SettingsButtonText, SettingsSilver, ActionCircleSize, SettingsButtonFontSize, UiSymbolTypeface, BorderBlack);
                settingsButton.Clicked += _ => _owner.ShowSettingsOverlay();

                AddStackedButton(actionRow, submitButton, 0.0);
                AddStackedButton(actionRow, tradeButton, ActionSpacing);
                AddStackedButton(actionRow, portfolioButton, ActionSpacing);
                AddStackedButton(actionRow, autorollButton, ActionSpacing);
                AddStackedButton(actionRow, rulesButton, ActionSpacing);
                AddStackedButton(actionRow, settingsButton, ActionSpacing);

                root.Children.Add(actionRow);

                StackPanel eventLogPanel = new()
                {
                    Width = EventLogWidth,
                    Orientation = Orientation.Vertical,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Bottom,
                    Margin = new Thickness(
                        0.0,
                        0.0,
                        HudRightMargin,
                        HudBottomMargin + ActionCircleSize + EventLogBottomGap)
                };
                Panel.SetZIndex(eventLogPanel, 30);
                root.Children.Add(eventLogPanel);

                Canvas chatLayer = new()
                {
                    Width = ChatLayerWidth,
                    Height = ChatLayerHeight,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Top,
                    Margin = new Thickness(0.0, ChatTopMargin, ChatRightMargin, 0.0)
                };
                Panel.SetZIndex(chatLayer, 60);
                root.Children.Add(chatLayer);
                _mainWindow.ScreenUi.Children.Add(root);

                _root = root;
                _turnIndicator = turnIndicator;
                _leftCluster = leftCluster;
                _cardCanvas = cardCanvas;
                _actionRow = actionRow;
                _eventLogPanel = eventLogPanel;
                _chatLayer = chatLayer;
                _timelineLabel = timelineLabel;
                _cardRailPresenter = new CardRailPresenter(
                    _owner,
                    cardCanvas,
                    new CardRailStyle(CardWidth, CardHeight, CardBaseTop, CardPopupTop, CardBorderThickness, CardCornerRadius, CardHoverScale, CardStepGap),
                    registerUiButtons: true,
                    selectedCardIndexProvider: GetSelectedCardIndex,
                    cardClicked: HandleCardRailCardClicked);
                _leftArrowButton = leftArrow;
                _rightArrowButton = rightArrow;
                _submitButton = submitButton;
                _tradeButton = tradeButton;
                _tradeNotificationBadge = tradeNotificationBadge;
                _portfolioButton = portfolioButton;
                _autorollButton = autorollButton;
                _helpButton = rulesButton;
                _settingsButton = settingsButton;
                AttachMarketplaceEvents();
                StartEventLogTimer();
                ApplyHUDScale();
                RefreshActionStates();
                RefreshEventLogHud();
            }

            private void TeardownVisuals()
            {
                DetachMarketplaceEvents();
                StopEventLogTimer();
                _cardRailPresenter?.Dispose();
                _cardRailPresenter = null;
                DisposeChatButtons();

                foreach (GameButton button in _uiButtons)
                {
                    _owner.UnregisterSelectableButton(button);
                    button.Dispose();
                }
                _uiButtons.Clear();
                _turnIndicator = null;
                _leftCluster = null;
                _cardCanvas = null;
                _actionRow = null;
                _eventLogPanel = null;
                _chatLayer = null;
                _timelineLabel = null;
                _leftArrowButton = null;
                _rightArrowButton = null;
                _submitButton = null;
                _tradeButton = null;
                _tradeNotificationBadge = null;
                _portfolioButton = null;
                _autorollButton = null;
                _helpButton = null;
                _settingsButton = null;
                _chatMainButton = null;
                _chatTextBox = null;
                _chatScrollViewer = null;
                _chatScrollThumb = null;

                if (_root != null)
                {
                    _mainWindow?.ScreenUi.Children.Remove(_root);
                    _root = null;
                }
            }

            internal bool IsChatTextInputFocused => _chatTextBox?.IsKeyboardFocusWithin == true;

            internal bool IsChatOpen => _chatMenuOpen;

            internal bool IsChatChannelOpen(int channelKey)
            {
                return _chatMenuOpen && _activeChatChannelKey == channelKey;
            }

            internal bool TryReleaseChatTextInputFromPointerSource(DependencyObject? source)
            {
                if (!_chatMenuOpen || IsSourceInsideChatLayer(source))
                {
                    return false;
                }

                bool changed = IsChatTextInputFocused || IsChatButton(_owner.SelectedButton);
                if (IsChatTextInputFocused)
                {
                    ReleaseChatTextInputFocus(selectActiveChannelButton: false);
                }

                if (IsChatButton(_owner.SelectedButton))
                {
                    _owner.SetSelectedButton(null);
                }

                return changed;
            }

            internal bool TryReleaseChatTextInput(bool selectActiveChannelButton)
            {
                if (!IsChatTextInputFocused)
                {
                    return false;
                }

                ReleaseChatTextInputFocus(selectActiveChannelButton);
                return true;
            }

            internal void RefreshChatUi()
            {
                if (_chatLayer == null)
                {
                    return;
                }

                DisposeChatButtons();
                _chatLayer.Children.Clear();
                _chatTextBox = null;
                _chatScrollViewer = null;
                _chatScrollThumb = null;

                if (!_owner.IsMultiplayerEnabled)
                {
                    _chatMenuOpen = false;
                    _activeChatChannelKey = null;
                    return;
                }

                IReadOnlyList<ChatChannelInfo> channels = _owner.GetChatChannels();
                if (channels.Count == 0)
                {
                    return;
                }

                NormalizeFocusedChatIndex(channels);
                AddChatMainButton();

                if (!_chatMenuOpen)
                {
                    return;
                }

                AddChatChannelButtons(channels);

                if (_activeChatChannelKey != null
                    && TryGetChatChannel(channels, _activeChatChannelKey.Value, out ChatChannelInfo activeChannel))
                {
                    AddChatPanel(activeChannel);
                }
            }

            internal bool TryHandleChatKey(Key key, Key mappedNavigationKey, ModifierKeys modifiers, bool isRepeat, bool isToggleKey)
            {
                if (!_owner.IsMultiplayerEnabled)
                {
                    return false;
                }

                if (isToggleKey)
                {
                    if (!isRepeat)
                    {
                        bool keyboardNavigationEnabled = _owner.KeyboardSelectionNavigationEnabled;
                        bool shiftDown = modifiers.HasFlag(ModifierKeys.Shift);
                        if (!keyboardNavigationEnabled)
                        {
                            ToggleChatMenu();
                        }
                        else if (shiftDown)
                        {
                            if (_chatMenuOpen)
                            {
                                CloseChatMenu(selectMainButton: false);
                            }
                        }
                        else if (_chatMenuOpen)
                        {
                            SelectChatMainButton();
                        }
                        else
                        {
                            OpenChatMenu(selectMainButton: true);
                        }
                    }

                    return true;
                }

                if (!_chatMenuOpen)
                {
                    return false;
                }

                bool isTextInputFocused = _chatTextBox?.IsKeyboardFocusWithin == true;
                if (isTextInputFocused)
                {
                    if (key == Key.Tab)
                    {
                        if (!isRepeat)
                        {
                            ReleaseChatTextInputFocus(selectActiveChannelButton: true);
                        }

                        return true;
                    }

                    if (key == Key.Escape)
                    {
                        if (!isRepeat)
                        {
                            ReleaseChatTextInputFocus(selectActiveChannelButton: true);
                        }

                        return false;
                    }

                    if (key == Key.Up || key == Key.Down)
                    {
                        ScrollChat(key == Key.Down ? 1 : -1, modifiers.HasFlag(ModifierKeys.Shift));
                        return true;
                    }

                    return false;
                }

                if (!_owner.KeyboardSelectionNavigationEnabled)
                {
                    return false;
                }

                IReadOnlyList<ChatChannelInfo> channels = _owner.GetChatChannels();
                if (channels.Count == 0)
                {
                    return false;
                }

                if (TryGetChatNumberIndex(key, out int numberIndex))
                {
                    if (!isRepeat && numberIndex < channels.Count)
                    {
                        SelectChatChannelButton(numberIndex, channels);
                    }

                    return true;
                }

                if (key == Key.Tab)
                {
                    if (!isRepeat)
                    {
                        if (_chatTextBox != null)
                        {
                            FocusChatInput();
                        }
                    }

                    return true;
                }

                if (_activeChatChannelKey != null && (key == Key.Up || key == Key.Down))
                {
                    ScrollChat(key == Key.Down ? 1 : -1, modifiers.HasFlag(ModifierKeys.Shift));
                    return true;
                }

                if (mappedNavigationKey is Key.A or Key.W or Key.D or Key.S)
                {
                    if (!isRepeat)
                    {
                        int delta = mappedNavigationKey is Key.A or Key.W ? -1 : 1;
                        if (modifiers.HasFlag(ModifierKeys.Shift))
                        {
                            delta *= 5;
                        }

                        MoveFocusedChatButton(delta, channels);
                    }

                    return true;
                }

                if (key is Key.Return or Key.Enter)
                {
                    if (!isRepeat)
                    {
                        if (ReferenceEquals(_owner.SelectedButton, _chatMainButton))
                        {
                            ToggleChatMenu();
                        }
                        else
                        {
                            OpenFocusedChatChannel(channels, focusInput: true);
                        }
                    }

                    return true;
                }

                if (key == Key.Escape)
                {
                    return false;
                }

                return false;
            }

            private bool IsSourceInsideChatLayer(DependencyObject? source)
            {
                DependencyObject? current = source;
                while (current != null)
                {
                    if (ReferenceEquals(current, _chatLayer))
                    {
                        return true;
                    }

                    DependencyObject? visualParent = null;
                    try
                    {
                        visualParent = VisualTreeHelper.GetParent(current);
                    }
                    catch (InvalidOperationException)
                    {
                        // Some WPF content objects are logical-only; fall back below.
                    }

                    current = visualParent ?? LogicalTreeHelper.GetParent(current);
                }

                return false;
            }

            private bool IsChatButton(GameButton? button)
            {
                if (button == null)
                {
                    return false;
                }

                if (ReferenceEquals(button, _chatMainButton))
                {
                    return true;
                }

                foreach (GameButton chatButton in _chatButtons)
                {
                    if (ReferenceEquals(button, chatButton))
                    {
                        return true;
                    }
                }

                return false;
            }

            private void QueueChatUiAction(Action action)
            {
                if (_chatLayer?.Dispatcher != null)
                {
                    _chatLayer.Dispatcher.BeginInvoke(new Action(() =>
                    {
                        try
                        {
                            action();
                        }
                        catch (Exception exception)
                        {
                            Debug.WriteLine($"Chat UI action failed: {exception}");
                            _chatMenuOpen = false;
                            _activeChatChannelKey = null;
                            Keyboard.ClearFocus();
                            RefreshChatUi();
                        }
                    }), DispatcherPriority.Background);
                    return;
                }

                try
                {
                    action();
                }
                catch (Exception exception)
                {
                    Debug.WriteLine($"Chat UI action failed: {exception}");
                }
            }

            private void AddChatMainButton()
            {
                GameButton mainButton = CreateChatMainButton();
                mainButton.Clicked += _ => QueueChatUiAction(ToggleChatMenu);
                _chatMainButton = mainButton;
                _chatButtons.Add(mainButton);
                _owner.RegisterUiSelectableButton(mainButton);

                Canvas buttonCanvas = new()
                {
                    Width = ChatMainButtonSize,
                    Height = ChatMainButtonSize,
                    Background = Brushes.Transparent
                };
                buttonCanvas.Children.Add(mainButton.Visual);
                AddSpeechBubbleIcon(buttonCanvas);

                Canvas.SetLeft(buttonCanvas, ChatPanelWidth + ChatPanelToButtonGap);
                Canvas.SetTop(buttonCanvas, 0.0);
                _chatLayer!.Children.Add(buttonCanvas);

                int unread = _owner.GetTotalChatUnreadCount();
                if (unread > 0)
                {
                    NotificationBadgeVisual badge = CreateNotificationBadge();
                    badge.SetCount(unread);
                    Canvas.SetLeft(badge.Visual, ChatMainButtonSize - NotificationBadgeSize + ChatNotificationBadgeRightOverhang);
                    Canvas.SetTop(badge.Visual, -NotificationBadgeTopOverhang);
                    Panel.SetZIndex(badge.Visual, 10);
                    buttonCanvas.Children.Add(badge.Visual);
                }
            }

            private void AddChatChannelButtons(IReadOnlyList<ChatChannelInfo> channels)
            {
                double x = ChatPanelWidth + ChatPanelToButtonGap + (ChatMainButtonSize - ChatChannelButtonWidth) / 2.0;
                double y = ChatMainButtonSize + ChatChannelButtonGap;

                for (int i = 0; i < channels.Count; ++i)
                {
                    ChatChannelInfo channel = channels[i];
                    Brush[] fillBrushes = channel.IsEveryone
                        ? CardWhite
                        : PlayerColors[channel.TargetPlayer!.Value];
                    GameButton button = CreateChatChannelButton(fillBrushes);
                    button.Tag = channel;
                    button.IsSelected = i == _focusedChatChannelIndex || _activeChatChannelKey == channel.Key;
                    button.Refresh();
                    button.Clicked += tag =>
                    {
                        if (tag is ChatChannelInfo clickedChannel)
                        {
                            QueueChatUiAction(() => ToggleChatChannel(clickedChannel));
                        }
                    };

                    _chatButtons.Add(button);
                    _owner.RegisterUiSelectableButton(button);
                    Canvas.SetLeft(button.Visual, x);
                    Canvas.SetTop(button.Visual, y);
                    _chatLayer!.Children.Add(button.Visual);

                    int unread = _owner.GetChatUnreadCount(channel.Key);
                    if (unread > 0 && button.Visual is Canvas channelCanvas)
                    {
                        NotificationBadgeVisual badge = CreateNotificationBadge();
                        badge.SetCount(unread);
                        Canvas.SetLeft(badge.Visual, ChatChannelButtonWidth - NotificationBadgeSize + ChatNotificationBadgeRightOverhang);
                        Canvas.SetTop(badge.Visual, -NotificationBadgeTopOverhang);
                        Panel.SetZIndex(badge.Visual, 10);
                        channelCanvas.Children.Add(badge.Visual);
                    }

                    y += ChatChannelButtonHeight + ChatChannelButtonGap;
                }
            }

            private void AddChatPanel(ChatChannelInfo channel)
            {
                Grid panelGrid = new()
                {
                    Width = ChatPanelWidth,
                    Height = ChatPanelHeight,
                    ClipToBounds = true
                };
                panelGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(ChatHeaderHeight) });
                panelGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1.0, GridUnitType.Star) });
                panelGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(ChatDividerToInputGap) });
                panelGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

                Border frame = new()
                {
                    Width = ChatPanelWidth,
                    Height = ChatPanelHeight,
                    Background = _owner.UsesLightBackgrounds
                        ? new SolidColorBrush(Color.FromArgb(232, 255, 255, 255))
                        : new SolidColorBrush(Color.FromArgb(232, 0, 0, 0)),
                    BorderBrush = LogoWhite[2],
                    BorderThickness = new Thickness(ChatPanelBorderThickness),
                    CornerRadius = new CornerRadius(ChatPanelCornerRadius),
                    IsHitTestVisible = false
                };

                Grid.SetRowSpan(frame, 4);
                panelGrid.Children.Add(frame);

                TextBlock title = new()
                {
                    Text = channel.IsEveryone ? "Everyone Chat" : $"Chat with {channel.Title}",
                    FontFamily = UiTextFontFamily,
                    FontWeight = FontWeights.Bold,
                    FontSize = ChatTitleFontSize,
                    Foreground = LogoWhite[2],
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    Margin = new Thickness(ChatPanelBorderThickness + 10.0, 0.0, ChatPanelBorderThickness + 10.0, 0.0)
                };
                Grid.SetRow(title, 0);
                panelGrid.Children.Add(title);

                Rectangle headerDivider = new()
                {
                    Height = ChatPanelBorderThickness,
                    Fill = LogoWhite[2],
                    VerticalAlignment = VerticalAlignment.Bottom,
                    Margin = new Thickness(
                        Math.Max(0.0, ChatPanelBorderThickness - ChatDividerHorizontalExtension),
                        0.0,
                        Math.Max(0.0, ChatPanelBorderThickness - ChatDividerHorizontalExtension),
                        0.0)
                };
                Grid.SetRow(headerDivider, 0);
                panelGrid.Children.Add(headerDivider);

                Grid historyRoot = new()
                {
                    Margin = new Thickness(
                        ChatHistoryHorizontalInset,
                        0.0,
                        ChatHistoryHorizontalInset,
                        0.0),
                    ClipToBounds = true,
                    Background = Brushes.Transparent
                };

                ScrollViewer scrollViewer = new()
                {
                    Margin = new Thickness(
                        0.0,
                        0.0,
                        ChatHistoryContentRightGap,
                        0.0),
                    VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
                    HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                    CanContentScroll = false,
                    PanningMode = PanningMode.VerticalOnly,
                    Background = Brushes.Transparent
                };
                StackPanel messagesPanel = new()
                {
                    Orientation = Orientation.Vertical,
                    Margin = new Thickness(0.0, ChatHistoryTopPadding, 0.0, ChatHistoryBottomPadding)
                };
                foreach (ChatMessage message in _owner.GetChatMessages(channel.Key))
                {
                    messagesPanel.Children.Add(CreateChatMessageVisual(message));
                }

                scrollViewer.Content = messagesPanel;
                historyRoot.Children.Add(scrollViewer);
                _chatScrollViewer = scrollViewer;

                Border scrollThumb = new()
                {
                    Width = InformationOverlayLayout.ScrollThumbWidth,
                    MinHeight = InformationOverlayLayout.ScrollThumbMinHeight,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Top,
                    Background = InformationScrollThumb,
                    CornerRadius = new CornerRadius(InformationOverlayLayout.ScrollThumbCornerRadius),
                    Cursor = Cursors.Hand,
                    Visibility = Visibility.Collapsed
                };
                Panel.SetZIndex(scrollThumb, 20);
                historyRoot.Children.Add(scrollThumb);
                _chatScrollThumb = scrollThumb;

                bool isDraggingThumb = false;
                double dragStartY = 0.0;
                double dragStartOffset = 0.0;
                scrollViewer.ScrollChanged += (_, _) => UpdateChatScrollThumb();
                scrollViewer.SizeChanged += (_, _) => UpdateChatScrollThumb();
                messagesPanel.SizeChanged += (_, _) => UpdateChatScrollThumb();
                scrollThumb.MouseLeftButtonDown += (_, e) =>
                {
                    isDraggingThumb = true;
                    dragStartY = e.GetPosition(scrollViewer).Y;
                    dragStartOffset = scrollViewer.VerticalOffset;
                    scrollThumb.CaptureMouse();
                    e.Handled = true;
                };
                scrollThumb.MouseMove += (_, e) =>
                {
                    if (!isDraggingThumb)
                    {
                        return;
                    }

                    double scrollableHeight = Math.Max(0.0, scrollViewer.ExtentHeight - scrollViewer.ViewportHeight);
                    double dragRange = Math.Max(
                        1.0,
                        scrollViewer.ActualHeight - ChatScrollThumbVerticalInset - ChatScrollThumbBottomInset - scrollThumb.ActualHeight);
                    double deltaY = e.GetPosition(scrollViewer).Y - dragStartY;
                    scrollViewer.ScrollToVerticalOffset(dragStartOffset + deltaY * scrollableHeight / dragRange);
                    e.Handled = true;
                };
                scrollThumb.MouseLeftButtonUp += (_, e) =>
                {
                    if (!isDraggingThumb)
                    {
                        return;
                    }

                    isDraggingThumb = false;
                    scrollThumb.ReleaseMouseCapture();
                    e.Handled = true;
                };

                Grid.SetRow(historyRoot, 1);
                panelGrid.Children.Add(historyRoot);

                Rectangle bottomDivider = new()
                {
                    Height = ChatPanelBorderThickness,
                    Fill = LogoWhite[2],
                    VerticalAlignment = VerticalAlignment.Bottom,
                    Margin = new Thickness(
                        Math.Max(0.0, ChatPanelBorderThickness - ChatDividerHorizontalExtension),
                        0.0,
                        Math.Max(0.0, ChatPanelBorderThickness - ChatDividerHorizontalExtension),
                        0.0),
                    IsHitTestVisible = false
                };
                Grid.SetRow(bottomDivider, 1);
                Panel.SetZIndex(bottomDivider, 12);
                panelGrid.Children.Add(bottomDivider);

                Grid inputGrid = CreateChatInputGrid(channel);
                Grid.SetRow(inputGrid, 3);
                panelGrid.Children.Add(inputGrid);

                Canvas.SetLeft(panelGrid, 0.0);
                Canvas.SetTop(panelGrid, 0.0);
                Panel.SetZIndex(panelGrid, 5);
                _chatLayer!.Children.Add(panelGrid);

                scrollViewer.Dispatcher.BeginInvoke(new Action(() =>
                {
                    scrollViewer.ScrollToEnd();
                    UpdateChatScrollThumb();
                }), DispatcherPriority.Background);
                if (_focusChatInputAfterRefresh)
                {
                    _focusChatInputAfterRefresh = false;
                    scrollViewer.Dispatcher.BeginInvoke(FocusChatInput, DispatcherPriority.Background);
                }
            }

            private FrameworkElement CreateChatMessageVisual(ChatMessage message)
            {
                bool isLocal = message.FromPlayer == _owner.GetViewPlayerId();
                DockPanel row = new()
                {
                    LastChildFill = false,
                    Margin = new Thickness(0.0, 0.0, 0.0, ChatMessageSpacing),
                    Tag = isLocal
                };

                if (!isLocal)
                {
                    Ellipse dot = new()
                    {
                        Width = ChatSenderDotSize,
                        Height = ChatSenderDotSize,
                        Fill = message.FromPlayer < PlayerColors.Length ? PlayerColors[message.FromPlayer][1] : CardWhite[1],
                        Stroke = LogoWhite[2],
                        StrokeThickness = 0.0,
                        Margin = new Thickness(0.0, 2.0, 8.0, 0.0),
                        VerticalAlignment = VerticalAlignment.Bottom
                    };
                    DockPanel.SetDock(dot, Dock.Left);
                    row.Children.Add(dot);
                }

                Border bubble = new()
                {
                    Background = CardWhite[1],
                    CornerRadius = new CornerRadius(8.0),
                    Padding = new Thickness(ChatMessageHorizontalPadding, ChatMessageVerticalPadding, ChatMessageHorizontalPadding, ChatMessageVerticalPadding),
                    MaxWidth = ChatMessageMaxWidth,
                    HorizontalAlignment = isLocal ? HorizontalAlignment.Right : HorizontalAlignment.Left,
                    Child = new TextBlock
                    {
                        Text = message.Text,
                        FontFamily = UiTextFontFamily,
                        FontSize = ChatMessageFontSize,
                        LineHeight = ChatMessageLineHeight,
                        Foreground = BorderBlack,
                        TextWrapping = TextWrapping.Wrap
                    }
                };
                DockPanel.SetDock(bubble, isLocal ? Dock.Right : Dock.Left);
                row.Children.Add(bubble);
                return row;
            }

            private Grid CreateChatInputGrid(ChatChannelInfo channel)
            {
                double sendButtonInset = Math.Max(0.0, (ChatInputMinHeight - ChatSendButtonSize) / 2.0);
                Grid inputGrid = new()
                {
                    MinHeight = ChatInputMinHeight,
                    MaxHeight = ChatInputMaxHeight,
                    Margin = new Thickness(ChatInputOuterMargin, 0.0, ChatInputOuterMargin, ChatInputOuterMargin)
                };
                inputGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) });
                inputGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(ChatSendButtonSize + 2.0 * sendButtonInset) });

                Border inputBackdrop = new()
                {
                    Background = CardWhite[1],
                    CornerRadius = new CornerRadius(ChatInputMinHeight / 2.0),
                    Padding = new Thickness(ChatInputPadding, 5.0, ChatInputPadding, 5.0)
                };
                Grid.SetColumnSpan(inputBackdrop, 2);
                inputGrid.Children.Add(inputBackdrop);

                TextBox textBox = new()
                {
                    Text = _chatDraftsByChannel.TryGetValue(channel.Key, out string? draft) ? draft : string.Empty,
                    MaxLength = MaxChatMessageLength,
                    TextWrapping = TextWrapping.Wrap,
                    AcceptsReturn = true,
                    BorderThickness = new Thickness(0.0),
                    Background = Brushes.Transparent,
                    Foreground = BorderBlack,
                    FontFamily = UiTextFontFamily,
                    FontSize = ChatMessageFontSize + 2.0,
                    VerticalContentAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(ChatInputPadding, 5.0, 6.0, 5.0)
                };
                textBox.TextChanged += (_, _) =>
                {
                    _chatDraftsByChannel[channel.Key] = textBox.Text;
                };
                textBox.PreviewKeyDown += (_, e) =>
                {
                    if (e.Key is Key.Return or Key.Enter)
                    {
                        if ((Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift)
                        {
                            return;
                        }

                        SendCurrentChatDraft(channel);
                        e.Handled = true;
                    }
                    else if (e.Key == Key.Tab)
                    {
                        ReleaseChatTextInputFocus(selectActiveChannelButton: true);
                        e.Handled = true;
                    }
                    else if (e.Key == Key.Escape)
                    {
                        ReleaseChatTextInputFocus(selectActiveChannelButton: true);
                        e.Handled = true;
                    }
                    else if (e.Key == Key.Up || e.Key == Key.Down)
                    {
                        ScrollChat(e.Key == Key.Down ? 1 : -1, Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));
                        e.Handled = true;
                    }
                };
                Grid.SetColumn(textBox, 0);
                inputGrid.Children.Add(textBox);
                _chatTextBox = textBox;

                Border sendButton = new()
                {
                    Width = ChatSendButtonSize,
                    Height = ChatSendButtonSize,
                    CornerRadius = new CornerRadius(ChatSendButtonSize / 2.0),
                    Background = TradeAcceptGreen[0],
                    BorderThickness = new Thickness(0.0),
                    Margin = new Thickness(0.0, 0.0, sendButtonInset, 0.0),
                    HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Center,
                    Child = new TextBlock
                    {
                        Text = "\u2191",
                        FontFamily = UiSymbolFontFamily,
                        FontSize = 38.0,
                        FontWeight = FontWeights.Bold,
                        Foreground = LogoWhite[2],
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center
                    }
                };
                sendButton.MouseLeftButtonDown += (_, e) =>
                {
                    SendCurrentChatDraft(channel);
                    e.Handled = true;
                };
                Grid.SetColumn(sendButton, 1);
                inputGrid.Children.Add(sendButton);

                return inputGrid;
            }

            private void SendCurrentChatDraft(ChatChannelInfo channel)
            {
                string text = _chatDraftsByChannel.TryGetValue(channel.Key, out string? draft) ? draft : _chatTextBox?.Text ?? string.Empty;
                if (_owner.SendMultiplayerChatMessage(channel.TargetPlayer, text))
                {
                    _chatDraftsByChannel[channel.Key] = string.Empty;
                    _focusChatInputAfterRefresh = true;
                    RefreshChatUi();
                }
            }

            private void ToggleChatMenu()
            {
                if (_chatMenuOpen)
                {
                    CloseChatMenu(selectMainButton: false);
                }
                else
                {
                    OpenChatMenu(selectMainButton: false);
                }
            }

            private void OpenChatMenu(bool selectMainButton)
            {
                _chatMenuOpen = true;
                IReadOnlyList<ChatChannelInfo> channels = _owner.GetChatChannels();
                NormalizeFocusedChatIndex(channels);
                _activeChatChannelKey = null;
                ReleaseKeyboardFocusToWindow(selectButton: false);
                RefreshChatUi();
                if (selectMainButton)
                {
                    SelectChatMainButton();
                }
            }

            private void CloseChatMenu(bool selectMainButton)
            {
                _chatMenuOpen = false;
                _activeChatChannelKey = null;
                ReleaseKeyboardFocusToWindow(selectButton: false);
                RefreshChatUi();
                if (selectMainButton)
                {
                    SelectChatMainButton();
                }
            }

            private void ToggleChatChannel(ChatChannelInfo channel)
            {
                if (_activeChatChannelKey == channel.Key)
                {
                    _activeChatChannelKey = null;
                    ReleaseKeyboardFocusToWindow(selectButton: false);
                    RefreshChatUi();
                    return;
                }

                OpenChatChannel(channel, focusInput: true);
            }

            private void OpenChatChannel(ChatChannelInfo channel, bool focusInput)
            {
                _chatMenuOpen = true;
                _activeChatChannelKey = channel.Key;
                _owner.MarkChatChannelRead(channel.Key);

                IReadOnlyList<ChatChannelInfo> channels = _owner.GetChatChannels();
                for (int i = 0; i < channels.Count; ++i)
                {
                    if (channels[i].Key == channel.Key)
                    {
                        _focusedChatChannelIndex = i;
                        break;
                    }
                }

                _focusChatInputAfterRefresh = focusInput;
                RefreshChatUi();
            }

            private void MoveFocusedChatChannel(int delta, IReadOnlyList<ChatChannelInfo> channels, bool openChannel)
            {
                if (channels.Count == 0)
                {
                    return;
                }

                _focusedChatChannelIndex = ((_focusedChatChannelIndex + delta) % channels.Count + channels.Count) % channels.Count;
                if (openChannel)
                {
                    OpenChatChannel(channels[_focusedChatChannelIndex], focusInput: false);
                }
                else
                {
                    SelectChatChannelButton(_focusedChatChannelIndex, channels);
                }
            }

            private void MoveFocusedChatButton(int delta, IReadOnlyList<ChatChannelInfo> channels)
            {
                if (channels.Count == 0)
                {
                    SelectChatMainButton();
                    return;
                }

                int count = channels.Count + 1;
                int currentIndex = GetFocusedChatButtonIndex(channels);
                int nextIndex = ((currentIndex + delta) % count + count) % count;
                if (nextIndex == 0)
                {
                    SelectChatMainButton();
                    return;
                }

                SelectChatChannelButton(nextIndex - 1, channels);
            }

            private int GetFocusedChatButtonIndex(IReadOnlyList<ChatChannelInfo> channels)
            {
                if (ReferenceEquals(_owner.SelectedButton, _chatMainButton))
                {
                    return 0;
                }

                if (_owner.SelectedButton?.Tag is ChatChannelInfo selectedChannel)
                {
                    for (int i = 0; i < channels.Count; ++i)
                    {
                        if (channels[i].Key == selectedChannel.Key)
                        {
                            return i + 1;
                        }
                    }
                }

                if (_activeChatChannelKey != null)
                {
                    for (int i = 0; i < channels.Count; ++i)
                    {
                        if (channels[i].Key == _activeChatChannelKey.Value)
                        {
                            return i + 1;
                        }
                    }
                }

                return Math.Clamp(_focusedChatChannelIndex + 1, 1, channels.Count);
            }

            private void SelectChatChannelButton(int index, IReadOnlyList<ChatChannelInfo> channels)
            {
                if (channels.Count == 0)
                {
                    return;
                }

                _focusedChatChannelIndex = Math.Clamp(index, 0, channels.Count - 1);
                RefreshChatUi();
                SelectChatChannelButtonByKey(channels[_focusedChatChannelIndex].Key);
            }

            private void OpenFocusedChatChannel(IReadOnlyList<ChatChannelInfo> channels, bool focusInput)
            {
                if (channels.Count == 0)
                {
                    return;
                }

                _focusedChatChannelIndex = Math.Clamp(_focusedChatChannelIndex, 0, channels.Count - 1);
                OpenChatChannel(channels[_focusedChatChannelIndex], focusInput);
            }

            private void FocusChatInput()
            {
                if (_chatTextBox == null)
                {
                    return;
                }

                _chatTextBox.Focus();
                _chatTextBox.CaretIndex = _chatTextBox.Text.Length;
            }

            private void ReleaseChatTextInputFocus(bool selectActiveChannelButton)
            {
                _focusChatInputAfterRefresh = false;
                ReleaseKeyboardFocusToWindow(selectButton: false);
                if (selectActiveChannelButton && _activeChatChannelKey != null)
                {
                    SelectChatChannelButtonByKey(_activeChatChannelKey.Value);
                }
            }

            private void ReleaseKeyboardFocusToWindow(bool selectButton)
            {
                Keyboard.ClearFocus();
                if (_mainWindow != null)
                {
                    _mainWindow.Focus();
                    Keyboard.Focus(_mainWindow);
                }

                if (!selectButton)
                {
                    return;
                }
            }

            private void SelectChatMainButton()
            {
                if (_chatMainButton == null)
                {
                    RefreshChatUi();
                }

                if (_chatMainButton != null)
                {
                    _owner.SetSelectedButton(_chatMainButton);
                }
            }

            private void SelectChatChannelButtonByKey(int channelKey)
            {
                foreach (GameButton button in _chatButtons)
                {
                    if (button.Tag is ChatChannelInfo channel && channel.Key == channelKey)
                    {
                        _owner.SetSelectedButton(button);
                        return;
                    }
                }
            }

            private void ScrollChat(int direction, bool fast)
            {
                if (_chatScrollViewer == null)
                {
                    return;
                }

                double multiplier = fast ? ChatFastScrollMultiplier : 1.0;
                _chatScrollViewer.ScrollToVerticalOffset(_chatScrollViewer.VerticalOffset + direction * ChatScrollStep * multiplier);
            }

            private void UpdateChatScrollThumb()
            {
                if (_chatScrollViewer == null || _chatScrollThumb == null)
                {
                    return;
                }

                double scrollableHeight = Math.Max(0.0, _chatScrollViewer.ExtentHeight - _chatScrollViewer.ViewportHeight);
                if (scrollableHeight <= 0.0 || _chatScrollViewer.ViewportHeight <= 0.0)
                {
                    _chatScrollThumb.Visibility = Visibility.Collapsed;
                    UpdateLocalChatMessageScrollbarMargin(false);
                    return;
                }

                double trackHeight = Math.Max(
                    1.0,
                    _chatScrollViewer.ActualHeight - ChatScrollThumbVerticalInset - ChatScrollThumbBottomInset);
                double thumbHeight = Math.Max(
                    InformationOverlayLayout.ScrollThumbMinHeight,
                    trackHeight * _chatScrollViewer.ViewportHeight / Math.Max(_chatScrollViewer.ExtentHeight, 1.0));
                thumbHeight = Math.Min(trackHeight, thumbHeight);
                double thumbTop = (_chatScrollViewer.VerticalOffset / scrollableHeight) * Math.Max(0.0, trackHeight - thumbHeight);

                _chatScrollThumb.Visibility = Visibility.Visible;
                _chatScrollThumb.Height = thumbHeight;
                _chatScrollThumb.Margin = new Thickness(
                    0.0,
                    ChatScrollThumbVerticalInset + thumbTop,
                    InformationOverlayLayout.ScrollThumbRightMargin,
                    0.0);
                UpdateLocalChatMessageScrollbarMargin(true);
            }

            private void UpdateLocalChatMessageScrollbarMargin(bool hasScrollbar)
            {
                if (_chatScrollViewer?.Content is not Panel messagesPanel)
                {
                    return;
                }

                double rightMargin = hasScrollbar ? ChatLocalMessageScrollbarGap : 0.0;
                foreach (UIElement child in messagesPanel.Children)
                {
                    if (child is DockPanel { Tag: bool isLocal } row && isLocal)
                    {
                        row.Margin = new Thickness(0.0, 0.0, rightMargin, ChatMessageSpacing);
                    }
                }
            }

            private void NormalizeFocusedChatIndex(IReadOnlyList<ChatChannelInfo> channels)
            {
                if (channels.Count == 0)
                {
                    _focusedChatChannelIndex = 0;
                    return;
                }

                if (_activeChatChannelKey != null)
                {
                    for (int i = 0; i < channels.Count; ++i)
                    {
                        if (channels[i].Key == _activeChatChannelKey)
                        {
                            _focusedChatChannelIndex = i;
                            return;
                        }
                    }

                    _activeChatChannelKey = null;
                }

                _focusedChatChannelIndex = Math.Clamp(_focusedChatChannelIndex, 0, channels.Count - 1);
            }

            private static bool TryGetChatChannel(IReadOnlyList<ChatChannelInfo> channels, int channelKey, out ChatChannelInfo channel)
            {
                foreach (ChatChannelInfo candidate in channels)
                {
                    if (candidate.Key == channelKey)
                    {
                        channel = candidate;
                        return true;
                    }
                }

                channel = default;
                return false;
            }

            private static bool TryGetChatNumberIndex(Key key, out int index)
            {
                index = key switch
                {
                    Key.D1 or Key.NumPad1 => 0,
                    Key.D2 or Key.NumPad2 => 1,
                    Key.D3 or Key.NumPad3 => 2,
                    Key.D4 or Key.NumPad4 => 3,
                    Key.D5 or Key.NumPad5 => 4,
                    Key.D6 or Key.NumPad6 => 5,
                    Key.D7 or Key.NumPad7 => 6,
                    Key.D8 or Key.NumPad8 => 7,
                    Key.D9 or Key.NumPad9 => 8,
                    _ => -1
                };
                return index >= 0;
            }

            private void DisposeChatButtons()
            {
                foreach (GameButton button in _chatButtons)
                {
                    _owner.UnregisterSelectableButton(button);
                    button.Dispose();
                }

                _chatButtons.Clear();
                _chatMainButton = null;
            }

            public void RefreshEventLogHud()
            {
                if (_eventLogPanel == null)
                {
                    return;
                }

                _eventLogPanel.Children.Clear();
                if (_owner.IsEventLogHudHidden)
                {
                    return;
                }

                List<EventLogEntry> visibleEntries = _owner.GetVisibleHudEventLogEntries();
                if (_owner._selectedHudEventLogEntry != null
                    && !visibleEntries.Exists(entry => entry.Id == _owner._selectedHudEventLogEntry.Id))
                {
                    _owner._selectedHudEventLogEntry = null;
                }

                foreach (EventLogEntry entry in visibleEntries)
                {
                    _eventLogPanel.Children.Add(CreateEventLogHudEntry(entry));
                }
            }

            private Border CreateEventLogHudEntry(EventLogEntry entry)
            {
                bool selected = _owner.IsHudEventLogEntrySelected(entry);
                bool isClickable = _owner.IsEventLogEntryClickable(entry);
                Border border = new()
                {
                    Background = EventLogBackdrop,
                    BorderBrush = selected ? EventLogSelectedBorder : Brushes.Transparent,
                    BorderThickness = new Thickness(selected ? EventLogSelectionBorderThickness : 0.0),
                    CornerRadius = new CornerRadius(EventLogEntryCornerRadius),
                    Padding = new Thickness(EventLogEntryHorizontalPadding, EventLogEntryVerticalPadding, EventLogEntryHorizontalPadding, EventLogEntryVerticalPadding),
                    Margin = new Thickness(0.0, 0.0, 0.0, EventLogEntrySpacing),
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Child = _owner.CreateEventLogEntryContent(
                        entry,
                        EventLogWidth - EventLogEntryHorizontalPadding * 2.0,
                        EventLogMessageFontSize,
                        EventLogMessageLineHeight,
                        EventLogLabelFontSize,
                        TextAlignment.Right)
                };
                if (isClickable)
                {
                    border.MouseLeftButtonDown += (_, e) =>
                    {
                        _owner.ShowEventLogEntryDetails(entry);
                        e.Handled = true;
                    };
                }
                return border;
            }

            private void StartEventLogTimer()
            {
                if (_eventLogTimer != null)
                {
                    return;
                }

                _eventLogTimer = new DispatcherTimer
                {
                    Interval = TimeSpan.FromMilliseconds(250)
                };
                _eventLogTimer.Tick += HandleEventLogTimerTick;
                _eventLogTimer.Start();
            }

            private void StopEventLogTimer()
            {
                if (_eventLogTimer == null)
                {
                    return;
                }

                _eventLogTimer.Tick -= HandleEventLogTimerTick;
                _eventLogTimer.Stop();
                _eventLogTimer = null;
            }

            private void HandleEventLogTimerTick(object? sender, EventArgs e)
            {
                RefreshEventLogHud();
            }

            private void RebuildCardRail()
            {
                if (_cardCanvas == null || _timelineLabel == null || _cardRailPresenter == null)
                {
                    return;
                }

                int previouslySelectedCardIndex = _suppressSelectedCardRestoreOnce ? -1 : GetSelectedCardIndex();
                int preferredFrontCardIndex = _suppressSelectedCardRestoreOnce ? 0 : _cardRailPresenter.FrontCardIndex;
                _suppressSelectedCardRestoreOnce = false;

                _cardCanvas.Children.Clear();
                _cardCanvas.Children.Add(_timelineLabel.Visual);

                Timeline? timeline = GetSelectedTimeline();
                string timelineText = timeline == null ? "Timeline -" : $"Timeline {timeline.Dimension+1}";
                _timelineLabel.SetText(timelineText);

                IReadOnlyList<Card> cards = GetCardsForSelectedTimeline(timeline);
                _cardRailPresenter.Rebuild(cards, preferredFrontCardIndex);

                if (previouslySelectedCardIndex >= 0 && _cardRailPresenter.CardCount > 0)
                {
                    TrySelectCard(Math.Clamp(previouslySelectedCardIndex, 0, _cardRailPresenter.CardCount - 1));
                }

                ApplyCardLayout();
            }

            private void ApplyCardLayout()
            {
                if (_cardCanvas == null || _timelineLabel == null)
                {
                    return;
                }

                int count = _cardRailPresenter?.CardCount ?? 0;
                double labelTop = count == 0 ? TimelineLabelTopWithoutCards : TimelineLabelTopWithCards;
                if (count == 0)
                {
                    _timelineLabel.Measure();
                    Canvas.SetLeft(_timelineLabel.Visual, (CardRailWidth - _timelineLabel.Width) / 2.0);
                    Canvas.SetTop(_timelineLabel.Visual, labelTop);
                    return;
                }
                _cardRailPresenter?.ApplyLayout();

                _timelineLabel.Measure();
                double labelWidth = _timelineLabel.Width;
                double labelX = Math.Max(0.0, (CardRailWidth - labelWidth) / 2.0);
                Canvas.SetLeft(_timelineLabel.Visual, labelX);
                Canvas.SetTop(_timelineLabel.Visual, labelTop);
                Panel.SetZIndex(_timelineLabel.Visual, 0);
            }

            private void ApplyHUDScale()
            {
                double scale = GetAutomaticHUDScale();
                if (_leftCluster != null)
                {
                    _leftCluster.Margin = new Thickness(HudLeftMargin * scale, 0, 0, HudBottomMargin * scale);
                    _leftCluster.LayoutTransform = new ScaleTransform(scale, scale);
                }

                if (_actionRow != null)
                {
                    _actionRow.Margin = new Thickness(0, 0, HudRightMargin * scale, HudBottomMargin * scale);
                    _actionRow.LayoutTransform = new ScaleTransform(scale, scale);
                }

                if (_eventLogPanel != null)
                {
                    _eventLogPanel.Margin = new Thickness(
                        0.0,
                        0.0,
                        HudRightMargin * scale,
                        (HudBottomMargin + ActionCircleSize + EventLogBottomGap) * scale);
                    _eventLogPanel.LayoutTransform = new ScaleTransform(scale, scale);
                }

                if (_chatLayer != null)
                {
                    _chatLayer.Margin = new Thickness(0.0, ChatTopMargin * scale, ChatRightMargin * scale, 0.0);
                    _chatLayer.LayoutTransform = new ScaleTransform(scale, scale);
                }
            }

            private double GetAutomaticHUDScale()
            {
                double scale = _owner.CurrentUIScale;
                if (_mainWindow == null)
                {
                    return scale;
                }

                double availableWidth = _mainWindow.ScreenUi.ActualWidth;
                double availableHeight = _mainWindow.ScreenUi.ActualHeight;
                double designWidth = HudLeftMargin + LeftClusterWidth + HudCenterMinimumGap + ActionRowWidth + HudRightMargin;
                double designHeight = HudBottomMargin + Math.Max(LeftClusterHeight, ActionButtonHeight);

                if (availableWidth > 0.0 && designWidth > 0.0)
                {
                    scale = Math.Min(scale, availableWidth / designWidth);
                }

                if (availableHeight > 0.0 && designHeight > 0.0)
                {
                    scale = Math.Min(scale, availableHeight / designHeight);
                }

                return Math.Max(HudMinimumScale, scale);
            }

            private Timeline? GetSelectedTimeline()
            {
                if (_state.Timelines.Count == 0)
                {
                    return null;
                }

                NormalizeSelectedTimelineIndex();
                if (!IsTimelineSelectable(_selectedTimelineIndex))
                {
                    return null;
                }

                return _state.Timelines[_selectedTimelineIndex];
            }

            private IReadOnlyList<Card> GetCardsForSelectedTimeline(Timeline? timeline)
            {
                if (timeline == null || timeline.Boards.Count == 0)
                {
                    return Array.Empty<Card>();
                }

                Board board = timeline.Boards[^1];
                if (board.Cards.Length == 0)
                {
                    return Array.Empty<Card>();
                }

                int playerIndex = _owner.GetViewPlayerId();
                if (playerIndex < 0)
                {
                    playerIndex = 0;
                }
                if (playerIndex >= board.Cards.Length)
                {
                    playerIndex = board.Cards.Length - 1;
                }

                return board.Cards[playerIndex];
            }

            private void HandleCardRailCardClicked(Card card, int cardIndex)
            {
                Timeline? timeline = GetSelectedTimeline();
                if (timeline == null || timeline.Boards.Count == 0)
                {
                    return;
                }

                byte playerId = _owner.GetViewPlayerId();
                Board board = timeline.Boards[^1];
                if (playerId >= board.Cards.Length || !board.Cards[playerId].Contains(card))
                {
                    _owner.ShowPlayableCardOverlay(card);
                    return;
                }

                _owner.HandleHeldCardButtonClicked(board, playerId, card);
            }

            private void RefreshTurnIndicator()
            {
                if (_turnIndicator == null)
                {
                    return;
                }

                _turnIndicator.Fill = CreateTurnIndicatorBrush();
            }

            private Brush CreateTurnIndicatorBrush()
            {
                Color baseColor = GetCurrentPlayerColor();
                if (baseColor.A == 0)
                {
                    return Brushes.Transparent;
                }

                LinearGradientBrush brush = new()
                {
                    StartPoint = new Point(0.5, 0.0),
                    EndPoint = new Point(0.5, 1.0)
                };
                brush.GradientStops.Add(new GradientStop(Color.FromArgb(0, baseColor.R, baseColor.G, baseColor.B), 0.0));
                brush.GradientStops.Add(new GradientStop(Color.FromArgb(0, baseColor.R, baseColor.G, baseColor.B), 0.22));
                brush.GradientStops.Add(new GradientStop(Color.FromArgb(TurnIndicatorMidAlpha, baseColor.R, baseColor.G, baseColor.B), 0.72));
                brush.GradientStops.Add(new GradientStop(Color.FromArgb(TurnIndicatorBottomAlpha, baseColor.R, baseColor.G, baseColor.B), 1.0));
                brush.Freeze();
                return brush;
            }

            private Color GetCurrentPlayerColor()
            {
                if (_state.PlayerTurn >= PlayerColors.Length)
                {
                    return Colors.Transparent;
                }

                return PlayerColors[_state.PlayerTurn][1] is SolidColorBrush solidBrush
                    ? solidBrush.Color
                    : Colors.Transparent;
            }

            private void ShiftSelectedTimeline(int delta)
            {
                int count = _state.Timelines.Count;
                if (count == 0)
                {
                    return;
                }

                int index = _selectedTimelineIndex;
                for (int i = 0; i < count; ++i)
                {
                    index = (index + delta + count) % count;
                    if (IsTimelineSelectable(index))
                    {
                        _selectedTimelineIndex = index;
                        break;
                    }
                }

                _suppressSelectedCardRestoreOnce = true;
                Refresh();
            }

            private void NormalizeSelectedTimelineIndex()
            {
                int count = _state.Timelines.Count;
                if (count <= 0)
                {
                    _selectedTimelineIndex = 0;
                    return;
                }

                _selectedTimelineIndex = ((_selectedTimelineIndex % count) + count) % count;
                if (IsTimelineSelectable(_selectedTimelineIndex))
                {
                    return;
                }

                for (int i = 0; i < count; ++i)
                {
                    if (IsTimelineSelectable(i))
                    {
                        _selectedTimelineIndex = i;
                        return;
                    }
                }
            }

            private bool IsTimelineSelectable(int timelineIndex)
            {
                if (_state.IsGameEnded)
                {
                    return timelineIndex >= 0 && timelineIndex < _state.Timelines.Count
                        && _state.Timelines[timelineIndex].Boards.Count > 0;
                }
                return _state.IsTimelineAvailableToPlayer(timelineIndex, _owner.GetViewPlayerId());
            }

            private void PlaceCanvasButton(Canvas canvas, GameButton button, double x, double y)
            {
                FrameworkElement visual = button.Visual;
                Canvas.SetLeft(visual, x);
                Canvas.SetTop(visual, y);
                canvas.Children.Add(visual);
            }

            private void AddStackedButton(StackPanel panel, GameButton button, double leftMargin)
            {
                FrameworkElement visual = button.Visual;
                visual.Margin = new Thickness(leftMargin, 0, 0, 0);
                panel.Children.Add(visual);
            }

            private GameButton CreatePillButton(string text, Brush[] brushes, double width, double height, double fontSize, bool useCanvasRoot = false)
            {
                Brush[] buttonBrushes = CreateRoundedButtonBrushes(brushes, width, height, height / 2.0, text, UiTextTypeface, fontSize, BorderBlack);
                Rectangle shape = new()
                {
                    Width = width,
                    Height = height,
                    RadiusX = height / 2.0,
                    RadiusY = height / 2.0,
                    Stroke = Brushes.Transparent,
                    StrokeThickness = 0.0,
                    SnapsToDevicePixels = true
                };

                GameButton button = useCanvasRoot
                    ? new GameButton(shape, buttonBrushes, [new TextBlock { Text = string.Empty, IsHitTestVisible = false }])
                    : new GameButton(shape, buttonBrushes);
                _owner.RegisterUiSelectableButton(button);
                _uiButtons.Add(button);
                return button;
            }

            private GameButton CreateChatChannelButton(Brush[] brushes)
            {
                Brush[] buttonBrushes = CreateRoundedShapeBrushes(
                    brushes,
                    ChatChannelButtonWidth,
                    ChatChannelButtonHeight,
                    ChatChannelButtonHeight / 2.0);
                Rectangle shape = new()
                {
                    Width = ChatChannelButtonWidth,
                    Height = ChatChannelButtonHeight,
                    RadiusX = ChatChannelButtonHeight / 2.0,
                    RadiusY = ChatChannelButtonHeight / 2.0,
                    Stroke = Brushes.Transparent,
                    StrokeThickness = 0.0,
                    SnapsToDevicePixels = true
                };

                return new GameButton(shape, buttonBrushes, [new TextBlock { Text = string.Empty, IsHitTestVisible = false }]);
            }

            private GameButton CreateChatMainButton()
            {
                Brush[] buttonBrushes = CreateChatMainButtonFillBrushes();
                Ellipse shape = new()
                {
                    Width = ChatMainButtonSize,
                    Height = ChatMainButtonSize,
                    Stroke = LogoWhite[2],
                    StrokeThickness = ButtonBorderThickness,
                    SnapsToDevicePixels = true
                };

                return new GameButton(shape, buttonBrushes);
            }

            private NotificationBadgeVisual CreateNotificationBadge()
            {
                return new NotificationBadgeVisual(
                    TradeRejectRed[1],
                    BorderBlack,
                    BorderBlack,
                    NotificationBadgeSize,
                    NotificationBadgeBorderThickness,
                    NotificationBadgeFontSize,
                    UiTextFontFamily);
            }

            private void AttachMarketplaceEvents()
            {
                if (_marketplaceEventsAttached)
                {
                    return;
                }

                _state.Marketplace.ProposalAdded += HandleMarketplaceProposalChanged;
                _state.Marketplace.ProposalRemoved += HandleMarketplaceProposalChanged;
                _state.Marketplace.ProposalChanged += HandleMarketplaceProposalChanged;
                _marketplaceEventsAttached = true;
            }

            private void DetachMarketplaceEvents()
            {
                if (!_marketplaceEventsAttached)
                {
                    return;
                }

                _state.Marketplace.ProposalAdded -= HandleMarketplaceProposalChanged;
                _state.Marketplace.ProposalRemoved -= HandleMarketplaceProposalChanged;
                _state.Marketplace.ProposalChanged -= HandleMarketplaceProposalChanged;
                _marketplaceEventsAttached = false;
            }

            private void HandleMarketplaceProposalChanged(TradeProposal _)
            {
                RefreshTradeNotificationIndicator();
            }

            private void RefreshTradeNotificationIndicator()
            {
                if (_tradeNotificationBadge == null)
                {
                    return;
                }

                _tradeNotificationBadge.SetCount(GetUnseenTradeProposalCountForCurrentPlayer());
            }

            private int GetUnseenTradeProposalCountForCurrentPlayer()
            {
                byte currentPlayer = _owner.GetViewPlayerId();
                int count = 0;
                foreach (TradeProposal proposal in _state.Marketplace.Proposals)
                {
                    if (proposal.IsDraft)
                    {
                        continue;
                    }

                    if ((proposal.OfferingPlayer == currentPlayer || proposal.ReceivingPlayer == currentPlayer)
                        && proposal.HasUnseenProposalFor(currentPlayer))
                    {
                        ++count;
                    }
                }

                return count;
            }

            private GameButton CreateCircleButton(string text, Brush[] brushes, double size, double fontSize, Typeface typeface, Brush foreground)
            {
                Brush[] buttonBrushes = CreateEllipseButtonBrushes(brushes, size, size, text, typeface, fontSize, foreground);
                Ellipse shape = new()
                {
                    Width = size,
                    Height = size,
                    Stroke = Brushes.Transparent,
                    StrokeThickness = 0.0,
                    SnapsToDevicePixels = true
                };

                GameButton button = new(shape, buttonBrushes);
                _owner.RegisterUiSelectableButton(button);
                _uiButtons.Add(button);
                return button;
            }

            private static Brush[] CreateChatMainButtonFillBrushes()
            {
                Brush[] brushes =
                [
                    new SolidColorBrush(Color.FromArgb(200, 0, 0, 0)),
                    new SolidColorBrush(Color.FromArgb(184, 0, 0, 0)),
                    new SolidColorBrush(Color.FromArgb(184, 30, 30, 30))
                ];

                foreach (Brush brush in brushes)
                {
                    brush.Freeze();
                }

                return brushes;
            }

            private void AddSpeechBubbleIcon(Canvas parent)
            {
                double size = ChatMainButtonSize;
                Rect bodyBounds = new(size * 0.22, size * 0.33, size * 0.56, size * 0.34);

                Ellipse body = new()
                {
                    Width = bodyBounds.Width,
                    Height = bodyBounds.Height,
                    Fill = LogoWhite[2],
                    StrokeThickness = 0.0,
                    IsHitTestVisible = false
                };
                Canvas.SetLeft(body, bodyBounds.X);
                Canvas.SetTop(body, bodyBounds.Y);
                parent.Children.Add(body);

                Polygon tail = new()
                {
                    Fill = LogoWhite[2],
                    StrokeThickness = 0.0,
                    IsHitTestVisible = false,
                    Points =
                    [
                        new Point(bodyBounds.X + bodyBounds.Width * 0.58, bodyBounds.Y + bodyBounds.Height * 0.74),
                        new Point(bodyBounds.X + bodyBounds.Width * 0.92, bodyBounds.Y + bodyBounds.Height * 1.18),
                        new Point(bodyBounds.X + bodyBounds.Width * 0.74, bodyBounds.Y + bodyBounds.Height * 0.57)
                    ]
                };
                parent.Children.Add(tail);
            }

            private Brush[] CreateRoundedButtonBrushes(Brush[] fillBrushes, double width, double height, double cornerRadius,
                string text, Typeface typeface, double fontSize, Brush foreground)
            {
                Brush[] buttonBrushes = new Brush[3];

                for (int i = 0; i < buttonBrushes.Length; ++i)
                {
                    Rect bounds = new(0.0, 0.0, width, height);
                    RectangleGeometry outerGeometry = new(bounds, cornerRadius, cornerRadius);
                    Rect innerBounds = new(
                        ButtonBorderThickness,
                        ButtonBorderThickness,
                        Math.Max(0.0, width - 2.0 * ButtonBorderThickness),
                        Math.Max(0.0, height - 2.0 * ButtonBorderThickness));
                    RectangleGeometry innerGeometry = new(
                        innerBounds,
                        Math.Max(0.0, cornerRadius - ButtonBorderThickness),
                        Math.Max(0.0, cornerRadius - ButtonBorderThickness));
                    Geometry textGeometry = GameVisualDrawingHelpers.CreateCenteredGlyphGeometry(
                        text,
                        typeface,
                        fontSize,
                        bounds,
                        foreground,
                        _owner.PixelsPerDip);

                    DrawingGroup group = new();
                    group.Children.Add(new GeometryDrawing(BorderBlack, null, outerGeometry));
                    group.Children.Add(new GeometryDrawing(fillBrushes[i], null, innerGeometry));
                    group.Children.Add(new GeometryDrawing(foreground, null, textGeometry));
                    group.Freeze();

                    DrawingBrush brush = new(group)
                    {
                        Stretch = Stretch.Fill
                    };
                    brush.Freeze();
                    buttonBrushes[i] = brush;
                }

                return buttonBrushes;
            }

            private Brush[] CreateRoundedShapeBrushes(Brush[] fillBrushes, double width, double height, double cornerRadius)
            {
                Brush[] buttonBrushes = new Brush[3];

                for (int i = 0; i < buttonBrushes.Length; ++i)
                {
                    Rect bounds = new(0.0, 0.0, width, height);
                    RectangleGeometry outerGeometry = new(bounds, cornerRadius, cornerRadius);
                    Rect innerBounds = new(
                        ButtonBorderThickness,
                        ButtonBorderThickness,
                        Math.Max(0.0, width - 2.0 * ButtonBorderThickness),
                        Math.Max(0.0, height - 2.0 * ButtonBorderThickness));
                    RectangleGeometry innerGeometry = new(
                        innerBounds,
                        Math.Max(0.0, cornerRadius - ButtonBorderThickness),
                        Math.Max(0.0, cornerRadius - ButtonBorderThickness));

                    DrawingGroup group = new();
                    group.Children.Add(new GeometryDrawing(BorderBlack, null, outerGeometry));
                    group.Children.Add(new GeometryDrawing(fillBrushes[i], null, innerGeometry));
                    group.Freeze();

                    DrawingBrush brush = new(group)
                    {
                        Stretch = Stretch.Fill
                    };
                    brush.Freeze();
                    buttonBrushes[i] = brush;
                }

                return buttonBrushes;
            }

            private Brush[] CreateEllipseButtonBrushes(Brush[] fillBrushes, double width, double height,
                string text, Typeface typeface, double fontSize, Brush foreground)
            {
                Brush[] buttonBrushes = new Brush[3];
                double centerX = width / 2.0;
                double centerY = height / 2.0;

                for (int i = 0; i < buttonBrushes.Length; ++i)
                {
                    Rect bounds = new(0.0, 0.0, width, height);
                    EllipseGeometry outerGeometry = new(new Point(centerX, centerY), width / 2.0, height / 2.0);
                    EllipseGeometry innerGeometry = new(
                        new Point(centerX, centerY),
                        Math.Max(0.0, width / 2.0 - ButtonBorderThickness),
                        Math.Max(0.0, height / 2.0 - ButtonBorderThickness));
                    Geometry textGeometry = GameVisualDrawingHelpers.CreateCenteredGlyphGeometry(
                        text,
                        typeface,
                        fontSize,
                        bounds,
                        foreground,
                        _owner.PixelsPerDip);

                    DrawingGroup group = new();
                    group.Children.Add(new GeometryDrawing(BorderBlack, null, outerGeometry));
                    group.Children.Add(new GeometryDrawing(fillBrushes[i], null, innerGeometry));
                    group.Children.Add(new GeometryDrawing(foreground, null, textGeometry));
                    group.Freeze();

                    DrawingBrush brush = new(group)
                    {
                        Stretch = Stretch.Fill
                    };
                    brush.Freeze();
                    buttonBrushes[i] = brush;
                }

                return buttonBrushes;
            }

            private GameButton CreateGlyphButton(string glyph, double width, double height, double fontSize, Brush[] brushes, FontFamily fontFamily, Brush foreground)
            {
                Ellipse shape = new()
                {
                    Width = width,
                    Height = height,
                    Stroke = Brushes.Transparent,
                    StrokeThickness = 0.0,
                    SnapsToDevicePixels = true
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

                GameButton button = new(shape, brushes, texts: [label]);
                _owner.RegisterUiSelectableButton(button);
                _uiButtons.Add(button);
                return button;
            }

            private static Brush[] CreateTransparentNavBrushes(bool usesLightBackgrounds)
            {
                Brush[] brushes = usesLightBackgrounds
                    ?
                    [
                        new SolidColorBrush(Color.FromArgb(200, 255, 255, 255)),
                        new SolidColorBrush(Color.FromArgb(184, 255, 255, 255)),
                        new SolidColorBrush(Color.FromArgb(184, 225, 225, 225))
                    ]
                    :
                    [
                        new SolidColorBrush(Color.FromArgb(200, 0, 0, 0)),
                        new SolidColorBrush(Color.FromArgb(184, 0, 0, 0)),
                        new SolidColorBrush(Color.FromArgb(184, 30, 30, 30))
                    ];

                foreach (Brush brush in brushes)
                {
                    brush.Freeze();
                }

                return brushes;
            }

            private static Brush CreateTimelineLabelBackdropBrush(bool usesLightBackgrounds)
            {
                SolidColorBrush brush = usesLightBackgrounds
                    ? new SolidColorBrush(Color.FromArgb(184, 255, 255, 255))
                    : new SolidColorBrush(Color.FromArgb(184, 0, 0, 0));
                brush.Freeze();
                return brush;
            }

            public void HandleSelectionChanged()
            {
                int selectedCardIndex = GetSelectedCardIndex();
                if (selectedCardIndex >= 0)
                {
                    _cardRailPresenter!.FrontCardIndex = selectedCardIndex;
                }

                ApplyCardLayout();
            }

            public bool TryHandleSelectionKey(Key key, ModifierKeys modifiers)
            {
                if (!IsHudButton(_owner.SelectedButton))
                {
                    return false;
                }

                bool skipCards = modifiers.HasFlag(ModifierKeys.Shift);
                return key switch
                {
                    Key.A => TryMoveHudSelection(-1, skipCards),
                    Key.D => TryMoveHudSelection(1, skipCards),
                    Key.S => TryShiftTimelineFromHudSelection(-1),
                    Key.W => TryShiftTimelineFromHudSelection(1),
                    _ => false
                };
            }

            public void SelectCurrentPlayerTimeline()
            {
                if (_owner.IsMultiplayerEnabled) return;
                int index = _state.Timelines.FindIndex(timeline =>
                    !timeline.Ended && timeline.Boards.Count > 0
                    && timeline.Boards[^1].Tokens.Any(token => token.PlayerId == _state.PlayerTurn && token.CanRoll));
                if (index >= 0) _selectedTimelineIndex = index;
            }

            private void FocusSelectedTimeline()
            {
                Timeline? timeline = GetSelectedTimeline();
                if (timeline?.Boards.Count > 0)
                {
                    _owner.FocusCameraOnBoard(timeline.Boards[^1]);
                }
            }

            public bool TryQuickSelectCard(int cardIndex)
            {
                return TrySelectCard(cardIndex);
            }

            public bool TryHandleCardFocusRequest()
            {
                if (TrySyncTimelineToSelectedBoard())
                {
                    return true;
                }

                return TrySelectTopCard();
            }

            public bool TrySyncTimelineToSelectedBoard()
            {
                if (!_owner.TryGetSelectedButtonOriginBoard(out Board? board) || board == null)
                {
                    return false;
                }

                Timeline? selectedTimeline = GetSelectedTimeline();
                if (selectedTimeline != null && board.Dimension == selectedTimeline.Dimension)
                {
                    return false;
                }

                return TrySetSelectedTimelineFromDimension(board.Dimension);
            }

            public bool TrySelectSubmitButton()
            {
                if (!CanSubmitTurn())
                {
                    return false;
                }

                return TrySelectButton(_submitButton);
            }

            public bool TryActivateSubmitButton()
            {
                if (!CanSubmitTurn())
                {
                    return false;
                }

                return TryActivateButton(_submitButton);
            }

            public bool TryActivateTradeButton()
            {
                return TryActivateButton(_tradeButton);
            }

            public bool TryActivatePortfolioButton()
            {
                return TryActivateButton(_portfolioButton);
            }

            public bool TryActivateAutorollButton()
            {
                return TryActivateButton(_autorollButton);
            }

            public bool TryActivateHelpButton()
            {
                return TryActivateButton(_helpButton);
            }

            public bool TryActivateSettingsButton()
            {
                return TryActivateButton(_settingsButton);
            }

            public bool ContainsButton(GameButton? button)
            {
                return IsHudButton(button);
            }

            public bool IsAutorollButton(GameButton? button)
            {
                return ReferenceEquals(button, _autorollButton);
            }

            private bool TrySetSelectedTimelineFromDimension(int dimension)
            {
                int timelineIndex = FindTimelineIndexByDimension(dimension);
                if (timelineIndex < 0)
                {
                    return false;
                }
                if (!IsTimelineSelectable(timelineIndex))
                {
                    return false;
                }

                if (timelineIndex == _selectedTimelineIndex)
                {
                    return true;
                }

                _selectedTimelineIndex = timelineIndex;
                if (_cardRailPresenter != null)
                {
                    _cardRailPresenter.FrontCardIndex = 0;
                }
                _suppressSelectedCardRestoreOnce = true;
                Refresh();
                return true;
            }

            private int FindTimelineIndexByDimension(int dimension)
            {
                for (int i = 0; i < _state.Timelines.Count; ++i)
                {
                    if (_state.Timelines[i].Dimension == dimension)
                    {
                        return i;
                    }
                }

                return -1;
            }

            private bool TryMoveHudSelection(int direction, bool skipCards)
            {
                GameButton? selectedButton = _owner.SelectedButton;
                if (selectedButton == null)
                {
                    return false;
                }

                if (skipCards && (TryGetCardIndex(selectedButton, out _)
                    || ReferenceEquals(selectedButton, _timelineLabel?.Button)))
                {
                    return TrySelectButton(direction < 0 ? _leftArrowButton : _rightArrowButton);
                }

                List<GameButton> navigationOrder = BuildHudNavigationOrder(skipCards);
                if (navigationOrder.Count == 0)
                {
                    return false;
                }

                int currentIndex = navigationOrder.IndexOf(selectedButton);
                if (currentIndex < 0)
                {
                    return false;
                }

                int nextIndex = currentIndex;
                for (int i = 0; i < navigationOrder.Count; ++i)
                {
                    nextIndex = (nextIndex + direction + navigationOrder.Count) % navigationOrder.Count;
                    GameButton candidate = navigationOrder[nextIndex];
                    if (!candidate.IsDeactivated)
                    {
                        return TrySelectButton(candidate);
                    }
                }

                return false;
            }

            private List<GameButton> BuildHudNavigationOrder(bool skipCards)
            {
                List<GameButton> navigationOrder = [];
                AddNavigationButton(navigationOrder, _leftArrowButton);
                if (!skipCards) AddNavigationButton(navigationOrder, _timelineLabel?.Button);

                if (!skipCards && _cardRailPresenter != null)
                {
                    navigationOrder.AddRange(_cardRailPresenter.Buttons);
                }

                AddNavigationButton(navigationOrder, _rightArrowButton);
                AddNavigationButton(navigationOrder, _submitButton);
                AddNavigationButton(navigationOrder, _tradeButton);
                AddNavigationButton(navigationOrder, _portfolioButton);
                AddNavigationButton(navigationOrder, _autorollButton);
                AddNavigationButton(navigationOrder, _helpButton);
                AddNavigationButton(navigationOrder, _settingsButton);
                return navigationOrder;
            }

            private static void AddNavigationButton(List<GameButton> buttons, GameButton? button)
            {
                if (button != null)
                {
                    buttons.Add(button);
                }
            }

            private bool TryShiftTimelineFromHudSelection(int delta)
            {
                bool hadSelectedCard = GetSelectedCardIndex() >= 0;
                ShiftSelectedTimeline(delta);

                if (hadSelectedCard)
                {
                    return (_cardRailPresenter?.CardCount ?? 0) > 0
                        ? TrySelectCard(0)
                        : TrySelectButton(_leftArrowButton);
                }

                return TrySelectButton(delta < 0 ? _leftArrowButton : _rightArrowButton);
            }

            private bool TrySelectTopCard()
            {
                int topCardIndex = GetTopCardIndex();
                return topCardIndex >= 0 && TrySelectCard(topCardIndex);
            }

            private bool TrySelectCard(int cardIndex)
            {
                if (_cardRailPresenter == null || cardIndex < 0 || cardIndex >= _cardRailPresenter.CardCount)
                {
                    return false;
                }

                _cardRailPresenter.FrontCardIndex = cardIndex;
                return TrySelectButton(_cardRailPresenter.GetButtonAt(cardIndex));
            }

            private bool TrySelectButton(GameButton? button)
            {
                if (button == null)
                {
                    return false;
                }

                _owner.SetSelectedButton(button);
                return true;
            }

            private bool TryActivateButton(GameButton? button)
            {
                if (button == null || button.IsDeactivated || !TrySelectButton(button))
                {
                    return false;
                }

                button.InvokeClick();
                return true;
            }

            private bool CanSubmitTurn()
            {
                return !_state.IsGameEnded
                    && _owner.CanUseTurnActions()
                    && _state.ActiveTokens.Count == 0
                    && !_owner.HasActiveArmageddon;
            }

            private bool CanAutoroll()
            {
                return !_state.IsGameEnded
                    && _owner.CanUseTurnActions()
                    && _state.ActiveTokens.Count > 0;
            }

            private bool IsHudButton(GameButton? button)
            {
                if (button == null)
                {
                    return false;
                }

                return ReferenceEquals(button, _leftArrowButton)
                    || ReferenceEquals(button, _timelineLabel?.Button)
                    || ReferenceEquals(button, _rightArrowButton)
                    || ReferenceEquals(button, _submitButton)
                    || ReferenceEquals(button, _tradeButton)
                    || ReferenceEquals(button, _portfolioButton)
                    || ReferenceEquals(button, _autorollButton)
                    || ReferenceEquals(button, _helpButton)
                    || ReferenceEquals(button, _settingsButton)
                    || (_cardRailPresenter?.TryGetCardIndex(button, out _) == true);
            }

            private int GetSelectedCardIndex()
            {
                return _cardRailPresenter?.TryGetCardIndex(_owner.SelectedButton, out int cardIndex) == true ? cardIndex : -1;
            }

            private bool TryGetCardIndex(GameButton? button, out int cardIndex)
            {
                cardIndex = -1;
                return _cardRailPresenter?.TryGetCardIndex(button, out cardIndex) == true;
            }

            private int GetTopCardIndex()
            {
                return _cardRailPresenter?.GetTopCardIndex() ?? -1;
            }

            private sealed class NotificationBadgeVisual
            {
                private readonly Border _badge;
                private readonly TextBlock _label;

                public NotificationBadgeVisual(
                    Brush fill,
                    Brush border,
                    Brush foreground,
                    double size,
                    double borderThickness,
                    double fontSize,
                    FontFamily fontFamily)
                {
                    _label = new TextBlock
                    {
                        FontFamily = fontFamily,
                        FontSize = fontSize,
                        FontWeight = FontWeights.Bold,
                        Foreground = foreground,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center,
                        TextAlignment = TextAlignment.Center,
                        IsHitTestVisible = false
                    };

                    _badge = new Border
                    {
                        Width = size,
                        Height = size,
                        Background = fill,
                        BorderBrush = border,
                        BorderThickness = new Thickness(borderThickness),
                        CornerRadius = new CornerRadius(size / 2.0),
                        Child = _label,
                        IsHitTestVisible = false,
                        Visibility = Visibility.Collapsed
                    };
                }

                public FrameworkElement Visual => _badge;

                public void SetCount(int count)
                {
                    if (count <= 0)
                    {
                        _badge.Visibility = Visibility.Collapsed;
                        return;
                    }

                    _label.Text = count >= 10 ? "+" : count.ToString();
                    _badge.Visibility = Visibility.Visible;
                }
            }

            private sealed class PillLabelVisual
            {
                private readonly Canvas _root;
                private readonly TextBlock _fillBlock;
                private readonly double _horizontalPadding;
                private readonly double _verticalPadding;
                public GameButton Button { get; }

                public PillLabelVisual(FontFamily fontFamily, double fontSize, FontWeight fontWeight,
                    Brush fill, Brush[] backgroundBrushes, double horizontalPadding, double verticalPadding, double cornerRadius)
                {
                    _horizontalPadding = horizontalPadding;
                    _verticalPadding = verticalPadding;
                    _root = new Canvas
                    {
                        Background = Brushes.Transparent,
                        IsHitTestVisible = true
                    };

                    Rectangle shape = new()
                    {
                        RadiusX = cornerRadius,
                        RadiusY = cornerRadius
                    };
                    _fillBlock = CreateTextBlock(fontFamily, fontSize, fontWeight, fill);
                    Button = new GameButton(shape, backgroundBrushes, [_fillBlock]);
                    _root.Children.Add(Button.Visual);
                }

                public Canvas Visual => _root;
                public double Width => _root.Width;
                public double Height => _root.Height;

                public void SetText(string text)
                {
                    _fillBlock.Text = text;
                    Measure();
                }

                public void Measure()
                {
                    _fillBlock.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                    Size size = _fillBlock.DesiredSize;

                    double width = size.Width + 2.0 * _horizontalPadding;
                    double height = size.Height + 2.0 * _verticalPadding;
                    _root.Width = width;
                    _root.Height = height;
                    Button.Visual.Width = width;
                    Button.Visual.Height = height;
                    if (Button.Visual is Canvas buttonCanvas && buttonCanvas.Children[0] is Rectangle shape)
                    {
                        shape.Width = width;
                        shape.Height = height;
                    }

                    Canvas.SetLeft(_fillBlock, _horizontalPadding);
                    Canvas.SetTop(_fillBlock, _verticalPadding);
                }

                private static TextBlock CreateTextBlock(FontFamily fontFamily, double fontSize, FontWeight fontWeight, Brush foreground)
                {
                    return new TextBlock
                    {
                        FontFamily = fontFamily,
                        FontSize = fontSize,
                        FontWeight = fontWeight,
                        Foreground = foreground,
                        IsHitTestVisible = false
                    };
                }
            }
        }
    }
}
