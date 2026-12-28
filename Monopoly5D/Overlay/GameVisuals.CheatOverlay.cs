using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using static Monopoly5D.PlayerHoldingsOverlayLayout;

namespace Monopoly5D
{
    internal sealed partial class GameVisuals
    {
        private const double CheatButtonWidth = 208.0;
        private const double CheatButtonHeight = 58.0;
        private const double CheatButtonFontSize = 20.0;
        private const double CheatButtonGap = 14.0;
        private const double CheatNumberRowGap = 12.0;
        private const double CheatNumberLabelWidth = 132.0;
        private const double CheatNumberBoxWidth = 130.0;
        private const double CheatNumberBoxHeight = 52.0;
        private const double CheatNumberBoxFontSize = 24.0;
        private const int CheatMoneyMax = 999999;
        private const int CheatDiceMax = 50;
        private const int CheatMoveMax = 1000;
        private const int CheatTimeTravelMonthsMax = 255;
        private const int CheatFreezeMonthsMax = 255;
        private const double CheatVisualIconSize = 108.0;
        private const double CheatVisualCellWidth = 148.0;
        private const double CheatVisualCellHeight = 156.0;
        private const double CheatCardWidth = 92.0;
        private const double CheatCardHeight = 132.0;
        private const double CheatCardBorderThickness = 3.0;
        private const double CheatCardCornerRadius = 10.0;
        private const double CheatCardCellWidth = 124.0;
        private const double CheatCardCellHeight = 182.0;

        public InformationOverlaySurface ShowCheatOverlay()
        {
            if (!CanOpenCheatMenu())
            {
                return ShowInformationOverlay(new InformationOverlaySpec("Cheat Menu")
                    .Add(new InformationTextOverlayItem("Cheats are not available for this player.")));
            }

            InformationOverlaySurface? surface = null;
            surface = ShowInformationOverlay(CreateCheatOverlaySpec(() => surface));
            return surface;
        }

