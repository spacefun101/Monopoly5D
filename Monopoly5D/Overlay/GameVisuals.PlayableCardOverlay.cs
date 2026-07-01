using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Monopoly5D
{
    internal sealed partial class GameVisuals
    {
        private CardRailPresenter? _activeCardChoiceRailPresenter;

        public CardDisplayOverlaySurface ShowPlayableCardOverlay(
            Card card,
            Action<UiOverlayCloseReason>? onClose = null,
            bool allowUserClose = true,
            bool reserveButtonArea = false)
        {
            CardDisplayOverlaySurface surface = ShowCardDisplayOverlay(onClose, allowUserClose, reserveButtonArea);
            AddPlayableCardContent(surface, card);
            return surface;
        }

        public CardDisplayOverlaySurface ShowHeldCardOverlay(
            Card card,
            Action onPlay,
            bool isPlayDeactivated,
            Action<UiOverlayCloseReason>? onClose = null,
            bool allowUserClose = true)
        {
            CardDisplayOverlaySurface surface = ShowPlayableCardOverlay(
                card,
                onClose,
                allowUserClose,
                reserveButtonArea: true);
            AddStreetActionButtons(surface, [new StreetCardActionSpec("Play", StreetActionButtonKind.Play, onPlay, isPlayDeactivated)]);
            return surface;
        }

        internal CardDisplayOverlaySurface ShowPlayableCardOverlayInExistingOverlay(
            UiOverlay overlay,
            Card card,
            Action<UiOverlayCloseReason>? onClose = null,
            bool allowUserClose = true,
            bool reserveButtonArea = false)
        {
            CardDisplayOverlaySurface surface = ShowCardDisplayOverlayInExistingOverlay(overlay, onClose, allowUserClose, reserveButtonArea);
            AddPlayableCardContent(surface, card);
            return surface;
        }

        internal CardDisplayOverlaySurface ShowHeldCardOverlayInExistingOverlay(
            UiOverlay overlay,
            Card card,
            Action onPlay,
            bool isPlayDeactivated,
            Action<UiOverlayCloseReason>? onClose = null,
            bool allowUserClose = true)
        {
            CardDisplayOverlaySurface surface = ShowPlayableCardOverlayInExistingOverlay(
                overlay,
                card,
                onClose,
                allowUserClose,
                reserveButtonArea: true);
            AddStreetActionButtons(surface, [new StreetCardActionSpec("Play", StreetActionButtonKind.Play, onPlay, isPlayDeactivated)]);
            return surface;
        }

        public void ShowCardChoiceOverlay(
            IReadOnlyList<Card> cards,
            string title,
            Action<Card> onSelected,
            bool allowUserClose = true)
        {
            if (cards.Count == 0)
            {
                return;
            }

            UiOverlay? overlay = null;
            Grid? root = null;
            Canvas? railCanvas = null;
            CardRailPresenter? railPresenter = null;
            SizeChangedEventHandler? sizeChangedHandler = null;

            overlay = ShowUiOverlay(reason =>
            {
                if (overlay != null && sizeChangedHandler != null)
                {
                    overlay.SizeChanged -= sizeChangedHandler;
                    sizeChangedHandler = null;
                }

                if (ReferenceEquals(_activeCardChoiceRailPresenter, railPresenter))
                {
                    _activeCardChoiceRailPresenter = null;
                }

                railPresenter?.Dispose();
                railPresenter = null;
                if (overlay != null && root != null)
                {
                    overlay.Children.Remove(root);
                }

                root = null;
            }, allowUserClose);

            root = new Grid
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch,
                Background = Brushes.Transparent
            };

            Border titlePill = CreateCardChoiceTitle(title);
            root.Children.Add(titlePill);

            railCanvas = new Canvas
            {
                Width = 900.0,
                Height = 270.0,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Background = Brushes.Transparent,
                ClipToBounds = false
            };
            root.Children.Add(railCanvas);
            overlay.Children.Add(root);

            railPresenter = new CardRailPresenter(
                this,
                railCanvas,
                new CardRailStyle(145.0, 216.0, 36.0, 0.0, 4.0, 14.0, 1.0, 20.0),
                registerUiButtons: true,
                cardClicked: (card, _) =>
                {
                    if (overlay?.Close(UiOverlayCloseReason.Programmatic) == true)
                    {
                        onSelected(card);
                    }
                });
            railPresenter.Rebuild(cards);
            _activeCardChoiceRailPresenter = railPresenter;
            SetSelectedButton(railPresenter.GetButtonAt(0));

            void UpdateRootSize()
            {
                if (overlay == null || root == null || railCanvas == null)
                {
                    return;
                }

                root.Width = Math.Max(0.0, overlay.ActualWidth);
                root.Height = Math.Max(0.0, overlay.ActualHeight);
                railCanvas.Width = Math.Min(900.0, Math.Max(320.0, root.Width - 180.0));
                railPresenter?.ApplyLayout();
            }

            sizeChangedHandler = (_, _) => UpdateRootSize();
            overlay.SizeChanged += sizeChangedHandler;
            UpdateRootSize();
        }

        private bool TryHandleActiveCardChoiceSelectionKey(Key key, ModifierKeys modifiers)
        {
            if (_activeCardChoiceRailPresenter == null)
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

            int step = modifiers.HasFlag(ModifierKeys.Shift) ? 5 : 1;
            return _activeCardChoiceRailPresenter.TrySelectAdjacent(SelectedButton, direction, step);
        }

        private Border CreateCardChoiceTitle(string title)
        {
            TextBlock titleText = new()
            {
                Text = title,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 48.0,
                FontWeight = FontWeights.Bold,
                Foreground = LogoWhite[2],
                TextAlignment = TextAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
                IsHitTestVisible = false
            };

            return new Border
            {
                Child = titleText,
                Background = CreatePlayableCardTitleBackdropBrush(),
                CornerRadius = new CornerRadius(34.0),
                Padding = new Thickness(28.0, 10.0, 28.0, 14.0),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0.0, 58.0, 0.0, 0.0),
                MaxWidth = 1000.0,
                IsHitTestVisible = false
            };
        }

        private Brush CreatePlayableCardTitleBackdropBrush()
        {
            SolidColorBrush brush = UsesLightBackgrounds
                ? new SolidColorBrush(Color.FromArgb(184, 255, 255, 255))
                : new SolidColorBrush(Color.FromArgb(184, 0, 0, 0));
            brush.Freeze();
            return brush;
        }

        private void AddPlayableCardContent(CardDisplayOverlaySurface surface, Card card)
        {
            Grid contentRoot = new()
            {
                Background = Brushes.Transparent,
                IsHitTestVisible = false
            };

            StackPanel layout = new()
            {
                Orientation = Orientation.Vertical,
                Margin = new Thickness(
                    CardOverlayLayout.PlayableCardContentHorizontalMargin,
                    CardOverlayLayout.PlayableCardContentTopMargin,
                    CardOverlayLayout.PlayableCardContentHorizontalMargin,
                    0.0),
                IsHitTestVisible = false
            };

            double contentWidth = CardOverlayLayout.CardWidth
                - 2.0 * CardOverlayLayout.CardHorizontalPadding
                - 2.0 * CardOverlayLayout.PlayableCardContentHorizontalMargin;

            AddPlayableCardTitle(layout, card, contentWidth);
            AddPlayableCardIcon(layout, card.VisualKind);
            AddPlayableCardDescription(layout, card, contentWidth);

            contentRoot.Children.Add(layout);
            surface.ContentCanvas.Children.Add(contentRoot);

            void UpdateContentRootSize()
            {
                contentRoot.Width = Math.Max(0.0, surface.ContentCanvas.ActualWidth);
                contentRoot.Height = Math.Max(0.0, surface.ContentCanvas.ActualHeight);
            }

            surface.ContentCanvas.SizeChanged += (_, _) => UpdateContentRootSize();
            UpdateContentRootSize();
        }

        private void AddPlayableCardTitle(StackPanel layout, Card card, double contentWidth)
        {
            string title = card.Title;
            Canvas titleHost = new()
            {
                Width = contentWidth,
                Height = CardOverlayLayout.PlayableCardTitleHeight,
                IsHitTestVisible = false
            };
            TextBlock titleText = new()
            {
                Text = title,
                FontFamily = new FontFamily("Segoe UI"),
                FontWeight = FontWeights.Bold,
                Foreground = BorderBlack,
                IsHitTestVisible = false
            };
            GameVisualDrawingHelpers.FitTextToBox(
                titleText,
                title,
                contentWidth,
                CardOverlayLayout.PlayableCardTitleHeight,
                CardOverlayLayout.PlayableCardTitleFontSize,
                CardOverlayLayout.PlayableCardTitleMinFontSize,
                0.0,
                0.0);
            titleHost.Children.Add(titleText);
            layout.Children.Add(titleHost);
        }

        private void AddPlayableCardIcon(StackPanel layout, CardVisualKind visualKind)
        {
            double iconSize = CardOverlayLayout.CardWidth * CardOverlayLayout.PlayableCardIconWidthRatio;
            Rectangle iconSlot = new()
            {
                Width = iconSize,
                Height = iconSize,
                Fill = CreatePlayableCardIconBrush(visualKind, iconSize, iconSize),
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0.0, CardOverlayLayout.PlayableCardIconTopMargin, 0.0, 0.0),
                IsHitTestVisible = false
            };
            layout.Children.Add(iconSlot);
        }

        private void AddPlayableCardDescription(StackPanel layout, Card card, double contentWidth)
        {
            TextBlock description = new()
            {
                Width = Math.Max(0.0, contentWidth - 2.0 * CardOverlayLayout.PlayableCardDescriptionHorizontalInset),
                Text = GetPlayableCardDescription(card),
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = CardOverlayLayout.PlayableCardDescriptionFontSize,
                LineHeight = CardOverlayLayout.PlayableCardDescriptionLineHeight,
                TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Left,
                Foreground = BorderBlack,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0.0, CardOverlayLayout.PlayableCardDescriptionTopMargin, 0.0, 0.0),
                IsHitTestVisible = false
            };
            layout.Children.Add(description);
        }

        private static string GetPlayableCardDescription(Card card)
        {
            return card.VisualKind switch
            {
                CardVisualKind.EmptyTest => card.Description,
                _ => card.Description
            };
        }
    }
}
