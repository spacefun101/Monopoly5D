using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using static Monopoly5D.DiceRollOverlayLayout;

namespace Monopoly5D
{
    internal sealed partial class GameVisuals
    {
        private const bool AnimateDiceRollByDefault = true;

        private DiceRollOverlayPresenter? _activeDiceRollOverlayPresenter;

        public UiOverlay ShowDiceRollOverlay(
            Token token,
            Board board,
            byte playerId,
            int diceCount,
            Func<int, List<Func<int, int>>, (int total, int[] dice)>? rollDice = null,
            Action<int, int[]>? onCloseAfterRoll = null,
            Action<int, int[]>? onRollCompleted = null,
            Func<Token, bool>? bailToken = null,
            int bailAmount = 0,
            bool allowUserClose = true,
            bool animateRoll = AnimateDiceRollByDefault,
            Action<IReadOnlyList<Card>>? onRollCompletedCards = null)
        {
            DiceRollOverlayPresenter presenter = new(this, token, board, playerId, diceCount, rollDice, onRollCompleted, onRollCompletedCards, bailToken, bailAmount, animateRoll);
            _activeDiceRollOverlayPresenter = presenter;

            UiOverlay overlay = ShowUiOverlay(reason =>
            {
                if (ReferenceEquals(_activeDiceRollOverlayPresenter, presenter))
                {
                    _activeDiceRollOverlayPresenter = null;
                }

                if (presenter.TryGetCompletedRoll(out int completedRollTotal, out int[] completedRollDice))
                {
                    onCloseAfterRoll?.Invoke(completedRollTotal, completedRollDice);
                }

                presenter.Dispose();
            }, allowUserClose);

            presenter.Attach(overlay);
            return overlay;
        }

        public bool TryHandleActiveUiOverlayEnterKey()
        {
            return _activeAuctionOverlayPresenter?.HandleEnterKey() == true
                || _activeDiceRollOverlayPresenter?.HandleEnterKey() == true
                || _activeTravelCarryOverlayPresenter?.HandleEnterKey() == true
                || _activeTradeProposalSetupKeyboard?.HandleEnterKey() == true
                || TryHandleActiveInformationOverlayEnterKey();
        }

        public bool TryHandleActiveUiOverlayEscapeKey()
        {
            return _activeAuctionOverlayPresenter?.HandleEscapeKey() == true
                || _activeDiceRollOverlayPresenter?.HandleEscapeKey() == true
                || _activeTravelCarryOverlayPresenter?.HandleEscapeKey() == true
                || _activeTradeProposalSetupKeyboard?.HandleEscapeKey() == true;
        }

        private sealed class DiceRollOverlayPresenter : IDisposable
        {
            private sealed class DieAnimationState
            {
                public int FinalFace { get; init; }
                public double DurationMs { get; init; }
                public double ElapsedMs { get; set; }
                public double NextChangeMs { get; set; }
                public bool IsSettled { get; set; }
            }

            private static readonly Brush[] RollButtonBrushes = GameVisualTheme.CreateFrozenShadeSet(Color.FromRgb(255, 149, 22));
            private static readonly FontFamily RollButtonFontFamily = new("Segoe UI");
            private static readonly FontFamily BailButtonFontFamily = new("Segoe UI");
            private static readonly FontFamily StatusFontFamily = new("Segoe UI");

            private readonly GameVisuals _owner;
            private readonly Brush _diceBarBrush;
            private readonly Brush _statusBoxBackground;
            private readonly Token _token;
            private readonly Board _board;
            private readonly byte _playerId;
            private readonly Func<int, List<Func<int, int>>, (int total, int[] dice)>? _rollDice;
            private readonly Action<int, int[]>? _onRollCompleted;
            private readonly Action<IReadOnlyList<Card>>? _onRollCompletedCards;
            private readonly Func<Token, bool>? _bailToken;
            private readonly int _bailAmount;
            private readonly bool _animateRoll;
            private readonly List<int> _diceFaces = [];
            private readonly List<DieAnimationState> _dieAnimations = [];
            private readonly List<Card> _playedRollCards = [];
            private readonly List<GameButton> _playedCardButtons = [];

            private UiOverlay? _overlay;
            private Grid? _root;
            private StackPanel? _dicePanel;
            private Canvas? _playedCardsArea;
            private Canvas? _cardRailCanvas;
            private CardRailPresenter? _cardRailPresenter;
            private CardDisplayOverlaySurface? _activeCardOverlay;
            private GameButton? _rollButton;
            private Canvas? _rerollChoiceHost;
            private GameButton? _rerollButton;
            private GameButton? _acceptRollButton;
            private GameButton? _bailButton;
            private FrameworkElement? _doublesStatusVisual;
            private FrameworkElement? _jailStatusVisual;
            private Rectangle? _inputBlocker;
            private DispatcherTimer? _animationTimer;
            private bool _hasCompletedRoll;
            private bool _isAnimating;
            private bool _closeOnAnyClick;
            private bool _suppressCloseUntilMouseUp;
            private bool _rerollAvailable;
            private bool _rerollUsed;
            private int _diceCount;
            private int[]? _completedRollDice;
            private int _completedRollTotal;
            private bool _disposed;

            private Brush BorderBlack => _owner.BorderBlack;
            private Brush[] LogoWhite => _owner.LogoWhite;
            private Brush[] JailFrameOrange => _owner.JailFrameOrange;
            private double UiScale => _owner.GetFitAwareOverlayUIScale(_overlay, DesignWidth, DesignHeight);
            private double DiceAnimationSpeed => Math.Clamp(_owner._appSettings.DiceRollAnimationSpeedMultiplier, 0.25, 3.0);

            public DiceRollOverlayPresenter(
                GameVisuals owner,
                Token token,
                Board board,
                byte playerId,
                int diceCount,
                Func<int, List<Func<int, int>>, (int total, int[] dice)>? rollDice,
                Action<int, int[]>? onRollCompleted,
                Action<IReadOnlyList<Card>>? onRollCompletedCards,
                Func<Token, bool>? bailToken,
                int bailAmount,
            bool animateRoll)
            {
                _owner = owner;
                _diceBarBrush = CreateDiceBarBrush(owner.UsesLightBackgrounds);
                _statusBoxBackground = CreateStatusBoxBackground(owner.UsesLightBackgrounds);
                _token = token;
                _board = board;
                _playerId = playerId;
                _diceCount = Math.Max(1, diceCount);
                _rollDice = rollDice;
                _onRollCompleted = onRollCompleted;
                _onRollCompletedCards = onRollCompletedCards;
                _bailToken = bailToken;
                _bailAmount = bailAmount;
                _animateRoll = animateRoll;

                for (int i = 0; i < _diceCount; ++i)
                {
                    _diceFaces.Add(3);
                }
            }

