using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using static Monopoly5D.ArmageddonOverlayLayout;

namespace Monopoly5D
{
    internal sealed partial class GameVisuals
    {
        private readonly List<ArmageddonWorldPresenter> _activeArmageddonPresenters = [];

        internal bool HasActiveArmageddon => _activeArmageddonPresenters.Count > 0;

        public bool TryHandleArmageddonNavigationKey(Key key, ModifierKeys modifiers, bool isRepeat)
        {
            if (_activeArmageddonPresenters.Count == 0)
            {
                return false;
            }

            if (TryGetArmageddonPresenterForCurrentFocus(out ArmageddonWorldPresenter? focusedPresenter)
                && focusedPresenter != null)
            {
                return focusedPresenter.TryHandleKey(key, modifiers, isRepeat);
            }

            if (isRepeat
                || modifiers.HasFlag(ModifierKeys.Shift)
                || key != Key.D
                || SelectedButton?.Tag is not Board board
                || !IsPresentTimelineBoard(board))
            {
                return false;
            }

            ArmageddonWorldPresenter? presenter = FindArmageddonPresenter(board);
            if (presenter == null)
            {
                return false;
            }

            presenter.SelectFirstTarget();
            return true;
        }

        public bool ShowArmageddonDisplay(
            Board board,
            int targetAmount,
            int durationSeconds,
            int inputMax,
            Func<byte, int, bool> donate,
            Action<bool> onFinished)
        {
            if (_mainWindow == null || board.Dimension < 0)
            {
                return false;
            }

            List<byte> participants = [];
            for (byte playerId = 0; playerId < _state.NPlayers; ++playerId)
            {
                if ((!_state.StrictPresence || board.HasPresentPlayer(playerId))
                    && playerId < board.Bankruptcies.Length
                    && !board.Bankruptcies[playerId])
                {
                    participants.Add(playerId);
                }
            }

            if (participants.Count == 0)
            {
                return false;
            }

            ArmageddonWorldPresenter presenter = new(
                this,
                board,
                participants,
                Math.Max(1, targetAmount),
                Math.Max(1, durationSeconds),
                Math.Max(1, inputMax),
                donate,
                onFinished);
            _activeArmageddonPresenters.Add(presenter);
            presenter.Show();
            RefreshHudActionStates();
            return true;
        }

        private void RemoveArmageddonPresenter(ArmageddonWorldPresenter presenter)
        {
            if (_activeArmageddonPresenters.Remove(presenter))
            {
                RefreshHudActionStates();
            }
        }

        private void ClearActiveArmageddonDisplays()
        {
            foreach (ArmageddonWorldPresenter presenter in _activeArmageddonPresenters.ToArray())
            {
                presenter.Dispose();
            }

            _activeArmageddonPresenters.Clear();
            RefreshHudActionStates();
        }

        private void RefreshArmageddonDisplaysForMoneyChanged(Board board, byte playerId)
        {
            foreach (ArmageddonWorldPresenter presenter in _activeArmageddonPresenters)
            {
                presenter.RefreshForMoneyChanged(board, playerId);
            }
        }

        internal void ApplyArmageddonDonationPreview(Board board, byte playerId, int amount)
        {
            foreach (ArmageddonWorldPresenter presenter in _activeArmageddonPresenters)
            {
                if (presenter.IsForBoard(board))
                {
                    presenter.ApplyDonation(playerId, amount);
                    return;
                }
            }
        }

        private ArmageddonWorldPresenter? FindArmageddonPresenter(Board board)
        {
            foreach (ArmageddonWorldPresenter presenter in _activeArmageddonPresenters)
            {
                if (presenter.IsForBoard(board))
                {
                    return presenter;
                }
            }

            return null;
        }

        private bool TryGetArmageddonPresenterForCurrentFocus(out ArmageddonWorldPresenter? presenter)
        {
            GameButton? selectedButton = SelectedButton;
            object? focusedElement = Keyboard.FocusedElement;
            foreach (ArmageddonWorldPresenter candidate in _activeArmageddonPresenters)
            {
                if (candidate.ContainsButton(selectedButton)
                    || focusedElement is TextBox textBox && candidate.ContainsTextBox(textBox))
                {
                    presenter = candidate;
                    return true;
                }
            }

            presenter = null;
            return false;
        }

