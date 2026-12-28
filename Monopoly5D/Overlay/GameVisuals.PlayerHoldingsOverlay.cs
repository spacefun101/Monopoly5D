using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using static Monopoly5D.PlayerHoldingsOverlayLayout;

namespace Monopoly5D
{
    internal sealed partial class GameVisuals
    {
        internal InformationOverlaySurface ShowPlayerHoldingsOverlay(Board board, byte playerId, string? title = null)
        {
            InformationOverlaySurface? surface = null;
            InformationOverlaySpec spec = new(title ?? CreatePlayerHoldingsTitle(board, playerId));
            foreach (InformationOverlayItem item in CreatePlayerHoldingsOverlayItems(board, playerId, () => surface))
            {
                spec.Add(item);
            }

            surface = ShowInformationOverlay(spec);
            return surface;
        }

        internal InformationOverlaySurface ShowBoardHoldingsOverlay(Board board)
        {
            InformationOverlaySurface? surface = null;
            InformationOverlaySpec spec = new($"Timeline {board.Dimension + 1}, Month {board.Month}");
            Timeline timeline = _state.Timelines[board.Dimension];
            if (!timeline.Ended && timeline.Boards.Count > 0 && ReferenceEquals(timeline.Boards[^1], board) && timeline.FrozenTimer > 0)
            {
                int monthsRemaining = (timeline.FrozenTimer + Math.Max(1, (int)_state.NPlayers) - 1) / Math.Max(1, (int)_state.NPlayers);
                spec.Add(new InformationTextOverlayItem($"Frozen: {monthsRemaining} months remaining"));
            }
            bool addedPlayerSection = false;

            for (byte playerId = 0; playerId < _state.NPlayers; ++playerId)
            {
                if (IsPlayerBankruptOnBoard(board, playerId))
                {
                    continue;
                }

                spec.Add(CreatePlayerHoldingsSection(
                    board,
                    playerId,
                    $"{GetPlayerName(playerId)}'s Holdings",
                    isExpandedByDefault: false,
                    () => surface));
                addedPlayerSection = true;
            }

            if (!addedPlayerSection)
            {
                spec.Add(new InformationTextOverlayItem("No non-bankrupt players are present on this board."));
            }

            surface = ShowInformationOverlay(spec);
            return surface;
        }

        internal InformationOverlaySurface ShowPortfolioOverlay(byte playerId, Action<UiOverlayCloseReason>? onClose = null)
        {
            InformationOverlaySurface? surface = null;
            InformationOverlaySpec spec = new($"{GetPlayerName(playerId)}'s Portfolio");
            (int totalWealth, int averageWealth) = CalculatePortfolioWealth(playerId);
            spec.Add(new InformationTextOverlayItem(
                $"Total Wealth: {FormatMoney(totalWealth)}{Environment.NewLine}Average Total Wealth: {FormatMoney(averageWealth)}")
            {
                FontSize = CapitalFontSize,
                LineHeight = CapitalLineHeight
            });

            bool addedTimelineSection = false;

            foreach (Timeline timeline in _state.Timelines)
            {
                if (timeline.Ended || timeline.Boards.Count == 0)
                {
                    continue;
                }

                Board board = timeline.Boards[^1];
                if (IsPlayerBankruptOnBoard(board, playerId))
                {
                    continue;
                }

                spec.Add(CreatePlayerHoldingsSection(
                    board,
                    playerId,
                    $"Timeline {timeline.Dimension + 1}",
                    isExpandedByDefault: false,
                    () => surface));
                addedTimelineSection = true;
            }

            if (!addedTimelineSection)
            {
                spec.Add(new InformationTextOverlayItem("No active timeline holdings are available for this player."));
            }

            surface = ShowInformationOverlay(spec, onClose);
            return surface;
        }

        private (int TotalWealth, int AverageWealth) CalculatePortfolioWealth(byte playerId)
        {
            if (_engine != null)
            {
                int[] totals = _engine.CalculateNetWorth();
                int[] averages = _engine.CalculateAverageWorth();
                int total = playerId < totals.Length ? totals[playerId] : 0;
                int average = playerId < averages.Length ? averages[playerId] : 0;
                return (total, average);
            }

            int activeTimelineCount = 0;
            int totalWealth = 0;
            foreach (Timeline timeline in _state.Timelines)
            {
                if (timeline.Ended || timeline.Boards.Count == 0)
                {
                    continue;
                }

                activeTimelineCount++;
                Board board = timeline.Boards[^1];
                if (IsPlayerBankruptOnBoard(board, playerId) || _state.BankruptPlayers.Contains(playerId) || playerId >= _state.NPlayers)
                {
                    continue;
                }

                int[] netWorths = board.GetNetWorths();
                if (playerId < netWorths.Length)
                {
                    totalWealth += netWorths[playerId];
                }
            }

            int averageWealth = activeTimelineCount == 0 ? 0 : totalWealth / activeTimelineCount;
            return (totalWealth, averageWealth);
        }