            public void Attach(UiOverlay overlay)
            {
                if (_disposed)
                {
                    return;
                }

                _overlay = overlay;

                Grid root = new()
                {
                    Background = Brushes.Transparent,
                    ClipToBounds = false
                };
                root.PreviewMouseDown += HandleRootPreviewMouseDown;
                root.PreviewMouseUp += HandleRootPreviewMouseUp;

                Border diceBar = new()
                {
                    Height = Scale(TopBarHeight),
                    Background = _diceBarBrush,
                    CornerRadius = new CornerRadius(0.0),
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    VerticalAlignment = VerticalAlignment.Top,
                    Margin = new Thickness(0.0, Scale(TopBarTop), 0.0, 0.0)
                };

                StackPanel dicePanel = new()
                {
                    Orientation = Orientation.Vertical,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                diceBar.Child = dicePanel;

                GameButton rollButton = CreateRollButton();
                rollButton.Clicked += _ => StartRollSequence();
                _owner.RegisterUiSelectableButton(rollButton);
                FrameworkElement rollButtonVisual = rollButton.Visual;
                rollButtonVisual.HorizontalAlignment = HorizontalAlignment.Center;
                rollButtonVisual.VerticalAlignment = VerticalAlignment.Top;
                rollButtonVisual.Margin = new Thickness(0.0, Scale(RollButtonTop), 0.0, 0.0);

                GameButton? bailButton = CreateBailButtonIfNeeded();

                Canvas playedCardsArea = new()
                {
                    Width = Scale(PlayedCardsWidth),
                    Height = Scale(PlayedCardsHeight),
                    Background = Brushes.Transparent,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Top,
                    Margin = new Thickness(0.0, Scale(PlayedCardsTop), 0.0, 0.0),
                    ClipToBounds = false
                };

                Canvas cardRailCanvas = new()
                {
                    Height = Scale(CardRailHeight),
                    Background = Brushes.Transparent,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Bottom,
                    Margin = new Thickness(0.0, 0.0, 0.0, Scale(CardRailBottom)),
                    ClipToBounds = false
                };

                Rectangle inputBlocker = new()
                {
                    Fill = Brushes.Transparent,
                    Visibility = Visibility.Collapsed,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    VerticalAlignment = VerticalAlignment.Stretch
                };
                Panel.SetZIndex(inputBlocker, 100);

                root.Children.Add(diceBar);
                root.Children.Add(rollButtonVisual);
                root.Children.Add(playedCardsArea);
                root.Children.Add(cardRailCanvas);
                root.Children.Add(inputBlocker);

                overlay.Children.Add(root);
                overlay.SizeChanged += HandleOverlaySizeChanged;

                _root = root;
                _dicePanel = dicePanel;
                _cardRailCanvas = cardRailCanvas;
                _playedCardsArea = playedCardsArea;
                _cardRailPresenter = new CardRailPresenter(
                    _owner,
                    cardRailCanvas,
                    CreateScaledCardRailStyle(),
                    registerUiButtons: false,
                    cardClicked: ShowCardOverlayForRollRail);
                _rollButton = rollButton;
                _bailButton = bailButton;
                _inputBlocker = inputBlocker;
                RefreshTokenStatusVisuals();

                UpdateRootSize();
                UpdateDiceLayout();
                UpdateCardRailWidth();
                RebuildCardRail();
                _owner.SetSelectedButton(rollButton);
            }

            public bool HandleEnterKey()
            {
                if (_disposed)
                {
                    return false;
                }

                if (TryCloseActiveCardOverlay())
                {
                    return true;
                }

                if (_isAnimating)
                {
                    SkipAnimationToEnd();
                    return true;
                }

                if (_hasCompletedRoll)
                {
                    if (_rerollAvailable && !_rerollUsed)
                    {
                        return _owner.BeginSelectedButtonKeyboardPress();
                    }

                    return _overlay?.Close(UiOverlayCloseReason.Programmatic) == true;
                }

                return _owner.BeginSelectedButtonKeyboardPress();
            }

            public bool HandleEscapeKey()
            {
                if (_disposed)
                {
                    return false;
                }

                if (TryCloseActiveCardOverlay())
                {
                    return true;
                }

                if (_isAnimating)
                {
                    SkipAnimationToEnd();
                    return true;
                }

                if (_hasCompletedRoll)
                {
                    return _overlay?.Close(UiOverlayCloseReason.Programmatic) == true;
                }

                return _owner.BeginSelectedButtonKeyboardPress();
            }

            public bool TryHandleSelectionKey(Key key, ModifierKeys modifiers)
            {
                if (_disposed || _activeCardOverlay != null || _isAnimating)
                {
                    return false;
                }

                int direction = key switch
                {
                    Key.A or Key.W => -1,
                    Key.D or Key.S => 1,
                    _ => 0
                };
                if (direction == 0)
                {
                    return false;
                }

                List<GameButton> buttons = GetKeyboardNavigationButtons();
                if (buttons.Count == 0)
                {
                    return false;
                }

                int step = modifiers.HasFlag(ModifierKeys.Shift) ? 5 : 1;
                int currentIndex = buttons.IndexOf(_owner.SelectedButton!);
                int nextIndex;
                if (currentIndex < 0)
                {
                    nextIndex = direction >= 0 ? 0 : buttons.Count - 1;
                }
                else
                {
                    nextIndex = currentIndex;
                    for (int i = 0; i < Math.Max(1, step); ++i)
                    {
                        nextIndex = WrapIndex(nextIndex + direction, buttons.Count);
                    }
                }

                GameButton target = buttons[nextIndex];
                _owner.SetSelectedButton(target);
                if (_cardRailPresenter?.TryGetCardIndex(target, out int cardIndex) == true)
                {
                    _cardRailPresenter.FrontCardIndex = cardIndex;
                    _cardRailPresenter.ApplyLayout();
                }

                return true;
            }

            public bool TryGetCompletedRoll(out int completedRollTotal, out int[] completedRollDice)
            {
                if (_completedRollDice == null)
                {
                    completedRollTotal = 0;
                    completedRollDice = [];
                    return false;
                }

                completedRollTotal = _completedRollTotal;
                completedRollDice = (int[])_completedRollDice.Clone();
                return true;
            }

            public void Dispose()
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
                _owner.ClearTokenRollPreview();

                StopAnimationTimer();

                _activeCardOverlay?.Close(UiOverlayCloseReason.Programmatic);
                _activeCardOverlay = null;

                if (_overlay != null)
                {
                    _overlay.SizeChanged -= HandleOverlaySizeChanged;
                }

                if (_root != null)
                {
                    _root.PreviewMouseDown -= HandleRootPreviewMouseDown;
                    _root.PreviewMouseUp -= HandleRootPreviewMouseUp;
                }

                _cardRailPresenter?.Dispose();
                _cardRailPresenter = null;
                _playedRollCards.Clear();
                ClearPlayedCardButtons();

                ClearDoublesStatusVisual();
                ClearJailStatusVisual();
                ClearRerollChoiceButtons(showRollButton: false);
                if (_rollButton != null)
                {
                    _owner.UnregisterSelectableButton(_rollButton);
                    _rollButton.Dispose();
                    _rollButton = null;
                }

                RemoveBailButton(refreshStatus: false);

                if (_root != null && _overlay != null)
                {
                    _overlay.Children.Remove(_root);
                }

                _inputBlocker = null;
                _root = null;
                _dicePanel = null;
                _playedCardsArea = null;
                _cardRailCanvas = null;
                _overlay = null;
            }

