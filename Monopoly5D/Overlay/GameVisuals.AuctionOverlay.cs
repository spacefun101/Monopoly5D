using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using static Monopoly5D.AuctionOverlayLayout;

namespace Monopoly5D
{
    internal sealed partial class GameVisuals
    {
        private AuctionOverlayPresenter? _activeAuctionOverlayPresenter;

        public void ShowAuctionOverlay(
            Board board,
            byte spaceIndex,
            byte hostPlayerId,
            IReadOnlyList<byte> participantIds,
            Func<byte, int, bool> resolveAuction,
            Func<int, int> getHostPayment,
            double turnDurationSeconds = DefaultTurnDurationSeconds,
            bool broadcastMultiplayerActions = false,
            bool settleAuction = true,
            bool allowParticipation = true,
            bool allowUserClose = false,
            bool trackAsActiveAuction = true,
            bool observeActiveAuction = false)
        {
            if (participantIds.Count == 0)
            {
                return;
            }

            AuctionOverlayPresenter? source = observeActiveAuction ? _activeAuctionOverlayPresenter : null;
            if (observeActiveAuction && (source == null || !source.Matches(board, spaceIndex, hostPlayerId)))
            {
                return;
            }

            UiOverlay? overlay = null;
            AuctionOverlayPresenter? presenter = null;
            overlay = ShowUiOverlay(reason =>
            {
                if (source != null && presenter != null)
                {
                    source.Changed -= presenter.CopyFrom;
                }
                if (trackAsActiveAuction && presenter != null && presenter.KeepRunningWithoutVisuals)
                {
                    presenter.DetachVisuals();
                    return;
                }

                if (trackAsActiveAuction && ReferenceEquals(_activeAuctionOverlayPresenter, presenter))
                {
                    _activeAuctionOverlayPresenter = null;
                }

                presenter?.Dispose();
            }, allowUserClose);

            presenter = new AuctionOverlayPresenter(
                this,
                overlay,
                board,
                spaceIndex,
                hostPlayerId,
                participantIds,
                resolveAuction,
                getHostPayment,
                turnDurationSeconds,
                broadcastMultiplayerActions,
                settleAuction,
                allowParticipation,
                allowUserClose);
            if (trackAsActiveAuction)
            {
                _activeAuctionOverlayPresenter = presenter;
            }

            presenter.Show();
            if (source != null)
            {
                source.Changed += presenter.CopyFrom;
                presenter.CopyFrom(source);
            }
        }

        internal void ShowMultiplayerAuctionOverlay(
            Board board,
            byte spaceIndex,
            byte hostPlayerId,
            IReadOnlyList<byte> participantIds,
            double turnDurationSeconds = DefaultTurnDurationSeconds,
            bool allowParticipation = true,
            bool allowUserClose = false,
            bool trackAsActiveAuction = true,
            bool observeActiveAuction = false)
        {
            ShowAuctionOverlay(
                board,
                spaceIndex,
                hostPlayerId,
                participantIds,
                resolveAuction: static (_, _) => true,
                getHostPayment: static bid => Math.Max(0, bid) / 10,
                turnDurationSeconds,
                broadcastMultiplayerActions: true,
                settleAuction: false,
                allowParticipation,
                allowUserClose,
                trackAsActiveAuction,
                observeActiveAuction);
        }

        internal void StartHeadlessAuctionOverlay(
            Board board,
            byte spaceIndex,
            byte hostPlayerId,
            IReadOnlyList<byte> participantIds,
            Func<byte, int, bool> resolveAuction,
            Func<int, int> getHostPayment,
            double turnDurationSeconds = DefaultTurnDurationSeconds,
            bool broadcastMultiplayerActions = false)
        {
            if (participantIds.Count == 0)
            {
                return;
            }

            _activeAuctionOverlayPresenter?.Dispose();
            UiOverlay overlay = new()
            {
                AllowUserClose = false
            };

            AuctionOverlayPresenter presenter = new(
                this,
                overlay,
                board,
                spaceIndex,
                hostPlayerId,
                participantIds,
                resolveAuction,
                getHostPayment,
                turnDurationSeconds,
                broadcastMultiplayerActions,
                settleAuction: true,
                allowParticipation: true,
                allowUserClose: false,
                renderVisual: false);
            _activeAuctionOverlayPresenter = presenter;
            presenter.Show();
        }

        internal bool TryApplyMultiplayerAuctionAction(MultiplayerAuctionActionPayload action)
        {
            return _activeAuctionOverlayPresenter?.TryApplyMultiplayerAction(action) == true;
        }

        private void StopActiveAuction()
        {
            _activeAuctionOverlayPresenter?.Dispose();
            _activeAuctionOverlayPresenter = null;
        }

        private bool HasLiveAuction(Board board, byte spaceIndex, byte hostPlayerId) =>
            _activeAuctionOverlayPresenter?.Matches(board, spaceIndex, hostPlayerId) == true;

        internal void StartSpectatedAuction(Board board, byte spaceIndex, byte hostPlayerId, IReadOnlyList<byte> participants)
        {
            _activeAuctionOverlayPresenter?.Dispose();
            AuctionOverlayPresenter presenter = new(
                this, new UiOverlay(), board, spaceIndex, hostPlayerId, participants,
                static (_, _) => true, static bid => Math.Max(0, bid) / 10,
                DefaultTurnDurationSeconds, broadcastMultiplayerActions: false, settleAuction: false,
                allowParticipation: false, allowUserClose: true, renderVisual: false);
            _activeAuctionOverlayPresenter = presenter;
            presenter.Show();
        }

        public bool TryHandleActiveAuctionOverlayKey(Key key, ModifierKeys modifiers, bool isRepeat)
        {
            return _activeAuctionOverlayPresenter?.HandleKey(key, modifiers, isRepeat) == true;
        }

        private sealed class AuctionOverlayPresenter : IDisposable
        {
            private sealed class ParticipantRow
            {
                public required byte PlayerId { get; init; }
                public required TextBlock BidText { get; init; }
                public required TextBlock NameText { get; init; }
                public required TextBlock CapitalText { get; init; }
                public required Rectangle Outline { get; init; }
                public required Rectangle StrikeLine { get; init; }
            }

            private readonly GameVisuals _owner;
            private readonly UiOverlay _overlay;
            private readonly Board _board;
            private readonly byte _spaceIndex;
            private readonly byte _hostPlayerId;
            private readonly List<byte> _participants;
            private readonly Func<byte, int, bool> _resolveAuction;
            private readonly Func<int, int> _getHostPayment;
            private readonly double _turnDurationSeconds;
            private readonly bool _broadcastMultiplayerActions;
            private readonly bool _settleAuction;
            private readonly bool _allowParticipation;
            private readonly bool _allowUserClose;
            private bool _renderVisual;
            private readonly int[] _bids;
            private readonly HashSet<byte> _foldedPlayers = [];
            private readonly List<ParticipantRow> _participantRows = [];
            private readonly List<GameButton> _buttons = [];
            private readonly List<Path> _timerConsumedWedges = [];
            private readonly DispatcherTimer _timer;

