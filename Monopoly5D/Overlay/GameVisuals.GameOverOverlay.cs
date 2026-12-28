using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using static Monopoly5D.GameOverOverlayLayout;

namespace Monopoly5D
{
    internal sealed partial class GameVisuals
    {
        private GameOverOverlayController? _gameOverOverlayController;

        public UiOverlay ShowGameOverOverlay()
        {
            UiOverlay? overlay = null;
            GameOverOverlayController? controller = null;
            overlay = ShowUiOverlay(_ =>
            {
                controller?.Dispose();
                if (ReferenceEquals(_gameOverOverlayController, controller))
                {
                    _gameOverOverlayController = null;
                }
            });

            controller = new GameOverOverlayController(this, overlay);
            _gameOverOverlayController = controller;
            overlay.Children.Add(controller.Root);
            controller.Start();
            return overlay;
        }

        internal bool TryHandleActiveGameOverOverlaySelectionKey(Key key)
        {
            return _gameOverOverlayController?.TryHandleSelectionKey(key) == true;
        }

        private string CreateGameOverMessage()
        {
            IReadOnlyList<byte> winners = _state.Winners;
            if (winners.Count == 0)
            {
                return "The game has ended with no winner.";
            }

            if (winners.Count == 1)
            {
                return $"{GetPlayerName(winners[0])} won.";
            }

            if (winners.Count == 2)
            {
                return $"{GetPlayerName(winners[0])} and {GetPlayerName(winners[1])} won.";
            }

            string[] names = new string[winners.Count];
            for (int i = 0; i < winners.Count; ++i)
            {
                names[i] = GetPlayerName(winners[i]);
            }

            return $"{string.Join(", ", names[..^1])}, and {names[^1]} won.";
        }

        private bool IsGameOverEventLogEntry(EventLogEntry entry)
        {
            return entry.Category == EventLogCategory.Game && entry.Importance == 0;
        }

        private sealed class GameOverOverlayController : IDisposable
        {
            private readonly GameVisuals _owner;
            private readonly UiOverlay _overlay;
            private readonly Canvas _root = new();
            private readonly Canvas _confettiCanvas = new() { ClipToBounds = true };
            private readonly Canvas _contentCanvas = new();
            private readonly Canvas _bottomCanvas = new();
            private readonly Rectangle _divider = new()
            {
                IsHitTestVisible = false
            };
            private readonly DispatcherTimer _timer = new()
            {
                Interval = TimeSpan.FromMilliseconds(33.0)
            };
            private readonly List<GameButton> _playerButtons = [];
            private readonly List<ConfettiPiece> _confetti = [];
            private readonly Random _rng = new();

            private double _dividerY;
            private double _scale = 1.0;
            private DateTime _lastTickUtc = DateTime.UtcNow;
            private double _spawnAccumulatorSeconds;
            private bool _isDisposed;

            public GameOverOverlayController(GameVisuals owner, UiOverlay overlay)
            {
                _owner = owner;
                _overlay = overlay;
                _root.IsHitTestVisible = true;
                _confettiCanvas.IsHitTestVisible = false;
                _contentCanvas.IsHitTestVisible = false;
                _divider.Fill = _owner.LogoWhite[2];
                _divider.IsHitTestVisible = false;
                _root.Children.Add(_contentCanvas);
                _root.Children.Add(_confettiCanvas);
                _root.Children.Add(_divider);
                _root.Children.Add(_bottomCanvas);

                _overlay.Loaded += HandleOverlayLoaded;
                _overlay.SizeChanged += HandleOverlaySizeChanged;
                _timer.Tick += HandleTimerTick;
            }

            public FrameworkElement Root => _root;

            public void Start()
            {
                _owner.SetSelectedButton(null);
                RefreshLayout();
                if (_owner.KeyboardSelectionNavigationEnabled && _playerButtons.Count > 0)
                {
                    _owner.SetSelectedButton(_playerButtons[0]);
                }
                _lastTickUtc = DateTime.UtcNow;
                _timer.Start();
            }

            public bool TryHandleSelectionKey(Key key)
            {
                int direction = key switch
                {
                    Key.A or Key.W => -1,
                    Key.D or Key.S => 1,
                    _ => 0
                };

                if (direction == 0)
                {
                    return false;
                }

                return SelectAdjacentPlayerButton(direction);
            }