            private void HandleOverlaySizeChanged(object sender, SizeChangedEventArgs e)
            {
                UpdateRootSize();
                UpdateDiceLayout();
                UpdateCardRailWidth();
                _cardRailPresenter?.ApplyLayout();
            }

            private void HandleRootPreviewMouseDown(object sender, MouseButtonEventArgs e)
            {
                if (_suppressCloseUntilMouseUp)
                {
                    e.Handled = true;
                    return;
                }

                if (_isAnimating)
                {
                    _suppressCloseUntilMouseUp = true;
                    SkipAnimationToEnd();
                    e.Handled = true;
                    return;
                }

                if (!_closeOnAnyClick)
                {
                    return;
                }

                if (_overlay?.Close(UiOverlayCloseReason.Programmatic) == true)
                {
                    e.Handled = true;
                }
            }

            private void HandleRootPreviewMouseUp(object sender, MouseButtonEventArgs e)
            {
                if (!_suppressCloseUntilMouseUp)
                {
                    return;
                }

                _suppressCloseUntilMouseUp = false;
                e.Handled = true;
            }

            private void UpdateRootSize()
            {
                if (_overlay == null || _root == null)
                {
                    return;
                }

                _root.Width = Math.Max(0.0, _overlay.ActualWidth);
                _root.Height = Math.Max(0.0, _overlay.ActualHeight);
            }

            private void UpdateDiceLayout()
            {
                if (_dicePanel == null || _root == null)
                {
                    return;
                }

                _dicePanel.Children.Clear();

                double diceSize = Scale(DiceSize);
                double diceGap = Scale(DiceGap);
                double availableWidth = Math.Max(0.0, _root.Width - 2.0 * Scale(DiceBarSidePadding));
                double singleRowWidth = GetDiceRowWidth(_diceCount, diceSize, diceGap);

                if (_diceCount <= 0)
                {
                    return;
                }

                if (singleRowWidth <= availableWidth || _diceCount == 1)
                {
                    _dicePanel.Children.Add(CreateDiceRow(0, _diceCount, diceSize, diceGap, topMargin: 0.0));
                    return;
                }

                int topRowCount = (_diceCount + 1) / 2;
                int bottomRowCount = _diceCount / 2;
                double twoRowDieSize = CalculateTwoRowDieSize(topRowCount, availableWidth);

                _dicePanel.Children.Add(CreateDiceRow(0, topRowCount, twoRowDieSize, Scale(TwoRowDiceGap), topMargin: 0.0));
                if (bottomRowCount > 0)
                {
                    _dicePanel.Children.Add(CreateDiceRow(topRowCount, bottomRowCount, twoRowDieSize, Scale(TwoRowDiceGap), topMargin: Scale(DiceRowGap)));
                }
            }

            private double CalculateTwoRowDieSize(int topRowCount, double availableWidth)
            {
                double maxWidthLimitedSize = topRowCount <= 0
                    ? Scale(DiceSize)
                    : (availableWidth - Math.Max(0, topRowCount - 1) * Scale(TwoRowDiceGap)) / topRowCount;
                double maxHeightLimitedSize = (Scale(TopBarHeight) - Scale(DiceRowGap)) / 2.0;
                return Math.Max(Scale(24.0), Math.Min(Scale(DiceSize), Math.Min(maxWidthLimitedSize, maxHeightLimitedSize)));
            }

            private StackPanel CreateDiceRow(int startIndex, int diceCount, double dieSize, double gap, double topMargin)
            {
                StackPanel row = new()
                {
                    Orientation = Orientation.Horizontal,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0.0, topMargin, 0.0, 0.0)
                };

                for (int i = 0; i < diceCount; ++i)
                {
                    int faceIndex = startIndex + i;
                    int face = faceIndex >= 0 && faceIndex < _diceFaces.Count ? _diceFaces[faceIndex] : 3;
                    Rectangle die = new()
                    {
                        Width = dieSize,
                        Height = dieSize,
                        Fill = GameVisualDrawingHelpers.CreateDieBrush(face, dieSize, dieSize),
                        Margin = new Thickness(gap / 2.0, 0.0, gap / 2.0, 0.0),
                        IsHitTestVisible = false
                    };
                    row.Children.Add(die);
                }

                return row;
            }

            private static double GetDiceRowWidth(int diceCount, double dieSize, double gap)
            {
                if (diceCount <= 0)
                {
                    return 0.0;
                }

                return diceCount * dieSize + Math.Max(0, diceCount - 1) * gap;
            }

            private CardRailStyle CreateScaledCardRailStyle()
            {
                return new CardRailStyle(
                    Scale(RailCardWidth),
                    Scale(RailCardHeight),
                    Scale(RailCardBaseTop),
                    Scale(RailCardPopupTop),
                    Scale(RailCardBorderThickness),
                    Scale(RailCardCornerRadius),
                    1.0,
                    Scale(RailCardGap));
            }

            private double Scale(double value)
            {
                return value * UiScale;
            }

