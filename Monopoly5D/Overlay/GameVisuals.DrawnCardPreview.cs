using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using static Monopoly5D.TokenVisualLayout;

namespace Monopoly5D
{
    internal sealed partial class GameVisuals
    {
        private sealed class DrawnCardPreviewHandle : IDisposable
        {
            private readonly Canvas _canvas;
            private readonly FrameworkElement _visual;
            private readonly GameButton _button;
            private bool _disposed;

            public DrawnCardPreviewHandle(
                Canvas canvas,
                FrameworkElement visual,
                GameButton button)
            {
                _canvas = canvas;
                _visual = visual;
                _button = button;
            }

            public void Dispose()
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
                _canvas.Children.Remove(_visual);
                _button.Dispose();
            }
        }

        public IDisposable? ShowDrawnCardPreview(
            Token token,
            Card card,
            Action<Card> onClicked)
        {
            if (_mainWindow == null || !TryGetDrawnCardPreviewWorldPosition(token, out Point worldPoint))
            {
                return null;
            }

            Rectangle shape = new()
            {
                Width = DrawnCardPreviewWidth,
                Height = DrawnCardPreviewHeight,
                RadiusX = DrawnCardPreviewCornerRadius,
                RadiusY = DrawnCardPreviewCornerRadius,
                Stroke = Brushes.Transparent,
                StrokeThickness = 0.0,
                SnapsToDevicePixels = true
            };

            GameButton button = new(shape,
            [
                CreateCardFaceBrush(card.VisualKind, DrawnCardPreviewWidth, DrawnCardPreviewHeight, DrawnCardPreviewBorderThickness, DrawnCardPreviewCornerRadius, 0),
                CreateCardFaceBrush(card.VisualKind, DrawnCardPreviewWidth, DrawnCardPreviewHeight, DrawnCardPreviewBorderThickness, DrawnCardPreviewCornerRadius, 1),
                CreateCardFaceBrush(card.VisualKind, DrawnCardPreviewWidth, DrawnCardPreviewHeight, DrawnCardPreviewBorderThickness, DrawnCardPreviewCornerRadius, 2)
            ]);
            button.Clicked += _ => onClicked(card);

            FrameworkElement visual = button.Visual;
            visual.Width = DrawnCardPreviewWidth;
            visual.Height = DrawnCardPreviewHeight;
            Panel.SetZIndex(visual, 700);
            Canvas.SetLeft(visual, worldPoint.X - DrawnCardPreviewWidth / 2.0);
            Canvas.SetTop(visual, worldPoint.Y - DrawnCardPreviewHeight - DrawnCardPreviewBottomSpacing);
            _mainWindow.WorldPopupCanvas.Children.Add(visual);

            return new DrawnCardPreviewHandle(_mainWindow.WorldPopupCanvas, visual, button);
        }

        private bool TryGetDrawnCardPreviewWorldPosition(Token token, out Point worldPoint)
        {
            worldPoint = default;
            if (_mainWindow == null)
            {
                return false;
            }

            Board? board = token.GetBoard();
            if (board == null)
            {
                return false;
            }

            (int boardX, int boardY) = GetRelativeBoardOrigin(board.Dimension, board.Month);
            (int tokenX, int tokenY) = GetRelativeActiveTokenOrigin(token.SpaceIndex);
            worldPoint = new(
                boardX + tokenX + ActiveTokenSize / 2.0,
                boardY + tokenY);
            return true;
        }
    }
}