        internal IReadOnlyList<InformationOverlayItem> CreatePlayerHoldingsOverlayItems(
            Board board,
            byte playerId,
            Func<InformationOverlaySurface?>? surfaceProvider = null)
        {
            List<InformationOverlayItem> items = [];
            if (playerId >= board.Money.Length)
            {
                return items;
            }

            Brush playerBorder = GetHoldingsPlayerBrush(playerId);
            int boardWealth = board.GetNetWorths()[playerId];
            items.Add(new InformationTextOverlayItem($"Board Wealth: {FormatMoney(boardWealth)}")
            {
                FontSize = CapitalFontSize,
                LineHeight = CapitalLineHeight
            });
            items.Add(new InformationTextOverlayItem($"Capital: {FormatMoney(board.Money[playerId])}")
            {
                FontSize = CapitalFontSize,
                LineHeight = CapitalLineHeight
            });

            if (HasOwnedProperties(board, playerId))
            {
                items.Add(new InformationSectionOverlayItem("Properties",
                [
                    new InformationVisualOverlayItem(() => CreateHoldingsPropertiesPanel(board, playerId, surfaceProvider))
                    {
                        Margin = new Thickness(0.0, SectionContentTopPadding, 0.0, 0.0)
                    }
                ])
                {
                    BorderBrush = playerBorder,
                    IsExpandedByDefault = false
                });
            }

            if (playerId < board.Cards.Length && board.Cards[playerId].Count > 0)
            {
                items.Add(new InformationSectionOverlayItem("Cards",
                [
                    new InformationVisualOverlayItem(() => CreateHoldingsCardsPanel(board, playerId, surfaceProvider))
                    {
                        Margin = new Thickness(0.0, SectionContentTopPadding, 0.0, 0.0)
                    }
                ])
                {
                    BorderBrush = playerBorder,
                    IsExpandedByDefault = false
                });
            }

            if (board.Tokens.Concat(board.FutureTokens).Any(token => token.PlayerId == playerId))
            {
                items.Add(new InformationSectionOverlayItem("Tokens",
                [
                    new InformationVisualOverlayItem(() => CreateHoldingsTokensPanel(board, playerId, surfaceProvider))
                    {
                        Margin = new Thickness(0.0, SectionContentTopPadding, 0.0, 0.0)
                    }
                ])
                {
                    BorderBrush = playerBorder,
                    IsExpandedByDefault = false
                });
            }

            return items;
        }

        private InformationSectionOverlayItem CreatePlayerHoldingsSection(
            Board board,
            byte playerId,
            string title,
            bool isExpandedByDefault,
            Func<InformationOverlaySurface?>? surfaceProvider)
        {
            InformationSectionOverlayItem section = new(title, CreatePlayerHoldingsOverlayItems(board, playerId, surfaceProvider))
            {
                BorderBrush = GetHoldingsPlayerBrush(playerId),
                IsExpandedByDefault = isExpandedByDefault
            };
            return section;
        }

        private Canvas CreateHoldingsPropertiesPanel(Board board, byte playerId, Func<InformationOverlaySurface?>? surfaceProvider)
        {
            Canvas canvas = CreateHoldingsCanvas();
            double x = 0.0;
            double y = 0.0;
            bool hasAny = false;

            foreach (HoldingsPropertyGroup propertyGroup in GetOwnedPropertyGroups(board, playerId))
            {
                double groupWidth = GetPropertyGroupWidth(propertyGroup.OwnedSpaces.Count);
                if (hasAny && x > 0.0 && x + groupWidth > ContentWidth)
                {
                    x = 0.0;
                    y += PropertyCardHeight + PropertyRowGap;
                }

                for (int i = 0; i < propertyGroup.OwnedSpaces.Count; ++i)
                {
                    byte spaceIndex = propertyGroup.OwnedSpaces[i];
                    int groupNumber = GetSpaceNumberInBlock(propertyGroup.Block, spaceIndex);
                    GameButton button = CreatePropertyMiniButton(board, spaceIndex, groupNumber, surfaceProvider);
                    Canvas.SetLeft(button.Visual, x + i * (PropertyCardWidth + PropertyCardGap));
                    Canvas.SetTop(button.Visual, y);
                    canvas.Children.Add(button.Visual);
                }

                x += groupWidth + PropertyGroupGap;
                hasAny = true;
            }

            canvas.Height = hasAny ? y + PropertyCardHeight : 0.0;
            return canvas;
        }