            private void UpdateCardRailWidth()
            {
                if (_root == null || _cardRailCanvas == null)
                {
                    return;
                }

                double availableWidth = Math.Max(Scale(320.0), _root.Width - 2.0 * Scale(CardRailSideMargin));
                _cardRailCanvas.Width = Math.Min(Scale(CardRailMaxWidth), availableWidth);
            }

            private void RebuildCardRail()
            {
                _cardRailPresenter?.Rebuild(GetCards());
            }

            private IReadOnlyList<Card> GetCards()
            {
                if (_playerId >= _board.Cards.Length)
                {
                    return Array.Empty<Card>();
                }

                return _board.Cards[_playerId];
            }

            private void ShowCardOverlayForRollRail(Card card, int cardIndex)
            {
                if (_disposed || _overlay == null || _isAnimating)
                {
                    return;
                }

                _activeCardOverlay?.Close(UiOverlayCloseReason.Programmatic);
                _activeCardOverlay = _owner.ShowHeldCardOverlayInExistingOverlay(
                    _overlay,
                    card,
                    () => PlayRollCard(card),
                    !CanPlayRollCard(card),
                    _ => _activeCardOverlay = null);
            }

            private bool TryCloseActiveCardOverlay()
            {
                if (_activeCardOverlay == null)
                {
                    return false;
                }

                CardDisplayOverlaySurface surface = _activeCardOverlay;
                _activeCardOverlay = null;
                return surface.Close(UiOverlayCloseReason.Programmatic);
            }

            private bool CanPlayRollCard(Card card)
            {
                return !_hasCompletedRoll
                    && !_isAnimating
                    && _playerId < _board.Cards.Length
                    && (!_board.State.StrictPresence || _board.HasPresentPlayer(_playerId))
                    && _board.Cards[_playerId].Contains(card)
                    && (card.VisualKind != CardVisualKind.ObjectVaporizer || _diceCount > 1)
                    && IsRollCard(card);
            }

            private void PlayRollCard(Card card)
            {
                if (!CanPlayRollCard(card))
                {
                    return;
                }

                _board.RemoveCard(_playerId, card);
                _playedRollCards.Add(card);

                if (card.VisualKind == CardVisualKind.ObjectVaporizer)
                {
                    ChangeDiceCount(-1);
                }
                else if (card.VisualKind == CardVisualKind.RasBlessing)
                {
                    ChangeDiceCount(1);
                }

                RebuildCardRail();
                RebuildPlayedCardsArea();
            }

            private void ShowCardOverlayForPlayedRollCard(Card card)
            {
                if (_disposed || _overlay == null || _isAnimating || _hasCompletedRoll || !_playedRollCards.Contains(card))
                {
                    return;
                }

                _activeCardOverlay?.Close(UiOverlayCloseReason.Programmatic);
                CardDisplayOverlaySurface surface = _owner.ShowPlayableCardOverlayInExistingOverlay(
                    _overlay,
                    card,
                    _ => _activeCardOverlay = null,
                    allowUserClose: true,
                    reserveButtonArea: true);
                _owner.AddStreetActionButtons(
                    surface,
                    [new StreetCardActionSpec("Take Back", StreetActionButtonKind.TakeBack, () => TakeBackRollCard(card))]);
                _activeCardOverlay = surface;
            }

            private void TakeBackRollCard(Card card)
            {
                if (_disposed || _isAnimating || _hasCompletedRoll || !_playedRollCards.Remove(card))
                {
                    return;
                }

                _board.AddCard(_playerId, card);
                if (card.VisualKind == CardVisualKind.ObjectVaporizer)
                {
                    ChangeDiceCount(1);
                }
                else if (card.VisualKind == CardVisualKind.RasBlessing)
                {
                    ChangeDiceCount(-1);
                }

                RebuildCardRail();
                RebuildPlayedCardsArea();
            }

            private void ChangeDiceCount(int delta)
            {
                _diceCount = Math.Max(1, _diceCount + delta);
                EnsureDiceFacesCount();
                UpdateDiceLayout();
            }

            private void EnsureDiceFacesCount()
            {
                while (_diceFaces.Count < _diceCount)
                {
                    _diceFaces.Add(3);
                }

                while (_diceFaces.Count > _diceCount)
                {
                    _diceFaces.RemoveAt(_diceFaces.Count - 1);
                }
            }

            private void RebuildPlayedCardsArea()
            {
                if (_playedCardsArea == null)
                {
                    return;
                }

                ClearPlayedCardButtons();
                _playedCardsArea.Children.Clear();
                if (_playedRollCards.Count == 0)
                {
                    return;
                }

                double playedCardWidth = Scale(PlayedCardWidth);
                double playedCardHeight = Scale(PlayedCardHeight);
                double playedCardGap = Scale(PlayedCardGap);
                double playedCardsWidth = Scale(PlayedCardsWidth);
                double playedCardsHeight = Scale(PlayedCardsHeight);
                double occupiedWidth = _playedRollCards.Count * playedCardWidth
                    + Math.Max(0, _playedRollCards.Count - 1) * playedCardGap;
                double startX = Math.Max(0.0, (playedCardsWidth - occupiedWidth) / 2.0);
                double y = Math.Max(0.0, (playedCardsHeight - playedCardHeight) / 2.0);

                for (int i = 0; i < _playedRollCards.Count; ++i)
                {
                    Card card = _playedRollCards[i];
                    GameButton cardButton = CreatePlayedRollCardButton(card);
                    cardButton.IsDeactivated = _hasCompletedRoll || _isAnimating;
                    cardButton.Clicked += _ => ShowCardOverlayForPlayedRollCard(card);

                    Canvas.SetLeft(cardButton.Visual, startX + i * (playedCardWidth + playedCardGap));
                    Canvas.SetTop(cardButton.Visual, y);
                    _playedCardsArea.Children.Add(cardButton.Visual);
                    _playedCardButtons.Add(cardButton);
                }
            }

            private GameButton CreatePlayedRollCardButton(Card card)
            {
                Rectangle shape = new()
                {
                    Width = Scale(PlayedCardWidth),
                    Height = Scale(PlayedCardHeight),
                    RadiusX = Scale(PlayedCardCornerRadius),
                    RadiusY = Scale(PlayedCardCornerRadius),
                    Stroke = Brushes.Transparent,
                    StrokeThickness = 0.0,
                    SnapsToDevicePixels = true
                };

                Brush[] brushes = new Brush[3];
                for (int i = 0; i < brushes.Length; ++i)
                {
                    brushes[i] = _owner.CreateCardFaceBrush(
                        card.VisualKind,
                        Scale(PlayedCardWidth),
                        Scale(PlayedCardHeight),
                        Scale(PlayedCardBorderThickness),
                        Scale(PlayedCardCornerRadius),
                        (byte)i);
                }

                return new GameButton(shape, brushes);
            }

