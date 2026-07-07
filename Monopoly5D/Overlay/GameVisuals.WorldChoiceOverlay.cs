using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using static Monopoly5D.WorldChoiceOverlayLayout;

namespace Monopoly5D
{
    internal sealed partial class GameVisuals
    {
        private const string PortalChoiceTitle = "Choose a timeline to travel to";
        private const string CrimeChoiceTitle = "Choose a player to burglarize";

        private WorldChoiceOverlayPresenter? _worldChoiceOverlayPresenter;

        public bool HasActiveWorldChoiceOverlay => _worldChoiceOverlayPresenter?.IsActive == true;

        public void ShowBoardChoiceOverlay(IReadOnlyList<Board> boards, Action<Board> onSelected)
        {
            ShowBoardChoiceOverlay(boards, -1, string.Empty, onSelected);
        }

        public void ShowBoardChoiceOverlay(IReadOnlyList<Board> boards, int referenceDimension, Action<Board> onSelected)
        {
            ShowBoardChoiceOverlay(boards, referenceDimension, string.Empty, onSelected);
        }

        public void ShowBoardChoiceOverlay(
            IReadOnlyList<Board> boards,
            int referenceDimension,
            string title,
            Action<Board> onSelected,
            bool allowUserClose = true)
        {
            ShowBoardChoiceOverlay(boards, referenceDimension, title, onSelected, onClosed: null, allowUserClose: allowUserClose);
        }

        public void ShowBoardChoiceOverlay(
            IReadOnlyList<Board> boards,
            int referenceDimension,
            string title,
            Action<Board> onSelected,
            Action? onClosed,
            bool allowUserClose = true)
        {
            List<Board> selectableBoards = [.. boards.Where(IsBoardOnSelectableTimeline)];
            if (selectableBoards.Count == 0)
            {
                return;
            }

            _worldChoiceOverlayPresenter ??= new WorldChoiceOverlayPresenter(this);
            _worldChoiceOverlayPresenter.ShowBoardChoices(selectableBoards, referenceDimension, title, onSelected, onClosed, allowUserClose);
        }

        public void ShowBankChoiceOverlay(Board board, IReadOnlyList<byte> playerIds, Action<byte> onSelected)
        {
            ShowBankChoiceOverlay(board, playerIds, string.Empty, onSelected);
        }

        public void ShowBankChoiceOverlay(
            Board board,
            IReadOnlyList<byte> playerIds,
            string title,
            Action<byte> onSelected,
            bool allowUserClose = true)
        {
            ShowBankChoiceOverlay(board, playerIds, title, onSelected, onClosed: null, allowUserClose: allowUserClose);
        }

        public void ShowBankChoiceOverlay(
            Board board,
            IReadOnlyList<byte> playerIds,
            string title,
            Action<byte> onSelected,
            Action? onClosed,
            bool allowUserClose = true)
        {
            if (playerIds.Count == 0 || !IsBoardOnSelectableTimeline(board))
            {
                return;
            }

            _worldChoiceOverlayPresenter ??= new WorldChoiceOverlayPresenter(this);
            _worldChoiceOverlayPresenter.ShowBankChoices(board, playerIds, title, onSelected, onClosed, allowUserClose);
        }

        public void ShowPropertyChoiceOverlay(
            Board board,
            IReadOnlyList<byte> spaceIndices,
            string title,
            Action<byte> onSelected,
            Action? onClosed = null,
            bool allowUserClose = true)
        {
            if (spaceIndices.Count == 0 || !IsBoardOnSelectableTimeline(board))
            {
                return;
            }

            _worldChoiceOverlayPresenter ??= new WorldChoiceOverlayPresenter(this);
            _worldChoiceOverlayPresenter.ShowPropertyChoices(board, spaceIndices, title, onSelected, onClosed, allowUserClose);
        }

        public void ShowTokenChoiceOverlay(
            Board board,
            IReadOnlyList<Token> tokens,
            string title,
            Action<Token> onSelected,
            Action? onClosed = null,
            bool allowUserClose = true)
        {
            if (tokens.Count == 0 || !IsBoardOnSelectableTimeline(board))
            {
                return;
            }

            _worldChoiceOverlayPresenter ??= new WorldChoiceOverlayPresenter(this);
            _worldChoiceOverlayPresenter.ShowTokenChoices(board, tokens, title, onSelected, onClosed, allowUserClose);
        }

        public void ShowMultiversePortalChoiceOverlay(
            int currentDimension,
            IReadOnlyList<Board> boards,
            Action<Board> onSelected,
            bool allowUserClose = true)
        {
            ShowBoardChoiceOverlay(boards, currentDimension, PortalChoiceTitle, onSelected, allowUserClose);
        }

        public void ShowCrimeChoiceOverlay(
            Board board,
            IReadOnlyList<byte> playerIds,
            Action<byte> onSelected,
            bool allowUserClose = true)
        {
            ShowBankChoiceOverlay(board, playerIds, CrimeChoiceTitle, onSelected, allowUserClose);
        }

        public bool ClearWorldChoiceOverlay(bool force = false)
        {
            if (_worldChoiceOverlayPresenter == null)
            {
                return false;
            }

            if (!force)
            {
                return _worldChoiceOverlayPresenter.TryCloseFromUser();
            }

            _worldChoiceOverlayPresenter.Close();
            return true;
        }

