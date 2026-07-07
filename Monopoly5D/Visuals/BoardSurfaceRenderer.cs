using System;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Monopoly5D
{
    internal sealed class BoardSurfaceRenderer
    {
        private readonly GameVisualLayout _layout;
        private readonly GameVisualTheme _theme;
        private readonly SpaceBrushFactory _spaceBrushFactory;
        private readonly BoardVisualRegistry _boardVisualRegistry;
        private readonly double _pixelsPerDip;
        private readonly Action<object> _boardButtonClicked;
        private readonly Action<object> _spaceButtonClicked;
        private readonly Action<GameButton> _registerButton;

        public BoardSurfaceRenderer(
            GameVisualLayout layout,
            GameVisualTheme theme,
            SpaceBrushFactory spaceBrushFactory,
            BoardVisualRegistry boardVisualRegistry,
            double pixelsPerDip,
            Action<object> boardButtonClicked,
            Action<object> spaceButtonClicked,
            Action<GameButton> registerButton)
        {
            _layout = layout;
            _theme = theme;
            _spaceBrushFactory = spaceBrushFactory;
            _boardVisualRegistry = boardVisualRegistry;
            _pixelsPerDip = pixelsPerDip;
            _boardButtonClicked = boardButtonClicked;
            _spaceButtonClicked = spaceButtonClicked;
            _registerButton = registerButton;
        }

        public void DrawBoardSurface(Board board)
        {
            CreateBoardButton(board);
            CreateSpaceButtons(board);
        }

        private void CreateBoardButton(Board board)
        {
            DrawingGroup[]? boardGroups = _theme.BoardGroup;
            if (boardGroups == null)
            {
                return;
            }

            Brush[] boardBrush = new Brush[3];
            for (byte i = 0; i < 3; i++)
            {
                DrawingGroup group = boardGroups[i].Clone();
                GameVisualDrawingHelpers.AddCenteredText(group, $"Timeline {board.Dimension + 1}, Month {board.Month}", _theme.LogoTypeface, 12, _theme.LogoWhite[i], _layout.BoardSize, 221, _pixelsPerDip);
                group.Freeze();
                boardBrush[i] = new DrawingBrush(group) { Stretch = Stretch.Uniform };
            }

            Rectangle rectangle = new()
            {
                Width = _layout.BoardSize,
                Height = _layout.BoardSize
            };

            GameButton button = new(rectangle, boardBrush)
            {
                Tag = board
            };
            button.Clicked += _boardButtonClicked;
            _registerButton(button);

            (int x, int y) = _layout.GetBoardOrigin(board.Dimension, board.Month);
            _boardVisualRegistry.AddBoardButton(button, board, x, y, 0, true);
        }

        private void CreateSpaceButtons(Board board)
        {
            int spacesPerSide = _layout.BoardSpaceCount / 4;
            for (int i = 0; i < _layout.BoardSpaceCount; ++i)
            {
                byte spaceIndex = checked((byte)i);
                Brush[] brushes = [_spaceBrushFactory.DrawSpace(board, spaceIndex, 0),
                    _spaceBrushFactory.DrawSpace(board, spaceIndex, 1), _spaceBrushFactory.DrawSpace(board, spaceIndex, 2)];

                Rectangle rectangle = new()
                {
                    Width = i % spacesPerSide == 0 ? _layout.BoardSpaceHeight : _layout.BoardSpaceWidth,
                    Height = _layout.BoardSpaceHeight
                };

                GameButton button = new(rectangle, brushes)
                {
                    Tag = (board, spaceIndex)
                };
                button.Clicked += _spaceButtonClicked;
                _registerButton(button);

                (int boardX, int boardY) = _layout.GetBoardOrigin(board.Dimension, board.Month);
                (int x, int y) = _layout.GetSpaceOrigin(spaceIndex);
                bool isCorner = i % spacesPerSide == 0;
                int rotation = isCorner ? 0 : i / spacesPerSide;

                if (rotation % 2 == 1)
                {
                    x += ((int)rectangle.Height - (int)rectangle.Width) / 2;
                    y -= ((int)rectangle.Height - (int)rectangle.Width) / 2;
                }

                _boardVisualRegistry.AddSpaceButton(button, board, boardX + x, boardY + y, rotation);
            }
        }
    }
}
