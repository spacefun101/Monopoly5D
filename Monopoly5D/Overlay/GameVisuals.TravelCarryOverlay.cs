using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using static Monopoly5D.TravelCarryOverlayLayout;

namespace Monopoly5D
{
    internal sealed partial class GameVisuals
    {
        private TravelCarryOverlayPresenter? _activeTravelCarryOverlayPresenter;

        public UiOverlay ShowTravelCarryOverlay(
            Token token,
            Board source,
            Board destination,
            Action<TravelCarrySelection> onConfirmed)
        {
            TravelCarryOverlayPresenter presenter = new(this, token, source, destination, onConfirmed);
            _activeTravelCarryOverlayPresenter = presenter;

            UiOverlay overlay = ShowUiOverlay(reason =>
            {
                if (ReferenceEquals(_activeTravelCarryOverlayPresenter, presenter))
                {
                    _activeTravelCarryOverlayPresenter = null;
                }

                presenter.ConfirmEmptyIfUserClosed(reason);
                presenter.Dispose();
            });

            presenter.Attach(overlay);
            return overlay;
        }

        private sealed class TravelCarryOverlayPresenter : IDisposable
        {
            private enum FocusRow
            {
                Travel,
                Rail,
                Money,
                SelectedCards
            }

            private static readonly Brush MoneyBoxBackground = CreateSolidBrush(250, 250, 250);
            private static readonly FontFamily TextFontFamily = new("Segoe UI");

            private readonly GameVisuals _owner;
            private readonly Token _token;
            private readonly Board _source;
            private readonly Board _destination;
            private readonly Action<TravelCarrySelection> _onConfirmed;
            private readonly List<int> _availableCardIndices = [];
            private readonly List<int> _selectedCardIndices = [];
            private readonly List<GameButton> _selectedCardButtons = [];
            private UiOverlay? _overlay;
            private Grid? _root;
            private TextBox? _moneyTextBox;
            private Canvas? _selectedCardsCanvas;
            private Canvas? _cardRailCanvas;
            private CardRailPresenter? _cardRailPresenter;
            private GameButton? _travelButton;
            private CardDisplayOverlaySurface? _activeCardOverlay;
            private int _preferredRailCardIndex;
            private int _preferredSelectedCardIndex;
            private bool _isUpdatingMoneyText;
            private bool _confirmed;
            private bool _disposed;

            private double UiScale => _owner.GetFitAwareOverlayUIScale(_overlay, DesignWidth, DesignHeight);

            public TravelCarryOverlayPresenter(
                GameVisuals owner,
                Token token,
                Board source,
                Board destination,
                Action<TravelCarrySelection> onConfirmed)
            {
                _owner = owner;
                _token = token;
                _source = source;
                _destination = destination;
                _onConfirmed = onConfirmed;
            }

            private int PlayerId => _token.PlayerId;