        public bool TryHandleWorldChoiceOverlayKey(Key key, ModifierKeys modifiers)
        {
            return _worldChoiceOverlayPresenter?.TryHandleKey(key, modifiers) == true;
        }

        private bool IsBoardOnSelectableTimeline(Board board)
        {
            return board.Dimension >= 0
                && board.Dimension < _state.Timelines.Count
                && !_state.Timelines[board.Dimension].Ended;
        }

        private Brush CreateWorldChoiceTitleBackdropBrush()
        {
            SolidColorBrush brush = UsesLightBackgrounds
                ? new SolidColorBrush(Color.FromArgb(184, 255, 255, 255))
                : new SolidColorBrush(Color.FromArgb(184, 0, 0, 0));
            brush.Freeze();
            return brush;
        }

        private sealed class WorldChoiceOverlayPresenter
        {
            private enum ChoiceMode
            {
                None,
                Board,
                Bank,
                Property,
                Token
            }

            private readonly GameVisuals _owner;
            private readonly List<GameButton> _buttons = [];
            private readonly List<Board> _boardChoices = [];
            private readonly List<byte> _bankChoices = [];
            private readonly List<byte> _propertyChoices = [];
            private readonly List<Token> _tokenChoices = [];
            private bool _previousScreenUiHitTesting;
            private Visibility _previousScreenUiVisibility;
            private bool _previousWorldButtonHitTesting;
            private bool _previousTokenButtonHitTesting;
            private ChoiceMode _mode;
            private int _selectedIndex = -1;
            private int _referenceDimension = -1;
            private FrameworkElement? _titleVisual;
            private GameButton? _closeButton;
            private FrameworkElement? _closeButtonVisual;
            private Action? _onClosed;
            private bool _allowUserClose = true;

            public WorldChoiceOverlayPresenter(GameVisuals owner)
            {
                _owner = owner;
            }

            public bool IsActive { get; private set; }

            public void ShowBoardChoices(
                IReadOnlyList<Board> boards,
                int referenceDimension,
                string title,
                Action<Board> onSelected,
                Action? onClosed = null,
                bool allowUserClose = true)
            {
                if (!Begin(title, onClosed, allowUserClose))
                {
                    return;
                }

                _mode = ChoiceMode.Board;
                _referenceDimension = referenceDimension;

                List<Board> sortedBoards = [.. boards];
                sortedBoards.Sort(static (left, right) =>
                {
                    int dimensionComparison = left.Dimension.CompareTo(right.Dimension);
                    return dimensionComparison != 0 ? dimensionComparison : left.Month.CompareTo(right.Month);
                });

                foreach (Board board in sortedBoards)
                {
                    Rectangle rectangle = new()
                    {
                        Width = _owner.BoardSize,
                        Height = _owner.BoardSize
                    };

                    GameButton button = new(rectangle, CreateBoardSnapshotBrushes(board))
                    {
                        Tag = board
                    };
                    button.Clicked += tag =>
                    {
                        if (tag is not Board selectedBoard)
                        {
                            return;
                        }

                        Close();
                        onSelected(selectedBoard);
                    };

                    _boardChoices.Add(board);
                    AddButton(button, board, _owner.BoardSize, _owner.BoardSize, BoardChoiceZIndex);
                }
            }

            public void ShowBankChoices(
                Board board,
                IReadOnlyList<byte> playerIds,
                string title,
                Action<byte> onSelected,
                Action? onClosed = null,
                bool allowUserClose = true)
            {
                if (!Begin(title, onClosed, allowUserClose))
                {
                    return;
                }

                _mode = ChoiceMode.Bank;
                AddBoardSnapshot(board);

                foreach (byte playerId in playerIds)
                {
                    if (playerId >= _owner.PlayerColors.Length)
                    {
                        continue;
                    }

                    Rectangle rectangle = new()
                    {
                        Width = GetBankWidth(),
                        Height = GetBankHeight()
                    };

                    GameButton button = new(rectangle, CreateBankSnapshotBrushes(board, playerId))
                    {
                        Tag = playerId
                    };
                    button.Clicked += tag =>
                    {
                        if (tag is not byte selectedPlayerId)
                        {
                            return;
                        }

                        Close();
                        onSelected(selectedPlayerId);
                    };

                    _bankChoices.Add(playerId);
                    AddBankButton(button, board, playerId);
                }
            }

            public void ShowPropertyChoices(
                Board board,
                IReadOnlyList<byte> spaceIndices,
                string title,
                Action<byte> onSelected,
                Action? onClosed = null,
                bool allowUserClose = true)
            {
                if (!Begin(title, onClosed, allowUserClose))
                {
                    return;
                }

                _mode = ChoiceMode.Property;
                AddBoardSnapshot(board);

                foreach (byte spaceIndex in spaceIndices)
                {
                    if (spaceIndex >= _owner.BoardSpaceCount)
                    {
                        continue;
                    }

                    GameButton button = CreateSpaceChoiceButton(board, spaceIndex);
                    button.Tag = spaceIndex;
                    button.Clicked += tag =>
                    {
                        if (tag is not byte selectedSpaceIndex)
                        {
                            return;
                        }

                        Close();
                        onSelected(selectedSpaceIndex);
                    };

                    _propertyChoices.Add(spaceIndex);
                    AddSpaceButton(button, board, spaceIndex);
                }
            }