        private bool IsPresentTimelineBoard(Board board)
        {
            return board.Dimension >= 0
                && board.Dimension < _state.Timelines.Count
                && _state.Timelines[board.Dimension].Boards.Count > 0
                && ReferenceEquals(_state.Timelines[board.Dimension].Boards[^1], board);
        }

        private sealed class ArmageddonWorldPresenter : IDisposable
        {
            private enum SelectionTarget
            {
                Amount,
                Donate
            }

            private sealed class ParticipantRow
            {
                public required byte PlayerId { get; init; }
                public required TextBox AmountBox { get; init; }
                public required GameButton DonateButton { get; init; }
                public required TextBlock DonatedText { get; init; }
            }

            private static readonly FontFamily TextFontFamily = new("Segoe UI");

            private readonly GameVisuals _owner;
            private readonly Board _board;
            private readonly List<byte> _participants;
            private readonly int[] _donations;
            private readonly int _targetAmount;
            private readonly int _durationSeconds;
            private readonly int _inputMax;
            private readonly Func<byte, int, bool> _donate;
            private readonly Action<bool> _onFinished;
            private readonly DispatcherTimer _timer;
            private readonly List<ParticipantRow> _rows = [];
            private readonly List<Path> _timerConsumedWedges = [];

            private Border? _root;
            private TextBlock? _totalText;
            private TextBlock? _timerSecondsText;
            private double _elapsedSeconds;
            private int _selectedRowIndex = -1;
            private SelectionTarget _selectedTarget = SelectionTarget.Amount;
            private bool _isDisposed;
            private bool _isCompleting;

            public ArmageddonWorldPresenter(
                GameVisuals owner,
                Board board,
                List<byte> participants,
                int targetAmount,
                int durationSeconds,
                int inputMax,
                Func<byte, int, bool> donate,
                Action<bool> onFinished)
            {
                _owner = owner;
                _board = board;
                _participants = participants;
                _targetAmount = targetAmount;
                _durationSeconds = durationSeconds;
                _inputMax = inputMax;
                _donate = donate;
                _onFinished = onFinished;
                _donations = new int[Math.Max(1, (int)owner._state.NPlayers)];

                _timer = new DispatcherTimer
                {
                    Interval = TimeSpan.FromMilliseconds(100.0)
                };
                _timer.Tick += OnTimerTick;
            }

            public void Show()
            {
                if (_isDisposed || _owner._mainWindow == null)
                {
                    return;
                }

                BuildVisualTree();
                RefreshAll();
                _timer.Start();
            }

            public void RefreshForMoneyChanged(Board board, byte playerId)
            {
                if (_isDisposed || !ReferenceEquals(board, _board))
                {
                    return;
                }

                foreach (ParticipantRow row in _rows)
                {
                    if (row.PlayerId == playerId)
                    {
                        RefreshRow(row);
                        return;
                    }
                }
            }

            public void ApplyDonation(byte playerId, int amount)
            {
                if (_isDisposed
                    || amount <= 0
                    || playerId >= _donations.Length)
                {
                    return;
                }

                _donations[playerId] += amount;
                RefreshAll();
            }

            public bool IsForBoard(Board board)
            {
                return ReferenceEquals(_board, board);
            }

            public bool ContainsButton(GameButton? button)
            {
                if (button == null)
                {
                    return false;
                }

                foreach (ParticipantRow row in _rows)
                {
                    if (ReferenceEquals(row.DonateButton, button))
                    {
                        return true;
                    }
                }

                return false;
            }

            public bool ContainsTextBox(TextBox textBox)
            {
                foreach (ParticipantRow row in _rows)
                {
                    if (ReferenceEquals(row.AmountBox, textBox))
                    {
                        return true;
                    }
                }

                return false;
            }

            public void SelectFirstTarget()
            {
                if (_rows.Count == 0)
                {
                    return;
                }

                SelectTarget(0, SelectionTarget.Amount);
            }