        private InformationOverlaySpec CreateCheatOverlaySpec(Func<InformationOverlaySurface?> surfaceProvider)
        {
            InformationOverlaySpec spec = new("Cheat Menu")
            {
                PanelWidthRatio = 0.86
            };
            string jailName = _state.Definition.GetRequiredSpaceName(SpaceCategory.Jail);
            string communityChestName = _state.Definition.GetRequiredSpaceName(SpaceCategory.CommunityChest);
            string chanceName = _state.Definition.GetRequiredSpaceName(SpaceCategory.Chance);

            spec.Add(new InformationTextOverlayItem(
                "Developer-only testing tools. Most actions ask for a board, player, property, or token using the world selector before mutating state."));

            if (CanKickMultiplayerPlayers)
            {
                spec.Add(new InformationSectionOverlayItem("Multiplayer Host", [
                    new InformationVisualOverlayItem(() => CreateCheatButtonPanel([
                        CheatAction("Grant Cheats", TradeGreen, () => SelectAnyPlayer(surfaceProvider, "Choose player to grant cheats", playerId =>
                        {
                            TryGrantMultiplayerCheatAccess(playerId);
                            surfaceProvider()?.Rebuild(CreateCheatOverlaySpec(surfaceProvider));
                        })),
                        CheatAction("Kick Player", TradeRejectRed, () => SelectAnyPlayer(surfaceProvider, "Choose player to kick", playerId =>
                        {
                            TryKickMultiplayerPlayer(playerId);
                            surfaceProvider()?.Rebuild(CreateCheatOverlaySpec(surfaceProvider));
                        }))
                    ]))
                ])
                {
                    IsExpandedByDefault = true,
                    BorderBrush = TradeRejectRed[1]
                });
            }

            spec.Add(new InformationSectionOverlayItem("Game Flow", [
                new InformationVisualOverlayItem(() => CreateCheatButtonPanel([
                    CheatAction("Advance Turn", TradeGreen, () => RunCheatAction(surfaceProvider, () => _engine?.AdvanceTurn())),
                    CheatAction("Rebuild Visuals", StreetLeaveGray, () => RenderCurrentStateAndReturnToCheats()),
                    CheatAction("Branch Timeline", StreetAuctionBlue, () => SelectAnyBoard(surfaceProvider, "Choose board to branch", BranchTimelineFromBoard)),
                    CheatAction("End Timeline", TradeRejectRed, () => SelectPresentBoard(surfaceProvider, "Choose timeline to end", EndTimeline)),
                    CheatAction("Travel Token", PortalPurple, () => SelectToken(surfaceProvider, "Choose token to travel", token =>
                    {
                        SelectPresentBoard(surfaceProvider, "Choose destination timeline", destination =>
                        {
                            _engine?.MultiverseTravel(token, destination.Dimension, allowCarryPossessions: false);
                            surfaceProvider()?.Rebuild(CreateCheatOverlaySpec(surfaceProvider));
                        });
                    }))
                ])),
                new InformationVisualOverlayItem(() => CreateCheatGameFlowNumericPanel(surfaceProvider))
                {
                    Margin = new Thickness(0.0, 4.0, 0.0, 0.0)
                }
            ])
            {
                IsExpandedByDefault = false,
                BorderBrush = AutorollOrange[1]
            });

            spec.Add(new InformationSectionOverlayItem("Money And Tokens", [
                new InformationVisualOverlayItem(() => CreateCheatNumericActionPanel(surfaceProvider))
                {
                    Margin = new Thickness(0.0, 0.0, 0.0, 10.0)
                },
                new InformationVisualOverlayItem(() => CreateCheatButtonPanel([
                    CheatAction($"Go To {jailName}", StreetMortgageIndigo, () => SelectToken(surfaceProvider, $"Choose token to send to {jailName}", token => RunCheatAction(surfaceProvider, () => _engine?.GoToJail(token)))),
                    CheatAction($"Free From {jailName}", StreetAuctionBlue, () => SelectToken(surfaceProvider, "Choose token to free", token => RunCheatAction(surfaceProvider, () =>
                    {
                        token.DoublesRolled = 0;
                        token.SetJailTurns(0);
                        token.SetCanRoll(token.PlayerId == _state.PlayerTurn);
                    })))
                ]))
            ])
            {
                IsExpandedByDefault = false,
                BorderBrush = SubmitCyan[1]
            });

            spec.Add(new InformationSectionOverlayItem($"{communityChestName} Cards", [
                new InformationTextOverlayItem("Click a card draft, then choose a board and player to add that card to their hand. Weight zero cards stay out of the draw deck but remain available here."),
                new InformationVisualOverlayItem(() => CreateCheatCommunityCardGrid(surfaceProvider))
            ])
            {
                IsExpandedByDefault = false,
                BorderBrush = CardIconCyan[1]
            });

            spec.Add(new InformationSectionOverlayItem($"{chanceName} Cards", [
                new InformationTextOverlayItem($"Click a card draft, then resolve it against a selected token. {chanceName} cards take effect immediately and never enter a hand."),
                new InformationVisualOverlayItem(() => CreateCheatChanceCardGrid(surfaceProvider))
            ])
            {
                IsExpandedByDefault = false,
                BorderBrush = ChanceAmber[1]
            });

            Board? propertyBoard = GetDefaultCheatBoard();
            spec.Add(new InformationSectionOverlayItem("Properties", [
                new InformationTextOverlayItem(propertyBoard == null
                    ? "No present board exists yet."
                    : $"Showing property cheats for Timeline {propertyBoard.Dimension + 1}, Month {propertyBoard.Month}. Use Choose From Board for another timeline."),
                new InformationVisualOverlayItem(() => CreateCheatButtonPanel([
                    CheatAction("Choose From Board", StreetAuctionBlue, () => SelectProperty(surfaceProvider, "Choose property to edit", (board, spaceIndex) => ShowCheatPropertyOptions(surfaceProvider, board, spaceIndex))),
                    CheatAction("Disown All", TradeRejectRed, () => SelectPresentBoard(surfaceProvider, "Choose board to clear ownership", board => RunCheatAction(surfaceProvider, () =>
                    {
                        foreach (byte spaceIndex in GetPropertySpaceIndices())
                        {
                            board.SetHouses(spaceIndex, 1);
                            board.SetOwner(spaceIndex, 255);
                        }
                    })))
                ])),
                new InformationVisualOverlayItem(() => propertyBoard == null
                    ? new Border { Height = 1.0, Background = Brushes.Transparent }
                    : CreateCheatPropertyGrid(propertyBoard, surfaceProvider))
                {
                    Margin = new Thickness(0.0, 8.0, 0.0, 0.0)
                }
            ])
            {
                IsExpandedByDefault = false,
                BorderBrush = PortfolioYellow[1]
            });

            spec.Add(new InformationSectionOverlayItem("Visual Gallery", [
                new InformationVisualOverlayItem(CreateCheatVisualGallery)
            ])
            {
                IsExpandedByDefault = false,
                BorderBrush = HelpMagenta[1]
            });

            return spec;
        }

        private static CheatButtonSpec CheatAction(string text, Brush[] brushes, Action action)
        {
            return new CheatButtonSpec(text, brushes, action);
        }

        private WrapPanel CreateCheatButtonPanel(IEnumerable<CheatButtonSpec> specs)
        {
            WrapPanel panel = new()
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Stretch
            };

            foreach (CheatButtonSpec spec in specs)
            {
                GameButton button = CreateOverlayActionButton(spec.Text, spec.Brushes, CheatButtonWidth, CheatButtonHeight, CheatButtonFontSize);
                button.Clicked += _ => spec.Action();
                button.Visual.Margin = new Thickness(0.0, 0.0, CheatButtonGap, CheatButtonGap);
                panel.Children.Add(button.Visual);
            }

            return panel;
        }

        private FrameworkElement CreateCheatGameFlowNumericPanel(Func<InformationOverlaySurface?> surfaceProvider)
        {
            TextBox freezeBox = CreateCheatIntegerTextBox("1");
            return CreateCheatNumberRow("Freeze", freezeBox, [
                CheatAction("Timeline", StreetMortgageIndigo, () => FreezeTimelineCheat(surfaceProvider, ReadCheatInteger(freezeBox, 1, 1, CheatFreezeMonthsMax)))
            ]);
        }