            public void ShowTokenChoices(
                Board board,
                IReadOnlyList<Token> tokens,
                string title,
                Action<Token> onSelected,
                Action? onClosed = null,
                bool allowUserClose = true)
            {
                if (!Begin(title, onClosed, allowUserClose))
                {
                    return;
                }

                _mode = ChoiceMode.Token;
                AddBoardSnapshot(board);

                for (int i = 0; i < tokens.Count; ++i)
                {
                    Token token = tokens[i];
                    GameButton button = CreateTokenChoiceButton(token);
                    button.Tag = token;
                    button.Clicked += tag =>
                    {
                        if (tag is not Token selectedToken)
                        {
                            return;
                        }

                        Close();
                        onSelected(selectedToken);
                    };

                    _tokenChoices.Add(token);
                    AddTokenButton(button, board, token, GetTokenDuplicateOffset(tokens, i));
                }
            }

            public bool TryHandleKey(Key key, ModifierKeys modifiers)
            {
                if (!IsActive)
                {
                    return false;
                }

                if (key is Key.Return or Key.Enter)
                {
                    return ActivateSelectedChoice();
                }

                int step = modifiers.HasFlag(ModifierKeys.Shift) ? FastSelectionStep : 1;
                return _mode switch
                {
                    ChoiceMode.Board when TryGetBoardSelectionDirection(key, out int direction) => MoveBoardSelection(direction, step),
                    ChoiceMode.Bank when TryGetBankSelectionDirection(key, out int direction) => MoveBankSelection(direction, step),
                    ChoiceMode.Bank when TryGetPlayerHotkey(key, out byte playerId) => SelectBankPlayer(playerId),
                    ChoiceMode.Property when TryGetBankSelectionDirection(key, out int direction) => MovePropertySelection(direction, step),
                    ChoiceMode.Token when TryGetBankSelectionDirection(key, out int direction) => MoveTokenSelection(direction, step),
                    _ => false
                };
            }

            public bool TryCloseFromUser()
            {
                if (!_allowUserClose)
                {
                    return false;
                }

                Close();
                return true;
            }

            public void Close()
            {
                if (!IsActive)
                {
                    return;
                }

                foreach (GameButton button in _buttons)
                {
                    button.Dispose();
                }

                _buttons.Clear();
                _boardChoices.Clear();
                _bankChoices.Clear();
                _propertyChoices.Clear();
                _tokenChoices.Clear();
                _mode = ChoiceMode.None;
                _selectedIndex = -1;
                _referenceDimension = -1;
                _allowUserClose = true;
                Action? onClosed = _onClosed;
                _onClosed = null;

                if (_owner._mainWindow != null)
                {
                    if (_titleVisual != null)
                    {
                        _owner._mainWindow.Overlay.Children.Remove(_titleVisual);
                        _titleVisual = null;
                    }

                    if (_closeButtonVisual != null)
                    {
                        _owner._mainWindow.Overlay.Children.Remove(_closeButtonVisual);
                        _closeButtonVisual = null;
                    }

                    _closeButton?.Dispose();
                    _closeButton = null;

                    MainWindow mainWindow = _owner._mainWindow;
                    Visibility screenUiVisibility = _previousScreenUiVisibility;
                    bool screenUiHitTesting = _previousScreenUiHitTesting;

                    mainWindow.WorldChoiceCanvas.Children.Clear();
                    mainWindow.WorldChoiceCanvas.IsHitTestVisible = false;
                    mainWindow.WorldButtonCanvas.IsHitTestVisible = _previousWorldButtonHitTesting;
                    mainWindow.TokenButtonCanvas.IsHitTestVisible = _previousTokenButtonHitTesting;

                    mainWindow.Dispatcher.BeginInvoke(
                        new Action(() =>
                        {
                            if (_owner.HasActiveUiOverlay || _owner.HasActiveWorldChoiceOverlay)
                            {
                                return;
                            }

                            mainWindow.ScreenUi.Visibility = screenUiVisibility;
                            mainWindow.ScreenUi.IsHitTestVisible = screenUiHitTesting;
                            _owner.RebuildDeferredScreenHudAfterOverlayClose(UiOverlayCloseReason.Programmatic);
                        }),
                        DispatcherPriority.Background);
                }

                IsActive = false;
                onClosed?.Invoke();
            }

            private bool Begin(string title, Action? onClosed, bool allowUserClose)
            {
                Close();

                if (_owner._mainWindow == null)
                {
                    return false;
                }

                MainWindow mainWindow = _owner._mainWindow;
                RenderOptions.SetBitmapScalingMode(mainWindow.Viewport, BitmapScalingMode.HighQuality);
                mainWindow.Viewport.CacheMode = null;

                _previousScreenUiVisibility = mainWindow.ScreenUi.Visibility;
                _previousScreenUiHitTesting = mainWindow.ScreenUi.IsHitTestVisible;
                _previousWorldButtonHitTesting = mainWindow.WorldButtonCanvas.IsHitTestVisible;
                _previousTokenButtonHitTesting = mainWindow.TokenButtonCanvas.IsHitTestVisible;

                mainWindow.ScreenUi.Visibility = Visibility.Hidden;
                mainWindow.ScreenUi.IsHitTestVisible = false;
                mainWindow.WorldButtonCanvas.IsHitTestVisible = false;
                mainWindow.TokenButtonCanvas.IsHitTestVisible = false;

                mainWindow.WorldChoiceCanvas.Children.Clear();
                mainWindow.WorldChoiceCanvas.IsHitTestVisible = true;
                AddBackdrop(mainWindow.WorldChoiceCanvas);
                AddTitle(mainWindow, title);
                if (allowUserClose)
                {
                    AddCloseButton(mainWindow);
                }

                _selectedIndex = -1;
                _onClosed = onClosed;
                _allowUserClose = allowUserClose;
                IsActive = true;
                return true;
            }