            public bool TryHandleKey(Key key, ModifierKeys modifiers, bool isRepeat)
            {
                if (_isDisposed || _isCompleting)
                {
                    return false;
                }

                if (key == Key.B)
                {
                    return ExitToBoard();
                }

                if (key is Key.Enter or Key.Return)
                {
                    if (isRepeat)
                    {
                        return true;
                    }

                    return DonateFromSelection();
                }

                if (key is not (Key.A or Key.D or Key.W or Key.S))
                {
                    return false;
                }

                if (isRepeat)
                {
                    return true;
                }

                if (_rows.Count == 0)
                {
                    return false;
                }

                if (_selectedRowIndex < 0)
                {
                    SelectFirstTarget();
                    return true;
                }

                if (key == Key.A && modifiers.HasFlag(ModifierKeys.Shift))
                {
                    return ExitToBoard();
                }

                int step = modifiers.HasFlag(ModifierKeys.Shift) ? 5 : 1;
                return key switch
                {
                    Key.W => SelectTarget(WrapIndex(_selectedRowIndex - step, _rows.Count), _selectedTarget),
                    Key.S => SelectTarget(WrapIndex(_selectedRowIndex + step, _rows.Count), _selectedTarget),
                    Key.A => MoveHorizontal(-step),
                    Key.D => MoveHorizontal(step),
                    _ => false
                };
            }

            public void Dispose()
            {
                if (_isDisposed)
                {
                    return;
                }

                _isDisposed = true;
                _timer.Stop();
                _timer.Tick -= OnTimerTick;

                foreach (ParticipantRow row in _rows)
                {
                    _owner.UnregisterSelectableButton(row.DonateButton);
                    row.DonateButton.Dispose();
                }

                _rows.Clear();
                _timerConsumedWedges.Clear();

                if (_root != null)
                {
                    _owner._mainWindow?.WorldPopupCanvas.Children.Remove(_root);
                    _root = null;
                }

                _owner.RemoveArmageddonPresenter(this);
            }

            private void BuildVisualTree()
            {
                double panelHeight = GetPanelHeight(_participants.Count);
                double bottomAreaTop = GetBottomAreaTop(panelHeight);
                double timerTop = bottomAreaTop + (Math.Max(TotalHeight, TimerSize) - TimerSize) / 2.0;

                Border root = new()
                {
                    Width = PanelWidth,
                    Height = panelHeight,
                    Background = _owner.ArmageddonPanelBackground,
                    CornerRadius = new CornerRadius(PanelCornerRadius),
                    SnapsToDevicePixels = true
                };

                Canvas panel = new()
                {
                    Width = PanelWidth,
                    Height = panelHeight,
                    Background = Brushes.Transparent,
                    ClipToBounds = false
                };
                root.Child = panel;

                TextBlock title = CreateText("ARMAGEDDON", TitleFontSize, FontWeights.Bold, _owner.LogoWhite[2], TextAlignment.Center);
                title.Width = PanelWidth;
                title.Height = TitleHeight;
                Canvas.SetLeft(title, 0.0);
                Canvas.SetTop(title, TitleTop);
                panel.Children.Add(title);

                for (int i = 0; i < _participants.Count; ++i)
                {
                    AddParticipantRow(panel, _participants[i], i);
                }

                _totalText = CreateText(string.Empty, TotalFontSize, FontWeights.Bold, _owner.LogoWhite[2], TextAlignment.Left);
                _totalText.Width = TotalWidth;
                _totalText.Height = TotalHeight;
                Canvas.SetLeft(_totalText, TotalLeft);
                Canvas.SetTop(_totalText, bottomAreaTop);
                panel.Children.Add(_totalText);

                FrameworkElement timerVisual = CreateTimerVisual();
                Canvas.SetLeft(timerVisual, TimerLeft);
                Canvas.SetTop(timerVisual, timerTop);
                panel.Children.Add(timerVisual);

                _timerSecondsText = CreateText(string.Empty, TimerSecondsFontSize, FontWeights.SemiBold, _owner.LogoWhite[2], TextAlignment.Left);
                _timerSecondsText.Width = TimerSecondsWidth;
                Canvas.SetLeft(_timerSecondsText, TimerSecondsLeft);
                Canvas.SetTop(_timerSecondsText, timerTop + 12.0);
                panel.Children.Add(_timerSecondsText);

                (int boardX, int boardY) = _owner.GetRelativeBoardOrigin(_board.Dimension, _board.Month);
                Canvas.SetLeft(root, boardX + _owner.BoardSize + PanelOffsetX);
                Canvas.SetTop(root, boardY + Math.Max(0.0, (_owner.BoardSize - panelHeight) / 2.0));
                Panel.SetZIndex(root, 20);
                _owner._mainWindow!.WorldPopupCanvas.Children.Add(root);
                _root = root;
            }