            public void Attach(UiOverlay overlay)
            {
                _overlay = overlay;

                Grid root = new()
                {
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    VerticalAlignment = VerticalAlignment.Stretch,
                    Focusable = true,
                    Background = Brushes.Transparent,
                    ClipToBounds = false
                };

                TextBlock title = new()
                {
                    Text = CreateTitleText(),
                    FontFamily = TextFontFamily,
                    FontSize = Scale(TitleFontSize),
                    Foreground = _owner.LogoWhite[2],
                    TextAlignment = TextAlignment.Center,
                    TextWrapping = TextWrapping.NoWrap,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    VerticalAlignment = VerticalAlignment.Top,
                    Margin = new Thickness(Scale(TitleHorizontalMargin), Scale(TitleTop), Scale(TitleHorizontalMargin), 0.0),
                    IsHitTestVisible = false
                };

                Border moneyBox = CreateMoneyBox();

                Canvas selectedCardsCanvas = new()
                {
                    Width = SelectedCardsWidth,
                    Height = SelectedCardsHeight,
                    Background = Brushes.Transparent,
                    ClipToBounds = false
                };

                GameButton travelButton = CreateTravelButton();
                travelButton.Clicked += _ => ConfirmTravel();
                _owner.RegisterUiSelectableButton(travelButton);
                FrameworkElement travelVisual = travelButton.Visual;

                Canvas carryStack = new()
                {
                    Width = CarryStackWidth,
                    Height = CarryStackHeight,
                    Background = Brushes.Transparent,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    ClipToBounds = false,
                    LayoutTransform = new ScaleTransform(UiScale, UiScale)
                };

                Canvas.SetLeft(moneyBox, (CarryStackWidth - MoneyBoxWidth) / 2.0);
                Canvas.SetTop(moneyBox, 0.0);
                Canvas.SetLeft(selectedCardsCanvas, (CarryStackWidth - SelectedCardsWidth) / 2.0);
                Canvas.SetTop(selectedCardsCanvas, MoneyBoxHeight + CarryStackVerticalGap);
                Canvas.SetLeft(travelVisual, (CarryStackWidth - TravelButtonWidth) / 2.0);
                Canvas.SetTop(travelVisual, MoneyBoxHeight + CarryStackVerticalGap + SelectedCardsHeight + CarryStackVerticalGap);
                carryStack.Children.Add(moneyBox);
                carryStack.Children.Add(selectedCardsCanvas);
                carryStack.Children.Add(travelVisual);

                Canvas cardRailCanvas = new()
                {
                    Height = Scale(CardRailHeight),
                    Background = Brushes.Transparent,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Bottom,
                    Margin = new Thickness(0.0, 0.0, 0.0, Scale(CardRailBottom)),
                    ClipToBounds = false
                };

                Panel.SetZIndex(title, 3);
                Panel.SetZIndex(carryStack, 4);
                Panel.SetZIndex(cardRailCanvas, 2);

                root.Children.Add(title);
                root.Children.Add(carryStack);
                root.Children.Add(cardRailCanvas);
                overlay.Children.Add(root);
                overlay.SizeChanged += HandleOverlaySizeChanged;

                _root = root;
                _selectedCardsCanvas = selectedCardsCanvas;
                _cardRailCanvas = cardRailCanvas;
                _travelButton = travelButton;
                _cardRailPresenter = new CardRailPresenter(
                    _owner,
                    cardRailCanvas,
                    new CardRailStyle(
                        Scale(RailCardWidth),
                        Scale(RailCardHeight),
                        Scale(RailCardBaseTop),
                        Scale(RailCardPopupTop),
                        Scale(RailCardBorderThickness),
                        Scale(RailCardCornerRadius),
                        1.0,
                        Scale(RailCardGap)),
                    registerUiButtons: true,
                    selectedCardIndexProvider: GetSelectedRailCardIndex,
                    cardClicked: ShowCardOverlayForCarryRail);

                ResetAvailableCards();
                UpdateRootSize();
                UpdateCardRailWidth();
                RebuildCardRail();
                RebuildSelectedCards();
                SelectTravelButton();
            }

            public bool HandleEnterKey()
            {
                if (_disposed)
                {
                    return false;
                }

                return _owner.BeginSelectedButtonKeyboardPress();
            }

            public bool HandleEscapeKey()
            {
                return TryCloseActiveCardOverlay();
            }

            public bool TryHandleSelectionKey(Key key)
            {
                if (_disposed)
                {
                    return false;
                }

                if (_activeCardOverlay != null)
                {
                    return false;
                }

                if (key is Key.A or Key.D)
                {
                    return MoveHorizontal(key == Key.D ? 1 : -1);
                }

                if (key is Key.W or Key.S)
                {
                    return MoveVertical(key == Key.S ? 1 : -1);
                }

                return false;
            }

            private bool MoveHorizontal(int direction)
            {
                if (TryGetSelectedRailCardIndex(out int railCardIndex))
                {
                    SelectRailCard(railCardIndex + direction);
                    return true;
                }

                int selectedCardIndex = _selectedCardButtons.IndexOf(_owner.SelectedButton!);
                if (selectedCardIndex >= 0)
                {
                    SelectSelectedCard(selectedCardIndex + direction);
                    return true;
                }

                return true;
            }

            private bool MoveVertical(int direction)
            {
                List<FocusRow> rows = GetVerticalRows();
                if (rows.Count == 0)
                {
                    return false;
                }

                FocusRow currentRow = GetCurrentFocusRow();
                int currentIndex = rows.IndexOf(currentRow);
                if (currentIndex < 0)
                {
                    currentIndex = 0;
                }

                int nextIndex = (currentIndex + direction + rows.Count) % rows.Count;
                SelectRow(rows[nextIndex], direction);
                return true;
            }

            private List<FocusRow> GetVerticalRows()
            {
                List<FocusRow> rows = [FocusRow.Travel];
                if (_cardRailPresenter?.CardCount > 0)
                {
                    rows.Add(FocusRow.Rail);
                }

                rows.Add(FocusRow.Money);
                if (_selectedCardButtons.Count > 0)
                {
                    rows.Add(FocusRow.SelectedCards);
                }

                return rows;
            }