            private void AddBackdrop(Canvas canvas)
            {
                Rectangle backdrop = new()
                {
                    Width = BackdropWorldSize,
                    Height = BackdropWorldSize,
                    Fill = _owner.WorldChoiceBackdrop,
                    IsHitTestVisible = false
                };

                Canvas.SetLeft(backdrop, BackdropWorldOffset);
                Canvas.SetTop(backdrop, BackdropWorldOffset);
                Canvas.SetZIndex(backdrop, BackdropZIndex);
                canvas.Children.Add(backdrop);
            }

            private void AddTitle(MainWindow mainWindow, string title)
            {
                if (string.IsNullOrWhiteSpace(title))
                {
                    return;
                }

                TextBlock titleText = new()
                {
                    Text = title,
                    FontSize = TitleFontSize,
                    FontWeight = FontWeights.Bold,
                    Foreground = _owner.LogoWhite[2],
                    TextAlignment = TextAlignment.Center,
                    TextWrapping = TextWrapping.Wrap,
                    IsHitTestVisible = false
                };

                Border titlePill = new()
                {
                    Child = titleText,
                    Background = _owner.CreateWorldChoiceTitleBackdropBrush(),
                    CornerRadius = new CornerRadius(TitlePillCornerRadius),
                    Padding = new Thickness(TitlePillHorizontalPadding, TitlePillVerticalPadding, TitlePillHorizontalPadding, TitlePillVerticalPadding),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Top,
                    Margin = new Thickness(TitleHorizontalMargin, TitleTopMargin, TitleHorizontalMargin, 0.0),
                    MaxWidth = Math.Max(0.0, mainWindow.Overlay.ActualWidth - 2.0 * TitleHorizontalMargin),
                    IsHitTestVisible = false
                };

                _titleVisual = titlePill;
                Panel.SetZIndex(titlePill, TitleZIndex);
                mainWindow.Overlay.Children.Add(titlePill);
            }

            private void AddCloseButton(MainWindow mainWindow)
            {
                Rectangle closeShape = new()
                {
                    Width = OverlayChromeLayout.CloseButtonSize,
                    Height = OverlayChromeLayout.CloseButtonSize,
                    RadiusX = OverlayChromeLayout.CloseButtonCornerRadius,
                    RadiusY = OverlayChromeLayout.CloseButtonCornerRadius,
                    Stroke = _owner.LogoWhite[1],
                    StrokeThickness = 1.0,
                    SnapsToDevicePixels = true
                };

                TextBlock closeGlyph = new()
                {
                    Text = "\u2573",
                    FontFamily = new FontFamily("Segoe UI Symbol"),
                    FontSize = OverlayChromeLayout.CloseGlyphFontSize,
                    FontWeight = FontWeights.Bold,
                    Foreground = _owner.LogoWhite[2],
                    IsHitTestVisible = false
                };
                GameVisualDrawingHelpers.CenterText(
                    closeGlyph,
                    OverlayChromeLayout.CloseButtonSize,
                    OverlayChromeLayout.CloseButtonSize);

                Brush[] brushes =
                [
                    new SolidColorBrush(Color.FromArgb(70, 255, 255, 255)),
                    new SolidColorBrush(Color.FromArgb(0, 255, 255, 255)),
                    new SolidColorBrush(Color.FromArgb(38, 255, 255, 255))
                ];
                _closeButton = new GameButton(closeShape, brushes, texts: [closeGlyph]);
                _closeButton.Clicked += _ => TryCloseFromUser();

                FrameworkElement visual = _closeButton.Visual;
                visual.HorizontalAlignment = HorizontalAlignment.Right;
                visual.VerticalAlignment = VerticalAlignment.Top;
                visual.Margin = new Thickness(0.0, OverlayChromeLayout.CloseButtonMargin, OverlayChromeLayout.CloseButtonMargin, 0.0);
                Panel.SetZIndex(visual, TitleZIndex + 1);
                _closeButtonVisual = visual;
                mainWindow.Overlay.Children.Add(visual);
            }

            private void AddBoardSnapshot(Board board)
            {
                if (_owner._mainWindow == null)
                {
                    return;
                }

                Rectangle boardVisual = new()
                {
                    Width = _owner.BoardSize,
                    Height = _owner.BoardSize,
                    Fill = CreateBoardSnapshotBrush(board, 0),
                    IsHitTestVisible = false
                };

                (int boardX, int boardY) = _owner.GetRelativeBoardOrigin(board.Dimension, board.Month);
                Canvas.SetLeft(boardVisual, boardX);
                Canvas.SetTop(boardVisual, boardY);
                Canvas.SetZIndex(boardVisual, BoardChoiceZIndex);
                _owner._mainWindow.WorldChoiceCanvas.Children.Add(boardVisual);
            }