            public void Dispose()
            {
                if (_isDisposed)
                {
                    return;
                }

                _isDisposed = true;
                _timer.Stop();
                _timer.Tick -= HandleTimerTick;
                _overlay.Loaded -= HandleOverlayLoaded;
                _overlay.SizeChanged -= HandleOverlaySizeChanged;
                ClearPlayerButtons();
                _confetti.Clear();
                _confettiCanvas.Children.Clear();
            }

            private void HandleOverlayLoaded(object sender, RoutedEventArgs e)
            {
                RefreshLayout();
            }

            private void HandleOverlaySizeChanged(object sender, SizeChangedEventArgs e)
            {
                RefreshLayout();
            }

            private void RefreshLayout()
            {
                double width = _overlay.ActualWidth > 1.0 ? _overlay.ActualWidth : ReferenceWidth;
                double height = _overlay.ActualHeight > 1.0 ? _overlay.ActualHeight : ReferenceHeight;
                _scale = Math.Max(0.35, Math.Min(width / ReferenceWidth, height / ReferenceHeight));
                _dividerY = Math.Max(360.0 * _scale, height * DividerTopRatio);

                _root.Width = width;
                _root.Height = height;
                _confettiCanvas.Width = width;
                _confettiCanvas.Height = _dividerY;
                _confettiCanvas.Clip = new RectangleGeometry(new Rect(0.0, 0.0, width, _dividerY));
                _contentCanvas.Width = width;
                _contentCanvas.Height = _dividerY;
                _bottomCanvas.Width = width;
                _bottomCanvas.Height = Math.Max(0.0, height - _dividerY - DividerThickness * _scale);
                Canvas.SetTop(_bottomCanvas, _dividerY + DividerThickness * _scale);

                _divider.Width = width;
                _divider.Height = DividerThickness * _scale;
                Canvas.SetLeft(_divider, 0.0);
                Canvas.SetTop(_divider, _dividerY);

                _contentCanvas.Children.Clear();
                _bottomCanvas.Children.Clear();
                ClearPlayerButtons();
                DrawHeader(width);
                DrawPodium(width);
                DrawPlayerSummaryBackdrop(width, height);
                DrawPlayerSummaries(width);
            }

            private void DrawHeader(double width)
            {
                AddCenteredText(
                    _contentCanvas,
                    "GAME OVER",
                    width / 2.0,
                    TitleTop * _scale,
                    TitleFontSize * _scale,
                    FontWeights.Bold);

                AddCenteredText(
                    _contentCanvas,
                    _owner.CreateGameOverMessage(),
                    width / 2.0,
                    MessageTop * _scale,
                    MessageFontSize * _scale,
                    FontWeights.Bold);
            }

            private void DrawPodium(double width)
            {
                double goldWidth = GoldPodiumWidth * _scale;
                double goldHeight = GoldPodiumHeight * _scale;
                double silverWidth = SilverPodiumWidth * _scale;
                double silverHeight = SilverPodiumHeight * _scale;
                double bronzeWidth = BronzePodiumWidth * _scale;
                double bronzeHeight = BronzePodiumHeight * _scale;
                double gap = PodiumGap * _scale;
                double sideOverlap = PodiumSideOverlap * _scale;
                double bottom = _dividerY - PodiumBottomPadding * _scale + PodiumDividerOverlap * _scale;
                double goldX = width / 2.0 - goldWidth / 2.0;
                double goldY = bottom - goldHeight;
                double silverX = goldX - silverWidth - gap + sideOverlap;
                double silverY = bottom - silverHeight;
                double bronzeX = goldX + goldWidth + gap - sideOverlap;
                double bronzeY = bottom - bronzeHeight;

                AddRectangle(_contentCanvas, goldX, goldY, goldWidth, goldHeight, _owner.WinnerGold[1]);
                AddRectangle(_contentCanvas, silverX, silverY, silverWidth, silverHeight, _owner.WinnerSilver[1]);
                AddRectangle(_contentCanvas, bronzeX, bronzeY, bronzeWidth, bronzeHeight, _owner.WinnerBronze[1]);
                DrawWinnerTokens(width, goldY);
            }