        private Canvas CreateHoldingsCardsPanel(Board board, byte playerId, Func<InformationOverlaySurface?>? surfaceProvider)
        {
            Canvas canvas = CreateHoldingsCanvas();
            double x = 0.0;
            double y = 0.0;
            bool hasAny = false;

            foreach (IGrouping<string, Card> cardGroup in board.Cards[playerId].GroupBy(GetCardStackKey))
            {
                Card card = cardGroup.First();
                int count = cardGroup.Count();
                int visibleCount = Math.Min(count, CardStackMaxVisibleCopies);
                double stackWidth = GetCardStackVisualWidth(visibleCount);

                if (hasAny && x > 0.0 && x + stackWidth > ContentWidth)
                {
                    x = 0.0;
                    y += CardStackHeight + CardStackRowGap;
                }

                GameButton button = CreateCardStackButton(card, count, visibleCount, surfaceProvider);
                Canvas.SetLeft(button.Visual, x);
                Canvas.SetTop(button.Visual, y);
                canvas.Children.Add(button.Visual);

                x += stackWidth + CardStackGap;
                hasAny = true;
            }

            canvas.Height = hasAny ? y + CardStackHeight : 0.0;
            return canvas;
        }

        private Canvas CreateHoldingsTokensPanel(Board board, byte playerId, Func<InformationOverlaySurface?>? surfaceProvider)
        {
            Canvas canvas = CreateHoldingsCanvas();
            double x = 0.0;
            double y = 0.0;
            bool hasAny = false;

            foreach (Token token in board.Tokens.Concat(board.FutureTokens).Where(token => token.PlayerId == playerId))
            {
                if (hasAny && x > 0.0 && x + TokenItemWidth > ContentWidth)
                {
                    x = 0.0;
                    y += TokenItemHeight + TokenRowGap;
                }

                FrameworkElement visual = CreateTokenHoldingVisual(board, token, surfaceProvider, board.FutureTokens.Contains(token));
                Canvas.SetLeft(visual, x);
                Canvas.SetTop(visual, y);
                canvas.Children.Add(visual);

                x += TokenItemWidth + TokenGap;
                hasAny = true;
            }

            canvas.Height = hasAny ? y + TokenItemHeight : 0.0;
            return canvas;
        }

        private Canvas CreateHoldingsCanvas()
        {
            return new Canvas
            {
                Width = ContentWidth,
                Background = Brushes.Transparent
            };
        }

        private GameButton CreatePropertyMiniButton(
            Board board,
            byte spaceIndex,
            int groupNumber,
            Func<InformationOverlaySurface?>? surfaceProvider)
        {
            Rectangle shape = new()
            {
                Width = PropertyCardWidth,
                Height = PropertyCardHeight,
                RadiusX = PropertyCardCornerRadius,
                RadiusY = PropertyCardCornerRadius,
                Stroke = BorderBlack,
                StrokeThickness = PropertyCardOuterStrokeThickness,
                SnapsToDevicePixels = true
            };

            Brush[] brushes =
            [
                CreatePropertyMiniBrush(board, spaceIndex, groupNumber, 0),
                CreatePropertyMiniBrush(board, spaceIndex, groupNumber, 1),
                CreatePropertyMiniBrush(board, spaceIndex, groupNumber, 2)
            ];

            GameButton button = new(shape, brushes)
            {
                Tag = (board, spaceIndex)
            };
            button.Clicked += _ => ShowPropertyDetailsFromHoldings(board, spaceIndex, surfaceProvider);
            return button;
        }