            private FocusRow GetCurrentFocusRow()
            {
                if (ReferenceEquals(_owner.SelectedButton, _travelButton))
                {
                    return FocusRow.Travel;
                }

                if (TryGetSelectedRailCardIndex(out _))
                {
                    return FocusRow.Rail;
                }

                if (_selectedCardButtons.Contains(_owner.SelectedButton!))
                {
                    return FocusRow.SelectedCards;
                }

                if (_moneyTextBox?.IsKeyboardFocusWithin == true)
                {
                    return FocusRow.Money;
                }

                return FocusRow.Travel;
            }

            private void SelectRow(FocusRow row, int direction)
            {
                switch (row)
                {
                    case FocusRow.Travel:
                        SelectTravelButton();
                        break;
                    case FocusRow.Rail:
                        SelectRailCard(direction >= 0 ? _preferredRailCardIndex : _preferredRailCardIndex);
                        break;
                    case FocusRow.Money:
                        SelectMoneyInput();
                        break;
                    case FocusRow.SelectedCards:
                        SelectSelectedCard(direction >= 0 ? _preferredSelectedCardIndex : _preferredSelectedCardIndex);
                        break;
                }
            }

            private void SelectTravelButton()
            {
                ClearMoneyFocus();
                _owner.SetSelectedButton(_travelButton);
            }

            private void SelectRailCard(int index)
            {
                if (_cardRailPresenter == null || _cardRailPresenter.CardCount == 0)
                {
                    SelectMoneyInput();
                    return;
                }

                int cardIndex = PositiveModulo(index, _cardRailPresenter.CardCount);
                GameButton? button = _cardRailPresenter.GetButtonAt(cardIndex);
                if (button == null)
                {
                    SelectMoneyInput();
                    return;
                }

                _preferredRailCardIndex = cardIndex;
                _cardRailPresenter.FrontCardIndex = cardIndex;
                ClearMoneyFocus();
                _owner.SetSelectedButton(button);
                _cardRailPresenter.ApplyLayout();
            }

            private void SelectMoneyInput()
            {
                if (_moneyTextBox == null)
                {
                    SelectTravelButton();
                    return;
                }

                _owner.SetSelectedButton(null);
                Keyboard.Focus(_moneyTextBox);
                _moneyTextBox.SelectAll();
            }

            private void SelectSelectedCard(int index)
            {
                if (_selectedCardButtons.Count == 0)
                {
                    SelectTravelButton();
                    return;
                }

                int cardIndex = PositiveModulo(index, _selectedCardButtons.Count);
                _preferredSelectedCardIndex = cardIndex;
                ClearMoneyFocus();
                _owner.SetSelectedButton(_selectedCardButtons[cardIndex]);
            }

            private void ClearMoneyFocus()
            {
                if (_moneyTextBox?.IsKeyboardFocusWithin == true && _root != null)
                {
                    Keyboard.Focus(_root);
                }
            }

            private static int PositiveModulo(int value, int count)
            {
                return count <= 0 ? 0 : (value % count + count) % count;
            }

            public void Dispose()
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
                if (_overlay != null)
                {
                    _overlay.SizeChanged -= HandleOverlaySizeChanged;
                }

                TryCloseActiveCardOverlay();
                ClearSelectedCardButtons();
                _cardRailPresenter?.Dispose();
                _cardRailPresenter = null;

                if (_travelButton != null)
                {
                    _owner.UnregisterSelectableButton(_travelButton);
                    _travelButton.Dispose();
                    _travelButton = null;
                }
            }

            private Border CreateMoneyBox()
            {
                TextBox textBox = new()
                {
                    Text = "$0",
                    FontFamily = TextFontFamily,
                    FontSize = MoneyFontSize,
                    FontWeight = FontWeights.Bold,
                    Foreground = _owner.BorderBlack,
                    Background = Brushes.Transparent,
                    BorderThickness = new Thickness(0.0),
                    TextAlignment = TextAlignment.Center,
                    VerticalContentAlignment = VerticalAlignment.Center,
                    CaretBrush = _owner.BorderBlack
                };
                textBox.PreviewTextInput += (_, e) => e.Handled = !e.Text.All(char.IsDigit);
                textBox.GotKeyboardFocus += (_, _) =>
                {
                    _owner.SetSelectedButton(null);
                    textBox.SelectAll();
                };
                textBox.TextChanged += (_, _) => NormalizeMoneyText();
                DataObject.AddPastingHandler(textBox, (_, e) =>
                {
                    if (e.DataObject.GetDataPresent(DataFormats.Text)
                        && e.DataObject.GetData(DataFormats.Text) is string text
                        && text.All(char.IsDigit))
                    {
                        return;
                    }

                    e.CancelCommand();
                });
                _moneyTextBox = textBox;

                return new Border
                {
                    Width = MoneyBoxWidth,
                    Height = MoneyBoxHeight,
                    Background = MoneyBoxBackground,
                    BorderBrush = _owner.BorderBlack,
                    BorderThickness = new Thickness(MoneyBoxBorderThickness),
                    CornerRadius = new CornerRadius(MoneyBoxCornerRadius),
                    Child = textBox
                };
            }