            private void AddParticipantRow(Canvas panel, byte playerId, int rowIndex)
            {
                double top = PlayerRowsTop + rowIndex * (PlayerRowHeight + PlayerRowGap);

                Ellipse dot = new()
                {
                    Width = PlayerDotSize,
                    Height = PlayerDotSize,
                    Fill = playerId < _owner.PlayerColors.Length ? _owner.PlayerColors[playerId][1] : _owner.BankruptcyGray[1],
                    Stroke = Brushes.Transparent,
                    IsHitTestVisible = false
                };
                Canvas.SetLeft(dot, PlayerDotLeft);
                Canvas.SetTop(dot, top + (PlayerRowHeight - PlayerDotSize) / 2.0);
                panel.Children.Add(dot);

                TextBlock name = CreateText(_owner.GetPlayerName(playerId), PlayerNameFontSize, FontWeights.Normal, _owner.LogoWhite[2], TextAlignment.Left);
                name.Width = PlayerNameWidth;
                name.TextTrimming = TextTrimming.CharacterEllipsis;
                Canvas.SetLeft(name, PlayerNameLeft);
                Canvas.SetTop(name, top + 1.0);
                panel.Children.Add(name);

                TextBox input = CreateMoneyInput();
                input.IsEnabled = _owner.CanControlPlayer(playerId);
                Canvas.SetLeft(input, DonateInputLeft);
                Canvas.SetTop(input, top + (PlayerRowHeight - DonateInputHeight) / 2.0);
                panel.Children.Add(input);

                GameButton donateButton = CreateDonateButton();
                donateButton.Tag = playerId;
                donateButton.Clicked += _ => DonateFromRow(playerId);
                _owner.RegisterUiSelectableButton(donateButton);
                Canvas.SetLeft(donateButton.Visual, DonateButtonLeft);
                Canvas.SetTop(donateButton.Visual, top + (PlayerRowHeight - DonateButtonSize) / 2.0);
                panel.Children.Add(donateButton.Visual);

                TextBlock donated = CreateText("$0", DonatedTotalFontSize, FontWeights.SemiBold, _owner.LogoWhite[2], TextAlignment.Right);
                donated.Width = DonatedTotalWidth;
                Canvas.SetLeft(donated, DonatedTotalLeft);
                Canvas.SetTop(donated, top + 1.0);
                panel.Children.Add(donated);

                ParticipantRow row = new()
                {
                    PlayerId = playerId,
                    AmountBox = input,
                    DonateButton = donateButton,
                    DonatedText = donated
                };
                _rows.Add(row);
            }

            private TextBox CreateMoneyInput()
            {
                TextBox input = new()
                {
                    Width = DonateInputWidth,
                    Height = DonateInputHeight,
                    Text = "$0",
                    FontFamily = TextFontFamily,
                    FontSize = DonateInputFontSize,
                    FontWeight = FontWeights.SemiBold,
                    TextAlignment = TextAlignment.Center,
                    Background = _owner.CardWhite[1],
                    Foreground = Brushes.Black,
                    BorderBrush = _owner.BorderBlack,
                    BorderThickness = new Thickness(1.0),
                    Padding = new Thickness(0.0),
                    VerticalContentAlignment = VerticalAlignment.Center
                };
                input.PreviewTextInput += OnMoneyPreviewTextInput;
                input.TextChanged += OnMoneyTextChanged;
                input.GotKeyboardFocus += (_, _) => input.SelectAll();
                input.LostKeyboardFocus += (_, _) =>
                {
                    input.BorderBrush = _owner.BorderBlack;
                    input.BorderThickness = new Thickness(1.0);
                };
                DataObject.AddPastingHandler(input, OnMoneyPaste);
                return input;
            }

