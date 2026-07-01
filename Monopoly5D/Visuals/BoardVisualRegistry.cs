using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;

namespace Monopoly5D
{
    internal sealed class BoardVisualRegistry
    {
        private readonly MainWindow? _mainWindow;
        private readonly GameVisualLayout _layout;

        private readonly Dictionary<Board, List<GameButton>> _boardSpaceButtons = [];
        private readonly Dictionary<Board, List<GameButton>> _boardButtons = [];
        private readonly Dictionary<Board, List<FrameworkElement>> _boardVisuals = [];
        private readonly HashSet<FrameworkElement> _primaryBoardHitVisuals = [];
        private readonly HashSet<FrameworkElement> _detailBoardHitVisuals = [];

        private Rect _cullWorldRect = Rect.Empty;
        private bool _hasCullWorldRect;
        private const double CullPadding = 300.0;
        private const double CullHysteresis = 220.0;

        public BoardVisualRegistry(MainWindow? mainWindow, GameVisualLayout layout)
        {
            _mainWindow = mainWindow;
            _layout = layout;
        }

        public Rect CullWorldRect => _cullWorldRect;
        public bool HasCullWorldRect => _hasCullWorldRect;

        public void ClearVisualState()
        {
            _boardSpaceButtons.Clear();
            _boardButtons.Clear();
            _boardVisuals.Clear();
            _primaryBoardHitVisuals.Clear();
            _detailBoardHitVisuals.Clear();
        }

        public bool TryGetSpaceButtons(Board board, out List<GameButton>? buttons)
        {
            return _boardSpaceButtons.TryGetValue(board, out buttons);
        }

        public bool TryGetBoardButtons(Board board, out List<GameButton>? buttons)
        {
            return _boardButtons.TryGetValue(board, out buttons);
        }

        public void RemoveSpaceButtons(Board board)
        {
            _boardSpaceButtons.Remove(board);
        }

        public void RemoveBoardButtons(Board board)
        {
            _boardButtons.Remove(board);
        }

        public void AddSpaceButton(GameButton button, Board board, double x, double y, int rotation = 0)
        {
            Canvas.SetLeft(button.Visual, x);
            Canvas.SetTop(button.Visual, y);
            GameVisualDrawingHelpers.SetRotation(button.Visual, rotation);

            if (!_boardSpaceButtons.ContainsKey(board))
            {
                _boardSpaceButtons[board] = [];
            }
            _boardSpaceButtons[board].Add(button);

            _mainWindow?.WorldButtonCanvas.Children.Add(button.Visual);
            RegisterBoardVisual(board, button.Visual, false);
        }

        public void AddBoardButton(GameButton button, Board board, double x, double y, int rotation = 0, bool primaryHitTarget = false)
        {
            Canvas.SetLeft(button.Visual, x);
            Canvas.SetTop(button.Visual, y);
            GameVisualDrawingHelpers.SetRotation(button.Visual, rotation);

            if (!_boardButtons.ContainsKey(board))
            {
                _boardButtons[board] = [];
            }
            _boardButtons[board].Add(button);

            _mainWindow?.WorldButtonCanvas.Children.Add(button.Visual);
            RegisterBoardVisual(board, button.Visual, primaryHitTarget);
        }

        public void UpdateViewportCulling(Rect visibleWorldRect)
        {
            if (visibleWorldRect.IsEmpty || _boardVisuals.Count == 0)
            {
                _cullWorldRect = visibleWorldRect;
                _hasCullWorldRect = true;
                return;
            }

            Rect hideRect = ExpandRect(visibleWorldRect, CullPadding);
            Rect showRect = ExpandRect(visibleWorldRect, CullPadding + CullHysteresis);

            _cullWorldRect = hideRect;
            _hasCullWorldRect = true;

            foreach (KeyValuePair<Board, List<FrameworkElement>> pair in _boardVisuals)
            {
                bool currentlyVisible = false;
                foreach (FrameworkElement visual in pair.Value)
                {
                    if (visual.Visibility == Visibility.Visible)
                    {
                        currentlyVisible = true;
                        break;
                    }
                }

                bool shouldBeVisible = ShouldBoardBeVisible(pair.Key, currentlyVisible, hideRect, showRect);
                Visibility visibility = shouldBeVisible ? Visibility.Visible : Visibility.Collapsed;

                foreach (FrameworkElement visual in pair.Value)
                {
                    if (visual.Visibility != visibility)
                    {
                        visual.Visibility = visibility;
                    }
                }
            }
        }

        public void RegisterBoardVisual(Board board, FrameworkElement visual, bool primaryHitTarget)
        {
            if (!_boardVisuals.TryGetValue(board, out List<FrameworkElement>? visuals))
            {
                visuals = [];
                _boardVisuals[board] = visuals;
            }
            visuals.Add(visual);

            if (primaryHitTarget)
            {
                _primaryBoardHitVisuals.Add(visual);
            }
            else
            {
                _detailBoardHitVisuals.Add(visual);
            }

            if (_hasCullWorldRect)
            {
                visual.Visibility = IsBoardVisible(board, _cullWorldRect) ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        public void UnregisterBoardVisual(Board board, FrameworkElement visual)
        {
            if (!_boardVisuals.TryGetValue(board, out List<FrameworkElement>? visuals))
            {
                return;
            }

            visuals.Remove(visual);
            _primaryBoardHitVisuals.Remove(visual);
            _detailBoardHitVisuals.Remove(visual);

            if (visuals.Count == 0)
            {
                _boardVisuals.Remove(board);
            }
        }

        public void SetDetailHitTestingEnabled(bool enabled)
        {
            foreach (FrameworkElement visual in _primaryBoardHitVisuals)
            {
                visual.IsHitTestVisible = true;
            }

            foreach (FrameworkElement visual in _detailBoardHitVisuals)
            {
                visual.IsHitTestVisible = enabled;
            }
        }

        private bool ShouldBoardBeVisible(Board board, bool currentlyVisible, Rect hideRect, Rect showRect)
        {
            if (currentlyVisible)
            {
                return IsBoardVisible(board, hideRect);
            }
            return IsBoardVisible(board, showRect);
        }

        private bool IsBoardVisible(Board board, Rect worldRect)
        {
            return IsBoardVisible(board.Dimension, board.Month, worldRect);
        }

        private bool IsBoardVisible(int dimension, int month, Rect worldRect)
        {
            if (worldRect.IsEmpty)
            {
                return true;
            }

            (int x, int y) = _layout.GetBoardOrigin(dimension, month);
            Rect boardRect = new(x, y, _layout.BoardSize, _layout.BoardSize);
            return boardRect.IntersectsWith(worldRect);
        }

        private static Rect ExpandRect(Rect rect, double padding)
        {
            return new Rect(rect.X - padding, rect.Y - padding, rect.Width + 2 * padding, rect.Height + 2 * padding);
        }
    }
}