            private void AddButton(GameButton button, Board board, double width, double height, int zIndex)
            {
                if (_owner._mainWindow == null)
                {
                    button.Dispose();
                    return;
                }

                (int boardX, int boardY) = _owner.GetRelativeBoardOrigin(board.Dimension, board.Month);
                Canvas.SetLeft(button.Visual, boardX);
                Canvas.SetTop(button.Visual, boardY);
                Canvas.SetZIndex(button.Visual, zIndex);
                button.Visual.Width = width;
                button.Visual.Height = height;

                _buttons.Add(button);
                _owner._mainWindow.WorldChoiceCanvas.Children.Add(button.Visual);
            }

            private bool MoveBoardSelection(int direction, int step)
            {
                if (_boardChoices.Count == 0)
                {
                    return true;
                }

                int index = _selectedIndex < 0
                    ? GetInitialBoardSelectionIndex(direction)
                    : WrapIndex(_selectedIndex + direction * step, _boardChoices.Count);

                if (_selectedIndex < 0 && step > 1)
                {
                    index = WrapIndex(index + direction * (step - 1), _boardChoices.Count);
                }

                SelectChoiceIndex(index);
                return true;
            }

            private int GetInitialBoardSelectionIndex(int direction)
            {
                if (direction < 0)
                {
                    for (int i = _boardChoices.Count - 1; i >= 0; --i)
                    {
                        if (_boardChoices[i].Dimension < _referenceDimension)
                        {
                            return i;
                        }
                    }

                    return _boardChoices.Count - 1;
                }

                for (int i = 0; i < _boardChoices.Count; ++i)
                {
                    if (_boardChoices[i].Dimension > _referenceDimension)
                    {
                        return i;
                    }
                }

                return 0;
            }

            private bool MoveBankSelection(int direction, int step)
            {
                if (_bankChoices.Count == 0)
                {
                    return true;
                }

                int index = _selectedIndex < 0
                    ? direction > 0 ? 0 : _bankChoices.Count - 1
                    : WrapIndex(_selectedIndex + direction * step, _bankChoices.Count);

                if (_selectedIndex < 0 && step > 1)
                {
                    index = WrapIndex(index + direction * (step - 1), _bankChoices.Count);
                }

                SelectChoiceIndex(index);
                return true;
            }

            private bool MovePropertySelection(int direction, int step)
            {
                if (_propertyChoices.Count == 0)
                {
                    return true;
                }

                int index = _selectedIndex < 0
                    ? direction > 0 ? 0 : _propertyChoices.Count - 1
                    : WrapIndex(_selectedIndex + direction * step, _propertyChoices.Count);

                if (_selectedIndex < 0 && step > 1)
                {
                    index = WrapIndex(index + direction * (step - 1), _propertyChoices.Count);
                }

                SelectChoiceIndex(index);
                return true;
            }

            private bool MoveTokenSelection(int direction, int step)
            {
                if (_tokenChoices.Count == 0)
                {
                    return true;
                }

                int index = _selectedIndex < 0
                    ? direction > 0 ? 0 : _tokenChoices.Count - 1
                    : WrapIndex(_selectedIndex + direction * step, _tokenChoices.Count);

                if (_selectedIndex < 0 && step > 1)
                {
                    index = WrapIndex(index + direction * (step - 1), _tokenChoices.Count);
                }

                SelectChoiceIndex(index);
                return true;
            }

            private bool SelectBankPlayer(byte playerId)
            {
                for (int i = 0; i < _bankChoices.Count; ++i)
                {
                    if (_bankChoices[i] == playerId)
                    {
                        SelectChoiceIndex(i);
                        break;
                    }
                }

                return true;
            }

            private bool ActivateSelectedChoice()
            {
                if (_selectedIndex < 0 || _selectedIndex >= _buttons.Count)
                {
                    return true;
                }

                _buttons[_selectedIndex].InvokeClick();
                return true;
            }

            private void SelectChoiceIndex(int index)
            {
                if (_selectedIndex >= 0 && _selectedIndex < _buttons.Count)
                {
                    _buttons[_selectedIndex].IsSelected = false;
                    _buttons[_selectedIndex].Refresh();
                }

                _selectedIndex = index;
                if (_selectedIndex < 0 || _selectedIndex >= _buttons.Count)
                {
                    return;
                }

                _buttons[_selectedIndex].IsSelected = true;
                _buttons[_selectedIndex].Refresh();
            }

            private static int WrapIndex(int index, int count)
            {
                if (count <= 0)
                {
                    return -1;
                }

                int wrapped = index % count;
                return wrapped < 0 ? wrapped + count : wrapped;
            }

            private static bool TryGetBoardSelectionDirection(Key key, out int direction)
            {
                direction = key switch
                {
                    Key.A or Key.W => -1,
                    Key.S or Key.D => 1,
                    _ => 0
                };

                return direction != 0;
            }

            private static bool TryGetBankSelectionDirection(Key key, out int direction)
            {
                direction = key switch
                {
                    Key.A or Key.W => 1,
                    Key.S or Key.D => -1,
                    _ => 0
                };

                return direction != 0;
            }