            private GameButton CreateDonateButton()
            {
                Ellipse shape = new()
                {
                    Width = DonateButtonSize,
                    Height = DonateButtonSize,
                    StrokeThickness = 0.0,
                    SnapsToDevicePixels = true
                };

                TextBlock plus = new()
                {
                    Text = "+",
                    FontFamily = TextFontFamily,
                    FontSize = DonateButtonFontSize,
                    FontWeight = FontWeights.Bold,
                    Foreground = Brushes.Black,
                    LineHeight = DonateButtonSize,
                    LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
                    TextAlignment = TextAlignment.Center,
                    Width = DonateButtonSize,
                    Height = DonateButtonSize
                };
                Canvas.SetLeft(plus, 0.0);
                Canvas.SetTop(plus, -1.0);
                return new GameButton(shape, CreateDonateButtonBrushes(), [plus]);
            }

            private Brush[] CreateDonateButtonBrushes()
            {
                Brush[] brushes = new Brush[3];
                for (int i = 0; i < brushes.Length; ++i)
                {
                    double center = DonateButtonSize / 2.0;
                    EllipseGeometry outer = new(new Point(center, center), center, center);
                    EllipseGeometry inner = new(new Point(center, center), center - 1.8, center - 1.8);
                    DrawingGroup group = new();
                    group.Children.Add(new GeometryDrawing(_owner.BorderBlack, null, outer));
                    group.Children.Add(new GeometryDrawing(_owner.ArmageddonDonateGreen[i], null, inner));
                    group.Freeze();
                    DrawingBrush brush = new(group) { Stretch = Stretch.Fill };
                    brush.Freeze();
                    brushes[i] = brush;
                }

                return brushes;
            }

            private FrameworkElement CreateTimerVisual()
            {
                Grid root = new()
                {
                    Width = TimerSize,
                    Height = TimerSize,
                    IsHitTestVisible = false
                };

                Ellipse background = new()
                {
                    Width = TimerSize,
                    Height = TimerSize,
                    Fill = _owner.LogoWhite[2],
                    Stroke = _owner.BorderBlack,
                    StrokeThickness = TimerStrokeThickness
                };
                root.Children.Add(background);

                Path consumed = new()
                {
                    Fill = _owner.ArmageddonTimerConsumed,
                    Stroke = null,
                    IsHitTestVisible = false
                };
                root.Children.Add(consumed);
                _timerConsumedWedges.Add(consumed);

                return root;
            }

            private void DonateFromRow(byte playerId)
            {
                ParticipantRow? row = FindRow(playerId);
                if (row == null)
                {
                    return;
                }

                int amount = ReadMoneyInput(row.AmountBox);
                if (amount <= 0 || amount > _inputMax || !_donate(playerId, amount))
                {
                    RefreshRow(row);
                    return;
                }

                _donations[playerId] += amount;
                row.AmountBox.Text = "$0";
                RefreshAll();
            }

            private bool DonateFromSelection()
            {
                if (_selectedRowIndex < 0 || _selectedRowIndex >= _rows.Count)
                {
                    SelectFirstTarget();
                    return true;
                }

                DonateFromRow(_rows[_selectedRowIndex].PlayerId);
                SelectTarget(_selectedRowIndex, _selectedTarget);
                return true;
            }

            private void RefreshAll()
            {
                foreach (ParticipantRow row in _rows)
                {
                    RefreshRow(row);
                }

                RefreshTotal();
                RefreshTimer();
            }

            private void RefreshRow(ParticipantRow row)
            {
                int donated = row.PlayerId < _donations.Length ? _donations[row.PlayerId] : 0;
                row.DonatedText.Text = FormatMoney(donated);

                int amount = ReadMoneyInput(row.AmountBox);
                bool canDonate = amount > 0
                    && _owner.CanControlPlayer(row.PlayerId)
                    && amount <= _inputMax
                    && row.PlayerId < _board.Money.Length
                    && row.PlayerId < _board.Bankruptcies.Length
                    && !_board.Bankruptcies[row.PlayerId]
                    && (!_owner._state.StrictPresence || _board.HasPresentPlayer(row.PlayerId))
                    && _board.Money[row.PlayerId] >= amount;
                row.DonateButton.IsDeactivated = !canDonate;
            }