        private FrameworkElement CreateCheatNumericActionPanel(Func<InformationOverlaySurface?> surfaceProvider)
        {
            StackPanel panel = new()
            {
                Orientation = Orientation.Vertical,
                HorizontalAlignment = HorizontalAlignment.Stretch
            };

            TextBox moneyBox = CreateCheatIntegerTextBox("100");
            panel.Children.Add(CreateCheatNumberRow("Money", moneyBox, [
                CheatAction("Give", TradeGreen, () => SelectMoneyTarget(surfaceProvider, ReadCheatInteger(moneyBox, 100, 0, CheatMoneyMax))),
                CheatAction("Take", TradeRejectRed, () => SelectMoneyTarget(surfaceProvider, -ReadCheatInteger(moneyBox, 100, 0, CheatMoneyMax))),
                CheatAction("Set", SubmitCyan, () => SelectMoneyTarget(surfaceProvider, ReadCheatInteger(moneyBox, 1500, 0, CheatMoneyMax), setExact: true))
            ]));

            TextBox diceBox = CreateCheatIntegerTextBox("2");
            panel.Children.Add(CreateCheatNumberRow("Dice", diceBox, [
                CheatAction("Roll Dice", AutorollOrange, () => RollDiceCheat(surfaceProvider, ReadCheatInteger(diceBox, 2, 1, CheatDiceMax)))
            ]));

            TextBox moveBox = CreateCheatIntegerTextBox("1");
            panel.Children.Add(CreateCheatNumberRow("Move", moveBox, [
                CheatAction("Forward", TradeGreen, () => MoveTokenCheat(surfaceProvider, ReadCheatInteger(moveBox, 1, 0, CheatMoveMax))),
                CheatAction("Backward", TradeCounterYellow, () => MoveTokenCheat(surfaceProvider, -ReadCheatInteger(moveBox, 1, 0, CheatMoveMax)))
            ]));

            TextBox timeBox = CreateCheatIntegerTextBox("1");
            panel.Children.Add(CreateCheatNumberRow("Time", timeBox, [
                CheatAction("Past", SupplyTeal, () => TimeTravelTokenCheat(surfaceProvider, ReadCheatInteger(timeBox, 1, 1, CheatTimeTravelMonthsMax), future: false)),
                CheatAction("Future", FutureCyan, () => TimeTravelTokenCheat(surfaceProvider, ReadCheatInteger(timeBox, 1, 1, CheatTimeTravelMonthsMax), future: true))
            ]));

            return panel;
        }

        private FrameworkElement CreateCheatNumberRow(string label, TextBox textBox, IEnumerable<CheatButtonSpec> actions)
        {
            WrapPanel row = new()
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Margin = new Thickness(0.0, 0.0, 0.0, CheatNumberRowGap)
            };

            row.Children.Add(new TextBlock
            {
                Width = CheatNumberLabelWidth,
                Height = CheatNumberBoxHeight,
                Text = label,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 24.0,
                FontWeight = FontWeights.SemiBold,
                Foreground = LogoWhite[2],
                VerticalAlignment = VerticalAlignment.Center,
                TextAlignment = TextAlignment.Left,
                IsHitTestVisible = false
            });

            textBox.Margin = new Thickness(0.0, 0.0, CheatButtonGap, 0.0);
            row.Children.Add(textBox);

            foreach (CheatButtonSpec action in actions)
            {
                GameButton button = CreateOverlayActionButton(action.Text, action.Brushes, CheatButtonWidth, CheatButtonHeight, CheatButtonFontSize);
                button.Clicked += _ => action.Action();
                button.Visual.Margin = new Thickness(0.0, 0.0, CheatButtonGap, 0.0);
                row.Children.Add(button.Visual);
            }