            private void NormalizeMoneyText()
            {
                if (_moneyTextBox == null || _isUpdatingMoneyText)
                {
                    return;
                }

                int money = ParseMoneyText(_moneyTextBox.Text);
                money = Math.Clamp(money, 0, GetMoneyLimit());
                string normalized = $"${money}";
                if (_moneyTextBox.Text == normalized)
                {
                    return;
                }

                _isUpdatingMoneyText = true;
                _moneyTextBox.Text = normalized;
                _moneyTextBox.CaretIndex = _moneyTextBox.Text.Length;
                _isUpdatingMoneyText = false;
            }

            private static int ParseMoneyText(string text)
            {
                int value = 0;
                foreach (char c in text)
                {
                    if (!char.IsDigit(c))
                    {
                        continue;
                    }

                    value = Math.Min(int.MaxValue / 10, value) * 10 + (c - '0');
                }

                return value;
            }

            private void ShowCardOverlayForCarryRail(Card card, int railCardIndex)
            {
                if (_disposed || _overlay == null)
                {
                    return;
                }

                if (railCardIndex < 0 || railCardIndex >= _availableCardIndices.Count)
                {
                    return;
                }

                int sourceCardIndex = _availableCardIndices[railCardIndex];
                _activeCardOverlay?.Close(UiOverlayCloseReason.Programmatic);
                CardDisplayOverlaySurface surface = _owner.ShowPlayableCardOverlayInExistingOverlay(
                    _overlay,
                    card,
                    _ => _activeCardOverlay = null,
                    reserveButtonArea: true);
                _activeCardOverlay = surface;

                bool canAdd = CanAddCard(sourceCardIndex);
                GameButton addButton = CreateAddCardButton(canAdd);
                addButton.Clicked += _ =>
                {
                    if (!CanAddCard(sourceCardIndex))
                    {
                        return;
                    }

                    _availableCardIndices.Remove(sourceCardIndex);
                    _selectedCardIndices.Add(sourceCardIndex);
                    RebuildSelectedCards();
                    RebuildCardRail();
                    surface.Close(UiOverlayCloseReason.Programmatic);
                    if (_travelButton != null)
                    {
                        _owner.SetSelectedButton(_travelButton);
                    }
                };
                surface.AddButton(addButton, AddCardButtonHorizontalMargin);
                surface.SetDefaultButton(addButton);
                surface.SelectDefaultButton();
            }