            private void RefreshTotal()
            {
                if (_totalText == null)
                {
                    return;
                }

                _totalText.Text = $"{FormatMoney(GetTotalDonated())}/{FormatMoney(_targetAmount)}";
            }

            private void RefreshTimer()
            {
                double ratio = Math.Clamp(_elapsedSeconds / _durationSeconds, 0.0, 1.0);
                Geometry consumedGeometry = CreateTimerConsumedGeometry(ratio);
                foreach (Path wedge in _timerConsumedWedges)
                {
                    wedge.Data = consumedGeometry;
                }

                if (_timerSecondsText != null)
                {
                    int secondsLeft = Math.Max(0, (int)Math.Ceiling(_durationSeconds - _elapsedSeconds));
                    _timerSecondsText.Text = secondsLeft.ToString(CultureInfo.InvariantCulture);
                }
            }

            private void OnTimerTick(object? sender, EventArgs e)
            {
                if (_isDisposed || _isCompleting)
                {
                    return;
                }

                _elapsedSeconds += _timer.Interval.TotalSeconds;
                RefreshTimer();
                if (_elapsedSeconds >= _durationSeconds)
                {
                    CompleteArmageddon();
                }
            }

            private void CompleteArmageddon()
            {
                if (_isCompleting)
                {
                    return;
                }

                _isCompleting = true;
                bool saved = GetTotalDonated() >= _targetAmount;
                _onFinished(saved);
                Dispose();
            }

            private int GetTotalDonated()
            {
                int total = 0;
                foreach (int donation in _donations)
                {
                    total += donation;
                }

                return total;
            }

            private ParticipantRow? FindRow(byte playerId)
            {
                foreach (ParticipantRow row in _rows)
                {
                    if (row.PlayerId == playerId)
                    {
                        return row;
                    }
                }

                return null;
            }

            private void OnMoneyPreviewTextInput(object sender, TextCompositionEventArgs e)
            {
                foreach (char c in e.Text)
                {
                    if (!char.IsDigit(c))
                    {
                        e.Handled = true;
                        return;
                    }
                }
            }

            private void OnMoneyPaste(object sender, DataObjectPastingEventArgs e)
            {
                if (!e.DataObject.GetDataPresent(DataFormats.Text))
                {
                    e.CancelCommand();
                    return;
                }

                string text = e.DataObject.GetData(DataFormats.Text) as string ?? string.Empty;
                foreach (char c in text)
                {
                    if (!char.IsDigit(c) && c != '$')
                    {
                        e.CancelCommand();
                        return;
                    }
                }
            }

            private void OnMoneyTextChanged(object sender, TextChangedEventArgs e)
            {
                if (sender is not TextBox input)
                {
                    return;
                }

                int value = Math.Min(_inputMax, ReadMoneyInput(input));
                string formatted = FormatMoney(value);
                if (input.Text != formatted)
                {
                    input.Text = formatted;
                    input.CaretIndex = input.Text.Length;
                }

                foreach (ParticipantRow row in _rows)
                {
                    if (ReferenceEquals(row.AmountBox, input))
                    {
                        RefreshRow(row);
                        return;
                    }
                }
            }

            private static int ReadMoneyInput(TextBox input)
            {
                string digits = ExtractDigits(input.Text);
                if (digits.Length == 0)
                {
                    return 0;
                }

                return int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out int value) ? value : 0;
            }

            private static string ExtractDigits(string text)
            {
                Span<char> buffer = stackalloc char[text.Length];
                int count = 0;
                foreach (char c in text)
                {
                    if (char.IsDigit(c))
                    {
                        buffer[count++] = c;
                    }
                }

                return new string(buffer[..count]);
            }

            private static string FormatMoney(int amount)
            {
                return $"${amount}";
            }