            return row;
        }

        private TextBox CreateCheatIntegerTextBox(string initialText)
        {
            TextBox textBox = new()
            {
                Width = CheatNumberBoxWidth,
                Height = CheatNumberBoxHeight,
                Text = initialText,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = CheatNumberBoxFontSize,
                FontWeight = FontWeights.SemiBold,
                Foreground = BorderBlack,
                Background = CardWhite[2],
                BorderBrush = BorderBlack,
                BorderThickness = new Thickness(3.0),
                TextAlignment = TextAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center,
                MaxLength = 6
            };

            bool isUpdating = false;
            textBox.PreviewTextInput += (_, e) => e.Handled = !e.Text.All(char.IsDigit);
            DataObject.AddPastingHandler(textBox, (_, e) =>
            {
                string? pastedText = e.DataObject.GetData(DataFormats.Text) as string;
                if (string.IsNullOrEmpty(pastedText) || !pastedText.All(char.IsDigit))
                {
                    e.CancelCommand();
                }
            });
            textBox.TextChanged += (_, _) =>
            {
                if (isUpdating)
                {
                    return;
                }

                string sanitized = new(textBox.Text.Where(char.IsDigit).ToArray());
                if (sanitized == textBox.Text)
                {
                    return;
                }

                isUpdating = true;
                textBox.Text = sanitized;
                textBox.CaretIndex = textBox.Text.Length;
                isUpdating = false;
            };
            textBox.GotKeyboardFocus += (_, _) => textBox.SelectAll();
            textBox.PreviewMouseLeftButtonDown += (_, e) =>
            {
                if (textBox.IsKeyboardFocusWithin)
                {
                    return;
                }

                e.Handled = true;
                textBox.Focus();
                textBox.SelectAll();
            };

            return textBox;
        }

        private static int ReadCheatInteger(TextBox textBox, int fallback, int min, int max)
        {
            int value = int.TryParse(textBox.Text, out int parsed) ? parsed : fallback;
            value = Math.Clamp(value, min, max);
            textBox.Text = value.ToString();
            textBox.CaretIndex = textBox.Text.Length;
            return value;
        }

        private void RollDiceCheat(Func<InformationOverlaySurface?> surfaceProvider, int diceCount)
        {
            SelectToken(surfaceProvider, "Choose token for dice", token =>
            {
                Board? board = token.GetBoard();
                if (board == null)
                {
                    return;
                }

                ShowDiceRollOverlay(
                    token,
                    board,
                    token.PlayerId,
                    diceCount,
                    _engine == null ? null : (count, transforms) => _engine.RollDice(count, transforms),
                    onCloseAfterRoll: null,
                    allowUserClose: true);
            });
        }

        private void MoveTokenCheat(Func<InformationOverlaySurface?> surfaceProvider, int distance)
        {
            SelectToken(surfaceProvider, "Choose token to move", token =>
                RunCheatAction(surfaceProvider, () => _engine?.AdvanceToken(token, distance)));
        }

        private void TimeTravelTokenCheat(Func<InformationOverlaySurface?> surfaceProvider, int months, bool future)
        {
            SelectToken(surfaceProvider, future ? "Choose token to send to the future" : "Choose token to send to the past", token =>
                RunCheatAction(surfaceProvider, () =>
                {
                    if (future)
                    {
                        _engine?.TimeTravelFuture(token, months, allowCarryPossessions: false);
                    }
                    else
                    {
                        _engine?.TimeTravelPast(token, months, allowCarryPossessions: false);
                    }
                }));
        }

        private void RunCheatAction(Func<InformationOverlaySurface?> surfaceProvider, Action action)
        {
            if (_state.IsGameEnded) return;
            action();
            surfaceProvider()?.Rebuild(CreateCheatOverlaySpec(surfaceProvider));
        }

        private void RenderCurrentStateAndReturnToCheats()
        {
            RenderCurrentState();
            ShowCheatOverlay();
        }

        private Board? GetDefaultCheatBoard()
        {
            if (TryGetSelectedButtonOriginBoard(out Board? selectedBoard) && selectedBoard != null)
            {
                return selectedBoard;
            }

            foreach (Timeline timeline in _state.Timelines)
            {
                if (!timeline.Ended && timeline.Boards.Count > 0)
                {
                    return timeline.Boards[^1];
                }
            }

            return _state.Timelines.FirstOrDefault(timeline => timeline.Boards.Count > 0)?.Boards[^1];
        }

        private List<Board> GetPresentBoards(bool includeEnded = false)
        {
            List<Board> boards = [];
            foreach (Timeline timeline in _state.Timelines)
            {
                if ((!includeEnded && timeline.Ended) || timeline.Boards.Count == 0)
                {
                    continue;
                }

                boards.Add(timeline.Boards[^1]);
            }

            return boards;
        }

        private List<Board> GetAllBoards(bool includeEnded = false)
        {
            List<Board> boards = [];
            foreach (Timeline timeline in _state.Timelines)
            {
                if (!includeEnded && timeline.Ended)
                {
                    continue;
                }

                boards.AddRange(timeline.Boards);
            }

            return boards;
        }

        private void SelectAnyBoard(Func<InformationOverlaySurface?> surfaceProvider, string title, Action<Board> onSelected)
        {
            List<Board> boards = GetAllBoards();
            if (boards.Count == 0)
            {
                return;
            }

            Action restore = HideInformationOverlayForWorldChoice(surfaceProvider);
            ShowBoardChoiceOverlay(boards, -1, title, onSelected, restore);
        }

        private void SelectPresentBoard(Func<InformationOverlaySurface?> surfaceProvider, string title, Action<Board> onSelected)
        {
            List<Board> boards = GetPresentBoards();
            if (boards.Count == 0)
            {
                return;
            }

            Action restore = HideInformationOverlayForWorldChoice(surfaceProvider);
            ShowBoardChoiceOverlay(boards, -1, title, onSelected, restore);
        }

        private void SelectMoneyTarget(Func<InformationOverlaySurface?> surfaceProvider, int amount, bool setExact = false)
        {
            SelectPresentBoard(surfaceProvider, "Choose board for money cheat", board =>
            {
                SelectPlayerOnBoard(surfaceProvider, board, "Choose player for money cheat", playerId =>
                {
                    if (setExact)
                    {
                        board.SetMoney(playerId, amount);
                    }
                    else
                    {
                        board.ChangeMoney(playerId, amount);
                    }

                    surfaceProvider()?.Rebuild(CreateCheatOverlaySpec(surfaceProvider));
                });
            });
        }

        private void SelectPlayerOnBoard(Func<InformationOverlaySurface?> surfaceProvider, Board board, string title, Action<byte> onSelected)
        {
            List<byte> playerIds = [];
            for (byte playerId = 0; playerId < _state.NPlayers; ++playerId)
            {
                if (playerId < board.Bankruptcies.Length && !board.Bankruptcies[playerId])
                {
                    playerIds.Add(playerId);
                }
            }

            if (playerIds.Count == 0)
            {
                return;
            }

            Action restore = HideInformationOverlayForWorldChoice(surfaceProvider);
            ShowBankChoiceOverlay(board, playerIds, title, onSelected, restore);
        }

        private void SelectAnyPlayer(Func<InformationOverlaySurface?> surfaceProvider, string title, Action<byte> onSelected)
        {
            Board? board = GetPresentBoards().FirstOrDefault();
            if (board == null)
            {
                return;
            }

            List<byte> playerIds = [];
            for (byte playerId = 0; playerId < _state.NPlayers; ++playerId)
            {
                if (playerId >= board.Bankruptcies.Length
                    || board.Bankruptcies[playerId]
                    || _state.BankruptPlayers.Contains(playerId))
                {
                    continue;
                }

                playerIds.Add(playerId);
            }

            if (playerIds.Count == 0)
            {
                return;
            }

            Action restore = HideInformationOverlayForWorldChoice(surfaceProvider);
            ShowBankChoiceOverlay(board, playerIds, title, onSelected, restore);
        }

        private void SelectToken(Func<InformationOverlaySurface?> surfaceProvider, string title, Action<Token> onSelected)
        {
            SelectPresentBoard(surfaceProvider, title, board =>
            {
                List<Token> tokens = [.. board.Tokens];
                if (tokens.Count == 0)
                {
                    surfaceProvider()?.Rebuild(CreateCheatOverlaySpec(surfaceProvider));
                    return;
                }

                Action restore = HideInformationOverlayForWorldChoice(surfaceProvider);
                FocusCameraOnBoard(board);
                ShowTokenChoiceOverlay(board, tokens, "Choose token", onSelected, restore);
            });
        }

        private void SelectProperty(Func<InformationOverlaySurface?> surfaceProvider, string title, Action<Board, byte> onSelected)
        {
            SelectPresentBoard(surfaceProvider, "Choose board for property cheat", board =>
            {
                List<byte> choices = GetPropertySpaceIndices();
                Action restore = HideInformationOverlayForWorldChoice(surfaceProvider);
                FocusCameraOnBoard(board);
                ShowPropertyChoiceOverlay(board, choices, title, spaceIndex => onSelected(board, spaceIndex), restore);
            });
        }

        private Action HideInformationOverlayForWorldChoice(Func<InformationOverlaySurface?> surfaceProvider)
        {
            FrameworkElement? root = surfaceProvider()?.Overlay.Parent as FrameworkElement;
            Visibility previousVisibility = root?.Visibility ?? Visibility.Visible;
            bool previousHitTesting = root?.IsHitTestVisible ?? true;
            if (root != null)
            {
                root.Visibility = Visibility.Hidden;
                root.IsHitTestVisible = false;
            }

            return () =>
            {
                if (root == null)
                {
                    return;
                }

                root.Visibility = previousVisibility;
                root.IsHitTestVisible = previousHitTesting;
            };
        }

        private void BranchTimelineFromBoard(Board board)
        {
            _state.Timelines.Add(new Timeline(board, _state.Timelines.Count, _state.PlayerTurn));
            _state.RebuildActiveTokens();
            RenderCurrentStateAndReturnToCheats();
        }

        private void FreezeTimelineCheat(Func<InformationOverlaySurface?> surfaceProvider, int months)
        {
            SelectPresentBoard(surfaceProvider, "Choose timeline to freeze", board =>
                RunCheatAction(surfaceProvider, () => FreezeTimeline(board, months)));
        }

        private void FreezeTimeline(Board board, int months)
        {
            Timeline? timeline = GetTimeline(board.Dimension);
            timeline?.Freeze((byte)Math.Clamp(months, 1, CheatFreezeMonthsMax));
        }

        private void EndTimeline(Board board)
        {
            if (_engine != null)
            {
                _engine.EndTimeline(board);
                RenderCurrentStateAndReturnToCheats();
                return;
            }

            Timeline? timeline = GetTimeline(board.Dimension);
            if (timeline == null)
            {
                return;
            }

            timeline.Ended = true;
            _state.NotifyTimelineUpdated(timeline);
            RenderCurrentStateAndReturnToCheats();
        }

        private Timeline? GetTimeline(int dimension)
        {
            return dimension >= 0 && dimension < _state.Timelines.Count ? _state.Timelines[dimension] : null;
        }

        private Canvas CreateCheatPropertyGrid(Board board, Func<InformationOverlaySurface?> surfaceProvider)
        {
            Canvas canvas = new()
            {
                Width = PlayerHoldingsOverlayLayout.ContentWidth,
                Background = Brushes.Transparent
            };

            double x = 0.0;
            double y = 0.0;
            foreach (byte spaceIndex in GetPropertySpaceIndices())
            {
                if (x > 0.0 && x + PropertyCardWidth > PlayerHoldingsOverlayLayout.ContentWidth)
                {
                    x = 0.0;
                    y += PropertyCardHeight + PropertyRowGap;
                }

                GameButton button = CreateCheatPropertyMiniButton(board, spaceIndex, surfaceProvider);
                Canvas.SetLeft(button.Visual, x);
                Canvas.SetTop(button.Visual, y);
                canvas.Children.Add(button.Visual);
                x += PropertyCardWidth + PropertyCardGap;
            }

            canvas.Height = y + PropertyCardHeight;
            return canvas;
        }

        private FrameworkElement CreateCheatCommunityCardGrid(Func<InformationOverlaySurface?> surfaceProvider)
        {
            WrapPanel panel = new()
            {
                Width = PlayerHoldingsOverlayLayout.ContentWidth,
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Stretch
            };

            foreach (CardDefinition definition in _state.Definition.CommunityChestDeck)
            {
                panel.Children.Add(CreateCheatCommunityCardCell(definition, surfaceProvider));
            }

            return panel;
        }

        private FrameworkElement CreateCheatChanceCardGrid(Func<InformationOverlaySurface?> surfaceProvider)
        {
            WrapPanel panel = new()
            {
                Width = PlayerHoldingsOverlayLayout.ContentWidth,
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Stretch
            };

            foreach (CardDefinition definition in _state.Definition.ChanceDeck)
            {
                panel.Children.Add(CreateCheatChanceCardCell(definition, surfaceProvider));
            }

            return panel;
        }

        private FrameworkElement CreateCheatCommunityCardCell(CardDefinition definition, Func<InformationOverlaySurface?> surfaceProvider)
        {
            StackPanel cell = new()
            {
                Width = CheatCardCellWidth,
                Height = CheatCardCellHeight,
                Orientation = Orientation.Vertical,
                Margin = new Thickness(0.0, 0.0, 10.0, 16.0)
            };

            Rectangle shape = new()
            {
                Width = CheatCardWidth,
                Height = CheatCardHeight,
                RadiusX = CheatCardCornerRadius,
                RadiusY = CheatCardCornerRadius,
                Stroke = Brushes.Transparent,
                StrokeThickness = 0.0,
                SnapsToDevicePixels = true
            };

            GameButton button = new(shape,
            [
                CreateCardFaceBrush(definition.VisualKind, CheatCardWidth, CheatCardHeight, CheatCardBorderThickness, CheatCardCornerRadius, 0),
                CreateCardFaceBrush(definition.VisualKind, CheatCardWidth, CheatCardHeight, CheatCardBorderThickness, CheatCardCornerRadius, 1),
                CreateCardFaceBrush(definition.VisualKind, CheatCardWidth, CheatCardHeight, CheatCardBorderThickness, CheatCardCornerRadius, 2)
            ]);
            button.Clicked += _ => ShowCheatCommunityCardOptions(surfaceProvider, definition);
            button.Visual.HorizontalAlignment = HorizontalAlignment.Center;
            cell.Children.Add(button.Visual);

            cell.Children.Add(new TextBlock
            {
                Text = definition.Weight == 0 ? $"{definition.Title}\n(weight 0)" : $"{definition.Title}\nx{definition.Weight}",
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 12.0,
                Foreground = LogoWhite[2],
                TextAlignment = TextAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Margin = new Thickness(0.0, 6.0, 0.0, 0.0),
                IsHitTestVisible = false
            });

            return cell;
        }

        private FrameworkElement CreateCheatChanceCardCell(CardDefinition definition, Func<InformationOverlaySurface?> surfaceProvider)
        {
            StackPanel cell = new()
            {
                Width = CheatCardCellWidth,
                Height = CheatCardCellHeight,
                Orientation = Orientation.Vertical,
                Margin = new Thickness(0.0, 0.0, 10.0, 16.0)
            };

            Rectangle shape = new()
            {
                Width = CheatCardWidth,
                Height = CheatCardHeight,
                RadiusX = CheatCardCornerRadius,
                RadiusY = CheatCardCornerRadius,
                Stroke = Brushes.Transparent,
                StrokeThickness = 0.0,
                SnapsToDevicePixels = true
            };

            GameButton button = new(shape,
            [
                CreateCardFaceBrush(definition.VisualKind, CheatCardWidth, CheatCardHeight, CheatCardBorderThickness, CheatCardCornerRadius, 0),
                CreateCardFaceBrush(definition.VisualKind, CheatCardWidth, CheatCardHeight, CheatCardBorderThickness, CheatCardCornerRadius, 1),
                CreateCardFaceBrush(definition.VisualKind, CheatCardWidth, CheatCardHeight, CheatCardBorderThickness, CheatCardCornerRadius, 2)
            ]);
            button.Clicked += _ => ShowCheatChanceCardOptions(surfaceProvider, definition);
            button.Visual.HorizontalAlignment = HorizontalAlignment.Center;
            cell.Children.Add(button.Visual);

            cell.Children.Add(new TextBlock
            {
                Text = GetCheatChanceCardCaption(definition),
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 12.0,
                Foreground = LogoWhite[2],
                TextAlignment = TextAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Margin = new Thickness(0.0, 6.0, 0.0, 0.0),
                IsHitTestVisible = false
            });

            return cell;
        }

        private static string GetCheatChanceCardCaption(CardDefinition definition)
        {
            if (definition.Title is "Travel" or "Train Ride")
            {
                return $"{definition.Title}\n{definition.Description}";
            }

            return definition.Weight == 1
                ? definition.Title
                : $"{definition.Title}\nx{definition.Weight}";
        }

        private void ShowCheatCommunityCardOptions(Func<InformationOverlaySurface?> surfaceProvider, CardDefinition definition)
        {
            Card card = CreateCardFromDefinition(definition);
            List<StreetCardActionSpec> actions =
            [
                new("Give", StreetActionButtonKind.Give, () => GiveCommunityCardCheat(surfaceProvider, definition))
            ];

            InformationOverlaySurface? parentSurface = surfaceProvider();
            if (parentSurface != null)
            {
                CardDisplayOverlaySurface surface = ShowPlayableCardOverlayInExistingOverlay(parentSurface.Overlay, card, reserveButtonArea: true);
                AddStreetActionButtons(surface, actions);
            }
            else
            {
                CardDisplayOverlaySurface surface = ShowPlayableCardOverlay(card, reserveButtonArea: true);
                AddStreetActionButtons(surface, actions);
            }
        }

        private void GiveCommunityCardCheat(Func<InformationOverlaySurface?> surfaceProvider, CardDefinition definition)
        {
            SelectPresentBoard(surfaceProvider, "Choose board for card cheat", board =>
            {
                SelectPlayerOnBoard(surfaceProvider, board, "Choose player to receive card", playerId =>
                {
                    Card card = CreateCardFromDefinition(definition);
                    board.AddCard(playerId, card);
                    surfaceProvider()?.Rebuild(CreateCheatOverlaySpec(surfaceProvider));
                });
            });
        }

        private void ShowCheatChanceCardOptions(Func<InformationOverlaySurface?> surfaceProvider, CardDefinition definition)
        {
            Card card = CreateCardFromDefinition(definition);
            List<StreetCardActionSpec> actions =
            [
                new("Resolve", StreetActionButtonKind.Play, () => ResolveChanceCardCheat(surfaceProvider, definition))
            ];

            InformationOverlaySurface? parentSurface = surfaceProvider();
            if (parentSurface != null)
            {
                CardDisplayOverlaySurface surface = ShowPlayableCardOverlayInExistingOverlay(parentSurface.Overlay, card, reserveButtonArea: true);
                AddStreetActionButtons(surface, actions);
            }
            else
            {
                CardDisplayOverlaySurface surface = ShowPlayableCardOverlay(card, reserveButtonArea: true);
                AddStreetActionButtons(surface, actions);
            }
        }

        private void ResolveChanceCardCheat(Func<InformationOverlaySurface?> surfaceProvider, CardDefinition definition)
        {
            SelectToken(surfaceProvider, "Choose token to resolve Chance card", token =>
            {
                surfaceProvider()?.Close(UiOverlayCloseReason.Programmatic);
                Card card = CreateCardFromDefinition(definition);
                card.ApplyEffect(token);
            });
        }

        private Card CreateCardFromDefinition(CardDefinition definition)
        {
            return _engine?.CreateCard(definition)
                ?? new Card(definition.Title, definition.Description, [.. definition.Values], null, definition.VisualKind, definition.EffectKind);
        }

        private GameButton CreateCheatPropertyMiniButton(Board board, byte spaceIndex, Func<InformationOverlaySurface?> surfaceProvider)
        {
            int groupNumber = GetCheatPropertyGroupNumber(spaceIndex);
            Rectangle shape = new()
            {
                Width = PropertyCardWidth,
                Height = PropertyCardHeight,
                RadiusX = PropertyCardCornerRadius,
                RadiusY = PropertyCardCornerRadius,
                Stroke = Brushes.Transparent,
                StrokeThickness = 0.0
            };

            GameButton button = new(shape,
            [
                CreatePropertyMiniBrush(board, spaceIndex, groupNumber, 0),
                CreatePropertyMiniBrush(board, spaceIndex, groupNumber, 1),
                CreatePropertyMiniBrush(board, spaceIndex, groupNumber, 2)
            ])
            {
                Tag = spaceIndex
            };
            button.Clicked += _ => ShowCheatPropertyOptions(surfaceProvider, board, spaceIndex);
            return button;
        }

        private void ShowCheatPropertyOptions(Func<InformationOverlaySurface?> surfaceProvider, Board board, byte spaceIndex)
        {
            List<StreetCardActionSpec> actions =
            [
                new("Give Turn", StreetActionButtonKind.Buy, () => RunCheatAction(surfaceProvider, () =>
                {
                    if (_state.PlayerTurn < _state.NPlayers)
                    {
                        board.SetOwner(spaceIndex, _state.PlayerTurn);
                        if (board.PropertyValues[spaceIndex] == 0)
                        {
                            board.SetHouses(spaceIndex, 1);
                        }
                    }
                })),
                new("Disown", StreetActionButtonKind.Leave, () => RunCheatAction(surfaceProvider, () =>
                {
                    board.SetHouses(spaceIndex, 1);
                    board.SetOwner(spaceIndex, 255);
                })),
                new("Mortgage", StreetActionButtonKind.Mortgage, () => RunCheatAction(surfaceProvider, () => board.SetHouses(spaceIndex, 0))),
                new("Unmortgage", StreetActionButtonKind.PayMortgage, () => RunCheatAction(surfaceProvider, () => board.SetHouses(spaceIndex, 1))),
                new("+House", StreetActionButtonKind.BuyHouse, () => RunCheatAction(surfaceProvider, () =>
                {
                    if (_state.Spaces[spaceIndex].Buildable)
                    {
                        board.SetHouses(spaceIndex, (byte)Math.Min(7, Math.Max(2, board.PropertyValues[spaceIndex] + 1)));
                    }
                })),
                new("-House", StreetActionButtonKind.SellHouse, () => RunCheatAction(surfaceProvider, () =>
                {
                    if (_state.Spaces[spaceIndex].Buildable)
                    {
                        board.SetHouses(spaceIndex, (byte)Math.Max(1, board.PropertyValues[spaceIndex] - 1));
                    }
                })),
                new("Upgrade", StreetActionButtonKind.UpgradeBlock, () => RunCheatAction(surfaceProvider, () => board.UpgradeBlock(spaceIndex))),
                new("View", StreetActionButtonKind.View, () =>
                {
                    surfaceProvider()?.Close();
                    FocusPropertyFromHoldings(board, spaceIndex);
                })
            ];

            InformationOverlaySurface? parentSurface = surfaceProvider();
            if (parentSurface != null)
            {
                if (IsStreetCategory(_state.Spaces[spaceIndex].Category))
                {
                    ShowStreetCardOverlayInExistingOverlay(parentSurface.Overlay, board, spaceIndex, actions);
                }
                else
                {
                    ShowSharedPropertyCardOverlayInExistingOverlay(parentSurface.Overlay, board, spaceIndex, actions);
                }
            }
            else if (IsStreetCategory(_state.Spaces[spaceIndex].Category))
            {
                ShowStreetCardOverlay(board, spaceIndex, actions);
            }
            else
            {
                ShowSharedPropertyCardOverlay(board, spaceIndex, actions);
            }
        }

        private List<byte> GetPropertySpaceIndices()
        {
            List<byte> spaceIndices = [];
            for (int i = 0; i < _state.BoardSize; ++i)
            {
                byte spaceIndex = checked((byte)i);
                if (IsPropertyCategory(_state.Spaces[spaceIndex].Category))
                {
                    spaceIndices.Add(spaceIndex);
                }
            }

            return spaceIndices;
        }

        private int GetCheatPropertyGroupNumber(byte spaceIndex)
        {
            foreach (IReadOnlyList<byte> block in _state.Definition.Blocks)
            {
                int number = GetSpaceNumberInBlock(block, spaceIndex);
                if (number > 1 || block.Count > 0 && block[0] == spaceIndex)
                {
                    return number;
                }
            }

            return 1;
        }

        private FrameworkElement CreateCheatVisualGallery()
        {
            WrapPanel panel = new()
            {
                Width = PlayerHoldingsOverlayLayout.ContentWidth,
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Stretch
            };

            foreach (SpaceCategory category in Enum.GetValues<SpaceCategory>())
            {
                panel.Children.Add(CreateCheatIconCell(category.ToString(), new Rectangle
                {
                    Width = CheatVisualIconSize,
                    Height = CheatVisualIconSize,
                    Fill = _spaceBrushFactory.DrawSpaceIcon(category, 1, InformationPanelBackground),
                    IsHitTestVisible = false
                }));
            }

            for (int face = 1; face <= 6; ++face)
            {
                panel.Children.Add(CreateCheatIconCell($"Die {face}", new Rectangle
                {
                    Width = CheatVisualIconSize,
                    Height = CheatVisualIconSize,
                    Fill = GameVisualDrawingHelpers.CreateDieBrush(face, CheatVisualIconSize, CheatVisualIconSize),
                    IsHitTestVisible = false
                }));
            }

            foreach (CardDefinition definition in _state.Definition.CommunityChestDeck)
            {
                panel.Children.Add(CreateCheatIconCell(definition.Title, new Rectangle
                {
                    Width = CheatVisualIconSize,
                    Height = CheatVisualIconSize,
                    Fill = CreatePlayableCardIconBrush(definition.VisualKind, CheatVisualIconSize, CheatVisualIconSize),
                    IsHitTestVisible = false
                }));
            }

            foreach (CardDefinition definition in _state.Definition.ChanceDeck)
            {
                panel.Children.Add(CreateCheatIconCell(definition.Title, new Rectangle
                {
                    Width = CheatVisualIconSize,
                    Height = CheatVisualIconSize,
                    Fill = CreatePlayableCardIconBrush(definition.VisualKind, CheatVisualIconSize, CheatVisualIconSize),
                    IsHitTestVisible = false
                }));
            }

            return panel;
        }

        private FrameworkElement CreateCheatIconCell(string caption, FrameworkElement visual)
        {
            StackPanel cell = new()
            {
                Width = CheatVisualCellWidth,
                Height = CheatVisualCellHeight,
                Orientation = Orientation.Vertical,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0.0, 0.0, 10.0, 16.0),
                IsHitTestVisible = false
            };

            Border visualHost = new()
            {
                Width = CheatVisualIconSize,
                Height = CheatVisualIconSize,
                Child = visual,
                Background = Brushes.Transparent,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            cell.Children.Add(visualHost);
            cell.Children.Add(new TextBlock
            {
                Text = caption,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 14.0,
                Foreground = LogoWhite[2],
                TextAlignment = TextAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Margin = new Thickness(0.0, 8.0, 0.0, 0.0),
                IsHitTestVisible = false
            });
            return cell;
        }

        private readonly record struct CheatButtonSpec(string Text, Brush[] Brushes, Action Action);
    }
}