            private Grid? _root;
            private Canvas? _surface;
            private Grid? _mainContent;
            private SizeChangedEventHandler? _rootSizeChangedHandler;
            private Canvas? _buttonLayer;
            private TextBlock? _titleText;
            private TextBlock? _subtitleText;
            private TextBlock? _resultText;
            private TextBox? _customMoneyBox;
            private CardDisplayOverlaySurface? _propertyCardSurface;
            private FrameworkElement? _floatingTimerVisual;
            private FrameworkElement? _timerVisual;
            private FrameworkElement? _hiddenOverlayRoot;

            private GameButton? _raiseOneButton;
            private GameButton? _raiseTenButton;
            private GameButton? _raiseHundredButton;
            private GameButton? _customRaiseButton;
            private GameButton? _viewButton;
            private GameButton? _foldButton;
            private GameButton? _okButton;

            private int _currentIndex;
            private int _currentBid;
            private byte? _currentWinner;
            private double _turnElapsedSeconds;
            private bool _auctionEnded;
            private bool _settledSuccessfully;
            private bool _isInWorldView;
            private bool _suppressWorldViewRestore;
            private bool _disposed;

            public event Action<AuctionOverlayPresenter>? Changed;

            public bool KeepRunningWithoutVisuals => !_disposed && !_auctionEnded && !_owner._state.IsGameEnded && _owner.IsMultiplayerEnabled;

            public void DetachVisuals()
            {
                _renderVisual = false;
                ReleaseVisuals();
            }

            public bool Matches(Board board, byte spaceIndex, byte hostPlayerId) =>
                !_disposed && _board.Dimension == board.Dimension && _board.Month == board.Month
                && _spaceIndex == spaceIndex && _hostPlayerId == hostPlayerId;

            public void CopyFrom(AuctionOverlayPresenter source)
            {
                if (_disposed)
                {
                    return;
                }

                Array.Copy(source._bids, _bids, Math.Min(source._bids.Length, _bids.Length));
                _foldedPlayers.Clear();
                _foldedPlayers.UnionWith(source._foldedPlayers);
                _currentIndex = source._currentIndex;
                _currentBid = source._currentBid;
                _currentWinner = source._currentWinner;
                _turnElapsedSeconds = source._turnElapsedSeconds;
                _auctionEnded = source._auctionEnded;
                _settledSuccessfully = source._settledSuccessfully;
                RefreshAll();
                if (_auctionEnded)
                {
                    _timer.Stop();
                    ShowEndedButtons();
                }
                else
                {
                    _timer.Start();
                }
            }

            public AuctionOverlayPresenter(
                GameVisuals owner,
                UiOverlay overlay,
                Board board,
                byte spaceIndex,
                byte hostPlayerId,
                IReadOnlyList<byte> participantIds,
                Func<byte, int, bool> resolveAuction,
                Func<int, int> getHostPayment,
                double turnDurationSeconds,
                bool broadcastMultiplayerActions,
                bool settleAuction,
                bool allowParticipation,
                bool allowUserClose,
                bool renderVisual = true)
            {
                _owner = owner;
                _overlay = overlay;
                _board = board;
                _spaceIndex = spaceIndex;
                _hostPlayerId = hostPlayerId;
                _participants = [.. participantIds];
                _resolveAuction = resolveAuction;
                _getHostPayment = getHostPayment;
                _turnDurationSeconds = Math.Max(1.0, turnDurationSeconds);
                _broadcastMultiplayerActions = broadcastMultiplayerActions;
                _settleAuction = settleAuction;
                _allowParticipation = allowParticipation;
                _allowUserClose = allowUserClose;
                _renderVisual = renderVisual;
                _bids = new int[Math.Max(1, (int)owner._state.NPlayers)];

                _timer = new DispatcherTimer
                {
                    Interval = TimeSpan.FromMilliseconds(100)
                };
                _timer.Tick += OnTimerTick;
            }

            public void Show()
            {
                if (_disposed)
                {
                    return;
                }

                if (_renderVisual)
                {
                    BuildVisualTree();
                }

                RefreshAll();

                if (!_allowParticipation)
                {
                    _timer.Start();
                    return;
                }

                if (_participants.Count == 0)
                {
                    EndAuction(null, settle: false);
                    return;
                }

                BeginCurrentTurn();
            }

            public bool HandleKey(Key key, ModifierKeys modifiers, bool isRepeat)
            {
                if (_disposed || !_renderVisual)
                {
                    return false;
                }

                if (_owner._activeCardDisplayOverlaySurface != null)
                {
                    return true;
                }

                if (key is Key.Return or Key.Enter)
                {
                    return HandleEnterKey();
                }

                if (isRepeat || _isInWorldView)
                {
                    return false;
                }

                if (!_allowParticipation && !_auctionEnded)
                {
                    return key switch
                    {
                        Key.V => ShowPropertyWorldView(),
                        Key.W or Key.A => MoveAuctionControlSelection(-1),
                        Key.S or Key.D => MoveAuctionControlSelection(1),
                        _ => false
                    };
                }

                return key switch
                {
                    Key.D1 or Key.NumPad1 => TryRaiseBy(1),
                    Key.D2 or Key.NumPad2 => TryRaiseBy(10),
                    Key.D3 or Key.NumPad3 => TryRaiseBy(100),
                    Key.F => FoldCurrentPlayer(),
                    Key.V => ShowPropertyWorldView(),
                    Key.W or Key.A => MoveAuctionControlSelection(-1),
                    Key.S or Key.D => MoveAuctionControlSelection(1),
                    _ => false
                };
            }

            public bool HandleEnterKey()
            {
                if (_disposed)
                {
                    return false;
                }

                if (_owner._activeCardDisplayOverlaySurface != null)
                {
                    return true;
                }

                if (_customMoneyBox?.IsKeyboardFocusWithin == true)
                {
                    TryRaiseCustom();
                    return true;
                }

                if (_owner.SelectedButton != null && _buttons.Contains(_owner.SelectedButton))
                {
                    _owner.SelectedButton.InvokeClick();
                    return true;
                }

                SelectPreferredButton();
                return true;
            }

            public bool HandleEscapeKey()
            {
                if (_disposed)
                {
                    return false;
                }

                if (_owner._activeCardDisplayOverlaySurface?.Close(UiOverlayCloseReason.EscapeKey) == true)
                {
                    return true;
                }

                if (_auctionEnded)
                {
                    _overlay.Close(UiOverlayCloseReason.Programmatic);
                }

                return true;
            }

            public void Dispose()
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
                _timer.Stop();
                _timer.Tick -= OnTimerTick;
                ReleaseVisuals();
            }

            private void ReleaseVisuals()
            {
                CloseWorldViewIfActive();

                foreach (GameButton button in _buttons)
                {
                    _owner.UnregisterSelectableButton(button);
                    button.Dispose();
                }

                _buttons.Clear();
                _propertyCardSurface?.Dispose();
                _propertyCardSurface = null;

                if (_root != null)
                {
                    _root.PreviewMouseDown -= OnRootPreviewMouseDown;
                    if (_rootSizeChangedHandler != null)
                    {
                        _root.SizeChanged -= _rootSizeChangedHandler;
                        _rootSizeChangedHandler = null;
                    }

                    _overlay.Children.Remove(_root);
                    _root = null;
                }

                _surface = null;
                _mainContent = null;
                _buttonLayer = null;
                _titleText = null;
                _subtitleText = null;
                _resultText = null;
                _timerVisual = null;

                RemoveFloatingTimer();
            }