        private Brush CreatePropertyMiniBrush(Board board, byte spaceIndex, int groupNumber, byte shading)
        {
            DrawingGroup group = new();
            Rect bounds = new(0.0, 0.0, PropertyCardWidth, PropertyCardHeight);
            Rect innerBounds = new(
                PropertyCardBorderThickness,
                PropertyCardBorderThickness,
                PropertyCardWidth - 2.0 * PropertyCardBorderThickness,
                PropertyCardHeight - 2.0 * PropertyCardBorderThickness);

            group.Children.Add(new GeometryDrawing(BorderBlack, null,
                new RectangleGeometry(bounds, PropertyCardCornerRadius, PropertyCardCornerRadius)));
            group.Children.Add(new GeometryDrawing(CardWhite[shading], null,
                new RectangleGeometry(innerBounds,
                    Math.Max(0.0, PropertyCardCornerRadius - PropertyCardBorderThickness),
                    Math.Max(0.0, PropertyCardCornerRadius - PropertyCardBorderThickness))));

            Space space = _state.Spaces[spaceIndex];
            if (space.Buildable)
            {
                AddStreetMiniCardContent(group, board, spaceIndex, groupNumber, shading);
            }
            else
            {
                AddSharedPropertyMiniCardContent(group, space.Category, groupNumber, shading);
            }

            if (board.PropertyValues[spaceIndex] == 0)
            {
                AddMortgageCross(group, bounds);
            }

            group.Freeze();
            DrawingBrush brush = new(group)
            {
                Stretch = Stretch.Fill
            };
            brush.Freeze();
            return brush;
        }

        private void AddStreetMiniCardContent(DrawingGroup group, Board board, byte spaceIndex, int groupNumber, byte shading)
        {
            Brush headerBrush = StreetColors[(int)_state.Spaces[spaceIndex].Category][shading];
            double maskInset = PropertyCardOuterStrokeThickness;
            double headerInset = PropertyCardBorderThickness;
            DrawingGroup headerGroup = new()
            {
                ClipGeometry = new RectangleGeometry(new Rect(
                    maskInset,
                    maskInset,
                    PropertyCardWidth - 2.0 * maskInset,
                    PropertyHeaderHeight + PropertyHeaderSeparatorThickness + PropertyCardBorderThickness))
            };

            Rect backingBounds = new(
                maskInset,
                maskInset,
                PropertyCardWidth - 2.0 * maskInset,
                PropertyHeaderHeight + PropertyHeaderSeparatorThickness + PropertyCardBorderThickness);
            headerGroup.Children.Add(new GeometryDrawing(BorderBlack, null,
                CreateTopRoundedRectangleGeometry(backingBounds, PropertyCardCornerRadius * 0.55)));

            Rect headerBounds = new(
                headerInset,
                headerInset,
                PropertyCardWidth - 2.0 * headerInset,
                PropertyHeaderHeight);
            headerGroup.Children.Add(new GeometryDrawing(headerBrush, null,
                CreateTopRoundedRectangleGeometry(headerBounds, PropertyCardCornerRadius * 0.55)));

            Rect separatorBounds = new(
                maskInset,
                PropertyCardBorderThickness + PropertyHeaderHeight,
                PropertyCardWidth - 2.0 * maskInset,
                PropertyHeaderSeparatorThickness);
            headerGroup.Children.Add(new GeometryDrawing(BorderBlack, null, new RectangleGeometry(separatorBounds)));
            group.Children.Add(headerGroup);

            Geometry numberGeometry = GameVisualDrawingHelpers.CreateCenteredGlyphGeometry(
                groupNumber.ToString(),
                LogoTypeface,
                PropertyNumberFontSize,
                new Rect(0.0, PropertyCardBorderThickness, PropertyCardWidth, PropertyHeaderHeight),
                BorderBlack,
                PixelsPerDip);
            group.Children.Add(new GeometryDrawing(BorderBlack, null, numberGeometry));

            byte propertyValue = board.PropertyValues[spaceIndex];
            if (propertyValue == 7)
            {
                AddMiniHotel(group, shading);
            }
            else if (propertyValue > 2)
            {
                AddMiniHouses(group, propertyValue - 2, shading);
            }
        }

        private static Geometry CreateTopRoundedRectangleGeometry(Rect rect, double radius)
        {
            double resolvedRadius = Math.Max(0.0, Math.Min(radius, Math.Min(rect.Width, rect.Height) / 2.0));
            StreamGeometry geometry = new();
            using (StreamGeometryContext context = geometry.Open())
            {
                context.BeginFigure(new Point(rect.Left, rect.Bottom), true, true);
                context.LineTo(new Point(rect.Left, rect.Top + resolvedRadius), true, false);
                context.ArcTo(
                    new Point(rect.Left + resolvedRadius, rect.Top),
                    new Size(resolvedRadius, resolvedRadius),
                    0.0,
                    false,
                    SweepDirection.Clockwise,
                    true,
                    false);
                context.LineTo(new Point(rect.Right - resolvedRadius, rect.Top), true, false);
                context.ArcTo(
                    new Point(rect.Right, rect.Top + resolvedRadius),
                    new Size(resolvedRadius, resolvedRadius),
                    0.0,
                    false,
                    SweepDirection.Clockwise,
                    true,
                    false);
                context.LineTo(new Point(rect.Right, rect.Bottom), true, false);
                context.LineTo(new Point(rect.Left, rect.Bottom), true, false);
            }

            geometry.Freeze();
            return geometry;
        }