            private void DrawWinnerTokens(double width, double goldY)
            {
                IReadOnlyList<byte> winners = _owner._state.Winners;
                if (winners.Count == 0)
                {
                    return;
                }

                int maxPerRow = Math.Min(4, winners.Count);
                int rows = (int)Math.Ceiling(winners.Count / (double)maxPerRow);
                double tokenSize = winners.Count == 1 ? WinnerTokenLargeSize * _scale : WinnerTokenSmallSize * _scale;
                double gap = WinnerTokenGap * _scale;
                double totalHeight = rows * tokenSize + (rows - 1) * gap;
                double yStart = goldY - WinnerTokenBottomGap * _scale - totalHeight;

                if (yStart < (MessageTop + MessageFontSize + 28.0) * _scale)
                {
                    tokenSize = Math.Max(42.0 * _scale, tokenSize * 0.78);
                    totalHeight = rows * tokenSize + (rows - 1) * gap;
                    yStart = goldY - WinnerTokenBottomGap * _scale - totalHeight;
                }

                for (int row = 0; row < rows; ++row)
                {
                    int firstIndex = row * maxPerRow;
                    int rowCount = Math.Min(maxPerRow, winners.Count - firstIndex);
                    double rowWidth = rowCount * tokenSize + (rowCount - 1) * gap;
                    double x = width / 2.0 - rowWidth / 2.0;
                    double y = yStart + row * (tokenSize + gap);

                    for (int col = 0; col < rowCount; ++col)
                    {
                        byte playerId = winners[firstIndex + col];
                        AddTokenCircle(_contentCanvas, playerId, x + col * (tokenSize + gap), y, tokenSize, WinnerTokenBorderThickness * _scale);
                    }
                }
            }

            private void DrawPlayerSummaries(double width)
            {
                byte playerCount = _owner._state.NPlayers;
                if (playerCount == 0)
                {
                    return;
                }

                int columns = Math.Min(PlayerSummaryColumns, Math.Max(1, (int)playerCount));
                double columnWidth = width / columns;
                double tokenSize = PlayerSummaryTokenSize * _scale;
                double topPadding = PlayerSummaryTopPadding * _scale;
                double leftPadding = PlayerSummaryLeftPadding * _scale;
                double rowHeight = tokenSize + PlayerSummaryRowGap * _scale;

                for (byte playerId = 0; playerId < playerCount; ++playerId)
                {
                    int row = playerId / columns;
                    int column = playerId % columns;
                    double x = column * columnWidth + leftPadding;
                    double y = topPadding + row * rowHeight;

                    GameButton button = CreatePlayerPortfolioButton(playerId, tokenSize);
                    Canvas.SetLeft(button.Visual, x);
                    Canvas.SetTop(button.Visual, y);
                    _bottomCanvas.Children.Add(button.Visual);
                    _playerButtons.Add(button);
                    _owner.RegisterUiSelectableButton(button);

                    TextBlock text = CreatePlayerSummaryText(playerId, columnWidth - leftPadding - tokenSize - PlayerSummaryTextLeftGap * _scale - 10.0 * _scale);
                    Canvas.SetLeft(text, x + tokenSize + PlayerSummaryTextLeftGap * _scale);
                    Canvas.SetTop(text, y + Math.Max(0.0, (tokenSize - PlayerSummaryLineHeight * _scale * 3.0) / 2.0));
                    _bottomCanvas.Children.Add(text);
                }
            }

            private void DrawPlayerSummaryBackdrop(double width, double height)
            {
                Rectangle backdrop = new()
                {
                    Width = width,
                    Height = Math.Max(0.0, height - _dividerY - DividerThickness * _scale),
                    Fill = AppSettingsStore.Current.VisualTheme == GameVisualThemeKind.Light
                        ? new SolidColorBrush(Color.FromArgb(185, 255, 255, 255))
                        : new SolidColorBrush(Color.FromArgb(185, 0, 0, 0)),
                    IsHitTestVisible = false
                };
                Canvas.SetLeft(backdrop, 0.0);
                Canvas.SetTop(backdrop, 0.0);
                _bottomCanvas.Children.Add(backdrop);
            }

            private GameButton CreatePlayerPortfolioButton(byte playerId, double size)
            {
                Ellipse shape = new()
                {
                    Width = size,
                    Height = size,
                    Stroke = _owner.LogoWhite[1],
                    StrokeThickness = PlayerSummaryTokenBorderThickness * _scale,
                    SnapsToDevicePixels = true
                };

                GameButton button = new(shape, GetPlayerBrushes(playerId))
                {
                    Tag = playerId
                };
                button.Clicked += _ => _owner.ShowPortfolioOverlay(playerId, reason =>
                {
                    if (reason is UiOverlayCloseReason.CloseButton or UiOverlayCloseReason.EscapeKey)
                    {
                        _owner.ShowGameOverOverlay();
                    }
                });
                return button;
            }

