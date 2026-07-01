using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Monopoly5D
{
    internal sealed partial class GameVisuals
    {
        private readonly record struct CardRailStyle(
            double CardWidth,
            double CardHeight,
            double CardBaseTop,
            double CardPopupTop,
            double CardBorderThickness,
            double CardCornerRadius,
            double CardHoverScale,
            double CardStepGap);

        private sealed class CardRailPresenter : IDisposable
        {
            private readonly GameVisuals _owner;
            private readonly Canvas _canvas;
            private readonly CardRailStyle _style;
            private readonly bool _registerUiButtons;
            private readonly Func<int>? _selectedCardIndexProvider;
            private readonly Action<Card, int>? _cardClicked;
            private readonly List<GameButton> _cardButtons = [];

            private int _frontCardIndex = -1;
            private int _hoveredCardIndex = -1;

            public CardRailPresenter(
                GameVisuals owner,
                Canvas canvas,
                CardRailStyle style,
                bool registerUiButtons,
                Func<int>? selectedCardIndexProvider = null,
                Action<Card, int>? cardClicked = null)
            {
                _owner = owner;
                _canvas = canvas;
                _style = style;
                _registerUiButtons = registerUiButtons;
                _selectedCardIndexProvider = selectedCardIndexProvider;
                _cardClicked = cardClicked;
            }

            public IReadOnlyList<GameButton> Buttons => _cardButtons;
            public int CardCount => _cardButtons.Count;
            public int FrontCardIndex
            {
                get => _frontCardIndex;
                set => _frontCardIndex = value;
            }

            public void Rebuild(IReadOnlyList<Card> cards, int preferredFrontCardIndex = -1)
            {
                _hoveredCardIndex = -1;
                ClearButtons();

                _frontCardIndex = cards.Count <= 0
                    ? -1
                    : Math.Clamp(preferredFrontCardIndex < 0 ? 0 : preferredFrontCardIndex, 0, cards.Count - 1);

                for (int i = 0; i < cards.Count; ++i)
                {
                    int cardIndex = i;
                    Card railCard = cards[i];
                    GameButton card = CreateCardButton(railCard.VisualKind);
                    card.Visual.MouseEnter += (_, _) =>
                    {
                        _hoveredCardIndex = cardIndex;
                        ApplyLayout();
                    };
                    card.Visual.MouseLeave += (_, _) =>
                    {
                        if (_hoveredCardIndex == cardIndex)
                        {
                            int selectedCardIndex = GetSelectedCardIndex();
                            _frontCardIndex = selectedCardIndex >= 0 ? selectedCardIndex : cardIndex;
                            _hoveredCardIndex = -1;
                            ApplyLayout();
                        }
                    };
                    card.Clicked += _ => _cardClicked?.Invoke(railCard, cardIndex);

                    if (_registerUiButtons)
                    {
                        _owner.RegisterUiSelectableButton(card);
                    }

                    _canvas.Children.Add(card.Visual);
                    _cardButtons.Add(card);
                }

                ApplyLayout();
            }

            public void ApplyLayout()
            {
                int count = _cardButtons.Count;
                if (count == 0)
                {
                    return;
                }

                double railWidth = _canvas.Width > 0.0 ? _canvas.Width : _canvas.ActualWidth;
                double step = count <= 1
                    ? 0.0
                    : Math.Min(_style.CardWidth + _style.CardStepGap, (railWidth - _style.CardWidth) / (count - 1));
                double occupiedWidth = _style.CardWidth + step * Math.Max(0, count - 1);
                double startX = Math.Max(0.0, (railWidth - occupiedWidth) / 2.0);
                int poppedCardIndex = GetPoppedCardIndex();

                for (int i = 0; i < count; ++i)
                {
                    GameButton card = _cardButtons[i];
                    double x = startX + i * step;
                    double y = poppedCardIndex == i ? _style.CardPopupTop : _style.CardBaseTop;

                    Canvas.SetLeft(card.Visual, x);
                    Canvas.SetTop(card.Visual, y);
                    double scale = poppedCardIndex == i ? _style.CardHoverScale : 1.0;
                    card.Visual.RenderTransform = new ScaleTransform(scale, scale);
                    Panel.SetZIndex(card.Visual, GetCardZIndex(i, count, poppedCardIndex));
                }
            }

            public bool TryGetCardIndex(GameButton? button, out int cardIndex)
            {
                cardIndex = button == null ? -1 : _cardButtons.IndexOf(button);
                return cardIndex >= 0;
            }

            public GameButton? GetButtonAt(int cardIndex)
            {
                return cardIndex >= 0 && cardIndex < _cardButtons.Count ? _cardButtons[cardIndex] : null;
            }

            public bool TrySelectAdjacent(GameButton? currentButton, int direction, int step = 1)
            {
                if (_cardButtons.Count == 0)
                {
                    return false;
                }

                int currentIndex = currentButton == null ? -1 : _cardButtons.IndexOf(currentButton);
                int nextIndex;
                if (currentIndex < 0)
                {
                    nextIndex = direction >= 0 ? 0 : _cardButtons.Count - 1;
                }
                else
                {
                    nextIndex = currentIndex;
                    for (int i = 0; i < Math.Max(1, step); ++i)
                    {
                        nextIndex = WrapIndex(nextIndex + direction, _cardButtons.Count);
                    }
                }

                _frontCardIndex = nextIndex;
                _owner.SetSelectedButton(_cardButtons[nextIndex]);
                ApplyLayout();
                return true;
            }

            public int GetTopCardIndex()
            {
                if (_hoveredCardIndex >= 0 && _hoveredCardIndex < _cardButtons.Count)
                {
                    return _hoveredCardIndex;
                }

                if (_frontCardIndex >= 0 && _frontCardIndex < _cardButtons.Count)
                {
                    return _frontCardIndex;
                }

                return _cardButtons.Count > 0 ? 0 : -1;
            }

            public void Dispose()
            {
                ClearButtons();
            }

            private void ClearButtons()
            {
                foreach (GameButton button in _cardButtons)
                {
                    if (_registerUiButtons)
                    {
                        _owner.UnregisterSelectableButton(button);
                    }

                    _canvas.Children.Remove(button.Visual);
                    button.Dispose();
                }

                _cardButtons.Clear();
            }

            private GameButton CreateCardButton(CardVisualKind visualKind)
            {
                Rectangle shape = new()
                {
                    Width = _style.CardWidth,
                    Height = _style.CardHeight,
                    RadiusX = _style.CardCornerRadius,
                    RadiusY = _style.CardCornerRadius,
                    Stroke = Brushes.Transparent,
                    StrokeThickness = 0.0,
                    SnapsToDevicePixels = true,
                    RenderTransformOrigin = new Point(0.5, 1.0)
                };

                return new GameButton(shape, CreateCardBrushes(visualKind));
            }

            private Brush[] CreateCardBrushes(CardVisualKind visualKind)
            {
                Brush[] buttonBrushes = new Brush[3];

                for (int i = 0; i < buttonBrushes.Length; ++i)
                {
                    buttonBrushes[i] = _owner.CreateCardFaceBrush(
                        visualKind,
                        _style.CardWidth,
                        _style.CardHeight,
                        _style.CardBorderThickness,
                        _style.CardCornerRadius,
                        (byte)i);
                }

                return buttonBrushes;
            }

            private int GetSelectedCardIndex()
            {
                return _selectedCardIndexProvider?.Invoke() ?? -1;
            }

            private int GetPoppedCardIndex()
            {
                if (_hoveredCardIndex >= 0 && _hoveredCardIndex < _cardButtons.Count)
                {
                    return _hoveredCardIndex;
                }

                int selectedCardIndex = GetSelectedCardIndex();
                return selectedCardIndex >= 0 && selectedCardIndex < _cardButtons.Count ? selectedCardIndex : -1;
            }

            private int GetCardZIndex(int index, int count, int poppedCardIndex)
            {
                if (poppedCardIndex < 0)
                {
                    if (index == _frontCardIndex)
                    {
                        return 1000;
                    }

                    if (_frontCardIndex >= 0)
                    {
                        if (index < _frontCardIndex)
                        {
                            return 200 + index;
                        }

                        return 200 + (count - index);
                    }

                    return 300 - index;
                }

                if (index == poppedCardIndex)
                {
                    return 1000;
                }

                if (index < poppedCardIndex)
                {
                    return 200 + index;
                }

                return 200 + (count - index);
            }

            private static int WrapIndex(int index, int count)
            {
                return (index % count + count) % count;
            }
        }
    }
}