        private void AddSharedPropertyMiniCardContent(DrawingGroup group, SpaceCategory category, int groupNumber, byte shading)
        {
            GameVisualDrawingHelpers.AddCenteredText(
                group,
                groupNumber.ToString(),
                LogoTypeface,
                PropertyNumberFontSize,
                BorderBlack,
                PropertyCardWidth,
                6.0,
                PixelsPerDip);

            Brush iconBrush = _spaceBrushFactory.DrawPropertyIcon(category, shading, CardWhite[shading]);
            Rect iconBounds = new(
                (PropertyCardWidth - PropertyIconSize) / 2.0,
                PropertyIconTop,
                PropertyIconSize,
                PropertyIconSize);
            group.Children.Add(new GeometryDrawing(iconBrush, null, new RectangleGeometry(iconBounds)));
        }

        private void AddMiniHouses(DrawingGroup group, int count, byte shading)
        {
            int cappedCount = Math.Clamp(count, 0, 4);
            double totalWidth = 2.0 * PropertyHouseSize + PropertyHouseGap;
            double totalHeight = 2.0 * PropertyHouseSize + PropertyHouseGap;
            double left = (PropertyCardWidth - totalWidth) / 2.0;
            double top = GetPropertyMiniBodyTop() + (GetPropertyMiniBodyHeight() - totalHeight) / 2.0;

            for (int i = 0; i < cappedCount; ++i)
            {
                int column = i % 2;
                int row = i / 2;
                Rect houseBounds = new(
                    left + column * (PropertyHouseSize + PropertyHouseGap),
                    top + row * (PropertyHouseSize + PropertyHouseGap),
                    PropertyHouseSize,
                    PropertyHouseSize);
                Rect houseFill = new(
                    houseBounds.X + PropertyCardBorderThickness * 0.55,
                    houseBounds.Y + PropertyCardBorderThickness * 0.55,
                    houseBounds.Width - PropertyCardBorderThickness * 1.1,
                    houseBounds.Height - PropertyCardBorderThickness * 1.1);
                group.Children.Add(new GeometryDrawing(BorderBlack, null, new RectangleGeometry(houseBounds)));
                group.Children.Add(new GeometryDrawing(HouseGreen[shading], null, new RectangleGeometry(houseFill)));
            }
        }

        private void AddMiniHotel(DrawingGroup group, byte shading)
        {
            double top = GetPropertyMiniBodyTop() + (GetPropertyMiniBodyHeight() - PropertyHotelSize) / 2.0;
            Rect hotelBounds = new(
                (PropertyCardWidth - PropertyHotelSize) / 2.0,
                top,
                PropertyHotelSize,
                PropertyHotelSize);
            Rect hotelFill = new(
                hotelBounds.X + PropertyCardBorderThickness * 0.55,
                hotelBounds.Y + PropertyCardBorderThickness * 0.55,
                hotelBounds.Width - PropertyCardBorderThickness * 1.1,
                hotelBounds.Height - PropertyCardBorderThickness * 1.1);

            group.Children.Add(new GeometryDrawing(BorderBlack, null, new RectangleGeometry(hotelBounds)));
            group.Children.Add(new GeometryDrawing(HotelRed[shading], null, new RectangleGeometry(hotelFill)));
        }

        private static double GetPropertyMiniBodyTop()
        {
            return PropertyCardBorderThickness + PropertyHeaderHeight + PropertyHeaderSeparatorThickness;
        }

        private static double GetPropertyMiniBodyHeight()
        {
            return Math.Max(0.0, PropertyCardHeight - PropertyCardBorderThickness - GetPropertyMiniBodyTop());
        }

        private void AddMortgageCross(DrawingGroup group, Rect bounds)
        {
            Pen pen = new(BorderBlack, PropertyMortgageLineThickness)
            {
                StartLineCap = PenLineCap.Round,
                EndLineCap = PenLineCap.Round
            };
            pen.Freeze();

            double inset = PropertyCardBorderThickness + 8.0;
            group.Children.Add(new GeometryDrawing(null, pen,
                new LineGeometry(new Point(bounds.Left + inset, bounds.Top + inset), new Point(bounds.Right - inset, bounds.Bottom - inset))));
            group.Children.Add(new GeometryDrawing(null, pen,
                new LineGeometry(new Point(bounds.Right - inset, bounds.Top + inset), new Point(bounds.Left + inset, bounds.Bottom - inset))));
        }

