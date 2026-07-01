using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Monopoly5D
{
    internal enum StreetActionButtonKind
    {
        Leave,
        Buy,
        Auction,
        BuyHouse,
        UpgradeBlock,
        PayMortgage,
        Mortgage,
        SellHouse,
        GoToProperty,
        Offer,
        Request,
        View,
        Play,
        TakeBack,
        Give
    }

    internal sealed class StreetCardActionSpec
    {
        public StreetCardActionSpec(string text, StreetActionButtonKind kind, Action? onClick = null, bool isDeactivated = false)
        {
            Text = text;
            Kind = kind;
            OnClick = onClick;
            IsDeactivated = isDeactivated;
        }

        public string Text { get; }
        public StreetActionButtonKind Kind { get; }
        public Action? OnClick { get; }
        public bool IsDeactivated { get; }
    }

    internal sealed partial class GameVisuals
    {
        public CardDisplayOverlaySurface ShowStreetCardOverlay(
            Board board,
            byte spaceIndex,
            IReadOnlyList<StreetCardActionSpec>? actionButtons = null,
            Action<UiOverlayCloseReason>? onClose = null,
            bool allowUserClose = true,
            bool selectInitialActionButton = true)
        {
            CardDisplayOverlaySurface surface = ShowCardDisplayOverlay(onClose, allowUserClose);
            if (TryAddStreetCardContent(surface, board, spaceIndex))
            {
                AddStreetActionButtons(surface, actionButtons, selectInitialActionButton);
            }

            return surface;
        }

        internal CardDisplayOverlaySurface ShowStreetCardOverlayInExistingOverlay(
            UiOverlay overlay,
            Board board,
            byte spaceIndex,
            IReadOnlyList<StreetCardActionSpec>? actionButtons = null,
            Action<UiOverlayCloseReason>? onClose = null,
            bool allowUserClose = true,
            bool selectInitialActionButton = true)
        {
            CardDisplayOverlaySurface surface = ShowCardDisplayOverlayInExistingOverlay(overlay, onClose, allowUserClose);
            if (TryAddStreetCardContent(surface, board, spaceIndex))
            {
                AddStreetActionButtons(surface, actionButtons, selectInitialActionButton);
            }

            return surface;
        }

        private bool TryAddStreetCardContent(CardDisplayOverlaySurface surface, Board board, byte spaceIndex)
        {
            const int StreetPriceIndex = 0;
            const int MortgageValueIndex = 1;
            const int BaseRentIndex = 2;
            const int BlockRentIndex = 3;
            const int OneHouseRentIndex = 4;
            const int TwoHouseRentIndex = 5;
            const int ThreeHouseRentIndex = 6;
            const int FourHouseRentIndex = 7;
            const int HotelRentIndex = 8;
            const int HouseCostIndex = 9;
            const int HouseSellPriceIndex = 10;

            Space space = _state.Spaces[spaceIndex];
            if (!IsStreetCategory(space.Category))
            {
                return false;
            }

            Brush headerFill = GetStreetHeaderBrush(space.Category);
            Brush headerTextBrush = IsDarkBrush(headerFill) ? CardWhite[2] : BorderBlack;
            IReadOnlyList<int> values = space.Values;
            int houseCost = values.Count > HouseCostIndex ? values[HouseCostIndex] : 0;
            int houseSellPrice = values.Count > HouseSellPriceIndex ? values[HouseSellPriceIndex] : houseCost / 2;
            int highlightedRentRow = GetHighlightedStreetRentRow(board, spaceIndex);

            Grid contentRoot = new()
            {
                Background = Brushes.Transparent,
                IsHitTestVisible = false
            };

            StackPanel layout = new()
            {
                Orientation = Orientation.Vertical,
                Margin = new Thickness(
                    CardOverlayLayout.StreetContentHorizontalMargin,
                    CardOverlayLayout.StreetContentTopMargin,
                    CardOverlayLayout.StreetContentHorizontalMargin,
                    CardOverlayLayout.StreetContentBottomMargin),
                IsHitTestVisible = false
            };

            Border header = new()
            {
                Height = CardOverlayLayout.StreetHeaderHeight,
                Background = headerFill,
                BorderBrush = BorderBlack,
                BorderThickness = new Thickness(CardOverlayLayout.StreetHeaderBorderThickness),
                CornerRadius = new CornerRadius(CardOverlayLayout.StreetHeaderCornerRadius),
                Padding = new Thickness(
                    CardOverlayLayout.StreetHeaderHorizontalPadding,
                    CardOverlayLayout.StreetHeaderVerticalPadding,
                    CardOverlayLayout.StreetHeaderHorizontalPadding,
                    CardOverlayLayout.StreetHeaderVerticalPadding),
                SnapsToDevicePixels = true,
                IsHitTestVisible = false
            };

            StackPanel headerTextStack = new()
            {
                Orientation = Orientation.Vertical,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                IsHitTestVisible = false
            };
            headerTextStack.Children.Add(new TextBlock
            {
                Text = "TITLE DEED",
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = CardOverlayLayout.StreetHeaderTitleFontSize,
                FontWeight = FontWeights.SemiBold,
                Foreground = headerTextBrush,
                HorizontalAlignment = HorizontalAlignment.Center,
                TextAlignment = TextAlignment.Center,
                IsHitTestVisible = false
            });
            headerTextStack.Children.Add(new TextBlock
            {
                Text = space.Name,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = CardOverlayLayout.StreetHeaderNameFontSize,
                FontWeight = FontWeights.Bold,
                Foreground = headerTextBrush,
                HorizontalAlignment = HorizontalAlignment.Center,
                TextAlignment = TextAlignment.Center,
                IsHitTestVisible = false
            });
            header.Child = headerTextStack;
            layout.Children.Add(header);

            Grid detailGrid = CreateTwoColumnGrid(4);
            AddDetailRow(detailGrid, 0, "Street Value:", values[StreetPriceIndex], FontWeights.Normal, CardOverlayLayout.StreetDetailFontSize, CardOverlayLayout.StreetRowSpacing);
            AddDetailRow(detailGrid, 1, "Mortgage Value:", values[MortgageValueIndex], FontWeights.Normal, CardOverlayLayout.StreetDetailFontSize, CardOverlayLayout.StreetRowSpacing);
            AddDetailRow(detailGrid, 2, "House Cost:", houseCost, FontWeights.Normal, CardOverlayLayout.StreetDetailFontSize, CardOverlayLayout.StreetRowSpacing);
            AddDetailRow(detailGrid, 3, "House Sell Value:", houseSellPrice, FontWeights.Normal, CardOverlayLayout.StreetDetailFontSize, CardOverlayLayout.StreetRowSpacing);
            detailGrid.Margin = new Thickness(0.0, CardOverlayLayout.StreetSectionSpacing, 0.0, 0.0);
            layout.Children.Add(detailGrid);

            Grid rentGrid = CreateTwoColumnGrid(7);
            rentGrid.Margin = new Thickness(0.0, CardOverlayLayout.StreetSectionSpacing, 0.0, 0.0);
            AddDetailRow(rentGrid, 0, "Base Rent:", values[BaseRentIndex], highlightedRentRow == 0 ? FontWeights.Bold : FontWeights.Normal, CardOverlayLayout.StreetDetailFontSize, CardOverlayLayout.StreetRowSpacing);
            AddDetailRow(rentGrid, 1, "Block Rent:", values[BlockRentIndex], highlightedRentRow == 1 ? FontWeights.Bold : FontWeights.Normal, CardOverlayLayout.StreetDetailFontSize, CardOverlayLayout.StreetRowSpacing);
            AddDetailRow(rentGrid, 2, "1 House:", values[OneHouseRentIndex], highlightedRentRow == 2 ? FontWeights.Bold : FontWeights.Normal, CardOverlayLayout.StreetDetailFontSize, CardOverlayLayout.StreetRowSpacing);
            AddDetailRow(rentGrid, 3, "2 Houses:", values[TwoHouseRentIndex], highlightedRentRow == 3 ? FontWeights.Bold : FontWeights.Normal, CardOverlayLayout.StreetDetailFontSize, CardOverlayLayout.StreetRowSpacing);
            AddDetailRow(rentGrid, 4, "3 Houses:", values[ThreeHouseRentIndex], highlightedRentRow == 4 ? FontWeights.Bold : FontWeights.Normal, CardOverlayLayout.StreetDetailFontSize, CardOverlayLayout.StreetRowSpacing);
            AddDetailRow(rentGrid, 5, "4 Houses:", values[FourHouseRentIndex], highlightedRentRow == 5 ? FontWeights.Bold : FontWeights.Normal, CardOverlayLayout.StreetDetailFontSize, CardOverlayLayout.StreetRowSpacing);
            AddDetailRow(rentGrid, 6, "With Hotel:", values[HotelRentIndex], highlightedRentRow == 6 ? FontWeights.Bold : FontWeights.Normal, CardOverlayLayout.StreetDetailFontSize, CardOverlayLayout.StreetRowSpacing);
            layout.Children.Add(rentGrid);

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

        private void AddStreetActionButtons(
            CardDisplayOverlaySurface surface,
            IReadOnlyList<StreetCardActionSpec>? actionButtons,
            bool selectInitialActionButton = true)
        {
            if (actionButtons == null || actionButtons.Count == 0)
            {
                return;
            }

            bool useWideSingleButton = actionButtons.Count == 1;
            GameButton? firstButton = null;
            GameButton? preferredButton = null;
            GameButton? buyButton = null;

            for (int i = 0; i < actionButtons.Count && i < 3; ++i)
            {
                StreetCardActionSpec actionButton = actionButtons[i];
                GameButton button = CreateStreetActionButton(actionButton, useWideSingleButton);
                button.Clicked += _ =>
                {
                    if (surface.Close(UiOverlayCloseReason.Programmatic))
                    {
                        actionButton.OnClick?.Invoke();
                    }
                };

                surface.AddButton(button, horizontalMargin: CardOverlayLayout.StreetActionButtonHorizontalMargin);
                firstButton ??= button;
                if (!actionButton.IsDeactivated)
                {
                    preferredButton ??= button;
                }
                if (actionButton.Kind == StreetActionButtonKind.Buy)
                {
                    buyButton = button;
                }
            }

            surface.SetDefaultButton(buyButton ?? preferredButton ?? firstButton);
            if (selectInitialActionButton)
            {
                surface.SelectDefaultButton();
            }
            else
            {
                SetSelectedButton(null);
            }
        }

        private GameButton CreateStreetActionButton(StreetCardActionSpec action, bool useWideButton = false)
        {
            Brush[] buttonBrushes = GetStreetActionBrushes(action.Kind);
            double buttonWidth = useWideButton
                ? CardOverlayLayout.CardWidth * CardOverlayLayout.SharedPropertySingleButtonWidthRatio
                : CardOverlayLayout.StreetActionButtonWidth;

            Rectangle shape = new()
            {
                Width = buttonWidth,
                Height = CardOverlayLayout.StreetActionButtonHeight,
                RadiusX = CardOverlayLayout.StreetActionButtonCornerRadius,
                RadiusY = CardOverlayLayout.StreetActionButtonCornerRadius,
                Stroke = BorderBlack,
                StrokeThickness = CardOverlayLayout.StreetActionButtonBorderThickness,
                SnapsToDevicePixels = true
            };

            TextBlock label = new()
            {
                Text = action.Text,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = CardOverlayLayout.StreetActionButtonFontSize,
                FontWeight = FontWeights.Bold,
                Foreground = BorderBlack
            };
            GameVisualDrawingHelpers.FitTextToBox(
                label,
                action.Text,
                buttonWidth,
                CardOverlayLayout.StreetActionButtonHeight,
                CardOverlayLayout.StreetActionButtonFontSize,
                CardOverlayLayout.StreetActionButtonMinFontSize,
                CardOverlayLayout.StreetActionButtonTextHorizontalPadding,
                CardOverlayLayout.StreetActionButtonTextVerticalPadding);

            GameButton button = new(shape, buttonBrushes, [label])
            {
                IsDeactivated = action.IsDeactivated
            };
            return button;
        }

        private Brush[] GetStreetActionBrushes(StreetActionButtonKind kind)
        {
            return kind switch
            {
                StreetActionButtonKind.Leave => StreetLeaveGray,
                StreetActionButtonKind.Buy => StreetBuyOrange,
                StreetActionButtonKind.Auction => StreetAuctionBlue,
                StreetActionButtonKind.BuyHouse => StreetBuyOrange,
                StreetActionButtonKind.UpgradeBlock => StreetBlockGold,
                StreetActionButtonKind.PayMortgage => StreetMortgageIndigo,
                StreetActionButtonKind.Mortgage => StreetMortgageIndigo,
                StreetActionButtonKind.SellHouse => StreetSellBlue,
                StreetActionButtonKind.GoToProperty => PortfolioYellow,
                StreetActionButtonKind.Offer => TradeGreen,
                StreetActionButtonKind.Request => StreetBlockGold,
                StreetActionButtonKind.View => StreetAuctionBlue,
                StreetActionButtonKind.Play => TradeGreen,
                StreetActionButtonKind.TakeBack => StreetAuctionBlue,
                StreetActionButtonKind.Give => TradeGreen,
                _ => StreetLeaveGray
            };
        }

        private static bool IsStreetCategory(SpaceCategory category)
        {
            return category <= SpaceCategory.DarkBlueStreet;
        }

        private Brush GetStreetHeaderBrush(SpaceCategory category)
        {
            return IsStreetCategory(category) ? StreetColors[(int)category][1] : CardWhite[1];
        }

        private static bool IsDarkBrush(Brush brush)
        {
            if (brush is not SolidColorBrush solidColorBrush)
            {
                return false;
            }

            Color color = solidColorBrush.Color;
            double luminance = (0.2126 * color.R + 0.7152 * color.G + 0.0722 * color.B) / 255.0;
            return luminance < 0.5;
        }

        private static int GetHighlightedStreetRentRow(Board board, byte spaceIndex)
        {
            if (spaceIndex >= board.State.BoardSize || board.Owners[spaceIndex] == 255 || board.PropertyValues[spaceIndex] == 0)
            {
                return -1;
            }

            int row = board.PropertyValues[spaceIndex] - 1;
            return row is >= 0 and <= 6 ? row : -1;
        }

        private static Grid CreateTwoColumnGrid(int rowCount)
        {
            Grid grid = new()
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Top,
                IsHitTestVisible = false
            };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            for (int i = 0; i < rowCount; ++i)
            {
                grid.RowDefinitions.Add(new RowDefinition
                {
                    Height = GridLength.Auto
                });
            }

            return grid;
        }

        private static void AddDetailRow(Grid grid, int rowIndex, string label, int amount, FontWeight fontWeight, double fontSize, double rowSpacing)
        {
            AddDetailTextRow(grid, rowIndex, label, FormatMoney(amount), fontWeight, fontSize, rowSpacing);
        }

        private static void AddDetailTextRow(Grid grid, int rowIndex, string label, string value, FontWeight fontWeight, double fontSize, double rowSpacing)
        {
            double verticalMargin = rowSpacing / 2.0;

            TextBlock labelBlock = new()
            {
                Text = label,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = fontSize,
                FontWeight = fontWeight,
                Foreground = Brushes.Black,
                HorizontalAlignment = HorizontalAlignment.Left,
                TextAlignment = TextAlignment.Left,
                Margin = new Thickness(
                    CardOverlayLayout.StreetDetailSideMargin,
                    verticalMargin,
                    CardOverlayLayout.StreetDetailColumnGap,
                    verticalMargin),
                IsHitTestVisible = false
            };
            Grid.SetRow(labelBlock, rowIndex);
            Grid.SetColumn(labelBlock, 0);

            TextBlock valueBlock = new()
            {
                Text = value,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = fontSize,
                FontWeight = fontWeight,
                Foreground = Brushes.Black,
                HorizontalAlignment = HorizontalAlignment.Right,
                TextAlignment = TextAlignment.Right,
                Margin = new Thickness(
                    CardOverlayLayout.StreetDetailColumnGap,
                    verticalMargin,
                    CardOverlayLayout.StreetDetailSideMargin,
                    verticalMargin),
                IsHitTestVisible = false
            };
            Grid.SetRow(valueBlock, rowIndex);
            Grid.SetColumn(valueBlock, 1);

            grid.Children.Add(labelBlock);
            grid.Children.Add(valueBlock);
        }

        private static string FormatMoney(int amount)
        {
            return amount < 0 ? $"-${Math.Abs(amount)}" : $"${amount}";
        }
    }
}