            private static bool TryGetPlayerHotkey(Key key, out byte playerId)
            {
                int index = key switch
                {
                    Key.D1 or Key.NumPad1 => 0,
                    Key.D2 or Key.NumPad2 => 1,
                    Key.D3 or Key.NumPad3 => 2,
                    Key.D4 or Key.NumPad4 => 3,
                    Key.D5 or Key.NumPad5 => 4,
                    Key.D6 or Key.NumPad6 => 5,
                    Key.D7 or Key.NumPad7 => 6,
                    Key.D8 or Key.NumPad8 => 7,
                    _ => -1
                };

                playerId = index < 0 ? (byte)0 : (byte)index;
                return index >= 0;
            }

            private void AddBankButton(GameButton button, Board board, byte playerId)
            {
                if (_owner._mainWindow == null)
                {
                    button.Dispose();
                    return;
                }

                (int boardX, int boardY) = _owner.GetRelativeBoardOrigin(board.Dimension, board.Month);
                (int bankX, int bankY) = _owner.BankLocations[playerId];
                Canvas.SetLeft(button.Visual, boardX + bankX - _owner.BigBorderWidth);
                Canvas.SetTop(button.Visual, boardY + bankY - _owner.BigBorderWidth);
                Canvas.SetZIndex(button.Visual, BankChoiceZIndex);

                _buttons.Add(button);
                _owner._mainWindow.WorldChoiceCanvas.Children.Add(button.Visual);
            }

            private GameButton CreateSpaceChoiceButton(Board board, byte spaceIndex)
            {
                bool isCorner = IsCornerSpace(spaceIndex);
                double width = isCorner ? _owner.BoardSpaceHeight : _owner.BoardSpaceWidth;
                double height = _owner.BoardSpaceHeight;
                Rectangle rectangle = new()
                {
                    Width = width,
                    Height = height
                };

                return new GameButton(rectangle, CreateSpaceSnapshotBrushes(board, spaceIndex, width, height));
            }

            private void AddSpaceButton(GameButton button, Board board, byte spaceIndex)
            {
                if (_owner._mainWindow == null)
                {
                    button.Dispose();
                    return;
                }

                (int boardX, int boardY) = _owner.GetRelativeBoardOrigin(board.Dimension, board.Month);
                (double x, double y, double width, double height, int rotation) = GetSpaceChoiceBounds(spaceIndex);
                Canvas.SetLeft(button.Visual, boardX + x);
                Canvas.SetTop(button.Visual, boardY + y);
                Canvas.SetZIndex(button.Visual, BankChoiceZIndex);
                button.Visual.Width = width;
                button.Visual.Height = height;
                button.Visual.RenderTransformOrigin = new Point(0.5, 0.5);
                button.Visual.RenderTransform = new RotateTransform(90.0 * rotation);

                _buttons.Add(button);
                _owner._mainWindow.WorldChoiceCanvas.Children.Add(button.Visual);
            }

            private GameButton CreateTokenChoiceButton(Token token)
            {
                int tokenSize = token.CanRoll ? _owner.ActiveTokenSize : _owner.InactiveTokenSize;
                double buttonSize = tokenSize + 2.0 * TokenChoicePadding;
                Rectangle rectangle = new()
                {
                    Width = buttonSize,
                    Height = buttonSize
                };

                return new GameButton(rectangle, CreateTokenSnapshotBrushes(token, buttonSize, tokenSize));
            }

            private void AddTokenButton(GameButton button, Board board, Token token, Vector duplicateOffset)
            {
                if (_owner._mainWindow == null)
                {
                    button.Dispose();
                    return;
                }

                int tokenSize = token.CanRoll ? _owner.ActiveTokenSize : _owner.InactiveTokenSize;
                double buttonSize = tokenSize + 2.0 * TokenChoicePadding;
                (int boardX, int boardY) = _owner.GetRelativeBoardOrigin(board.Dimension, board.Month);
                (int tokenX, int tokenY) = _owner.GetRelativeTokenOrigin(token);
                Canvas.SetLeft(button.Visual, boardX + tokenX - TokenChoicePadding + duplicateOffset.X);
                Canvas.SetTop(button.Visual, boardY + tokenY - TokenChoicePadding + duplicateOffset.Y);
                Canvas.SetZIndex(button.Visual, TokenChoiceZIndex);
                button.Visual.Width = buttonSize;
                button.Visual.Height = buttonSize;

                _buttons.Add(button);
                _owner._mainWindow.WorldChoiceCanvas.Children.Add(button.Visual);
            }

            private Brush[] CreateTokenSnapshotBrushes(Token token, double buttonSize, int tokenSize)
            {
                Brush[] brushes = new Brush[3];
                for (byte shading = 0; shading < brushes.Length; ++shading)
                {
                    DrawingGroup group = new();
                    Point center = new(buttonSize / 2.0, buttonSize / 2.0);
                    double radius = tokenSize / 2.0;
                    Brush fill = token.CanRoll
                        ? _owner.ActiveTokenBrushes[token.PlayerId][shading]
                        : _owner.InactiveTokenBrushes[token.PlayerId][shading];
                    group.Children.Add(new GeometryDrawing(fill, new Pen(_owner.BorderBlack, 2.0), new EllipseGeometry(center, radius, radius)));
                    group.Freeze();

                    DrawingBrush brush = new(group)
                    {
                        Stretch = Stretch.Fill
                    };
                    brush.Freeze();
                    brushes[shading] = brush;
                }

                return brushes;
            }