        private GameButton CreateCardStackButton(
            Card card,
            int cardCount,
            int visibleCount,
            Func<InformationOverlaySurface?>? surfaceProvider)
        {
            double width = GetCardStackVisualWidth(visibleCount);
            Rectangle shape = new()
            {
                Width = width,
                Height = CardStackHeight,
                RadiusX = CardStackCornerRadius,
                RadiusY = CardStackCornerRadius,
                SnapsToDevicePixels = true
            };

            Brush[] brushes =
            [
                CreateCardStackBrush(card.VisualKind, cardCount, visibleCount, width, 0),
                CreateCardStackBrush(card.VisualKind, cardCount, visibleCount, width, 1),
                CreateCardStackBrush(card.VisualKind, cardCount, visibleCount, width, 2)
            ];

            GameButton button = new(shape, brushes)
            {
                Tag = card
            };
            button.Clicked += _ => ShowCardDetailsFromHoldings(card, surfaceProvider);
            return button;
        }

        private Brush CreateCardStackBrush(CardVisualKind visualKind, int cardCount, int visibleCount, double width, byte shading)
        {
            DrawingGroup group = new();
            for (int i = visibleCount - 1; i >= 0; --i)
            {
                double left = i * CardStackSideOffset;
                Rect bounds = new(left, 0.0, CardStackWidth, CardStackHeight);
                Rect innerBounds = new(
                    left + CardStackBorderThickness,
                    CardStackBorderThickness,
                    CardStackWidth - 2.0 * CardStackBorderThickness,
                    CardStackHeight - 2.0 * CardStackBorderThickness);
                group.Children.Add(new GeometryDrawing(BorderBlack, null,
                    new RectangleGeometry(bounds, CardStackCornerRadius, CardStackCornerRadius)));
                group.Children.Add(new GeometryDrawing(CardWhite[shading], null,
                    new RectangleGeometry(innerBounds,
                        Math.Max(0.0, CardStackCornerRadius - CardStackBorderThickness),
                        Math.Max(0.0, CardStackCornerRadius - CardStackBorderThickness))));

                if (i == 0)
                {
                    AddCardIconArt(group, visualKind, Inset(innerBounds, innerBounds.Width * 0.14, innerBounds.Height * 0.18), shading);
                }
            }

            if (cardCount > 1)
            {
                FormattedText countText = GameVisualDrawingHelpers.BuildFormattedText(
                    $"x{cardCount}",
                    LogoTypeface,
                    CardStackCountFontSize,
                    BorderBlack,
                    PixelsPerDip);
                Point origin = new(
                    Math.Max(0.0, CardStackWidth - countText.Width - 12.0),
                    Math.Max(0.0, CardStackHeight - countText.Height - 8.0));
                group.Children.Add(new GeometryDrawing(BorderBlack, null, countText.BuildGeometry(origin)));
            }

            group.Freeze();
            DrawingBrush brush = new(group)
            {
                Stretch = Stretch.Fill,
                Viewbox = new Rect(0.0, 0.0, width, CardStackHeight),
                ViewboxUnits = BrushMappingMode.Absolute
            };
            brush.Freeze();
            return brush;
        }

