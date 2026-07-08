using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Monopoly5D
{
    internal sealed partial class GameVisuals
    {
        private const double RemoteCursorDefaultScale = 0.72;
        private const double RemoteCursorNaturalWidth = 24.0;
        private const double RemoteCursorNaturalHeight = 32.0;
        private const double RemoteCursorBaseLabelFontSize = 8.0;
        private readonly Dictionary<byte, RemoteCursorVisual> _remoteCursorVisuals = [];
        private double _lastRemoteCursorScale = double.NaN;

        private double RemoteCursorScale => System.Math.Clamp(_appSettings.RemoteCursorScale, 0.40, 1.40);
        private double RemoteCursorWidth => RemoteCursorNaturalWidth * RemoteCursorScale;
        private double RemoteCursorHeight => RemoteCursorNaturalHeight * RemoteCursorScale;
        private double RemoteCursorHotspotX => 1.0 * RemoteCursorScale;
        private double RemoteCursorHotspotY => 1.0 * RemoteCursorScale;
        private double RemoteCursorLabelFontSize => RemoteCursorBaseLabelFontSize * RemoteCursorScale / RemoteCursorDefaultScale;
        private double RemoteCursorUiScale => RemoteCursorScale / RemoteCursorDefaultScale;

        internal void RefreshRemoteCursors()
        {
            if (_mainWindow == null || !IsMultiplayerEnabled || !_appSettings.ShowMultiplayerCursors)
            {
                ClearRemoteCursorVisuals();
                return;
            }

            double currentScale = RemoteCursorScale;
            if (double.IsNaN(_lastRemoteCursorScale)
                || System.Math.Abs(_lastRemoteCursorScale - currentScale) > 0.001)
            {
                ClearRemoteCursorVisuals();
                _lastRemoteCursorScale = currentScale;
            }

            HashSet<byte> visiblePlayers = [];
            foreach ((byte playerId, MultiplayerCursorState cursorState) in _multiplayer.RemoteCursors)
            {
                if (playerId >= _state.NPlayers
                    || CanControlPlayer(playerId)
                    || !_multiplayer.IsConnected(playerId))
                {
                    continue;
                }

                visiblePlayers.Add(playerId);
                if (!_remoteCursorVisuals.ContainsKey(playerId))
                {
                    RemoteCursorVisual visual = CreateRemoteCursorVisual(playerId);
                    _remoteCursorVisuals[playerId] = visual;
                    _mainWindow.RemoteCursorCanvas.Children.Add(visual.Root);
                }

                _remoteCursorVisuals[playerId].NameLabel.Visibility = _appSettings.ShowMultiplayerCursorNames
                    ? Visibility.Visible
                    : Visibility.Collapsed;
                PositionRemoteCursor(playerId, cursorState.WorldPosition);
            }

            foreach (byte playerId in new List<byte>(_remoteCursorVisuals.Keys))
            {
                if (!visiblePlayers.Contains(playerId))
                {
                    RemoveRemoteCursorVisual(playerId);
                }
            }
        }

        internal void UpdateRemoteCursorScreenPositions()
        {
            if (_mainWindow == null)
            {
                return;
            }

            foreach ((byte playerId, RemoteCursorVisual _) in _remoteCursorVisuals)
            {
                if (_multiplayer.RemoteCursors.TryGetValue(playerId, out MultiplayerCursorState? state))
                {
                    PositionRemoteCursor(playerId, state.WorldPosition);
                }
            }
        }

        private void ClearRemoteCursorVisuals()
        {
            if (_mainWindow != null)
            {
                foreach (RemoteCursorVisual visual in _remoteCursorVisuals.Values)
                {
                    _mainWindow.RemoteCursorCanvas.Children.Remove(visual.Root);
                }
            }

            _remoteCursorVisuals.Clear();
        }

        private void RemoveRemoteCursorVisual(byte playerId)
        {
            if (_remoteCursorVisuals.Remove(playerId, out RemoteCursorVisual? visual) && _mainWindow != null)
            {
                _mainWindow.RemoteCursorCanvas.Children.Remove(visual.Root);
            }
        }

        private RemoteCursorVisual CreateRemoteCursorVisual(byte playerId)
        {
            double cursorScale = RemoteCursorScale;
            double uiScale = RemoteCursorUiScale;
            Canvas root = new()
            {
                Width = 180.0 * uiScale,
                Height = RemoteCursorHeight + 18.0 * uiScale,
                IsHitTestVisible = false
            };

            Path cursor = new()
            {
                Data = CreateRemoteCursorGeometry(),
                Fill = GetRemoteCursorBrush(playerId),
                Stroke = BorderBlack,
                StrokeThickness = 1.5 / cursorScale,
                Stretch = Stretch.None,
                RenderTransform = new ScaleTransform(cursorScale, cursorScale),
                IsHitTestVisible = false
            };
            cursor.RenderTransform.Freeze();
            root.Children.Add(cursor);

            TextBlock name = new()
            {
                Text = GetPlayerName(playerId),
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = RemoteCursorLabelFontSize,
                FontWeight = FontWeights.SemiBold,
                Foreground = LogoWhite[2],
                Background = new SolidColorBrush(Color.FromArgb(150, 0, 0, 0)),
                Padding = new Thickness(3.0 * uiScale, 0.0, 3.0 * uiScale, 1.0 * uiScale),
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxWidth = 112.0 * uiScale,
                IsHitTestVisible = false,
                Visibility = _appSettings.ShowMultiplayerCursorNames ? Visibility.Visible : Visibility.Collapsed
            };
            Canvas.SetLeft(name, RemoteCursorWidth * 0.55 + 4.0 * uiScale);
            Canvas.SetTop(name, RemoteCursorHeight * 0.45);
            root.Children.Add(name);

            return new RemoteCursorVisual(root, name);
        }

        private void PositionRemoteCursor(byte playerId, Point worldPosition)
        {
            if (_mainWindow == null || !_remoteCursorVisuals.TryGetValue(playerId, out RemoteCursorVisual? visual))
            {
                return;
            }

            Point screenPosition = _mainWindow.WorldToScreen(worldPosition);
            Canvas.SetLeft(visual.Root, screenPosition.X - RemoteCursorHotspotX);
            Canvas.SetTop(visual.Root, screenPosition.Y - RemoteCursorHotspotY);
        }

        private Brush GetRemoteCursorBrush(byte playerId)
        {
            if (playerId < PlayerColors.Length)
            {
                return PlayerColors[playerId][1];
            }

            return BankruptcyGray[1];
        }

        private static Geometry CreateRemoteCursorGeometry()
        {
            StreamGeometry geometry = new()
            {
                FillRule = FillRule.Nonzero
            };

            using StreamGeometryContext context = geometry.Open();
            context.BeginFigure(new Point(2.5, 1.5), isFilled: true, isClosed: true);
            context.LineTo(new Point(2.5, 25.0), isStroked: true, isSmoothJoin: true);
            context.LineTo(new Point(8.7, 18.7), isStroked: true, isSmoothJoin: true);
            context.LineTo(new Point(13.3, 30.5), isStroked: true, isSmoothJoin: true);
            context.LineTo(new Point(18.7, 28.4), isStroked: true, isSmoothJoin: true);
            context.LineTo(new Point(14.1, 16.8), isStroked: true, isSmoothJoin: true);
            context.LineTo(new Point(22.8, 16.8), isStroked: true, isSmoothJoin: true);
            geometry.Freeze();
            return geometry;
        }

        private sealed record RemoteCursorVisual(Canvas Root, TextBlock NameLabel);
    }
}