            private void ClearPlayedCardButtons()
            {
                foreach (GameButton button in _playedCardButtons)
                {
                    _playedCardsArea?.Children.Remove(button.Visual);
                    button.Dispose();
                }

                _playedCardButtons.Clear();
            }

            private static bool IsRollCard(Card card)
            {
                return card.VisualKind is CardVisualKind.ObjectVaporizer
                    or CardVisualKind.RasBlessing
                    or CardVisualKind.QuantumRigging
                    or CardVisualKind.HyperspaceEngine
                    or CardVisualKind.ManyWorldsAdvantage
                    or CardVisualKind.RomanChariot
                    or CardVisualKind.TarPit
                    or CardVisualKind.AntimatterDice
                    or CardVisualKind.ReturnToMonkey;
            }

            private void StartRollSequence()
            {
                if (_disposed || _isAnimating)
                {
                    return;
                }

                if (_hasCompletedRoll)
                {
                    if (_rerollAvailable && !_rerollUsed)
                    {
                        StartRerollSequence();
                    }

                    return;
                }

                (int total, int[] dice) = ResolveCompletedRoll();
                _completedRollTotal = total;
                _completedRollDice = dice;
                if (!_animateRoll)
                {
                    ApplyCompletedRollImmediately();
                    return;
                }

                _dieAnimations.Clear();
                double animationSpeed = DiceAnimationSpeed;
                for (int i = 0; i < _diceCount; ++i)
                {
                    _dieAnimations.Add(new DieAnimationState
                    {
                        FinalFace = _completedRollDice[i],
                        DurationMs = (AnimationMinDurationMs + _owner._rng.NextDouble() * (AnimationMaxDurationMs - AnimationMinDurationMs)) / animationSpeed,
                        ElapsedMs = 0.0,
                        NextChangeMs = 0.0
                    });
                }

                _isAnimating = true;
                SetAnimationInteractionState(true);
                EnsureAnimationTimer();
                _animationTimer!.Start();
            }

            private void StartRerollSequence()
            {
                ClearRerollChoiceButtons(showRollButton: true);
                _rerollUsed = true;
                _hasCompletedRoll = false;
                _closeOnAnyClick = false;
                _completedRollDice = null;
                _completedRollTotal = 0;
                for (int i = 0; i < _diceFaces.Count; ++i)
                {
                    _diceFaces[i] = 3;
                }

                _owner.ClearTokenRollPreview();
                UpdateRollButtonText("ROLL");
                if (_rollButton != null)
                {
                    _rollButton.Visual.Visibility = Visibility.Visible;
                    _rollButton.IsDeactivated = false;
                    _owner.SetSelectedButton(_rollButton);
                }

                UpdateDiceLayout();
                StartRollSequence();
            }

            private void ApplyCompletedRollImmediately()
            {
                if (_completedRollDice == null)
                {
                    return;
                }

                for (int i = 0; i < _completedRollDice.Length && i < _diceFaces.Count; ++i)
                {
                    _diceFaces[i] = _completedRollDice[i];
                }

                UpdateDiceLayout();
                FinishRollSequence();
            }

            private void SkipAnimationToEnd()
            {
                if (!_isAnimating || _completedRollDice == null)
                {
                    return;
                }

                StopAnimationTimer();

                for (int i = 0; i < _completedRollDice.Length && i < _diceFaces.Count; ++i)
                {
                    _diceFaces[i] = _completedRollDice[i];
                }

                UpdateDiceLayout();
                FinishRollSequence();
            }

            private void EnsureAnimationTimer()
            {
                if (_animationTimer != null)
                {
                    return;
                }

                _animationTimer = new DispatcherTimer(DispatcherPriority.Render)
                {
                    Interval = TimeSpan.FromMilliseconds(AnimationTickMs)
                };
                _animationTimer.Tick += HandleAnimationTick;
            }

            private void HandleAnimationTick(object? sender, EventArgs e)
            {
                if (_completedRollDice == null)
                {
                    StopAnimationTimer();
                    SetAnimationInteractionState(false);
                    return;
                }

                bool anyFaceChanged = false;
                bool allSettled = true;

                for (int i = 0; i < _dieAnimations.Count; ++i)
                {
                    DieAnimationState state = _dieAnimations[i];
                    if (state.IsSettled)
                    {
                        continue;
                    }

                    allSettled = false;
                    state.ElapsedMs = Math.Min(state.DurationMs, state.ElapsedMs + AnimationTickMs);

                    if (state.ElapsedMs >= state.DurationMs)
                    {
                        if (_diceFaces[i] != state.FinalFace)
                        {
                            _diceFaces[i] = state.FinalFace;
                            anyFaceChanged = true;
                        }

                        state.IsSettled = true;
                        continue;
                    }

                    if (state.ElapsedMs < state.NextChangeMs)
                    {
                        continue;
                    }

                    _diceFaces[i] = GetRandomFaceExcept(_diceFaces[i]);
                    anyFaceChanged = true;

                    double progress = state.ElapsedMs / state.DurationMs;
                    double animationSpeed = DiceAnimationSpeed;
                    double changeInterval = Lerp(
                        AnimationStartChangeIntervalMs,
                        AnimationEndChangeIntervalMs,
                        progress * progress) / animationSpeed;
                    state.NextChangeMs = state.ElapsedMs + changeInterval;
                }

                if (anyFaceChanged)
                {
                    UpdateDiceLayout();
                }

                if (!allSettled)
                {
                    for (int i = 0; i < _dieAnimations.Count; ++i)
                    {
                        if (!_dieAnimations[i].IsSettled)
                        {
                            return;
                        }
                    }
                }

                StopAnimationTimer();
                UpdateDiceLayout();
                FinishRollSequence();
            }

            private void FinishRollSequence()
            {
                _isAnimating = false;
                _hasCompletedRoll = true;
                _rerollAvailable = _playedRollCards.Exists(static card => card.VisualKind == CardVisualKind.ManyWorldsAdvantage);
                _closeOnAnyClick = !_rerollAvailable || _rerollUsed;

                if (_completedRollDice != null)
                {
                    _owner.ShowTokenRollPreview(_token, _completedRollDice, persistsThroughRender: true);
                    _onRollCompleted?.Invoke(_completedRollTotal, _completedRollDice);
                    _onRollCompletedCards?.Invoke([.. _playedRollCards]);
                }

                UpdateRollButtonText(GetCompletedRollDisplayText());

                if (_rollButton != null)
                {
                    if (_rerollAvailable && !_rerollUsed)
                    {
                        ShowRerollChoiceButtons();
                    }
                    else
                    {
                        ClearRerollChoiceButtons(showRollButton: true);
                        _rollButton.IsDeactivated = true;
                    }
                }

                RebuildPlayedCardsArea();
                SetAnimationInteractionState(false);
            }