            private GameButton CreateAddCardButton(bool canAdd)
            {
                Rectangle shape = new()
                {
                    Width = AddCardButtonWidth,
                    Height = AddCardButtonHeight,
                    RadiusX = AddCardButtonCornerRadius,
                    RadiusY = AddCardButtonCornerRadius,
                    Stroke = _owner.BorderBlack,
                    StrokeThickness = AddCardButtonBorderThickness,
                    SnapsToDevicePixels = true
                };

                TextBlock label = new()
                {
                    Text = "Add",
                    FontFamily = TextFontFamily,
                    FontSize = AddCardButtonFontSize,
                    FontWeight = FontWeights.Bold,
                    Foreground = _owner.BorderBlack
                };
                GameVisualDrawingHelpers.CenterText(label, AddCardButtonWidth, AddCardButtonHeight);

                return new GameButton(shape, _owner.StreetBuyOrange, [label])
                {
                    IsDeactivated = !canAdd
                };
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

            private void RebuildCardRail()
            {
                _cardRailPresenter?.Rebuild(GetAvailableCards(), _preferredRailCardIndex);
            }

            private void RebuildSelectedCards()
            {
                ClearSelectedCardButtons();
                if (_selectedCardsCanvas == null || _selectedCardIndices.Count == 0)
                {
                    return;
                }

                IReadOnlyList<Card> cards = GetSourceCards();
                int count = _selectedCardIndices.Count;
                double occupiedWidth = count * SelectedCardWidth + (count - 1) * SelectedCardGap;
                double startX = (SelectedCardsWidth - occupiedWidth) / 2.0;

                for (int i = 0; i < count; ++i)
                {
                    int cardIndex = _selectedCardIndices[i];
                    if (cardIndex < 0 || cardIndex >= cards.Count)
                    {
                        continue;
                    }

                    GameButton cardButton = CreateDisplayCardButton(cards[cardIndex].VisualKind, SelectedCardWidth, SelectedCardHeight);
                    int selectedPosition = i;
                    cardButton.Clicked += _ =>
                    {
                        if (selectedPosition >= 0 && selectedPosition < _selectedCardIndices.Count)
                        {
                            int returnedCardIndex = _selectedCardIndices[selectedPosition];
                            _selectedCardIndices.RemoveAt(selectedPosition);
                            _availableCardIndices.Add(returnedCardIndex);
                            RebuildCardRail();
                            RebuildSelectedCards();
                            if (_travelButton != null)
                            {
                                _owner.SetSelectedButton(_travelButton);
                            }
                        }
                    };

                    Canvas.SetLeft(cardButton.Visual, startX + i * (SelectedCardWidth + SelectedCardGap));
                    Canvas.SetTop(cardButton.Visual, 0.0);
                    _owner.RegisterUiSelectableButton(cardButton);
                    _selectedCardsCanvas.Children.Add(cardButton.Visual);
                    _selectedCardButtons.Add(cardButton);
                }
            }

            private void ClearSelectedCardButtons()
            {
                if (_selectedCardsCanvas != null)
                {
                    foreach (GameButton button in _selectedCardButtons)
                    {
                        _selectedCardsCanvas.Children.Remove(button.Visual);
                        _owner.UnregisterSelectableButton(button);
                        button.Dispose();
                    }
                }

                _selectedCardButtons.Clear();
            }

            private GameButton CreateDisplayCardButton(CardVisualKind visualKind, double width, double height)
            {
                Rectangle shape = new()
                {
                    Width = width,
                    Height = height,
                    RadiusX = SelectedCardCornerRadius,
                    RadiusY = SelectedCardCornerRadius,
                    Stroke = _owner.BorderBlack,
                    StrokeThickness = SelectedCardBorderThickness,
                    SnapsToDevicePixels = true
                };

                return new GameButton(shape, CreateCardBrushes(visualKind, width, height, SelectedCardBorderThickness, SelectedCardCornerRadius));
            }

            private Brush[] CreateCardBrushes(CardVisualKind visualKind, double width, double height, double borderThickness, double cornerRadius)
            {
                Brush[] brushes = new Brush[3];
                for (int shade = 0; shade < brushes.Length; ++shade)
                {
                    brushes[shade] = _owner.CreateCardFaceBrush(
                        visualKind,
                        width,
                        height,
                        borderThickness,
                        cornerRadius,
                        (byte)shade);
                }

                return brushes;
            }

            private GameButton CreateTravelButton()
            {
                Rectangle shape = new()
                {
                    Width = TravelButtonWidth,
                    Height = TravelButtonHeight,
                    RadiusX = TravelButtonCornerRadius,
                    RadiusY = TravelButtonCornerRadius,
                    Stroke = _owner.BorderBlack,
                    StrokeThickness = TravelButtonBorderThickness,
                    SnapsToDevicePixels = true
                };

                TextBlock label = new()
                {
                    Text = "Travel",
                    FontFamily = TextFontFamily,
                    FontSize = TravelButtonFontSize,
                    FontWeight = FontWeights.Bold,
                    Foreground = _owner.LogoWhite[2]
                };
                GameVisualDrawingHelpers.CenterText(label, TravelButtonWidth, TravelButtonHeight);
                return new GameButton(shape, _owner.PortalPurple, [label]);
            }

            private void ConfirmTravel()
            {
                if (_disposed || _overlay == null || _confirmed)
                {
                    return;
                }

                TravelCarrySelection selection = new(GetSelectedMoney(), _selectedCardIndices);
                _confirmed = true;
                if (_overlay.Close(UiOverlayCloseReason.Programmatic))
                {
                    _onConfirmed(selection);
                }
            }

            public void ConfirmEmptyIfUserClosed(UiOverlayCloseReason reason)
            {
                if (_confirmed || !IsEmptyTravelCloseReason(reason))
                {
                    return;
                }

                _confirmed = true;
                _onConfirmed(TravelCarrySelection.Empty);
            }

            private static bool IsEmptyTravelCloseReason(UiOverlayCloseReason reason)
            {
                return reason is UiOverlayCloseReason.CloseButton or UiOverlayCloseReason.EscapeKey;
            }

            private int GetSelectedMoney()
            {
                return Math.Clamp(ParseMoneyText(_moneyTextBox?.Text ?? string.Empty), 0, GetMoneyLimit());
            }

            private bool CanAddCard(int cardIndex)
            {
                return cardIndex >= 0
                    && cardIndex < GetSourceCards().Count
                    && _availableCardIndices.Contains(cardIndex)
                    && !_selectedCardIndices.Contains(cardIndex)
                    && _selectedCardIndices.Count < GetCardLimit();
            }

            private int GetMoneyLimit()
            {
                if (PlayerId >= _source.Money.Length)
                {
                    return 0;
                }

                int availableMoney = Math.Max(0, _source.Money[PlayerId]);
                return _owner._state.TravelCarryMoneyLimit == GameState.UnlimitedPossessionCarryLimit
                    ? availableMoney
                    : Math.Min(availableMoney, Math.Max(0, _owner._state.TravelCarryMoneyLimit));
            }

            private int GetCardLimit()
            {
                int availableCards = GetSourceCards().Count;
                return _owner._state.TravelCarryCardLimit == GameState.UnlimitedPossessionCarryLimit
                    ? availableCards
                    : Math.Min(availableCards, Math.Max(0, _owner._state.TravelCarryCardLimit));
            }

            private IReadOnlyList<Card> GetSourceCards()
            {
                return PlayerId >= 0 && PlayerId < _source.Cards.Length
                    ? _source.Cards[PlayerId]
                    : Array.Empty<Card>();
            }

            private List<Card> GetAvailableCards()
            {
                IReadOnlyList<Card> sourceCards = GetSourceCards();
                List<Card> cards = [];
                foreach (int cardIndex in _availableCardIndices)
                {
                    if (cardIndex >= 0 && cardIndex < sourceCards.Count)
                    {
                        cards.Add(sourceCards[cardIndex]);
                    }
                }

                return cards;
            }

            private void ResetAvailableCards()
            {
                _availableCardIndices.Clear();
                IReadOnlyList<Card> sourceCards = GetSourceCards();
                for (int i = 0; i < sourceCards.Count; ++i)
                {
                    _availableCardIndices.Add(i);
                }
            }

            private int GetSelectedRailCardIndex()
            {
                return TryGetSelectedRailCardIndex(out int cardIndex) ? cardIndex : -1;
            }

            private bool TryGetSelectedRailCardIndex(out int cardIndex)
            {
                cardIndex = -1;
                return _cardRailPresenter?.TryGetCardIndex(_owner.SelectedButton, out cardIndex) == true;
            }

            private string CreateTitleText()
            {
                return $"Choose to bring up to {FormatMoneyLimit(_owner._state.TravelCarryMoneyLimit)} and {FormatCardLimit(_owner._state.TravelCarryCardLimit)} along";
            }

            private static string FormatMoneyLimit(int limit)
            {
                return limit == GameState.UnlimitedPossessionCarryLimit
                    ? "unlimited money"
                    : $"${Math.Max(0, limit)}";
            }

            private static string FormatCardLimit(int limit)
            {
                if (limit == GameState.UnlimitedPossessionCarryLimit)
                {
                    return "unlimited cards";
                }

                int count = Math.Max(0, limit);
                return count == 1 ? "1 card" : $"{count} cards";
            }

            private void HandleOverlaySizeChanged(object sender, SizeChangedEventArgs e)
            {
                UpdateRootSize();
                UpdateCardRailWidth();
                _cardRailPresenter?.ApplyLayout();
            }

            private void UpdateRootSize()
            {
                if (_root == null || _overlay == null)
                {
                    return;
                }

                _root.Width = Math.Max(0.0, _overlay.ActualWidth);
                _root.Height = Math.Max(0.0, _overlay.ActualHeight);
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

            private double Scale(double value)
            {
                return value * UiScale;
            }

            private static Brush CreateSolidBrush(byte r, byte g, byte b)
            {
                SolidColorBrush brush = new(Color.FromRgb(r, g, b));
                brush.Freeze();
                return brush;
            }
        }
    }
}