        private FrameworkElement CreateTokenHoldingVisual(Board board, Token token, Func<InformationOverlaySurface?>? surfaceProvider, bool isFuture)
        {
            Grid root = new()
            {
                Width = TokenItemWidth,
                Height = TokenItemHeight,
                Background = Brushes.Transparent
            };
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(TokenCircleSize) });
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) });

            Ellipse shape = new()
            {
                Width = TokenCircleSize,
                Height = TokenCircleSize,
                Stroke = BorderBlack,
                StrokeThickness = TokenCircleBorderThickness,
                SnapsToDevicePixels = true,
                VerticalAlignment = VerticalAlignment.Center
            };
            Brush[][] tokenBrushSet = token.CanRoll ? ActiveTokenBrushes : InactiveTokenBrushes;
            Brush[] brushes = token.PlayerId < tokenBrushSet.Length ? tokenBrushSet[token.PlayerId] : BankruptcyGray;
            GameButton tokenButton = new(shape, brushes)
            {
                Tag = token
            };
            tokenButton.Clicked += _ =>
            {
                if (isFuture)
                {
                    return;
                }

                surfaceProvider?.Invoke()?.Close(UiOverlayCloseReason.Programmatic);
                FocusTokenFromHoldings(board, token);
            };

            FrameworkElement buttonVisual = tokenButton.Visual;
            buttonVisual.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(buttonVisual, 0);
            root.Children.Add(buttonVisual);

            string info = GetTokenHoldingsInfo(token, isFuture);
            if (!string.IsNullOrWhiteSpace(info))
            {
                TextBlock infoText = new()
                {
                    Text = info,
                    FontFamily = new FontFamily("Segoe UI"),
                    FontSize = TokenInfoFontSize,
                    LineHeight = Math.Min(TokenInfoLineHeight, TokenItemHeight / Math.Max(1, info.Split('\n').Length)),
                    Foreground = LogoWhite[2],
                    TextWrapping = TextWrapping.Wrap,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(TokenInfoLeftMargin, 0.0, 0.0, 0.0),
                    IsHitTestVisible = false
                };
                Grid.SetColumn(infoText, 1);
                root.Children.Add(infoText);
            }

            return root;
        }

        private void ShowPropertyDetailsFromHoldings(
            Board board,
            byte spaceIndex,
            Func<InformationOverlaySurface?>? surfaceProvider)
        {
            InformationOverlaySurface? parentSurface = surfaceProvider?.Invoke();
            List<StreetCardActionSpec> actionButtons =
            [
                new("View", StreetActionButtonKind.GoToProperty, () =>
                {
                    parentSurface?.Close(UiOverlayCloseReason.Programmatic);
                    FocusPropertyFromHoldings(board, spaceIndex);
                })
            ];

            if (parentSurface != null)
            {
                if (IsStreetCategory(_state.Spaces[spaceIndex].Category))
                {
                    ShowStreetCardOverlayInExistingOverlay(parentSurface.Overlay, board, spaceIndex, actionButtons);
                }
                else
                {
                    ShowSharedPropertyCardOverlayInExistingOverlay(parentSurface.Overlay, board, spaceIndex, actionButtons);
                }

                return;
            }

            if (IsStreetCategory(_state.Spaces[spaceIndex].Category))
            {
                ShowStreetCardOverlay(board, spaceIndex, actionButtons);
            }
            else
            {
                ShowSharedPropertyCardOverlay(board, spaceIndex, actionButtons);
            }
        }

        private void ShowCardDetailsFromHoldings(Card card, Func<InformationOverlaySurface?>? surfaceProvider)
        {
            InformationOverlaySurface? parentSurface = surfaceProvider?.Invoke();
            if (parentSurface != null)
            {
                ShowPlayableCardOverlayInExistingOverlay(parentSurface.Overlay, card, reserveButtonArea: false);
                return;
            }

            ShowPlayableCardOverlay(card, reserveButtonArea: false);
        }

        private void FocusPropertyFromHoldings(Board board, byte spaceIndex)
        {
            if (TryGetSelectableSpaceButtons(board, out List<GameButton>? spaceButtons)
                && spaceButtons != null
                && spaceIndex < spaceButtons.Count)
            {
                SetSelectedButton(spaceButtons[spaceIndex]);
            }

            if (!TryGetSpaceWorldBounds(board, spaceIndex, out Rect worldBounds))
            {
                return;
            }

            _mainWindow?.FocusCameraOnWorldRectForInteraction(worldBounds, FocusBottomInset);
        }

        private void FocusTokenFromHoldings(Board board, Token token)
        {
            if (TryGetSelectableTokenButton(token, out GameButton? button) && button != null)
            {
                SetSelectedButton(button);
            }

            if (!ReferenceEquals(token.GetBoard(), board) || !TryGetTokenWorldBounds(board, token, out Rect worldBounds))
            {
                return;
            }

            _mainWindow?.FocusCameraOnWorldRectForInteraction(worldBounds, FocusBottomInset);
        }

        private bool TryGetSpaceWorldBounds(Board board, byte spaceIndex, out Rect worldBounds)
        {
            worldBounds = Rect.Empty;
            if (spaceIndex >= BoardSpaceCount)
            {
                return false;
            }

            int spacesPerSide = BoardSpaceCount / 4;
            int side = spaceIndex / spacesPerSide;
            bool isCorner = spaceIndex % spacesPerSide == 0;
            (int boardX, int boardY) = GetRelativeBoardOrigin(board.Dimension, board.Month);
            (int spaceX, int spaceY) = GetRelativeSpaceOrigin(spaceIndex);
            double width = isCorner || side % 2 == 1 ? BoardSpaceHeight : BoardSpaceWidth;
            double height = isCorner || side % 2 == 0 ? BoardSpaceHeight : BoardSpaceWidth;
            worldBounds = new Rect(boardX + spaceX, boardY + spaceY, width, height);
            return true;
        }

        private bool TryGetTokenWorldBounds(Board board, Token token, out Rect worldBounds)
        {
            worldBounds = Rect.Empty;
            if (!ReferenceEquals(token.GetBoard(), board))
            {
                return false;
            }

            (int boardX, int boardY) = GetRelativeBoardOrigin(board.Dimension, board.Month);
            (int tokenX, int tokenY) = GetRelativeTokenOrigin(token);
            int size = token.CanRoll ? ActiveTokenSize : InactiveTokenSize;
            worldBounds = new Rect(boardX + tokenX, boardY + tokenY, size, size);
            return true;
        }

        private Brush GetHoldingsPlayerBrush(byte playerId)
        {
            return playerId < PlayerColors.Length ? PlayerColors[playerId][1] : InformationSectionDefaultBorder;
        }

        private string CreatePlayerHoldingsTitle(Board board, byte playerId)
        {
            return $"{GetPlayerName(playerId)}'s Holdings{Environment.NewLine}Timeline {board.Dimension + 1} Month {board.Month}";
        }

        private string GetPlayerName(byte playerId)
        {
            return playerId < _playerNames.Length && !string.IsNullOrWhiteSpace(_playerNames[playerId])
                ? _playerNames[playerId]
                : $"Player {playerId + 1}";
        }

        private static bool IsPlayerBankruptOnBoard(Board board, byte playerId)
        {
            return playerId < board.Bankruptcies.Length && board.Bankruptcies[playerId];
        }

        private bool HasOwnedProperties(Board board, byte playerId)
        {
            for (byte i = 0; i < board.Owners.Length; ++i)
            {
                if (board.Owners[i] == playerId && IsPropertyCategory(_state.Spaces[i].Category))
                {
                    return true;
                }
            }

            return false;
        }

        private IEnumerable<HoldingsPropertyGroup> GetOwnedPropertyGroups(Board board, byte playerId)
        {
            foreach (IReadOnlyList<byte> block in _state.Definition.Blocks)
            {
                List<byte> ownedSpaces = [];
                foreach (byte spaceIndex in block)
                {
                    if (spaceIndex < board.Owners.Length && board.Owners[spaceIndex] == playerId)
                    {
                        ownedSpaces.Add(spaceIndex);
                    }
                }

                if (ownedSpaces.Count > 0)
                {
                    yield return new HoldingsPropertyGroup(block, ownedSpaces);
                }
            }
        }

        private static int GetSpaceNumberInBlock(IReadOnlyList<byte> block, byte spaceIndex)
        {
            for (int i = 0; i < block.Count; ++i)
            {
                if (block[i] == spaceIndex)
                {
                    return i + 1;
                }
            }

            return 1;
        }

        private static double GetPropertyGroupWidth(int count)
        {
            return count <= 0
                ? 0.0
                : count * PropertyCardWidth + (count - 1) * PropertyCardGap;
        }

        private static double GetCardStackVisualWidth(int visibleCount)
        {
            return CardStackWidth + Math.Max(0, visibleCount - 1) * CardStackSideOffset;
        }

        private static bool IsPropertyCategory(SpaceCategory category)
        {
            return IsStreetCategory(category) || IsSharedPropertyCategory(category);
        }

        private static string GetTokenHoldingsInfo(Token token, bool isFuture)
        {
            List<string> lines = [];
            if (token.CanRoll)
            {
                lines.Add("Active");
            }

            if (isFuture)
            {
                lines.Add($"Future: Month {token.Month}");
            }

            if (token.JailTurns > 0)
            {
                lines.Add("Imprisoned");
                lines.Add($"Months Left: {token.JailTurns}");
            }

            if (token.DoublesRolled > 0)
            {
                lines.Add($"Doubles: {token.DoublesRolled}");
            }

            if (token.JailPasses > 0)
            {
                lines.Add($"Passes: {token.JailPasses}");
            }

            if (token.DNASpliced)
            {
                lines.Add("DNA Spliced");
            }

            return string.Join(Environment.NewLine, lines);
        }

        private static string GetCardStackKey(Card card)
        {
            return $"{(int)card.VisualKind}\u001F{card.Title}\u001F{card.Description}\u001F{string.Join(",", card.Values)}";
        }

        private sealed class HoldingsPropertyGroup
        {
            public HoldingsPropertyGroup(IReadOnlyList<byte> block, List<byte> ownedSpaces)
            {
                Block = block;
                OwnedSpaces = ownedSpaces;
            }

            public IReadOnlyList<byte> Block { get; }
            public List<byte> OwnedSpaces { get; }
        }
    }
}