            private void SetAnimationInteractionState(bool isAnimating)
            {
                if (_overlay != null)
                {
                    _overlay.AllowUserClose = !isAnimating;
                }

                if (_inputBlocker != null)
                {
                    _inputBlocker.Visibility = isAnimating ? Visibility.Visible : Visibility.Collapsed;
                }

                if (_rollButton != null)
                {
                    _rollButton.IsDeactivated = isAnimating || (_hasCompletedRoll && (!_rerollAvailable || _rerollUsed));
                }

                if (_rerollButton != null)
                {
                    _rerollButton.IsDeactivated = isAnimating;
                }

                if (_acceptRollButton != null)
                {
                    _acceptRollButton.IsDeactivated = isAnimating;
                }

                if (_bailButton != null)
                {
                    _bailButton.IsDeactivated = isAnimating || _hasCompletedRoll;
                }

                foreach (GameButton playedCardButton in _playedCardButtons)
                {
                    playedCardButton.IsDeactivated = isAnimating || _hasCompletedRoll;
                }
            }

            private void ShowRerollChoiceButtons()
            {
                if (_root == null || _rollButton == null)
                {
                    return;
                }

                ClearRerollChoiceButtons(showRollButton: false);
                _rollButton.Visual.Visibility = Visibility.Collapsed;
                _rollButton.IsDeactivated = true;
                _owner.UnregisterSelectableButton(_rollButton);

                double rerollChoiceButtonWidth = Scale(RerollChoiceButtonWidth);
                double rerollChoiceButtonGap = Scale(RerollChoiceButtonGap);
                double hostWidth = rerollChoiceButtonWidth * 2.0 + rerollChoiceButtonGap;
                Canvas host = new()
                {
                    Width = hostWidth,
                    Height = Scale(RollButtonHeight),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Top,
                    Margin = new Thickness(0.0, Scale(RollButtonTop), 0.0, 0.0),
                    Background = Brushes.Transparent,
                    ClipToBounds = false
                };

                GameButton rerollButton = CreateRollButton("Roll Again", rerollChoiceButtonWidth, Scale(RerollChoiceButtonFontSize));
                rerollButton.Clicked += _ => StartRerollSequence();
                Canvas.SetLeft(rerollButton.Visual, 0.0);
                Canvas.SetTop(rerollButton.Visual, 0.0);

                GameButton acceptRollButton = CreateRollButton(GetCompletedRollDisplayText(), rerollChoiceButtonWidth, Scale(RerollChoiceButtonFontSize));
                acceptRollButton.Clicked += _ => _overlay?.Close(UiOverlayCloseReason.Programmatic);
                Canvas.SetLeft(acceptRollButton.Visual, rerollChoiceButtonWidth + rerollChoiceButtonGap);
                Canvas.SetTop(acceptRollButton.Visual, 0.0);

                host.Children.Add(rerollButton.Visual);
                host.Children.Add(acceptRollButton.Visual);
                _root.Children.Add(host);

                _rerollChoiceHost = host;
                _rerollButton = rerollButton;
                _acceptRollButton = acceptRollButton;
                _owner.RegisterUiSelectableButton(rerollButton);
                _owner.RegisterUiSelectableButton(acceptRollButton);
                _owner.SetSelectedButton(acceptRollButton);
            }

            private void ClearRerollChoiceButtons(bool showRollButton)
            {
                if (_rerollButton != null)
                {
                    _owner.UnregisterSelectableButton(_rerollButton);
                    _rerollButton.Dispose();
                    _rerollButton = null;
                }

                if (_acceptRollButton != null)
                {
                    _owner.UnregisterSelectableButton(_acceptRollButton);
                    _acceptRollButton.Dispose();
                    _acceptRollButton = null;
                }

                if (_rerollChoiceHost != null)
                {
                    _root?.Children.Remove(_rerollChoiceHost);
                    _rerollChoiceHost = null;
                }

                if (showRollButton && _rollButton != null)
                {
                    _rollButton.Visual.Visibility = Visibility.Visible;
                    _owner.RegisterUiSelectableButton(_rollButton);
                }
            }

            private void UpdateRollButtonText(string text)
            {
                if (_rollButton == null)
                {
                    return;
                }

                _rollButton.SetText(0, text);
                IReadOnlyList<TextBlock> textBlocks = _rollButton.GetTextBlocks();
                if (textBlocks.Count > 0)
                {
                    GameVisualDrawingHelpers.CenterText(textBlocks[0], Scale(RollButtonWidth), Scale(RollButtonHeight));
                }
            }

            private void StopAnimationTimer()
            {
                if (_animationTimer == null)
                {
                    return;
                }

                _animationTimer.Stop();
                _animationTimer.Tick -= HandleAnimationTick;
                _animationTimer = null;
            }

            private (int total, int[] dice) ResolveCompletedRoll()
            {
                List<Func<int, int>> transforms = GetRollTransforms();
                (int total, int[] dice) rolled = _rollDice?.Invoke(_diceCount, transforms) ?? CreateFallbackRoll();
                return (rolled.total, NormalizeDiceFaces(rolled.dice));
            }

            private (int total, int[] dice) CreateFallbackRoll()
            {
                int[] dice = new int[_diceCount];
                int total = 0;
                for (int i = 0; i < dice.Length; ++i)
                {
                    dice[i] = _owner._rng.Next(1, 7);
                    total += dice[i];
                }

                return (total, dice);
            }

            private string GetCompletedRollDisplayText()
            {
                if (_completedRollDice == null)
                {
                    return "ROLL";
                }

                string totalText = _completedRollTotal.ToString();
                if (HasTriples(_completedRollDice))
                {
                    return $"***{totalText}***";
                }

                return HasDoubles(_completedRollDice) ? $"*{totalText}*" : totalText;
            }