            private Vector GetTokenDuplicateOffset(IReadOnlyList<Token> tokens, int tokenIndex)
            {
                Token token = tokens[tokenIndex];
                (int x, int y) = _owner.GetRelativeTokenOrigin(token);
                int duplicateIndex = 0;
                int duplicateCount = 0;

                for (int i = 0; i < tokens.Count; ++i)
                {
                    (int candidateX, int candidateY) = _owner.GetRelativeTokenOrigin(tokens[i]);
                    if (candidateX != x || candidateY != y)
                    {
                        continue;
                    }

                    if (i < tokenIndex)
                    {
                        duplicateIndex++;
                    }

                    duplicateCount++;
                }

                if (duplicateCount <= 1)
                {
                    return new Vector();
                }

                double center = (duplicateCount - 1) / 2.0;
                double offset = (duplicateIndex - center) * TokenChoiceDuplicateOffset;
                return new Vector(offset, -offset);
            }

            private Brush[] CreateSpaceSnapshotBrushes(Board board, byte spaceIndex, double width, double height)
            {
                Brush[] brushes = new Brush[3];
                for (byte shading = 0; shading < brushes.Length; ++shading)
                {
                    DrawingGroup group = new();
                    using (DrawingContext dc = group.Open())
                    {
                        dc.DrawRectangle(
                            _owner._spaceBrushFactory.DrawSpace(board, spaceIndex, shading),
                            null,
                            new Rect(0.0, 0.0, width, height));
                    }

                    group.Freeze();
                    DrawingBrush brush = new(group)
                    {
                        Stretch = Stretch.Fill
                    };
                    brush.Freeze();
                    brushes[shading] = brush;
                }

                return brushes;
            }

            private (double X, double Y, double Width, double Height, int Rotation) GetSpaceChoiceBounds(byte spaceIndex)
            {
                bool isCorner = IsCornerSpace(spaceIndex);
                double width = isCorner ? _owner.BoardSpaceHeight : _owner.BoardSpaceWidth;
                double height = _owner.BoardSpaceHeight;
                (int x, int y) = _owner.GetRelativeSpaceOrigin(spaceIndex);
                int rotation = isCorner ? 0 : spaceIndex / (_owner.BoardSpaceCount / 4);
                if (rotation % 2 == 1)
                {
                    x += ((int)height - (int)width) / 2;
                    y -= ((int)height - (int)width) / 2;
                }

                return (x, y, width, height, rotation);
            }

            private bool IsCornerSpace(byte spaceIndex)
            {
                return spaceIndex % (_owner.BoardSpaceCount / 4) == 0;
            }

            private Brush[] CreateBoardSnapshotBrushes(Board board)
            {
                Brush[] brushes = new Brush[3];
                for (byte shading = 0; shading < brushes.Length; ++shading)
                {
                    brushes[shading] = CreateBoardSnapshotBrush(board, shading);
                }

                return brushes;
            }

            private Brush CreateBoardSnapshotBrush(Board board, byte shading)
            {
                DrawingGroup group = CreateBoardSnapshotDrawing(board, shading);
                group.Freeze();

                DrawingBrush brush = new(group)
                {
                    Stretch = Stretch.Fill
                };
                brush.Freeze();
                return brush;
            }

            private DrawingGroup CreateBoardSnapshotDrawing(Board board, byte shading)
            {
                DrawingGroup group = new();
                using DrawingContext dc = group.Open();

                DrawingGroup? baseBoard = CreateBaseBoardDrawing(board, shading);
                if (baseBoard != null)
                {
                    dc.DrawDrawing(baseBoard);
                }

                DrawSpaceSnapshots(dc, board, shading);
                DrawBankSnapshots(dc, board, shading);
                DrawTokenSnapshots(dc, board, shading);
                return group;
            }

            private DrawingGroup? CreateBaseBoardDrawing(Board board, byte shading)
            {
                if (_owner.BoardGroup == null)
                {
                    return null;
                }

                DrawingGroup group = _owner.BoardGroup[shading].Clone();
                GameVisualDrawingHelpers.AddCenteredText(
                    group,
                    $"Timeline {board.Dimension + 1}, Month {board.Month}",
                    _owner.LogoTypeface,
                    12,
                    _owner.LogoWhite[shading],
                    _owner.BoardSize,
                    221,
                    _owner.PixelsPerDip);
                group.Freeze();
                return group;
            }

            private void DrawSpaceSnapshots(DrawingContext dc, Board board, byte shading)
            {
                int spacesPerSide = _owner.BoardSpaceCount / 4;
                for (int i = 0; i < _owner.BoardSpaceCount; ++i)
                {
                    byte position = checked((byte)i);
                    bool isCorner = position % spacesPerSide == 0;
                    double width = isCorner ? _owner.BoardSpaceHeight : _owner.BoardSpaceWidth;
                    double height = _owner.BoardSpaceHeight;
                    (int x, int y) = _owner.GetRelativeSpaceOrigin(position);
                    int rotation = isCorner ? 0 : position / spacesPerSide;

                    if (rotation % 2 == 1)
                    {
                        x += ((int)height - (int)width) / 2;
                        y -= ((int)height - (int)width) / 2;
                    }

                    Point center = new(x + width / 2.0, y + height / 2.0);
                    dc.PushTransform(new RotateTransform(90 * rotation, center.X, center.Y));
                    dc.DrawRectangle(_owner._spaceBrushFactory.DrawSpace(board, position, shading), null, new Rect(x, y, width, height));
                    dc.Pop();
                }
            }

