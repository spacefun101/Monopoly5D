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
        public CardDisplayOverlaySurface ShowSpaceInfoCardOverlay(
            byte spaceIndex,
            Action<UiOverlayCloseReason>? onClose = null,
            bool allowUserClose = true)
        {
            if (spaceIndex >= _state.BoardSize)
            {
                return ShowCardDisplayOverlay(onClose, allowUserClose, reserveButtonArea: false);
            }

            Space space = _state.Spaces[spaceIndex];
            SizeChangedEventHandler? contentSizeChangedHandler = null;
            CardDisplayOverlaySurface? surface = null;

            surface = ShowCardDisplayOverlay(reason =>
            {
                if (surface != null && contentSizeChangedHandler != null)
                {
                    surface.ContentCanvas.SizeChanged -= contentSizeChangedHandler;
                    contentSizeChangedHandler = null;
                }

                onClose?.Invoke(reason);
            }, allowUserClose, reserveButtonArea: false);

            Grid contentRoot = new()
            {
                Background = Brushes.Transparent,
                IsHitTestVisible = false
            };

            StackPanel layout = new()
            {
                Orientation = Orientation.Vertical,
                Margin = new Thickness(
                    CardOverlayLayout.SpaceInfoContentHorizontalMargin,
                    CardOverlayLayout.SpaceInfoContentTopMargin,
                    CardOverlayLayout.SpaceInfoContentHorizontalMargin,
                    0.0),
                IsHitTestVisible = false
            };

            double contentWidth = CardOverlayLayout.CardWidth
                - 2.0 * CardOverlayLayout.CardHorizontalPadding
                - 2.0 * CardOverlayLayout.SpaceInfoContentHorizontalMargin;

            Canvas titleHost = new()
            {
                Width = contentWidth,
                Height = CardOverlayLayout.SpaceInfoTitleHeight,
                IsHitTestVisible = false
            };
            TextBlock titleText = new()
            {
                Text = space.Name,
                FontFamily = new FontFamily("Segoe UI"),
                FontWeight = FontWeights.Bold,
                Foreground = BorderBlack,
                IsHitTestVisible = false
            };
            GameVisualDrawingHelpers.FitTextToBox(
                titleText,
                space.Name,
                contentWidth,
                CardOverlayLayout.SpaceInfoTitleHeight,
                CardOverlayLayout.SpaceInfoTitleFontSize,
                CardOverlayLayout.SpaceInfoTitleMinFontSize,
                0.0,
                0.0);
            titleHost.Children.Add(titleText);
            layout.Children.Add(titleHost);

            double iconSize = CardOverlayLayout.CardWidth * CardOverlayLayout.SpaceInfoIconWidthRatio;
            Rectangle icon = new()
            {
                Width = iconSize,
                Height = iconSize,
                Fill = _spaceBrushFactory.DrawSpaceIcon(space.Category, 1, CardWhite[1]),
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0.0, CardOverlayLayout.SpaceInfoIconTopMargin, 0.0, 0.0),
                IsHitTestVisible = false
            };
            layout.Children.Add(icon);

            TextBlock description = new()
            {
                Width = Math.Max(0.0, contentWidth - 2.0 * CardOverlayLayout.SpaceInfoDescriptionHorizontalInset),
                Text = GetSpaceInfoDescription(space),
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = CardOverlayLayout.SpaceInfoDescriptionFontSize,
                LineHeight = CardOverlayLayout.SpaceInfoDescriptionLineHeight,
                TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Left,
                Foreground = BorderBlack,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0.0, CardOverlayLayout.SpaceInfoDescriptionTopMargin, 0.0, 0.0),
                IsHitTestVisible = false
            };
            layout.Children.Add(description);

            contentRoot.Children.Add(layout);
            surface.ContentCanvas.Children.Add(contentRoot);

            void UpdateContentRootSize()
            {
                if (surface == null)
                {
                    return;
                }

                contentRoot.Width = Math.Max(0.0, surface.ContentCanvas.ActualWidth);
                contentRoot.Height = Math.Max(0.0, surface.ContentCanvas.ActualHeight);
            }

            contentSizeChangedHandler = (_, _) => UpdateContentRootSize();
            surface.ContentCanvas.SizeChanged += contentSizeChangedHandler;
            UpdateContentRootSize();
            return surface;
        }

        private static string GetSpaceInfoDescription(Space space)
        {
            IReadOnlyList<int> values = space.Values;
            return space.Category switch
            {
                SpaceCategory.Chance => $"Draw a {space.Name} card and resolve its effect.",
                SpaceCategory.CommunityChest => $"Draw a {space.Name} card and resolve its effect.",
                SpaceCategory.Go => $"Pass {space.Name}: collect {FormatMoney(GetSpaceInfoValue(values, 0))}.\nLand here: collect {FormatMoney(GetSpaceInfoValue(values, 1))}.",
                SpaceCategory.Crime => $"If another player is absent from this board, steal {FormatMoney(GetSpaceInfoValue(values, 1))} from one absent player.\nIf no one is absent, pay {FormatMoney(GetSpaceInfoValue(values, 0))}.",
                SpaceCategory.Jail => $"Move directly to {space.Name}.\nStay for up to {GetSpaceInfoValue(values, 0)} turns.\nWhen the timer expires, pay {FormatMoney(GetSpaceInfoValue(values, 2))}.",
                SpaceCategory.TimeMachine => $"Roll {GetSpaceInfoValue(values, 0)} die.\nTravel that many boards into the past.",
                SpaceCategory.MultiversePortal => "Travel to another timeline.",
                SpaceCategory.TravelToTheFuture => $"Roll {GetSpaceInfoValue(values, 0)} die.\nPay {FormatMoney(GetSpaceInfoValue(values, 1))} per step rolled, then travel that many boards into the future.",
                _ => "No special effect."
            };
        }

        private static int GetSpaceInfoValue(IReadOnlyList<int> values, int index)
        {
            return index >= 0 && index < values.Count ? values[index] : 0;
        }
    }
}