            private List<Func<int, int>> GetRollTransforms()
            {
                List<Func<int, int>> transforms = [];
                foreach (Card card in _playedRollCards)
                {
                    switch (card.VisualKind)
                    {
                        case CardVisualKind.QuantumRigging:
                            transforms.Add(static _ => 7);
                            break;
                        case CardVisualKind.HyperspaceEngine:
                            transforms.Add(static total => total * 2);
                            break;
                        case CardVisualKind.RomanChariot:
                            transforms.Add(static total => total + 3);
                            break;
                        case CardVisualKind.TarPit:
                            transforms.Add(static total => total - 3);
                            break;
                        case CardVisualKind.AntimatterDice:
                            transforms.Add(static total => -total);
                            break;
                        case CardVisualKind.ReturnToMonkey:
                            transforms.Add(static _ => 0);
                            break;
                    }
                }

                return transforms;
            }

            private int[] NormalizeDiceFaces(IReadOnlyList<int> dice)
            {
                int[] normalized = new int[_diceCount];
                for (int i = 0; i < normalized.Length; ++i)
                {
                    int face = i < dice.Count ? dice[i] : 3;
                    normalized[i] = Math.Clamp(face, 1, 6);
                }

                return normalized;
            }

            private int GetRandomFaceExcept(int currentFace)
            {
                int nextFace = currentFace;
                while (nextFace == currentFace)
                {
                    nextFace = _owner._rng.Next(1, 7);
                }

                return nextFace;
            }

            private static bool HasDoubles(IReadOnlyList<int> dice)
            {
                for (int i = 0; i < dice.Count - 1; ++i)
                {
                    for (int j = i + 1; j < dice.Count; ++j)
                    {
                        if (dice[i] == dice[j])
                        {
                            return true;
                        }
                    }
                }

                return false;
            }

            private static bool HasTriples(IReadOnlyList<int> dice)
            {
                for (int i = 0; i < dice.Count - 2; ++i)
                {
                    for (int j = i + 1; j < dice.Count - 1; ++j)
                    {
                        for (int k = j + 1; k < dice.Count; ++k)
                        {
                            if (dice[i] == dice[j] && dice[j] == dice[k])
                            {
                                return true;
                            }
                        }
                    }
                }

                return false;
            }

            private static double Lerp(double start, double end, double amount)
            {
                return start + (end - start) * amount;
            }

            private GameButton CreateRollButton()
            {
                return CreateRollButton("ROLL", Scale(RollButtonWidth), Scale(RollButtonFontSize));
            }

            private GameButton CreateRollButton(string text, double width, double fontSize)
            {
                double height = Scale(RollButtonHeight);
                Rectangle shape = new()
                {
                    Width = width,
                    Height = height,
                    RadiusX = Scale(RollButtonCornerRadius),
                    RadiusY = Scale(RollButtonCornerRadius),
                    Stroke = BorderBlack,
                    StrokeThickness = Scale(RollButtonBorderThickness),
                    SnapsToDevicePixels = true
                };

                TextBlock label = new()
                {
                    Text = text,
                    FontFamily = RollButtonFontFamily,
                    FontSize = fontSize,
                    FontWeight = FontWeights.Bold,
                    Foreground = LogoWhite[2]
                };
                GameVisualDrawingHelpers.FitTextToBox(
                    label,
                    text,
                    width,
                    height,
                    fontSize,
                    Math.Min(Scale(22.0), fontSize),
                    horizontalPadding: Scale(14.0),
                    verticalPadding: Scale(8.0));

                return new GameButton(shape, RollButtonBrushes, [label]);
            }

            private GameButton? CreateBailButtonIfNeeded()
            {
                if (_bailToken == null || _token.JailTurns == 0)
                {
                    return null;
                }

                Rectangle shape = new()
                {
                    Width = Scale(BailButtonWidth),
                    Height = Scale(BailButtonHeight),
                    RadiusX = Scale(BailButtonCornerRadius),
                    RadiusY = Scale(BailButtonCornerRadius),
                    Stroke = BorderBlack,
                    StrokeThickness = Scale(BailButtonBorderThickness),
                    SnapsToDevicePixels = true
                };

                TextBlock label = new()
                {
                    Text = $"Bail: ${_bailAmount}",
                    FontFamily = BailButtonFontFamily,
                    FontSize = Scale(BailButtonFontSize),
                    FontWeight = FontWeights.Bold,
                    Foreground = LogoWhite[2]
                };
                GameVisualDrawingHelpers.CenterText(label, Scale(BailButtonWidth), Scale(BailButtonHeight));

                GameButton button = new(shape, CreateBailButtonBrushes(), [label]);
                button.Clicked += _ => BailToken();
                _owner.RegisterUiSelectableButton(button);
                return button;
            }

            private void BailToken()
            {
                if (_disposed || _isAnimating || _hasCompletedRoll || _bailToken == null)
                {
                    return;
                }

                if (!_bailToken(_token))
                {
                    return;
                }

                RemoveBailButton(refreshStatus: true);
                if (_rollButton != null)
                {
                    _owner.SetSelectedButton(_rollButton);
                }
            }

            private void RemoveBailButton(bool refreshStatus)
            {
                if (_bailButton == null)
                {
                    if (refreshStatus)
                    {
                        RefreshTokenStatusVisuals();
                    }

                    return;
                }

                GameButton bailButton = _bailButton;
                _bailButton = null;
                _owner.UnregisterSelectableButton(bailButton);
                if (_root != null)
                {
                    _root.Children.Remove(bailButton.Visual);
                }
                bailButton.Dispose();

                if (refreshStatus)
                {
                    RefreshTokenStatusVisuals();
                }
            }