            private void DrawBankSnapshots(DrawingContext dc, Board board, byte shading)
            {
                for (byte playerId = 0; playerId < _owner.PlayerColors.Length; ++playerId)
                {
                    DrawBankSnapshot(dc, board, playerId, shading, _owner.BankLocations[playerId].Item1 - _owner.BigBorderWidth, _owner.BankLocations[playerId].Item2 - _owner.BigBorderWidth);
                }
            }

            private Brush[] CreateBankSnapshotBrushes(Board board, byte playerId)
            {
                Brush[] brushes = new Brush[3];
                for (byte shading = 0; shading < brushes.Length; ++shading)
                {
                    DrawingGroup group = new();
                    using (DrawingContext dc = group.Open())
                    {
                        DrawBankSnapshot(dc, board, playerId, shading, 0.0, 0.0);
                    }

                    group.Freeze();
                    DrawingBrush brush = new(group)
                    {
                        Stretch = Stretch.Fill
                    };
                    brush.Freeze();
                    brushes[shading] = brush;
                }

                return brushes;
            }

            private void DrawBankSnapshot(DrawingContext dc, Board board, byte playerId, byte shading, double x, double y)
            {
                Rect rect = new(x, y, GetBankWidth(), GetBankHeight());
                Brush brush = board.Bankruptcies[playerId]
                    ? _owner.BankruptcyBankBrushes[playerId][shading]
                    : _owner.BankBrushes[playerId][shading];

                dc.DrawRectangle(brush, null, rect);
                DrawCenteredText(
                    dc,
                    FormatBankCardCount(board.Cards[playerId].Count),
                    20,
                    new Rect(x, y, _owner.BankCardWidth + 2 * _owner.BigBorderWidth, GetBankHeight()));
                DrawText(
                    dc,
                    FormatBankMoney(board.Money[playerId]),
                    28,
                    new Point(x + _owner.BankCardWidth + 2 * _owner.BigBorderWidth, y + _owner.BigBorderWidth + 0.15 * _owner.BankHeight));
            }

            private void DrawTokenSnapshots(DrawingContext dc, Board board, byte shading)
            {
                foreach (Token token in board.Tokens)
                {
                    int size = token.CanRoll ? _owner.ActiveTokenSize : _owner.InactiveTokenSize;
                    Brush brush = token.CanRoll
                        ? _owner.ActiveTokenBrushes[token.PlayerId][shading]
                        : _owner.InactiveTokenBrushes[token.PlayerId][shading];
                    (int x, int y) = _owner.GetRelativeTokenOrigin(token);
                    double radius = size / 2.0;
                    dc.DrawEllipse(brush, null, new Point(x + radius, y + radius), radius, radius);
                }
            }

            private double GetBankWidth()
            {
                return _owner.BankCardWidth + _owner.BankMoneyWidth + 2 * _owner.BigBorderWidth;
            }

            private double GetBankHeight()
            {
                return _owner.BankHeight + 2 * _owner.BigBorderWidth;
            }

            private void DrawCenteredText(DrawingContext dc, string text, double fontSize, Rect bounds)
            {
                Size measuredSize = MeasureBankTextBlock(text, fontSize);
                FormattedText formatted = BuildBankButtonFormattedText(text, fontSize);
                Point origin = new(
                    bounds.X + (bounds.Width - measuredSize.Width) / 2.0,
                    bounds.Y + (bounds.Height - measuredSize.Height) / 2.0);
                dc.DrawText(formatted, origin);
            }

            private void DrawText(DrawingContext dc, string text, double fontSize, Point origin)
            {
                FormattedText formatted = BuildBankButtonFormattedText(text, fontSize);
                dc.DrawText(formatted, origin);
            }

            private FormattedText BuildBankButtonFormattedText(string text, double fontSize)
            {
                TextBlock textBlock = CreateBankTextBlock(text, fontSize);
                Typeface typeface = new(textBlock.FontFamily, textBlock.FontStyle, textBlock.FontWeight, textBlock.FontStretch);
                return GameVisualDrawingHelpers.BuildFormattedText(text, typeface, fontSize, _owner.BorderBlack, _owner.PixelsPerDip);
            }

            private static Size MeasureBankTextBlock(string text, double fontSize)
            {
                TextBlock textBlock = CreateBankTextBlock(text, fontSize);
                textBlock.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                return textBlock.DesiredSize;
            }

            private static TextBlock CreateBankTextBlock(string text, double fontSize)
            {
                return new TextBlock
                {
                    Text = text,
                    FontSize = fontSize
                };
            }

            private static string FormatBankCardCount(int cardCount)
            {
                return cardCount > 9 ? "+" : $"{cardCount}";
            }

            private static string FormatBankMoney(int money)
            {
                return money < 0 ? $"-${-money}" : $"${money}";
            }
        }
    }
}