            private void BuildVisualTree()
            {
                Grid root = new()
                {
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    VerticalAlignment = VerticalAlignment.Stretch,
                    Background = Brushes.Transparent,
                    Focusable = true
                };
                root.PreviewMouseDown += OnRootPreviewMouseDown;

                Canvas surface = new()
                {
                    Width = DesignWidth,
                    Height = DesignHeight,
                    ClipToBounds = false,
                    Background = Brushes.Transparent,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };

                Grid mainContent = new()
                {
                    Width = DesignWidth,
                    Height = DesignHeight,
                    Background = Brushes.Transparent
                };
                surface.Children.Add(mainContent);

                AddPropertyCard(surface);
                AddAuctionPanel(surface);
                AddTimer(surface);

                root.Children.Add(surface);
                _overlay.Children.Add(root);

                _root = root;
                _surface = surface;
                _mainContent = mainContent;
                _rootSizeChangedHandler = (_, _) => UpdateSurfaceScale();
                root.SizeChanged += _rootSizeChangedHandler;
                UpdateSurfaceScale();
            }

            private void UpdateSurfaceScale()
            {
                if (_surface == null)
                {
                    return;
                }

                double scale = _owner.GetFitAwareOverlayUIScale(_overlay, DesignWidth, DesignHeight);
                _surface.LayoutTransform = new ScaleTransform(scale, scale);
            }

