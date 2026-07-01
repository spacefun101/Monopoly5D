using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace Monopoly5D
{
    internal sealed partial class GameVisuals
    {
        private readonly BankVisualRenderer _bankVisuals;

        private sealed class BankVisualRenderer
        {
            private readonly GameVisuals _owner;
            private MainWindow? _mainWindow => _owner._mainWindow;
            private Random _rng => _owner._rng;
            private int BankMoneyWidth => _owner.BankMoneyWidth;
            private int BankCardWidth => _owner.BankCardWidth;
            private int BankHeight => _owner.BankHeight;
            private double BigBorderWidth => _owner.BigBorderWidth;
            private double BankMoneyDeltaFontSize => _owner.BankMoneyDeltaFontSize;
            private TimeSpan BankMoneyDeltaFadeDuration => _owner.BankMoneyDeltaFadeDuration;
            private (int, int)[] BankLocations => _owner.BankLocations;
            private Brush[][] BankBrushes => _owner.BankBrushes;
            private Brush[][] BankruptcyBankBrushes => _owner.BankruptcyBankBrushes;
            private Brush[][] PlayerColors => _owner.PlayerColors;
            private Brush BorderBlack => _owner.BorderBlack;
            private Brush MoneyGainGreen => _owner.MoneyGainGreen;
            private Brush MoneyLossRed => _owner.MoneyLossRed;
            private Typeface BankTypeface => _owner.BankTypeface;
            private double PixelsPerDip => _owner.PixelsPerDip;

            private readonly Dictionary<(Board Board, byte PlayerId), int> _displayedBankMoney = [];
            private readonly Dictionary<Board, List<FrameworkElement>> _bankMoneyDeltaVisuals = [];

            public BankVisualRenderer(GameVisuals owner)
            {
                _owner = owner;
            }

            public void ClearVisualState()
            {
                _displayedBankMoney.Clear();
                _bankMoneyDeltaVisuals.Clear();
            }

            public void ClearBoardState(Board board)
            {
                ClearBankMoneyDeltaVisuals(board);
                ClearDisplayedBankMoney(board);
            }

            public void UpdateBankVisuals(Board board, byte playerId)
            {
                if (!_owner._boardVisualRegistry.TryGetBoardButtons(board, out List<GameButton>? buttons) || buttons == null)
                {
                    return;
                }

                int currentMoney = board.Money[playerId];
                int previousMoney = _displayedBankMoney.TryGetValue((board, playerId), out int displayedMoney)
                    ? displayedMoney
                    : currentMoney;
                _displayedBankMoney[(board, playerId)] = currentMoney;

                foreach (GameButton button in buttons)
                {
                    if (button.Tag is not ValueTuple<byte, Board> tag || tag.Item1 != playerId || tag.Item2 != board)
                    {
                        continue;
                    }

                    Brush[] brushes = GetBankBrushes(board, playerId);
                    button.Pressed = brushes[0];
                    button.Normal = brushes[1];
                    button.Hover = brushes[2];

                    IReadOnlyList<TextBlock> textBlocks = button.GetTextBlocks();
                    UpdateBankTextBlocks(textBlocks, board, playerId);

                    button.Refresh();

                    int delta = currentMoney - previousMoney;
                    if (delta != 0)
                    {
                        ShowBankMoneyDelta(board, playerId, delta);
                    }
                    return;
                }
            }

            public void CreateBankButtons(Board board)
            {
                byte nPlayers = (byte)PlayerColors.Length;

                for (byte i = 0; i < nPlayers; ++i)
                {
                    Rectangle rectangle = new()
                    {
                        Width = BankCardWidth + BankMoneyWidth + 2 * BigBorderWidth,
                        Height = BankHeight + 2 * BigBorderWidth
                    };

                    TextBlock cardText = new()
                    {
                        FontSize = 20,
                        Foreground = BorderBlack
                    };
                    SetBankCardText(cardText, board.Cards[i].Count);

                    TextBlock moneyText = new()
                    {
                        FontSize = 28,
                        Foreground = BorderBlack
                    };
                    SetBankMoneyText(moneyText, board.Money[i]);

                    _displayedBankMoney[(board, i)] = board.Money[i];

                    GameButton button = new(rectangle, GetBankBrushes(board, i), texts: new List<TextBlock>([cardText, moneyText]))
                    {
                        Tag = (i, board)
                    };

                    button.Clicked += _owner.HandleBankButtonClicked;
                    _owner.RegisterSelectableButton(button);

                    (int X, int Y) = _owner.GetRelativeBoardOrigin(board.Dimension, board.Month);
                    (double x, double y) = BankLocations[i];
                    x -= BigBorderWidth;
                    y -= BigBorderWidth;

                    _owner._boardVisualRegistry.AddBoardButton(button, board, X + x, Y + y, 0, false);
                }
            }

            private Brush[] GetBankBrushes(Board board, byte playerId)
            {
                return board.Bankruptcies[playerId] ? BankruptcyBankBrushes[playerId] : BankBrushes[playerId];
            }

            private void UpdateBankTextBlocks(IReadOnlyList<TextBlock> textBlocks, Board board, byte playerId)
            {
                if (textBlocks.Count > 0)
                {
                    SetBankCardText(textBlocks[0], board.Cards[playerId].Count);
                }

                if (textBlocks.Count > 1)
                {
                    SetBankMoneyText(textBlocks[1], board.Money[playerId]);
                }
            }

            private void SetBankCardText(TextBlock cardText, int cardCount)
            {
                cardText.Text = FormatBankCardCount(cardCount);
                GameVisualDrawingHelpers.CenterText(cardText, BankCardWidth + 2 * BigBorderWidth, BankHeight + 2 * BigBorderWidth);
            }

            private void SetBankMoneyText(TextBlock moneyText, int money)
            {
                moneyText.Text = FormatBankMoney(money);
                Canvas.SetLeft(moneyText, BankCardWidth + 2 * BigBorderWidth);
                Canvas.SetTop(moneyText, BigBorderWidth + 0.15 * BankHeight);
            }

            private static string FormatBankCardCount(int cardCount)
            {
                return cardCount > 9 ? "+" : $"{cardCount}";
            }

            private static string FormatBankMoney(int money)
            {
                return money < 0 ? $"-${-money}" : $"${money}";
            }

            private void ShowBankMoneyDelta(Board board, byte playerId, int delta)
            {
                if (_mainWindow == null || delta == 0)
                {
                    return;
                }

                Brush moneyDeltaBrush = delta > 0 ? MoneyGainGreen : MoneyLossRed;
                FormattedText formatted = GameVisualDrawingHelpers.BuildFormattedText(
                    $"{(delta > 0 ? "+" : "-")}${Math.Abs(delta)}",
                    BankTypeface,
                    BankMoneyDeltaFontSize,
                    moneyDeltaBrush,
                    PixelsPerDip);
                Geometry textGeometry = formatted.BuildGeometry(new Point(0, 0));
                Rect bounds = textGeometry.Bounds;

                Path deltaText = new()
                {
                    Data = textGeometry,
                    Fill = moneyDeltaBrush,
                    Stroke = BorderBlack,
                    StrokeThickness = 0.1,
                    StrokeLineJoin = PenLineJoin.Round,
                    IsHitTestVisible = false,
                    Opacity = 1.0
                };

                (int boardX, int boardY) = _owner.GetRelativeBoardOrigin(board.Dimension, board.Month);
                (double bankX, double bankY) = BankLocations[playerId];
                double minX = boardX + bankX + BankCardWidth + 8.0;
                double maxX = boardX + bankX + BankCardWidth + BankMoneyWidth - bounds.Width - 6.0;
                double x = Math.Max(minX, maxX - _rng.NextDouble() * 16.0) - bounds.Left;
                double y = boardY + bankY + 1.0 + _rng.NextDouble() * 5.0 - bounds.Top;

                Canvas.SetLeft(deltaText, x);
                Canvas.SetTop(deltaText, y);
                Canvas.SetZIndex(deltaText, 100);

                _mainWindow.TokenGraphicsCanvas.Children.Add(deltaText);
                _owner._boardVisualRegistry.RegisterBoardVisual(board, deltaText, false);

                if (!_bankMoneyDeltaVisuals.TryGetValue(board, out List<FrameworkElement>? visuals))
                {
                    visuals = [];
                    _bankMoneyDeltaVisuals[board] = visuals;
                }
                visuals.Add(deltaText);

                DoubleAnimation fade = new(1.0, 0.0, new Duration(BankMoneyDeltaFadeDuration))
                {
                    FillBehavior = FillBehavior.Stop
                };
                fade.Completed += (_, _) => RemoveBankMoneyDeltaVisual(board, deltaText);
                deltaText.BeginAnimation(UIElement.OpacityProperty, fade);
            }

            private void RemoveBankMoneyDeltaVisual(Board board, FrameworkElement visual)
            {
                visual.BeginAnimation(UIElement.OpacityProperty, null);
                _mainWindow?.TokenGraphicsCanvas.Children.Remove(visual);
                _owner._boardVisualRegistry.UnregisterBoardVisual(board, visual);

                if (!_bankMoneyDeltaVisuals.TryGetValue(board, out List<FrameworkElement>? visuals))
                {
                    return;
                }

                visuals.Remove(visual);
                if (visuals.Count == 0)
                {
                    _bankMoneyDeltaVisuals.Remove(board);
                }
            }

            private void ClearBankMoneyDeltaVisuals(Board board)
            {
                if (!_bankMoneyDeltaVisuals.TryGetValue(board, out List<FrameworkElement>? visuals))
                {
                    return;
                }

                foreach (FrameworkElement visual in new List<FrameworkElement>(visuals))
                {
                    RemoveBankMoneyDeltaVisual(board, visual);
                }
            }

            private void ClearDisplayedBankMoney(Board board)
            {
                for (byte i = 0; i < PlayerColors.Length; ++i)
                {
                    _displayedBankMoney.Remove((board, i));
                }
            }
        }
    }
}