            private void RefreshTokenStatusVisuals()
            {
                if (_root == null)
                {
                    return;
                }

                ClearDoublesStatusVisual();
                ClearJailStatusVisual();

                FrameworkElement? primaryVisual = _bailButton?.Visual;
                if (primaryVisual == null && _token.DoublesRolled > 0)
                {
                    _doublesStatusVisual = CreateStatusBox(
                        $"Doubles: {_token.DoublesRolled}",
                        JailFrameOrange[1],
                        Scale(DoublesStatusWidth),
                        Scale(DoublesStatusHeight),
                        Scale(DoublesStatusCornerRadius),
                        Scale(DoublesStatusBorderThickness),
                        Scale(DoublesStatusFontSize),
                        FontWeights.Bold);
                    primaryVisual = _doublesStatusVisual;
                    _root.Children.Add(primaryVisual);
                }
                else if (primaryVisual != null && !_root.Children.Contains(primaryVisual))
                {
                    _root.Children.Add(primaryVisual);
                }

                string? jailStatusText = GetJailStatusText();
                if (jailStatusText != null)
                {
                    _jailStatusVisual = CreateStatusBox(
                        jailStatusText,
                        LogoWhite[1],
                        Scale(JailStatusWidth),
                        Scale(JailStatusHeight),
                        Scale(JailStatusCornerRadius),
                        Scale(JailStatusBorderThickness),
                        Scale(JailStatusFontSize),
                        FontWeights.SemiBold);
                    _root.Children.Add(_jailStatusVisual);
                }

                if (primaryVisual != null)
                {
                    double primaryBottom = Scale(BailButtonBottom)
                        + (_jailStatusVisual != null ? Scale(JailStatusHeight + JailStatusGap) : 0.0);
                    PlaceBottomLeft(primaryVisual, Scale(BailButtonLeft), primaryBottom);
                    Panel.SetZIndex(primaryVisual, 5);
                }

                if (_jailStatusVisual != null)
                {
                    PlaceBottomLeft(_jailStatusVisual, Scale(BailButtonLeft), Scale(BailButtonBottom));
                    Panel.SetZIndex(_jailStatusVisual, 5);
                }
            }

            private string? GetJailStatusText()
            {
                string jailName = _owner._state.Definition.GetRequiredSpaceName(SpaceCategory.Jail);

                if (_token.JailTurns > 0)
                {
                    string turnLabel = _token.JailTurns == 1 ? "turn" : "turns";
                    return $"{jailName}: {_token.JailTurns} {turnLabel}";
                }

                if (_token.JailPasses > 0)
                {
                    string passLabel = _token.JailPasses == 1 ? "pass" : "passes";
                    return $"{jailName}: {_token.JailPasses} {passLabel}";
                }

                return null;
            }

            private Border CreateStatusBox(
                string text,
                Brush borderBrush,
                double width,
                double height,
                double cornerRadius,
                double borderThickness,
                double fontSize,
                FontWeight fontWeight)
            {
                TextBlock label = new()
                {
                    Text = text,
                    FontFamily = StatusFontFamily,
                    FontSize = fontSize,
                    FontWeight = fontWeight,
                    Foreground = LogoWhite[2],
                    TextAlignment = TextAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    IsHitTestVisible = false
                };

                return new Border
                {
                    Width = width,
                    Height = height,
                    Background = _statusBoxBackground,
                    BorderBrush = borderBrush,
                    BorderThickness = new Thickness(borderThickness),
                    CornerRadius = new CornerRadius(cornerRadius),
                    Child = label,
                    IsHitTestVisible = false,
                    SnapsToDevicePixels = true
                };
            }

            private void ClearDoublesStatusVisual()
            {
                if (_doublesStatusVisual != null && _root != null)
                {
                    _root.Children.Remove(_doublesStatusVisual);
                }

                _doublesStatusVisual = null;
            }

            private void ClearJailStatusVisual()
            {
                if (_jailStatusVisual != null && _root != null)
                {
                    _root.Children.Remove(_jailStatusVisual);
                }

                _jailStatusVisual = null;
            }

            private static void PlaceBottomLeft(FrameworkElement visual, double left, double bottom)
            {
                visual.HorizontalAlignment = HorizontalAlignment.Left;
                visual.VerticalAlignment = VerticalAlignment.Bottom;
                visual.Margin = new Thickness(left, 0.0, 0.0, bottom);
            }

            private static Brush CreateDiceBarBrush(bool usesLightBackgrounds)
            {
                SolidColorBrush brush = usesLightBackgrounds
                    ? new SolidColorBrush(Color.FromArgb(178, 255, 255, 255))
                    : new SolidColorBrush(Color.FromArgb(178, 0, 0, 0));
                brush.Freeze();
                return brush;
            }

            private static Brush CreateStatusBoxBackground(bool usesLightBackgrounds)
            {
                SolidColorBrush brush = usesLightBackgrounds
                    ? new SolidColorBrush(Color.FromArgb(184, 255, 255, 255))
                    : new SolidColorBrush(Color.FromArgb(184, 0, 0, 0));
                brush.Freeze();
                return brush;
            }

            private Brush[] CreateBailButtonBrushes()
            {
                Brush[] brushes = new Brush[3];
                for (int i = 0; i < brushes.Length; ++i)
                {
                    DrawingGroup group = new();
                    Rect bounds = new(0.0, 0.0, BailButtonWidth, BailButtonHeight);
                    RectangleGeometry outer = new(bounds, BailButtonCornerRadius, BailButtonCornerRadius);
                    Rect innerBounds = new(
                        BailButtonBorderThickness,
                        BailButtonBorderThickness,
                        Math.Max(0.0, BailButtonWidth - 2.0 * BailButtonBorderThickness),
                        Math.Max(0.0, BailButtonHeight - 2.0 * BailButtonBorderThickness));
                    RectangleGeometry inner = new(
                        innerBounds,
                        Math.Max(0.0, BailButtonCornerRadius - BailButtonBorderThickness),
                        Math.Max(0.0, BailButtonCornerRadius - BailButtonBorderThickness));

                    group.Children.Add(new GeometryDrawing(BorderBlack, null, outer));
                    group.Children.Add(new GeometryDrawing(JailFrameOrange[i], null, inner));
                    group.Freeze();

                    DrawingBrush brush = new(group)
                    {
                        Stretch = Stretch.Fill
                    };
                    brush.Freeze();
                    brushes[i] = brush;
                }

                return brushes;
            }

            private List<GameButton> GetKeyboardNavigationButtons()
            {
                List<GameButton> buttons = [];
                AddIfInteractive(buttons, _rollButton);
                AddIfInteractive(buttons, _rerollButton);
                AddIfInteractive(buttons, _acceptRollButton);
                AddIfInteractive(buttons, _bailButton);

                foreach (GameButton button in _playedCardButtons)
                {
                    AddIfInteractive(buttons, button);
                }

                if (_cardRailPresenter != null && !_hasCompletedRoll)
                {
                    foreach (GameButton button in _cardRailPresenter.Buttons)
                    {
                        AddIfInteractive(buttons, button);
                    }
                }

                return buttons;
            }

            private static void AddIfInteractive(List<GameButton> buttons, GameButton? button)
            {
                if (button != null && !button.IsDeactivated && button.Visual.Visibility == Visibility.Visible)
                {
                    buttons.Add(button);
                }
            }

            private static int WrapIndex(int index, int count)
            {
                return (index % count + count) % count;
            }
        }
    }
}