            private void AddPropertyCard(Canvas surface)
            {
                double scale = PropertyCardScale;
                Viewbox cardHost = new()
                {
                    Width = CardOverlayLayout.CardWidth * scale,
                    Height = CardOverlayLayout.CardHeight * scale,
                    Stretch = Stretch.Fill,
                    ClipToBounds = false
                };

                Border cardBorder = new()
                {
                    Width = CardOverlayLayout.CardWidth,
                    Height = CardOverlayLayout.CardHeight,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    Background = _owner.CardWhite[1],
                    BorderBrush = _owner.BorderBlack,
                    BorderThickness = new Thickness(CardOverlayLayout.CardBorderThickness),
                    CornerRadius = new CornerRadius(CardOverlayLayout.CardCornerRadius),
                    SnapsToDevicePixels = true
                };

                Grid cardLayout = new()
                {
                    Margin = new Thickness(
                        CardOverlayLayout.CardHorizontalPadding,
                        CardOverlayLayout.CardTopPadding,
                        CardOverlayLayout.CardHorizontalPadding,
                        CardOverlayLayout.CardBottomPadding)
                };
                cardLayout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1.0, GridUnitType.Star) });
                cardLayout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(0.0) });

                Canvas contentCanvas = new()
                {
                    Background = Brushes.Transparent,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    VerticalAlignment = VerticalAlignment.Stretch,
                    ClipToBounds = false
                };
                Grid.SetRow(contentCanvas, 0);

                StackPanel buttonHost = new()
                {
                    Visibility = Visibility.Collapsed
                };
                Grid.SetRow(buttonHost, 1);

                cardLayout.Children.Add(contentCanvas);
                cardLayout.Children.Add(buttonHost);
                cardBorder.Child = cardLayout;
                cardHost.Child = cardBorder;

                _propertyCardSurface = new CardDisplayOverlaySurface(_owner, _overlay, cardBorder, cardLayout, contentCanvas, buttonHost);
                if (!_owner.TryAddStreetCardContent(_propertyCardSurface, _board, _spaceIndex))
                {
                    _owner.TryAddSharedPropertyCardContent(_propertyCardSurface, _board, _spaceIndex);
                }

                Canvas.SetLeft(cardHost, PropertyCardLeft);
                Canvas.SetTop(cardHost, PropertyCardTop);
                surface.Children.Add(cardHost);
            }

            private void AddAuctionPanel(Canvas surface)
            {
                Border panel = new()
                {
                    Width = PanelWidth,
                    Height = PanelHeight,
                    Background = _owner.AuctionPanelBackground,
                    CornerRadius = new CornerRadius(PanelCornerRadius),
                    Padding = new Thickness(PanelPadding),
                    SnapsToDevicePixels = true
                };
                Canvas.SetLeft(panel, PanelLeft);
                Canvas.SetTop(panel, PanelTop);

                Canvas panelCanvas = new()
                {
                    Width = PanelWidth,
                    Height = PanelHeight,
                    ClipToBounds = false,
                    Background = Brushes.Transparent
                };
                panel.Child = panelCanvas;

                _titleText = CreateText("Auction", TitleFontSize, FontWeights.Bold, _owner.LogoWhite[2], TextAlignment.Center);
                _titleText.Width = PanelWidth - 2.0 * HeaderHorizontalMargin;
                _titleText.Height = TitleHeight;
                _titleText.TextWrapping = TextWrapping.NoWrap;
                _titleText.TextTrimming = TextTrimming.CharacterEllipsis;
                Canvas.SetLeft(_titleText, HeaderHorizontalMargin);
                Canvas.SetTop(_titleText, TitleTop);
                panelCanvas.Children.Add(_titleText);

                _subtitleText = CreateText(string.Empty, SubtitleFontSize, FontWeights.Bold, _owner.LogoWhite[2], TextAlignment.Center);
                _subtitleText.Width = PanelWidth - 2.0 * HeaderHorizontalMargin;
                _subtitleText.Height = SubtitleHeight;
                _subtitleText.TextWrapping = TextWrapping.NoWrap;
                _subtitleText.TextTrimming = TextTrimming.CharacterEllipsis;
                Canvas.SetLeft(_subtitleText, HeaderHorizontalMargin);
                Canvas.SetTop(_subtitleText, SubtitleTop);
                panelCanvas.Children.Add(_subtitleText);

                _resultText = CreateText(string.Empty, ResultFontSize, FontWeights.SemiBold, _owner.LogoWhite[2], TextAlignment.Center);
                _resultText.Width = PanelWidth;
                Canvas.SetLeft(_resultText, 0.0);
                Canvas.SetTop(_resultText, ResultTop);
                panelCanvas.Children.Add(_resultText);

                for (int i = 0; i < _participants.Count; ++i)
                {
                    AddParticipantRow(panelCanvas, _participants[i], i);
                }

                _buttonLayer = new Canvas()
                {
                    Width = PanelWidth,
                    Height = PanelHeight,
                    Background = Brushes.Transparent
                };
                panelCanvas.Children.Add(_buttonLayer);
                AddActiveAuctionButtons();

                surface.Children.Add(panel);
            }

            private void AddParticipantRow(Canvas panelCanvas, byte playerId, int rowIndex)
            {
                double rowTop = ParticipantTop + rowIndex * (ParticipantRowHeight + ParticipantRowGap);

                Rectangle outline = new()
                {
                    Width = ParticipantOutlineWidth,
                    Height = ParticipantOutlineHeight,
                    RadiusX = ParticipantOutlineRadius,
                    RadiusY = ParticipantOutlineRadius,
                    Stroke = _owner.LogoWhite[2],
                    StrokeThickness = ParticipantOutlineThickness,
                    Fill = Brushes.Transparent,
                    Visibility = Visibility.Collapsed,
                    IsHitTestVisible = false
                };
                Canvas.SetLeft(outline, ParticipantOutlineLeft);
                Canvas.SetTop(outline, rowTop + (ParticipantRowHeight - ParticipantOutlineHeight) / 2.0);
                panelCanvas.Children.Add(outline);

                TextBlock bidText = CreateText("$0", ParticipantBidFontSize, FontWeights.Normal, _owner.LogoWhite[2], TextAlignment.Right);
                bidText.TextDecorations = TextDecorations.Underline;
                bidText.Width = ParticipantBidWidth;
                Canvas.SetLeft(bidText, ParticipantBidLeft);
                Canvas.SetTop(bidText, rowTop + ParticipantBidTextTopOffset);
                panelCanvas.Children.Add(bidText);

                Ellipse dot = new()
                {
                    Width = ParticipantDotSize,
                    Height = ParticipantDotSize,
                    Fill = playerId < _owner.PlayerColors.Length ? _owner.PlayerColors[playerId][1] : _owner.StreetLeaveGray[1],
                    Stroke = _owner.LogoWhite[2],
                    StrokeThickness = 0.0,
                    IsHitTestVisible = false
                };
                Canvas.SetLeft(dot, ParticipantDotLeft);
                Canvas.SetTop(dot, rowTop + (ParticipantRowHeight - ParticipantDotSize) / 2.0);
                panelCanvas.Children.Add(dot);

                TextBlock nameText = CreateText(_owner.GetPlayerName(playerId), ParticipantNameFontSize, FontWeights.Normal, _owner.LogoWhite[2], TextAlignment.Left);
                nameText.TextDecorations = TextDecorations.Underline;
                nameText.Width = ParticipantNameWidth;
                nameText.TextWrapping = TextWrapping.NoWrap;
                nameText.TextTrimming = TextTrimming.CharacterEllipsis;
                Canvas.SetLeft(nameText, ParticipantNameLeft);
                Canvas.SetTop(nameText, rowTop + ParticipantNameTextTopOffset);
                panelCanvas.Children.Add(nameText);

                TextBlock capitalText = CreateText("$0", ParticipantCapitalFontSize, FontWeights.Normal, _owner.LogoWhite[2], TextAlignment.Right);
                capitalText.Width = ParticipantCapitalWidth;
                Canvas.SetLeft(capitalText, ParticipantCapitalLeft);
                Canvas.SetTop(capitalText, rowTop + ParticipantCapitalTextTopOffset);
                panelCanvas.Children.Add(capitalText);

                Rectangle strikeLine = new()
                {
                    Width = PanelWidth - 90.0,
                    Height = FoldStrikeThickness,
                    Fill = _owner.LogoWhite[2],
                    RadiusX = FoldStrikeThickness / 2.0,
                    RadiusY = FoldStrikeThickness / 2.0,
                    Visibility = Visibility.Collapsed,
                    IsHitTestVisible = false
                };
                Canvas.SetLeft(strikeLine, 45.0);
                Canvas.SetTop(strikeLine, rowTop + ParticipantRowHeight / 2.0 - FoldStrikeThickness / 2.0);
                panelCanvas.Children.Add(strikeLine);

                _participantRows.Add(new ParticipantRow
                {
                    PlayerId = playerId,
                    BidText = bidText,
                    NameText = nameText,
                    CapitalText = capitalText,
                    Outline = outline,
                    StrikeLine = strikeLine
                });
            }

            private void AddActiveAuctionButtons()
            {
                if (_buttonLayer == null)
                {
                    return;
                }

                ClearButtons();
                _buttonLayer.Children.Clear();

                if (!_allowParticipation)
                {
                    AddSpectatorAuctionButtons();
                    return;
                }

                _raiseOneButton = AddButton(_buttonLayer, "Raise $1", _owner.TradeGreen, FirstButtonRowLeft, FirstButtonRowTop, LargeButtonWidth, ButtonHeight, TryRaiseOne);
                _raiseTenButton = AddButton(_buttonLayer, "Raise $10", _owner.TradeGreen, FirstButtonRowLeft + LargeButtonWidth + ButtonGap, FirstButtonRowTop, LargeButtonWidth, ButtonHeight, TryRaiseTen);
                _raiseHundredButton = AddButton(_buttonLayer, "Raise $100", _owner.TradeGreen, FirstButtonRowLeft + 2.0 * (LargeButtonWidth + ButtonGap), FirstButtonRowTop, LargeButtonWidth, ButtonHeight, TryRaiseHundred);

                _customRaiseButton = AddButton(_buttonLayer, "Raise:", _owner.TradeGreen, SecondButtonRowLeft, SecondButtonRowTop, SmallButtonWidth, ButtonHeight, TryRaiseCustom);

                double secondGap = SecondButtonGap;
                double moneyBoxLeft = SecondButtonRowLeft + SmallButtonWidth + secondGap;
                double viewLeft = moneyBoxLeft + CustomMoneyBoxWidth + secondGap;
                double foldLeft = viewLeft + MediumButtonWidth + secondGap;

                _customMoneyBox = new TextBox
                {
                    Width = CustomMoneyBoxWidth,
                    Height = CustomMoneyBoxHeight,
                    Text = "$0",
                    FontFamily = new FontFamily("Segoe UI"),
                    FontSize = CustomMoneyFontSize,
                    FontWeight = FontWeights.Normal,
                    Foreground = _owner.BorderBlack,
                    Background = _owner.CardWhite[1],
                    BorderBrush = _owner.BorderBlack,
                    BorderThickness = new Thickness(2.0),
                    TextAlignment = TextAlignment.Center,
                    VerticalContentAlignment = VerticalAlignment.Center,
                    MaxLength = 7,
                    CaretBrush = _owner.BorderBlack
                };
                _customMoneyBox.PreviewTextInput += OnCustomMoneyPreviewTextInput;
                _customMoneyBox.PreviewKeyDown += OnCustomMoneyPreviewKeyDown;
                _customMoneyBox.TextChanged += OnCustomMoneyTextChanged;
                _customMoneyBox.GotKeyboardFocus += (_, _) => _owner.SetSelectedButton(null);
                Canvas.SetLeft(_customMoneyBox, moneyBoxLeft);
                Canvas.SetTop(_customMoneyBox, SecondButtonRowTop + (ButtonHeight - CustomMoneyBoxHeight) / 2.0);
                _buttonLayer.Children.Add(_customMoneyBox);

                _viewButton = AddButton(_buttonLayer, "View", _owner.StreetAuctionBlue, viewLeft, SecondButtonRowTop, MediumButtonWidth, ButtonHeight, ShowPropertyWorldView);
                _foldButton = AddButton(_buttonLayer, "Fold", _owner.TradeRejectRed, foldLeft, SecondButtonRowTop, MediumButtonWidth, ButtonHeight, FoldCurrentPlayer);
            }

            private void AddSpectatorAuctionButtons()
            {
                if (_buttonLayer == null)
                {
                    return;
                }

                _customMoneyBox = null;
                double left = (PanelWidth - MediumButtonWidth) / 2.0;
                _viewButton = AddButton(_buttonLayer, "View", _owner.StreetAuctionBlue, left, SecondButtonRowTop, MediumButtonWidth, ButtonHeight, ShowPropertyWorldView);
                SelectAuctionButton(_viewButton);
            }

            private GameButton AddButton(Canvas host, string text, Brush[] brushes, double left, double top, double width, double height, Func<bool> onClick)
            {
                Rectangle shape = new()
                {
                    Width = width,
                    Height = height,
                    RadiusX = ButtonRadius,
                    RadiusY = ButtonRadius,
                    Stroke = _owner.BorderBlack,
                    StrokeThickness = ButtonBorderThickness,
                    SnapsToDevicePixels = true
                };

                TextBlock label = new()
                {
                    FontFamily = new FontFamily("Segoe UI"),
                    FontWeight = FontWeights.Normal,
                    Foreground = _owner.BorderBlack,
                    IsHitTestVisible = false
                };
                GameVisualDrawingHelpers.FitTextToBox(
                    label,
                    text,
                    width,
                    height,
                    ButtonFontSize,
                    ButtonMinFontSize,
                    ButtonTextHorizontalPadding,
                    ButtonTextVerticalPadding);

                GameButton button = new(shape, brushes, [label]);
                button.Clicked += _ => onClick();
                _owner.RegisterUiSelectableButton(button);
                _buttons.Add(button);

                Canvas.SetLeft(button.Visual, left);
                Canvas.SetTop(button.Visual, top);
                host.Children.Add(button.Visual);
                return button;
            }

            private void AddTimer(Canvas surface)
            {
                FrameworkElement timerVisual = CreateTimerVisual();
                _timerVisual = timerVisual;
                Canvas.SetLeft(timerVisual, PanelLeft + TimerLeft);
                Canvas.SetTop(timerVisual, TimerTop);
                Panel.SetZIndex(timerVisual, 20);
                surface.Children.Add(timerVisual);
                UpdateTimerVisuals();
            }

            private FrameworkElement CreateTimerVisual()
            {
                Grid timer = new()
                {
                    Width = TimerSize,
                    Height = TimerSize,
                    ClipToBounds = false,
                    Background = Brushes.Transparent
                };

                Ellipse baseCircle = new()
                {
                    Width = TimerSize,
                    Height = TimerSize,
                    Fill = _owner.LogoWhite[2],
                    Stroke = _owner.BorderBlack,
                    StrokeThickness = TimerStrokeThickness,
                    IsHitTestVisible = false
                };
                timer.Children.Add(baseCircle);

                Path consumedWedge = new()
                {
                    Fill = _owner.AuctionTimerConsumed,
                    Stretch = Stretch.None,
                    IsHitTestVisible = false
                };
                timer.Children.Add(consumedWedge);
                _timerConsumedWedges.Add(consumedWedge);

                return timer;
            }

            private void BeginCurrentTurn()
            {
                if (_auctionEnded)
                {
                    return;
                }

                if (_participants.Count == 0)
                {
                    EndAuction(null, settle: false);
                    return;
                }

                byte currentPlayer = _participants[_currentIndex];
                if (_foldedPlayers.Contains(currentPlayer))
                {
                    AdvanceToNextBidder();
                    return;
                }

                _turnElapsedSeconds = 0.0;
                _timer.Start();
                RefreshAll();
                SelectPreferredButton();
            }

            private bool TryRaiseOne()
            {
                return TryRaiseBy(1);
            }

            private bool TryRaiseTen()
            {
                return TryRaiseBy(10);
            }

            private bool TryRaiseHundred()
            {
                return TryRaiseBy(100);
            }

            private bool TryRaiseCustom()
            {
                return TryRaiseBy(GetCustomRaiseAmount());
            }

            internal bool TryApplyMultiplayerAction(MultiplayerAuctionActionPayload action)
            {
                if (_disposed
                    || action.Dimension != _board.Dimension
                    || action.Month != _board.Month
                    || action.SpaceIndex != _spaceIndex
                    || action.HostPlayerId != _hostPlayerId)
                {
                    return false;
                }

                return action.Action switch
                {
                    "Raise" => TryRaiseBy(action.Amount, action.ActorPlayerId, requireLocalControl: false, broadcastAction: false),
                    "Fold" => FoldCurrentPlayer(action.ActorPlayerId, requireLocalControl: false, broadcastAction: false),
                    _ => false
                };
            }

            private bool TryRaiseBy(int amount)
            {
                if (!_allowParticipation || _participants.Count == 0)
                {
                    return false;
                }

                return TryRaiseBy(amount, _participants[_currentIndex], requireLocalControl: true, broadcastAction: true);
            }

            private bool TryRaiseBy(int amount, byte actorPlayerId, bool requireLocalControl, bool broadcastAction)
            {
                if (_auctionEnded || amount <= 0 || _participants.Count == 0)
                {
                    return false;
                }

                byte currentPlayer = _participants[_currentIndex];
                if (actorPlayerId != currentPlayer || (requireLocalControl && !_owner.CanControlPlayer(currentPlayer)))
                {
                    return false;
                }

                int newBid = _currentBid + amount;
                if (currentPlayer >= _board.Money.Length || newBid > _board.Money[currentPlayer])
                {
                    return false;
                }

                if (broadcastAction)
                {
                    BroadcastAuctionAction("Raise", currentPlayer, amount);
                }

                _currentBid = newBid;
                _currentWinner = currentPlayer;
                if (currentPlayer < _bids.Length)
                {
                    _bids[currentPlayer] = newBid;
                }

                ClearCustomMoneyFocus();
                AdvanceToNextBidder();
                return true;
            }

            private bool FoldCurrentPlayer()
            {
                if (!_allowParticipation || _participants.Count == 0)
                {
                    return false;
                }

                return FoldCurrentPlayer(_participants[_currentIndex], requireLocalControl: true, broadcastAction: true);
            }

            private bool FoldCurrentPlayer(byte actorPlayerId, bool requireLocalControl, bool broadcastAction)
            {
                if (_auctionEnded || _participants.Count == 0)
                {
                    return false;
                }

                byte currentPlayer = _participants[_currentIndex];
                if (actorPlayerId != currentPlayer || (requireLocalControl && !_owner.CanControlPlayer(currentPlayer)))
                {
                    return false;
                }

                if (broadcastAction)
                {
                    BroadcastAuctionAction("Fold", currentPlayer, 0);
                }

                _foldedPlayers.Add(currentPlayer);
                ClearCustomMoneyFocus();
                AdvanceToNextBidder();
                return true;
            }

            private void BroadcastAuctionAction(string action, byte actorPlayerId, int amount)
            {
                if (!_broadcastMultiplayerActions)
                {
                    return;
                }

                _owner.RequestMultiplayerCommand(
                    MultiplayerCommandTypes.AuctionAction,
                    new MultiplayerAuctionActionPayload(
                        _board.Dimension,
                        _board.Month,
                        _spaceIndex,
                        _hostPlayerId,
                        actorPlayerId,
                        action,
                        amount));
            }

            private void AdvanceToNextBidder()
            {
                if (_auctionEnded)
                {
                    return;
                }

                int activeCount = CountActiveParticipants();
                if (activeCount <= 0)
                {
                    EndAuction(null, settle: false);
                    return;
                }

                if (activeCount == 1)
                {
                    if (_currentWinner.HasValue && _currentBid > 0)
                    {
                        EndAuction(_currentWinner.Value, settle: true);
                        return;
                    }

                    byte? onlyActiveParticipant = GetOnlyActiveParticipant();
                    if (!onlyActiveParticipant.HasValue)
                    {
                        EndAuction(null, settle: false);
                        return;
                    }

                    int onlyActiveIndex = _participants.IndexOf(onlyActiveParticipant.Value);
                    if (onlyActiveIndex < 0)
                    {
                        EndAuction(null, settle: false);
                        return;
                    }

                    _currentIndex = onlyActiveIndex;
                    BeginCurrentTurn();
                    return;
                }

                for (int i = 0; i < _participants.Count; ++i)
                {
                    _currentIndex = (_currentIndex + 1) % _participants.Count;
                    byte candidate = _participants[_currentIndex];
                    if (_foldedPlayers.Contains(candidate))
                    {
                        continue;
                    }

                    if (_currentWinner.HasValue && candidate == _currentWinner.Value)
                    {
                        EndAuction(_currentWinner.Value, settle: true);
                        return;
                    }

                    BeginCurrentTurn();
                    return;
                }

                EndAuction(_currentWinner, settle: _currentWinner.HasValue);
            }

            private void EndAuction(byte? winnerPlayerId, bool settle)
            {
                if (_auctionEnded)
                {
                    return;
                }

                _auctionEnded = true;
                _timer.Stop();
                if (_timerVisual != null)
                {
                    _timerVisual.Visibility = Visibility.Collapsed;
                }

                RemoveFloatingTimer();
                _currentWinner = winnerPlayerId;

                if (settle && winnerPlayerId.HasValue)
                {
                    _settledSuccessfully = !_settleAuction || _resolveAuction(winnerPlayerId.Value, _currentBid);
                }

                RefreshAll();
                ShowEndedButtons();
                if (!_renderVisual)
                {
                    if (ReferenceEquals(_owner._activeAuctionOverlayPresenter, this))
                    {
                        _owner._activeAuctionOverlayPresenter = null;
                    }

                    Dispose();
                }
            }

            private void ShowEndedButtons()
            {
                if (_buttonLayer == null)
                {
                    return;
                }

                ClearButtons();
                _buttonLayer.Children.Clear();
                _customMoneyBox = null;

                double left = (PanelWidth - OkButtonWidth) / 2.0;
                _okButton = AddButton(_buttonLayer, "Ok", _owner.TradeGreen, left, SecondButtonRowTop, OkButtonWidth, ButtonHeight, () =>
                {
                    _overlay.Close(UiOverlayCloseReason.Programmatic);
                    return true;
                });
                _owner.SetSelectedButton(_okButton);
            }

            private bool ShowPropertyWorldView()
            {
                if (_auctionEnded || _isInWorldView)
                {
                    return false;
                }

                _hiddenOverlayRoot = _overlay.Parent as FrameworkElement;
                if (_hiddenOverlayRoot != null)
                {
                    _hiddenOverlayRoot.Visibility = Visibility.Hidden;
                    _hiddenOverlayRoot.IsHitTestVisible = false;
                }

                AddFloatingTimer();
                _isInWorldView = true;
                _owner.FocusPropertyFromHoldings(_board, _spaceIndex);
                _owner.ShowPropertyChoiceOverlay(
                    _board,
                    [_spaceIndex],
                    "View auction property",
                    selectedSpaceIndex =>
                    {
                        if (IsStreetCategory(_owner._state.Spaces[selectedSpaceIndex].Category))
                        {
                            _owner.ShowStreetCardOverlayInExistingOverlay(_overlay, _board, selectedSpaceIndex);
                        }
                        else
                        {
                            _owner.ShowSharedPropertyCardOverlayInExistingOverlay(_overlay, _board, selectedSpaceIndex);
                        }
                    },
                    RestoreAuctionView);
                return true;
            }

            private void RestoreAuctionView()
            {
                if (_disposed || _suppressWorldViewRestore)
                {
                    return;
                }

                _isInWorldView = false;
                RemoveFloatingTimer();
                if (_hiddenOverlayRoot != null)
                {
                    _hiddenOverlayRoot.Visibility = Visibility.Visible;
                    _hiddenOverlayRoot.IsHitTestVisible = true;
                    _hiddenOverlayRoot = null;
                }

                SelectPreferredButton();
            }

            private void CloseWorldViewIfActive()
            {
                if (!_isInWorldView)
                {
                    return;
                }

                _suppressWorldViewRestore = true;
                _owner.ClearWorldChoiceOverlay();
                _suppressWorldViewRestore = false;
                _isInWorldView = false;
                RemoveFloatingTimer();
                if (_hiddenOverlayRoot != null)
                {
                    _hiddenOverlayRoot.Visibility = Visibility.Visible;
                    _hiddenOverlayRoot.IsHitTestVisible = true;
                    _hiddenOverlayRoot = null;
                }
            }

            private void AddFloatingTimer()
            {
                RemoveFloatingTimer();
                if (_owner._mainWindow == null)
                {
                    return;
                }

                FrameworkElement timerVisual = CreateTimerVisual();
                timerVisual.HorizontalAlignment = HorizontalAlignment.Right;
                timerVisual.VerticalAlignment = VerticalAlignment.Bottom;
                timerVisual.Margin = new Thickness(0.0, 0.0, TimerMarginRight, TimerMarginBottom);
                Panel.SetZIndex(timerVisual, WorldChoiceOverlayLayout.TitleZIndex + 2);
                _owner._mainWindow.Overlay.Children.Add(timerVisual);
                _floatingTimerVisual = timerVisual;
                UpdateTimerVisuals();
            }

            private void RemoveFloatingTimer()
            {
                if (_floatingTimerVisual == null)
                {
                    return;
                }

                if (_floatingTimerVisual is Grid grid)
                {
                    foreach (UIElement child in grid.Children)
                    {
                        if (child is Path path)
                        {
                            _timerConsumedWedges.Remove(path);
                        }
                    }
                }

                _owner._mainWindow?.Overlay.Children.Remove(_floatingTimerVisual);
                _floatingTimerVisual = null;
            }

            private void OnTimerTick(object? sender, EventArgs e)
            {
                if (_auctionEnded)
                {
                    _timer.Stop();
                    return;
                }

                _turnElapsedSeconds += _timer.Interval.TotalSeconds;
                UpdateTimerVisuals();
                Changed?.Invoke(this);
                if (!_allowParticipation)
                {
                    return;
                }
                if (_turnElapsedSeconds >= _turnDurationSeconds)
                {
                    _owner._activeCardDisplayOverlaySurface?.Close(UiOverlayCloseReason.Programmatic);
                    CloseWorldViewIfActive();
                    FoldCurrentPlayer();
                }
            }

            private void RefreshAll()
            {
                if (_titleText != null)
                {
                    _titleText.Text = $"Auction by {_owner.GetPlayerName(_hostPlayerId)}";
                    _titleText.FontSize = TitleFontSize;
                    _titleText.Width = PanelWidth - 2.0 * HeaderHorizontalMargin;
                    _titleText.Height = TitleHeight;
                    _titleText.TextWrapping = TextWrapping.NoWrap;
                    _titleText.TextTrimming = TextTrimming.CharacterEllipsis;
                    Canvas.SetLeft(_titleText, HeaderHorizontalMargin);
                    Canvas.SetTop(_titleText, TitleTop);
                }

                if (_subtitleText != null)
                {
                    _subtitleText.Text = $"Timeline {_board.Dimension + 1}";
                    _subtitleText.FontSize = SubtitleFontSize;
                    _subtitleText.Width = PanelWidth - 2.0 * HeaderHorizontalMargin;
                    _subtitleText.Height = SubtitleHeight;
                    _subtitleText.TextWrapping = TextWrapping.NoWrap;
                    _subtitleText.TextTrimming = TextTrimming.CharacterEllipsis;
                    Canvas.SetLeft(_subtitleText, HeaderHorizontalMargin);
                    Canvas.SetTop(_subtitleText, SubtitleTop);
                }

                if (_resultText != null)
                {
                    _resultText.Text = CreateResultText();
                    _resultText.Visibility = string.IsNullOrWhiteSpace(_resultText.Text) ? Visibility.Collapsed : Visibility.Visible;
                }

                if (!_auctionEnded && _owner.IsMultiplayerEnabled && _allowParticipation && !_allowUserClose)
                {
                    byte localPlayerId = _owner.GetViewPlayerId();
                    _overlay.AllowUserClose = _foldedPlayers.Contains(localPlayerId);
                }

                foreach (ParticipantRow row in _participantRows)
                {
                    int bid = row.PlayerId < _bids.Length ? _bids[row.PlayerId] : 0;
                    row.BidText.Text = FormatMoney(bid);
                    row.CapitalText.Text = row.PlayerId < _board.Money.Length ? FormatMoney(_board.Money[row.PlayerId]) : "$0";
                    bool folded = _foldedPlayers.Contains(row.PlayerId);
                    row.StrikeLine.Visibility = folded ? Visibility.Visible : Visibility.Collapsed;
                    row.Outline.Visibility = !_auctionEnded && _participants.Count > 0 && row.PlayerId == _participants[_currentIndex]
                        ? Visibility.Visible
                        : Visibility.Collapsed;
                    row.NameText.Opacity = folded ? 0.55 : 1.0;
                    row.BidText.Opacity = folded ? 0.55 : 1.0;
                    row.CapitalText.Opacity = folded ? 0.55 : 1.0;
                }

                RefreshButtonStates();
                UpdateTimerVisuals();
                Changed?.Invoke(this);
            }

            private void RefreshButtonStates()
            {
                if (_auctionEnded)
                {
                    return;
                }

                if (!_allowParticipation)
                {
                    return;
                }

                bool canRaiseOne = CanRaiseBy(1);
                bool canRaiseTen = CanRaiseBy(10);
                bool canRaiseHundred = CanRaiseBy(100);
                bool canRaiseCustom = CanRaiseBy(GetCustomRaiseAmount());

                if (_raiseOneButton != null)
                {
                    _raiseOneButton.IsDeactivated = !canRaiseOne;
                }

                if (_raiseTenButton != null)
                {
                    _raiseTenButton.IsDeactivated = !canRaiseTen;
                }

                if (_raiseHundredButton != null)
                {
                    _raiseHundredButton.IsDeactivated = !canRaiseHundred;
                }

                if (_customRaiseButton != null)
                {
                    _customRaiseButton.IsDeactivated = !canRaiseCustom;
                }

                if (_foldButton != null && _participants.Count > 0)
                {
                    _foldButton.IsDeactivated = !_owner.CanControlPlayer(_participants[_currentIndex]);
                }
            }

            private bool CanRaiseBy(int amount)
            {
                if (!_allowParticipation || _auctionEnded || amount <= 0 || _participants.Count == 0)
                {
                    return false;
                }

                byte currentPlayer = _participants[_currentIndex];
                int newBid = _currentBid + amount;
                return _owner.CanControlPlayer(currentPlayer)
                    && currentPlayer < _board.Money.Length
                    && newBid <= _board.Money[currentPlayer];
            }

            private string CreateResultText()
            {
                if (!_auctionEnded)
                {
                    return string.Empty;
                }

                if (!_currentWinner.HasValue)
                {
                    return "No winner. The property remains unowned.";
                }

                string winnerName = _owner.GetPlayerName(_currentWinner.Value);
                int hostPayment = _getHostPayment(_currentBid);
                string result = _settledSuccessfully
                    ? $"{winnerName} wins for {FormatMoney(_currentBid)}. Host payment: {FormatMoney(hostPayment)}."
                    : $"{winnerName} would win for {FormatMoney(_currentBid)}, but the auction could not be settled.";
                return result;
            }

            private int CountActiveParticipants()
            {
                int count = 0;
                foreach (byte playerId in _participants)
                {
                    if (!_foldedPlayers.Contains(playerId))
                    {
                        ++count;
                    }
                }

                return count;
            }

            private byte? GetOnlyActiveParticipant()
            {
                foreach (byte playerId in _participants)
                {
                    if (!_foldedPlayers.Contains(playerId))
                    {
                        return playerId;
                    }
                }

                return null;
            }

            private int GetCustomRaiseAmount()
            {
                if (_customMoneyBox == null)
                {
                    return 0;
                }

                string digits = ExtractDigits(_customMoneyBox.Text);
                return int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out int value)
                    ? Math.Clamp(value, 0, 99999)
                    : 0;
            }

            private void OnCustomMoneyPreviewTextInput(object sender, TextCompositionEventArgs e)
            {
                foreach (char c in e.Text)
                {
                    if (!char.IsDigit(c))
                    {
                        e.Handled = true;
                        return;
                    }
                }
            }

            private void OnCustomMoneyTextChanged(object sender, TextChangedEventArgs e)
            {
                if (_customMoneyBox == null)
                {
                    return;
                }

                string digits = ExtractDigits(_customMoneyBox.Text);
                if (digits.Length == 0)
                {
                    digits = "0";
                }

                if (digits.Length > 5)
                {
                    digits = digits[..5];
                }

                string formatted = $"${int.Parse(digits, CultureInfo.InvariantCulture)}";
                if (_customMoneyBox.Text != formatted)
                {
                    _customMoneyBox.Text = formatted;
                    _customMoneyBox.CaretIndex = _customMoneyBox.Text.Length;
                }

                RefreshButtonStates();
            }

            private void OnCustomMoneyPreviewKeyDown(object sender, KeyEventArgs e)
            {
                if (e.Key is Key.W or Key.A)
                {
                    e.Handled = MoveAuctionControlSelection(-1);
                    return;
                }

                if (e.Key is Key.S or Key.D)
                {
                    e.Handled = MoveAuctionControlSelection(1);
                    return;
                }

                if (e.Key is Key.Return or Key.Enter)
                {
                    TryRaiseCustom();
                    e.Handled = true;
                }
            }

            private void OnRootPreviewMouseDown(object sender, MouseButtonEventArgs e)
            {
                if (_customMoneyBox?.IsKeyboardFocusWithin != true)
                {
                    return;
                }

                if (IsDescendantOf(e.OriginalSource as DependencyObject, _customMoneyBox))
                {
                    return;
                }

                ClearCustomMoneyFocus();
                if (ReferenceEquals(_owner.SelectedButton, _customRaiseButton))
                {
                    _owner.SetSelectedButton(null);
                }
            }

            private bool MoveAuctionControlSelection(int direction)
            {
                int controlCount = GetAuctionControlCount();
                if (controlCount == 0)
                {
                    return false;
                }

                int startIndex = GetSelectedAuctionControlIndex();
                int index = startIndex;
                for (int i = 0; i < controlCount; ++i)
                {
                    index = (index + direction + controlCount) % controlCount;
                    if (TrySelectAuctionControl(index))
                    {
                        return true;
                    }
                }

                return SelectPreferredButton();
            }

            private int GetAuctionControlCount()
            {
                if (_auctionEnded)
                {
                    return 1;
                }

                return _allowParticipation ? 7 : 1;
            }

            private int GetSelectedAuctionControlIndex()
            {
                if (_auctionEnded)
                {
                    return ReferenceEquals(_owner.SelectedButton, _okButton) ? 0 : -1;
                }

                if (!_allowParticipation)
                {
                    return ReferenceEquals(_owner.SelectedButton, _viewButton) ? 0 : -1;
                }

                if (_customMoneyBox?.IsKeyboardFocusWithin == true)
                {
                    return 4;
                }

                GameButton? selected = _owner.SelectedButton;
                if (ReferenceEquals(selected, _raiseOneButton))
                {
                    return 0;
                }

                if (ReferenceEquals(selected, _raiseTenButton))
                {
                    return 1;
                }

                if (ReferenceEquals(selected, _raiseHundredButton))
                {
                    return 2;
                }

                if (ReferenceEquals(selected, _customRaiseButton))
                {
                    return 3;
                }

                if (ReferenceEquals(selected, _viewButton))
                {
                    return 5;
                }

                return ReferenceEquals(selected, _foldButton) ? 6 : -1;
            }

            private bool TrySelectAuctionControl(int index)
            {
                if (_auctionEnded)
                {
                    return index == 0 && SelectAuctionButton(_okButton);
                }

                if (!_allowParticipation)
                {
                    return index == 0 && SelectAuctionButton(_viewButton);
                }

                return index switch
                {
                    0 => SelectAuctionButton(_raiseOneButton),
                    1 => SelectAuctionButton(_raiseTenButton),
                    2 => SelectAuctionButton(_raiseHundredButton),
                    3 => SelectAuctionButton(_customRaiseButton),
                    4 => SelectCustomMoneyBox(),
                    5 => SelectAuctionButton(_viewButton),
                    6 => SelectAuctionButton(_foldButton),
                    _ => false
                };
            }

            private bool SelectAuctionButton(GameButton? button)
            {
                if (button == null || button.IsDeactivated)
                {
                    return false;
                }

                ClearCustomMoneyFocus();
                _owner.SetSelectedButton(button);
                return true;
            }

            private bool SelectCustomMoneyBox()
            {
                if (_auctionEnded || _customMoneyBox == null)
                {
                    return false;
                }

                _owner.SetSelectedButton(null);
                Keyboard.Focus(_customMoneyBox);
                _customMoneyBox.SelectAll();
                return true;
            }

            private bool SelectPreferredButton()
            {
                if (_auctionEnded && _okButton != null)
                {
                    return SelectAuctionButton(_okButton);
                }

                if (!_allowParticipation)
                {
                    return SelectAuctionButton(_viewButton);
                }

                foreach (int index in new[] { 0, 1, 2, 3, 6, 5 })
                {
                    if (TrySelectAuctionControl(index))
                    {
                        return true;
                    }
                }

                return false;
            }

            private void ClearButtons()
            {
                foreach (GameButton button in _buttons)
                {
                    _owner.UnregisterSelectableButton(button);
                    button.Dispose();
                }

                _buttons.Clear();
                _raiseOneButton = null;
                _raiseTenButton = null;
                _raiseHundredButton = null;
                _customRaiseButton = null;
                _viewButton = null;
                _foldButton = null;
                _okButton = null;
            }

            private void UpdateTimerVisuals()
            {
                double ratio = _auctionEnded ? 1.0 : Math.Clamp(_turnElapsedSeconds / _turnDurationSeconds, 0.0, 1.0);
                Geometry consumedGeometry = CreateTimerConsumedGeometry(ratio);
                foreach (Path path in _timerConsumedWedges)
                {
                    path.Data = consumedGeometry;
                }

            }

            private static Geometry CreateTimerConsumedGeometry(double ratio)
            {
                if (ratio <= 0.0)
                {
                    return Geometry.Empty;
                }

                Point center = new(TimerSize / 2.0, TimerSize / 2.0);
                double radius = TimerSize / 2.0 - TimerStrokeThickness / 2.0;
                if (ratio >= 1.0)
                {
                    return new EllipseGeometry(center, radius, radius);
                }

                double startAngle = -90.0;
                double endAngle = startAngle + ratio * 360.0;
                Point startPoint = PointOnCircle(center, radius, startAngle);
                Point endPoint = PointOnCircle(center, radius, endAngle);

                PathFigure figure = new()
                {
                    StartPoint = center,
                    IsClosed = true
                };
                figure.Segments.Add(new LineSegment(startPoint, true));
                figure.Segments.Add(new ArcSegment(
                    endPoint,
                    new Size(radius, radius),
                    0.0,
                    ratio > 0.5,
                    SweepDirection.Clockwise,
                    true));
                figure.Segments.Add(new LineSegment(center, true));

                PathGeometry geometry = new();
                geometry.Figures.Add(figure);
                return geometry;
            }

            private static Point PointOnCircle(Point center, double radius, double angleDegrees)
            {
                double radians = angleDegrees * Math.PI / 180.0;
                return new Point(
                    center.X + radius * Math.Cos(radians),
                    center.Y + radius * Math.Sin(radians));
            }

            private static TextBlock CreateText(string text, double fontSize, FontWeight fontWeight, Brush foreground, TextAlignment alignment)
            {
                return new TextBlock
                {
                    Text = text,
                    FontFamily = new FontFamily("Segoe UI"),
                    FontSize = fontSize,
                    FontWeight = fontWeight,
                    Foreground = foreground,
                    TextAlignment = alignment,
                    TextWrapping = TextWrapping.NoWrap,
                    IsHitTestVisible = false
                };
            }

            private static string ExtractDigits(string text)
            {
                Span<char> buffer = stackalloc char[text.Length];
                int count = 0;
                foreach (char c in text)
                {
                    if (char.IsDigit(c))
                    {
                        buffer[count++] = c;
                    }
                }

                return new string(buffer[..count]);
            }

            private void ClearCustomMoneyFocus()
            {
                if (_customMoneyBox?.IsKeyboardFocusWithin == true)
                {
                    Keyboard.Focus(_root);
                }
            }

            private static bool IsDescendantOf(DependencyObject? source, DependencyObject target)
            {
                while (source != null)
                {
                    if (ReferenceEquals(source, target))
                    {
                        return true;
                    }

                    source = VisualTreeHelper.GetParent(source);
                }

                return false;
            }
        }
    }
}