            private TextBlock CreatePlayerSummaryText(byte playerId, double width)
            {
                (int totalWealth, int averageWealth) = _owner.CalculatePortfolioWealth(playerId);
                return new TextBlock
                {
                    Text = $"{_owner.GetPlayerName(playerId)}{Environment.NewLine}Total Wealth: {FormatMoney(totalWealth)}{Environment.NewLine}Average Wealth: {FormatMoney(averageWealth)}",
                    FontFamily = new FontFamily("Segoe UI"),
                    FontSize = PlayerSummaryFontSize * _scale,
                    LineHeight = PlayerSummaryLineHeight * _scale,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = _owner.LogoWhite[2],
                    Width = Math.Max(80.0 * _scale, width),
                    TextWrapping = TextWrapping.NoWrap,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    IsHitTestVisible = false
                };
            }

            private void ClearPlayerButtons()
            {
                foreach (GameButton button in _playerButtons)
                {
                    _owner.UnregisterSelectableButton(button);
                    button.Dispose();
                }

                _playerButtons.Clear();
            }

            private bool SelectAdjacentPlayerButton(int direction)
            {
                if (_playerButtons.Count == 0)
                {
                    return false;
                }

                int currentIndex = _playerButtons.IndexOf(_owner.SelectedButton!);
                int nextIndex = currentIndex < 0
                    ? (direction > 0 ? 0 : _playerButtons.Count - 1)
                    : (currentIndex + direction + _playerButtons.Count) % _playerButtons.Count;

                _owner.SetSelectedButton(_playerButtons[nextIndex]);
                return true;
            }

            private Brush[] GetPlayerBrushes(byte playerId)
            {
                return playerId < _owner.PlayerColors.Length
                    ? _owner.PlayerColors[playerId]
                    : _owner.BankruptcyGray;
            }

            private void AddTokenCircle(Canvas canvas, byte playerId, double x, double y, double size, double strokeThickness)
            {
                Ellipse token = new()
                {
                    Width = size,
                    Height = size,
                    Fill = GetPlayerBrushes(playerId)[1],
                    Stroke = _owner.LogoWhite[1],
                    StrokeThickness = strokeThickness,
                    SnapsToDevicePixels = true,
                    IsHitTestVisible = false
                };
                Canvas.SetLeft(token, x);
                Canvas.SetTop(token, y);
                canvas.Children.Add(token);
            }

            private void HandleTimerTick(object? sender, EventArgs e)
            {
                DateTime now = DateTime.UtcNow;
                double deltaSeconds = Math.Max(0.001, (now - _lastTickUtc).TotalSeconds);
                _lastTickUtc = now;
                UpdateConfetti(deltaSeconds);
                SpawnConfetti(deltaSeconds);
            }

            private void UpdateConfetti(double deltaSeconds)
            {
                for (int i = _confetti.Count - 1; i >= 0; --i)
                {
                    ConfettiPiece piece = _confetti[i];
                    piece.Y += piece.FallSpeed * deltaSeconds;
                    piece.Angle += piece.SpinSpeed * deltaSeconds;
                    piece.Rotation.Angle = piece.Angle;
                    Canvas.SetTop(piece.Visual, piece.Y);

                    if (piece.Y > _dividerY + piece.Visual.Height)
                    {
                        _confettiCanvas.Children.Remove(piece.Visual);
                        _confetti.RemoveAt(i);
                    }
                }
            }

            private void SpawnConfetti(double deltaSeconds)
            {
                _spawnAccumulatorSeconds += deltaSeconds;
                while (_spawnAccumulatorSeconds >= ConfettiSpawnIntervalSeconds)
                {
                    _spawnAccumulatorSeconds -= ConfettiSpawnIntervalSeconds;
                    for (int i = 0; i < ConfettiPiecesPerSpawn; ++i)
                    {
                        AddConfettiPiece();
                    }
                }
            }

