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
        public CardDisplayOverlaySurface ShowSharedPropertyCardOverlay(
            Board board,
            byte spaceIndex,
            IReadOnlyList<StreetCardActionSpec>? actionButtons = null,
            Action<UiOverlayCloseReason>? onClose = null,
            bool allowUserClose = true,
            bool selectInitialActionButton = true)
        {
            CardDisplayOverlaySurface surface = ShowCardDisplayOverlay(onClose, allowUserClose);
            if (TryAddSharedPropertyCardContent(surface, board, spaceIndex))
            {
                AddStreetActionButtons(surface, actionButtons, selectInitialActionButton);
            }

            return surface;
        }

        internal CardDisplayOverlaySurface ShowSharedPropertyCardOverlayInExistingOverlay(
            UiOverlay overlay,
            Board board,
            byte spaceIndex,
            IReadOnlyList<StreetCardActionSpec>? actionButtons = null,
            Action<UiOverlayCloseReason>? onClose = null,
            bool allowUserClose = true,
            bool selectInitialActionButton = true)
        {
            CardDisplayOverlaySurface surface = ShowCardDisplayOverlayInExistingOverlay(overlay, onClose, allowUserClose);
            if (TryAddSharedPropertyCardContent(surface, board, spaceIndex))
            {
                AddStreetActionButtons(surface, actionButtons, selectInitialActionButton);
            }

            return surface;
        }

        private bool TryAddSharedPropertyCardContent(CardDisplayOverlaySurface surface, Board board, byte spaceIndex)
        {
            Space space = _state.Spaces[spaceIndex];
            if (!IsSharedPropertyCategory(space.Category))
            {
                return false;
            }

            Grid contentRoot = new()
            {
                Background = Brushes.Transparent,
                IsHitTestVisible = false
            };

            StackPanel layout = new()
            {
                Orientation = Orientation.Vertical,
                Margin = new Thickness(
                    CardOverlayLayout.SharedPropertyContentHorizontalMargin,
                    CardOverlayLayout.SharedPropertyContentTopMargin,
                    CardOverlayLayout.SharedPropertyContentHorizontalMargin,
                    0.0),
                IsHitTestVisible = false
            };

            double contentWidth = CardOverlayLayout.CardWidth
                - 2.0 * CardOverlayLayout.CardHorizontalPadding
                - 2.0 * CardOverlayLayout.SharedPropertyContentHorizontalMargin;

            Canvas nameHost = new()
            {
                Width = contentWidth,
                Height = CardOverlayLayout.SharedPropertyNameHeight,
                IsHitTestVisible = false
            };
            TextBlock nameText = new()
            {
                Text = space.Name,
                FontFamily = new FontFamily("Segoe UI"),
                FontWeight = FontWeights.Bold,
                Foreground = BorderBlack,
                IsHitTestVisible = false
            };
            GameVisualDrawingHelpers.FitTextToBox(
                nameText,
                space.Name,
                contentWidth,
                CardOverlayLayout.SharedPropertyNameHeight,
                CardOverlayLayout.SharedPropertyNameFontSize,
                CardOverlayLayout.SharedPropertyNameMinFontSize,
                0.0,
                0.0);
            nameHost.Children.Add(nameText);
            layout.Children.Add(nameHost);

            double iconSize = CardOverlayLayout.CardWidth * CardOverlayLayout.SharedPropertyIconWidthRatio;
            Rectangle icon = new()
            {
                Width = iconSize,
                Height = iconSize,
                Fill = _spaceBrushFactory.DrawPropertyIcon(space.Category, 1, CardWhite[1]),
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0.0, CardOverlayLayout.SharedPropertyIconTopMargin, 0.0, 0.0),
                IsHitTestVisible = false
            };
            layout.Children.Add(icon);

            Grid infoGrid = CreateSharedPropertyInfoGrid(board, spaceIndex);
            infoGrid.Width = Math.Max(0.0, contentWidth - 2.0 * CardOverlayLayout.SharedPropertyInfoHorizontalInset);
            infoGrid.HorizontalAlignment = HorizontalAlignment.Center;
            double infoTopMargin = space.Category == SpaceCategory.Railroad
                ? CardOverlayLayout.SharedPropertyRailroadInfoTopMargin
                : CardOverlayLayout.SharedPropertyInfoTopMargin;
            infoGrid.Margin = new Thickness(0.0, infoTopMargin, 0.0, 0.0);
            layout.Children.Add(infoGrid);

            contentRoot.Children.Add(layout);
            surface.ContentCanvas.Children.Add(contentRoot);

            void UpdateContentRootSize()
            {
                contentRoot.Width = Math.Max(0.0, surface.ContentCanvas.ActualWidth);
                contentRoot.Height = Math.Max(0.0, surface.ContentCanvas.ActualHeight);
            }

            surface.ContentCanvas.SizeChanged += (_, _) => UpdateContentRootSize();
            UpdateContentRootSize();
            return true;
        }

        private Grid CreateSharedPropertyInfoGrid(Board board, byte spaceIndex)
        {
            Space space = _state.Spaces[spaceIndex];
            IReadOnlyList<int> values = space.Values;
            int rentRowCount = Math.Max(0, values.Count - 2);
            Grid grid = CreateTwoColumnGrid(2 + rentRowCount);

            string propertyLabel = space.Category == SpaceCategory.Railroad ? "Railroad Value:" : "Utility Value:";
            AddDetailRow(grid, 0, propertyLabel, GetSharedPropertyValue(values, 0), FontWeights.Normal, CardOverlayLayout.SharedPropertyDetailFontSize, CardOverlayLayout.SharedPropertyDetailRowSpacing);
            AddDetailRow(grid, 1, "Mortgage Value:", GetSharedPropertyValue(values, 1), FontWeights.Normal, CardOverlayLayout.SharedPropertyDetailFontSize, CardOverlayLayout.SharedPropertyDetailRowSpacing);

            int highlightedRentRow = GetHighlightedSharedPropertyRentRow(board, spaceIndex, rentRowCount);
            for (int i = 0; i < rentRowCount; ++i)
            {
                FontWeight fontWeight = highlightedRentRow == i ? FontWeights.Bold : FontWeights.Normal;
                int value = GetSharedPropertyValue(values, i + 2);

                if (space.Category == SpaceCategory.Railroad)
                {
                    string label = $"{i + 1} Railroad{(i == 0 ? string.Empty : "s")}:";
                    AddDetailRow(grid, i + 2, label, value, fontWeight, CardOverlayLayout.SharedPropertyDetailFontSize, CardOverlayLayout.SharedPropertyDetailRowSpacing);
                }
                else
                {
                    string label = $"{i + 1} Utilit{(i == 0 ? "y" : "ies")}:";
                    AddDetailTextRow(grid, i + 2, label, $"{value}x Roll", fontWeight, CardOverlayLayout.SharedPropertyDetailFontSize, CardOverlayLayout.SharedPropertyDetailRowSpacing);
                }
            }

            return grid;
        }

        private static int GetHighlightedSharedPropertyRentRow(Board board, byte spaceIndex, int rentRowCount)
        {
            if (spaceIndex >= board.State.BoardSize || board.Owners[spaceIndex] == 255 || board.PropertyValues[spaceIndex] == 0)
            {
                return -1;
            }

            int row = board.PropertyValues[spaceIndex] - 1;
            return row >= 0 && row < rentRowCount ? row : -1;
        }

        private static int GetSharedPropertyValue(IReadOnlyList<int> values, int index)
        {
            return index >= 0 && index < values.Count ? values[index] : 0;
        }

        private static bool IsSharedPropertyCategory(SpaceCategory category)
        {
            return category is SpaceCategory.Railroad
                or SpaceCategory.ElectricCompany
                or SpaceCategory.WaterWorks;
        }
    }
}