            private bool MoveHorizontal(int step)
            {
                int currentIndex = _selectedRowIndex * 2 + (_selectedTarget == SelectionTarget.Amount ? 0 : 1);
                if (step < 0 && currentIndex == 0)
                {
                    return ExitToBoard();
                }

                int targetCount = _rows.Count * 2;
                int nextIndex = currentIndex;
                for (int i = 0; i < Math.Abs(step); ++i)
                {
                    nextIndex += Math.Sign(step);
                    if (nextIndex < 0)
                    {
                        return ExitToBoard();
                    }

                    if (nextIndex >= targetCount)
                    {
                        nextIndex = 0;
                    }
                }

                return SelectTarget(nextIndex / 2, nextIndex % 2 == 0 ? SelectionTarget.Amount : SelectionTarget.Donate);
            }

            private bool SelectTarget(int rowIndex, SelectionTarget target)
            {
                if (rowIndex < 0 || rowIndex >= _rows.Count)
                {
                    return false;
                }

                ClearAmountHighlights();
                _selectedRowIndex = rowIndex;
                _selectedTarget = target;
                ParticipantRow row = _rows[rowIndex];
                if (target == SelectionTarget.Amount)
                {
                    _owner.SetSelectedButton(null);
                    row.AmountBox.BorderBrush = _owner.ArmageddonDonateGreen[2];
                    row.AmountBox.BorderThickness = new Thickness(3.0);
                    Keyboard.Focus(row.AmountBox);
                    row.AmountBox.Focus();
                    row.AmountBox.SelectAll();
                }
                else
                {
                    Keyboard.Focus(_owner._mainWindow);
                    _owner.SetSelectedButton(row.DonateButton);
                }

                return true;
            }

            private void ClearAmountHighlights()
            {
                foreach (ParticipantRow row in _rows)
                {
                    row.AmountBox.BorderBrush = _owner.BorderBlack;
                    row.AmountBox.BorderThickness = new Thickness(1.0);
                }
            }

            private bool ExitToBoard()
            {
                ClearAmountHighlights();
                _selectedRowIndex = -1;
                if (_owner.TryGetSelectableBoardButtons(_board, out List<GameButton>? buttons)
                    && buttons is { Count: > 0 })
                {
                    Keyboard.Focus(_owner._mainWindow);
                    _owner.SetSelectedButton(buttons[0]);
                    return true;
                }

                return false;
            }

            private static int WrapIndex(int index, int count)
            {
                return (index % count + count) % count;
            }

            private static TextBlock CreateText(string text, double fontSize, FontWeight fontWeight, Brush foreground, TextAlignment alignment)
            {
                return new TextBlock
                {
                    Text = text,
                    FontFamily = TextFontFamily,
                    FontSize = fontSize,
                    FontWeight = fontWeight,
                    Foreground = foreground,
                    TextAlignment = alignment,
                    TextWrapping = TextWrapping.NoWrap,
                    IsHitTestVisible = false
                };
            }

            private static Geometry CreateTimerConsumedGeometry(double ratio)
            {
                if (ratio <= 0.0)
                {
                    return Geometry.Empty;
                }

                Point center = new(TimerSize / 2.0, TimerSize / 2.0);
                double radius = TimerSize / 2.0 - TimerStrokeThickness / 2.0;
                if (ratio >= 1.0)
                {
                    return new EllipseGeometry(center, radius, radius);
                }

                double startAngle = -90.0;
                double endAngle = startAngle + ratio * 360.0;
                Point startPoint = PointOnCircle(center, radius, startAngle);
                Point endPoint = PointOnCircle(center, radius, endAngle);

                PathFigure figure = new()
                {
                    StartPoint = center,
                    IsClosed = true
                };
                figure.Segments.Add(new LineSegment(startPoint, true));
                figure.Segments.Add(new ArcSegment(
                    endPoint,
                    new Size(radius, radius),
                    0.0,
                    ratio > 0.5,
                    SweepDirection.Clockwise,
                    true));
                figure.Segments.Add(new LineSegment(center, true));

                PathGeometry geometry = new();
                geometry.Figures.Add(figure);
                return geometry;
            }

            private static Point PointOnCircle(Point center, double radius, double angleDegrees)
            {
                double radians = angleDegrees * Math.PI / 180.0;
                return new Point(
                    center.X + radius * Math.Cos(radians),
                    center.Y + radius * Math.Sin(radians));
            }
        }
    }
}
