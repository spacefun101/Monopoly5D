using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace Monopoly5D
{
    internal sealed partial class GameVisuals
    {
        private readonly BoardDeactivationRenderer _boardDeactivationRenderer;

        private sealed class BoardDeactivationRenderer
        {
            private readonly GameVisuals _owner;
            private MainWindow? _mainWindow => _owner._mainWindow;
            private BoardVisualRegistry _boardVisualRegistry => _owner._boardVisualRegistry;
            private BankVisualRenderer _bankVisuals => _owner._bankVisuals;
            private int BoardSize => _owner.BoardSize;
            private double BigBorderWidth => _owner.BigBorderWidth;
            private (int, int)[] BankLocations => _owner.BankLocations;
            private int InactiveTokenSize => _owner.InactiveTokenSize;
            private Brush[][] InactiveTokenBrushes => _owner.InactiveTokenBrushes;
            private Brush BorderBlack => _owner.BorderBlack;
            private double PixelsPerDip => _owner.PixelsPerDip;

            public BoardDeactivationRenderer(GameVisuals owner)
            {
                _owner = owner;
            }

            public void DeactivateBoard(Board board)
            {
                _bankVisuals.ClearBoardState(board);

                DrawingGroup[] groups = [new(), new(), new()];

                if (!_boardVisualRegistry.TryGetSpaceButtons(board, out List<GameButton>? spaceButtons) || spaceButtons == null || spaceButtons.Count == 0)
                {
                    return;
                }

                if (!_boardVisualRegistry.TryGetBoardButtons(board, out List<GameButton>? boardButtons) || boardButtons == null || boardButtons.Count == 0)
                {
                    return;
                }

                List<GameButton> buttons = [.. boardButtons, .. spaceButtons];

                using (DrawingContext dc0 = groups[0].Open())
                using (DrawingContext dc1 = groups[1].Open())
                using (DrawingContext dc2 = groups[2].Open())
                {
                    DrawingContext[] dcs = [dc0, dc1, dc2];

                    foreach (GameButton button in buttons)
                    {
                        double x = 0;
                        double y = 0;
                        int rotation = 0;

                        if (button.Tag is ValueTuple<Board, byte> spaceTag)
                        {
                            byte position = spaceTag.Item2;
                            int spacesPerSide = _owner.BoardSpaceCount / 4;
                            (x, y) = _owner.GetRelativeSpaceOrigin(position);
                            rotation = position % spacesPerSide == 0 ? 0 : position / spacesPerSide;
                        }
                        else if (button.Tag is ValueTuple<byte, Board> bankTag)
                        {
                            (x, y) = BankLocations[bankTag.Item1];
                            x -= BigBorderWidth;
                            y -= BigBorderWidth;
                        }

                        double width = button.Visual.Width;
                        double height = button.Visual.Height;
                        Brush[] buttonBrushes = [button.Pressed, button.Normal, button.Hover];

                        if (rotation % 2 == 1)
                        {
                            x += (height - width) / 2;
                            y -= (height - width) / 2;
                        }

                        Point center = new(x + width / 2.0, y + height / 2.0);

                        for (byte i = 0; i < 3; ++i)
                        {
                            DrawingContext dc = dcs[i];
                            dc.PushTransform(new RotateTransform(90 * rotation, center.X, center.Y));
                            dc.DrawRectangle(buttonBrushes[i], null, new Rect(x, y, width, height));
                            DrawButtonText(button, dc, x, y);
                            dc.Pop();
                        }
                    }

                    foreach (Token token in board.Tokens)
                    {
                        _owner.RemoveToken(token);

                        (int x, int y) = _owner.GetRelativeTokenOrigin(token);
                        int radius = InactiveTokenSize / 2;
                        x += radius;
                        y += radius;

                        Brush[] tokenBrushes = InactiveTokenBrushes[token.PlayerId];
                        for (byte i = 0; i < 3; ++i)
                        {
                            dcs[i].DrawEllipse(tokenBrushes[i], null, new Point(x, y), radius, radius);
                        }
                    }
                }

                Brush[] brushes = new Brush[3];
                for (byte i = 0; i < 3; ++i)
                {
                    groups[i].Freeze();
                    brushes[i] = CreateFrozenBitmapBrush(groups[i], BoardSize, BoardSize, Stretch.Uniform, DeactivatedBoardRasterScale);
                }

                _owner.HandleBoardButtonsBeingRemoved(board);

                foreach (GameButton button in buttons)
                {
                    _owner.UnregisterSelectableButton(button);
                    _mainWindow?.WorldButtonCanvas.Children.Remove(button.Visual);
                    _boardVisualRegistry.UnregisterBoardVisual(board, button.Visual);
                    button.Dispose();
                }

                _boardVisualRegistry.RemoveSpaceButtons(board);
                _boardVisualRegistry.RemoveBoardButtons(board);

                Rectangle rectangle = new() { Width = BoardSize, Height = BoardSize };
                GameButton boardButton = new(rectangle, brushes) { Tag = board };
                boardButton.Clicked += _owner.HandleBoardButtonClicked;
                _owner.RegisterSelectableButton(boardButton);
                (int boardX, int boardY) = _owner.GetRelativeBoardOrigin(board.Dimension, board.Month);
                _boardVisualRegistry.AddBoardButton(boardButton, board, boardX, boardY, 0, true);
            }

            private void DrawButtonText(GameButton button, DrawingContext dc, double x, double y)
            {
                IReadOnlyList<TextBlock> textBlocks = button.GetTextBlocks();
                if (textBlocks.Count == 0)
                {
                    return;
                }

                foreach (TextBlock textBlock in textBlocks)
                {
                    string text = textBlock.Text ?? string.Empty;
                    if (string.IsNullOrEmpty(text))
                    {
                        continue;
                    }

                    Brush brush = textBlock.Foreground ?? BorderBlack;
                    Typeface typeface = new(textBlock.FontFamily, textBlock.FontStyle, textBlock.FontWeight, textBlock.FontStretch);
                    FormattedText formatted = GameVisualDrawingHelpers.BuildFormattedText(text, typeface, textBlock.FontSize, brush, PixelsPerDip);

                    double textX = Canvas.GetLeft(textBlock);
                    double textY = Canvas.GetTop(textBlock);
                    if (double.IsNaN(textX))
                    {
                        textX = 0;
                    }
                    if (double.IsNaN(textY))
                    {
                        textY = 0;
                    }

                    dc.DrawText(formatted, new Point(x + textX, y + textY));
                }
            }

            private Brush CreateFrozenBitmapBrush(Drawing drawing, double widthDip, double heightDip, Stretch stretch, double rasterScale = 1.0)
            {
                DpiScale dpi = _mainWindow is null
                    ? new DpiScale(1.0, 1.0)
                    : VisualTreeHelper.GetDpi(_mainWindow);

                double clampedScale = Math.Max(1.0, rasterScale);
                int pixelWidth = Math.Max(1, (int)Math.Ceiling(widthDip * dpi.DpiScaleX * clampedScale));
                int pixelHeight = Math.Max(1, (int)Math.Ceiling(heightDip * dpi.DpiScaleY * clampedScale));
                DrawingVisual visual = new();
                using (DrawingContext dc = visual.RenderOpen())
                {
                    dc.DrawDrawing(drawing);
                }

                RenderTargetBitmap bitmap = new(pixelWidth, pixelHeight, 96.0 * dpi.DpiScaleX * clampedScale, 96.0 * dpi.DpiScaleY * clampedScale, PixelFormats.Pbgra32);
                bitmap.Render(visual);
                bitmap.Freeze();

                ImageBrush brush = new(bitmap)
                {
                    Stretch = stretch,
                    AlignmentX = AlignmentX.Left,
                    AlignmentY = AlignmentY.Top
                };
                brush.Freeze();
                return brush;
            }
        }
    }
}