            private void AddConfettiPiece()
            {
                double width = Math.Max(1.0, _root.Width);
                double zoneWidth = width / 3.0;
                bool leftSide = _rng.Next(2) == 0;
                double x = leftSide
                    ? _rng.NextDouble() * zoneWidth
                    : width * 2.0 / 3.0 + _rng.NextDouble() * zoneWidth;
                double pieceWidth = Lerp(ConfettiMinWidth, ConfettiMaxWidth, _rng.NextDouble()) * _scale;
                double pieceHeight = Lerp(ConfettiMinHeight, ConfettiMaxHeight, _rng.NextDouble()) * _scale;
                double y = -pieceHeight - _rng.NextDouble() * 60.0 * _scale;
                RotateTransform rotation = new(_rng.NextDouble() * 360.0);
                Rectangle visual = new()
                {
                    Width = pieceWidth,
                    Height = pieceHeight,
                    Fill = CreateConfettiBrush(_owner._state.Winners.Count == 0),
                    RenderTransform = rotation,
                    RenderTransformOrigin = new Point(0.5, 0.5),
                    IsHitTestVisible = false
                };

                Canvas.SetLeft(visual, x);
                Canvas.SetTop(visual, y);
                _confettiCanvas.Children.Add(visual);
                _confetti.Add(new ConfettiPiece(
                    visual,
                    rotation,
                    y,
                    rotation.Angle,
                    Lerp(ConfettiMinFallSpeed, ConfettiMaxFallSpeed, _rng.NextDouble()) * _scale,
                    Lerp(ConfettiMinSpinSpeed, ConfettiMaxSpinSpeed, _rng.NextDouble())));
            }

            private Brush CreateConfettiBrush(bool grayscale)
            {
                Color color;
                if (grayscale)
                {
                    byte shade = (byte)Math.Round(Lerp(90.0, 245.0, _rng.NextDouble()));
                    color = Color.FromRgb(shade, shade, shade);
                }
                else
                {
                    color = HsvToRgb(_rng.NextDouble() * 360.0, 1.0, 1.0);
                }

                SolidColorBrush brush = new(color);
                brush.Freeze();
                return brush;
            }

            private static Color HsvToRgb(double hue, double saturation, double value)
            {
                double c = value * saturation;
                double x = c * (1.0 - Math.Abs((hue / 60.0) % 2.0 - 1.0));
                double m = value - c;
                (double r, double g, double b) = hue switch
                {
                    < 60.0 => (c, x, 0.0),
                    < 120.0 => (x, c, 0.0),
                    < 180.0 => (0.0, c, x),
                    < 240.0 => (0.0, x, c),
                    < 300.0 => (x, 0.0, c),
                    _ => (c, 0.0, x)
                };

                return Color.FromRgb(
                    (byte)Math.Round((r + m) * 255.0),
                    (byte)Math.Round((g + m) * 255.0),
                    (byte)Math.Round((b + m) * 255.0));
            }

            private static double Lerp(double min, double max, double t)
            {
                return min + (max - min) * t;
            }

            private void AddCenteredText(Canvas canvas, string text, double centerX, double top, double fontSize, FontWeight fontWeight)
            {
                TextBlock block = new()
                {
                    Text = text,
                    FontFamily = new FontFamily("Segoe UI"),
                    FontSize = fontSize,
                    FontWeight = fontWeight,
                    Foreground = _owner.LogoWhite[2],
                    TextAlignment = TextAlignment.Center,
                    IsHitTestVisible = false
                };
                block.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                Canvas.SetLeft(block, centerX - block.DesiredSize.Width / 2.0);
                Canvas.SetTop(block, top);
                canvas.Children.Add(block);
            }

            private static void AddRectangle(Canvas canvas, double x, double y, double width, double height, Brush fill)
            {
                Rectangle rectangle = new()
                {
                    Width = width,
                    Height = height,
                    Fill = fill,
                    IsHitTestVisible = false
                };
                Canvas.SetLeft(rectangle, x);
                Canvas.SetTop(rectangle, y);
                canvas.Children.Add(rectangle);
            }

            private sealed class ConfettiPiece
            {
                public ConfettiPiece(Rectangle visual, RotateTransform rotation, double y, double angle, double fallSpeed, double spinSpeed)
                {
                    Visual = visual;
                    Rotation = rotation;
                    Y = y;
                    Angle = angle;
                    FallSpeed = fallSpeed;
                    SpinSpeed = spinSpeed;
                }

                public Rectangle Visual { get; }
                public RotateTransform Rotation { get; }
                public double Y { get; set; }
                public double Angle { get; set; }
                public double FallSpeed { get; }
                public double SpinSpeed { get; }
            }
        }
    }
}
