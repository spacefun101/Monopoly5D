using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;

namespace Monopoly5D
{
    internal sealed class GameSelectionController
    {
        private enum SelectedButtonKind
        {
            Board,
            Space,
            Bank,
            Token
        }

        private readonly record struct ButtonSelectionRequest(
            SelectedButtonKind Kind,
            Board? Board = null,
            byte Index = 0,
            Token? Token = null);

        private readonly GameVisuals _owner;
        private readonly GameState _state;

        private readonly Dictionary<FrameworkElement, GameButton> _selectableButtons = [];
        private readonly HashSet<GameButton> _worldSelectableButtons = [];
        private GameButton? _keyboardPressedButton;
        private ButtonSelectionRequest? _pendingSelection;
        private GameButton? _lastSelectedWorldButton;
        private ButtonSelectionRequest? _pendingLastSelectedWorldButton;
        private GameButton? _selectionBeforeOverlay;
        private ButtonSelectionRequest? _pendingSelectionBeforeOverlay;

        public GameButton? SelectedButton { get; private set; }
        public GameButton? LastSelectedWorldButton => _lastSelectedWorldButton;

        public GameSelectionController(GameVisuals owner, GameState state)
        {
            _owner = owner;
            _state = state;
        }

        private bool _keyboardSelectionNavigationEnabled = true;
        public bool KeyboardSelectionNavigationEnabled
        {
            get => _keyboardSelectionNavigationEnabled;
            set
            {
                if (_keyboardSelectionNavigationEnabled == value)
                {
                    return;
                }

                _keyboardSelectionNavigationEnabled = value;
                UpdateSelectedButtonHighlight();
            }
        }

        internal void ClearSelectableButtonState()
        {
            EndSelectedButtonKeyboardPress();
            SetSelectedButtonCore(null, clearPendingSelection: true);
            _lastSelectedWorldButton = null;
            _pendingLastSelectedWorldButton = null;
            _selectionBeforeOverlay = null;
            _pendingSelectionBeforeOverlay = null;
            _worldSelectableButtons.Clear();
            _selectableButtons.Clear();
        }

        internal void ClearWorldSelectableButtonState()
        {
            if (_keyboardPressedButton != null && IsWorldSelectableButton(_keyboardPressedButton))
            {
                _keyboardPressedButton.SetProgrammaticallyPressed(false);
                _keyboardPressedButton = null;
            }

            if (SelectedButton != null && IsWorldSelectableButton(SelectedButton))
            {
                SetSelectedButtonCore(null, clearPendingSelection: false);
            }

            PreserveTrackedWorldButtonAsPending(ref _lastSelectedWorldButton, ref _pendingLastSelectedWorldButton);
            PreserveTrackedWorldButtonAsPending(ref _selectionBeforeOverlay, ref _pendingSelectionBeforeOverlay);

            foreach (GameButton button in _worldSelectableButtons)
            {
                _selectableButtons.Remove(button.Visual);
            }

            _worldSelectableButtons.Clear();
        }

        internal void RegisterSelectableButton(GameButton button)
        {
            RegisterSelectableButton(button, isWorldButton: true);
        }

        internal void RegisterUiSelectableButton(GameButton button)
        {
            RegisterSelectableButton(button, isWorldButton: false);
        }

        private void RegisterSelectableButton(GameButton button, bool isWorldButton)
        {
            _selectableButtons[button.Visual] = button;
            if (isWorldButton)
            {
                _worldSelectableButtons.Add(button);
            }
            else
            {
                _worldSelectableButtons.Remove(button);
            }

            if (_pendingSelection is ButtonSelectionRequest request
                && MatchesSelectionRequest(button, request))
            {
                SetSelectedButtonCore(button, clearPendingSelection: true);
            }

            TryPromoteTrackedButton(button, ref _lastSelectedWorldButton, ref _pendingLastSelectedWorldButton);
            TryPromoteTrackedButton(button, ref _selectionBeforeOverlay, ref _pendingSelectionBeforeOverlay);
            TrySelectInitialGoSpace(button, isWorldButton);
        }

        internal void UnregisterSelectableButton(GameButton button)
        {
            _selectableButtons.Remove(button.Visual);
            _worldSelectableButtons.Remove(button);

            if (ReferenceEquals(_keyboardPressedButton, button))
            {
                button.SetProgrammaticallyPressed(false);
                _keyboardPressedButton = null;
            }

            ClearTrackedButtonIfMatches(ref _lastSelectedWorldButton, ref _pendingLastSelectedWorldButton, button);
            ClearTrackedButtonIfMatches(ref _selectionBeforeOverlay, ref _pendingSelectionBeforeOverlay, button);

            if (ReferenceEquals(SelectedButton, button))
            {
                SetSelectedButtonCore(null, clearPendingSelection: false);
            }
        }

        public void SetSelectedButton(GameButton? button)
        {
            SetSelectedButtonCore(button, clearPendingSelection: true);
        }

        public void RememberSelectionBeforeOverlay()
        {
            _selectionBeforeOverlay = SelectedButton;
            _pendingSelectionBeforeOverlay = _pendingSelection;
        }

        public void RestoreSelectionAfterOverlayClose()
        {
            if (TryResolveTrackedButton(ref _selectionBeforeOverlay, ref _pendingSelectionBeforeOverlay, out GameButton? button)
                && button != null)
            {
                SetSelectedButton(button);
            }
            else if (_pendingSelectionBeforeOverlay is ButtonSelectionRequest request)
            {
                QueueSelection(request);
            }
            else
            {
                SetSelectedButton(null);
            }

            _selectionBeforeOverlay = null;
            _pendingSelectionBeforeOverlay = null;
        }

        public bool TryRestoreLastSelectedWorldButton()
        {
            if (TryResolveTrackedButton(ref _lastSelectedWorldButton, ref _pendingLastSelectedWorldButton, out GameButton? button)
                && button != null)
            {
                SetSelectedButton(button);
                return true;
            }

            if (_pendingLastSelectedWorldButton is not ButtonSelectionRequest request)
            {
                return false;
            }

            QueueSelection(request);
            return true;
        }

        public void UpdateSelectedButtonFromPointerSource(DependencyObject? source)
        {
            if (TryGetButtonFromPointerSource(source, out GameButton? button))
            {
                SetSelectedButton(button);
                return;
            }

            SetSelectedButton(null);
        }

        internal bool TryGetSelectableButtonFromPointerSource(DependencyObject? source, out GameButton? button)
        {
            return TryGetButtonFromPointerSource(source, out button);
        }

        public bool BeginSelectedButtonKeyboardPress()
        {
            if (SelectedButton == null)
            {
                return false;
            }

            if (ReferenceEquals(_keyboardPressedButton, SelectedButton))
            {
                return true;
            }

            EndSelectedButtonKeyboardPress();
            _keyboardPressedButton = SelectedButton;
            _keyboardPressedButton.SetProgrammaticallyPressed(true);
            _keyboardPressedButton.InvokeClick();
            return true;
        }

        public void EndSelectedButtonKeyboardPress()
        {
            if (_keyboardPressedButton == null)
            {
                return;
            }

            _keyboardPressedButton.SetProgrammaticallyPressed(false);
            _keyboardPressedButton = null;
        }

        public bool TrySelectAdjacentActiveToken(int direction, out Token? token)
        {
            token = null;

            int attempts = Math.Max(1, _state.ActiveTokens.Count);
            for (int i = 0; i < attempts; ++i)
            {
                if (!_state.TryCycleActiveToken(direction, out token) || token == null)
                {
                    return false;
                }

                if (_owner.CanControlPlayer(token.PlayerId))
                {
                    return TrySelectTokenButton(token);
                }
            }

            if (token == null)
            {
                return false;
            }

            return false;
        }

        public bool TrySelectOriginBoard()
        {
            Board? board = GetBoard(0, 0);
            if (board == null)
            {
                return false;
            }

            return TrySelectBoardButton(board);
        }

        public bool TryHandleSelectionNavigationKey(Key key, ModifierKeys modifiers)
        {
            if (!KeyboardSelectionNavigationEnabled)
            {
                return false;
            }

            if (SelectedButton == null)
            {
                return _state.IsGameEnded && key is Key.A or Key.D or Key.W or Key.S && TrySelectOriginBoard();
            }

            if (TryMapPlayerKey(key, out byte playerId))
            {
                return TrySelectPlayerBankFromSelection(playerId);
            }

            bool shiftDown = modifiers.HasFlag(ModifierKeys.Shift);

            if (key == Key.R)
            {
                return TrySelectOriginBoard();
            }

            return SelectedButton.Tag switch
            {
                Board board => TryHandleBoardSelectionKey(board, key, shiftDown),
                ValueTuple<Board, byte> spaceSelection => TryHandleSpaceSelectionKey(spaceSelection.Item1, spaceSelection.Item2, key, shiftDown),
                ValueTuple<byte, Board> bankSelection => TryHandleBankSelectionKey(bankSelection.Item2, bankSelection.Item1, key, shiftDown),
                Token token => TryHandleTokenSelectionKey(token, key, shiftDown),
                _ => false
            };
        }

        internal void HandleTokenButtonRemoved(Token token)
        {
            if (SelectedButton?.Tag is not Token selectedToken || !ReferenceEquals(selectedToken, token))
            {
                UpdateTrackedTokenButtonOnRemoval(ref _lastSelectedWorldButton, ref _pendingLastSelectedWorldButton, token);
                UpdateTrackedTokenButtonOnRemoval(ref _selectionBeforeOverlay, ref _pendingSelectionBeforeOverlay, token);
                return;
            }

            Board? board = token.GetBoard();
            if (board != null && TryCreateAdvancedTokenSelectionRequest(token, board, out ButtonSelectionRequest advancedRequest))
            {
                QueueSelection(advancedRequest);
            }
            else if (board != null)
            {
                QueueSelection(new ButtonSelectionRequest(SelectedButtonKind.Space, board, token.SpaceIndex));
            }
            else
            {
                SetSelectedButton(null);
            }

            UpdateTrackedTokenButtonOnRemoval(ref _lastSelectedWorldButton, ref _pendingLastSelectedWorldButton, token);
            UpdateTrackedTokenButtonOnRemoval(ref _selectionBeforeOverlay, ref _pendingSelectionBeforeOverlay, token);
        }

        internal void HandleBoardButtonsBeingRemoved(Board board)
        {
            if (SelectedButton != null
                && TryCreateSelectionRequest(SelectedButton, out ButtonSelectionRequest current)
                && ReferenceEquals(GetBoardFromSelectionRequest(current), board)
                && TryCreateAdvancedSelectionRequest(current, out ButtonSelectionRequest request))
            {
                QueueSelection(request);
            }

            UpdateTrackedBoardButtonOnRemoval(ref _lastSelectedWorldButton, ref _pendingLastSelectedWorldButton, board);
            UpdateTrackedBoardButtonOnRemoval(ref _selectionBeforeOverlay, ref _pendingSelectionBeforeOverlay, board);
        }

        private void SetSelectedButtonCore(GameButton? button, bool clearPendingSelection)
        {
            if (ReferenceEquals(SelectedButton, button))
            {
                RememberLastSelectedWorldButton(button);
                UpdateSelectedButtonHighlight();

                if (clearPendingSelection)
                {
                    _pendingSelection = null;
                }

                _owner.HandleSelectionChanged();
                return;
            }

            EndSelectedButtonKeyboardPress();

            if (SelectedButton != null)
            {
                SelectedButton.IsSelected = false;
                SelectedButton.Refresh();
            }

            SelectedButton = button;

            RememberLastSelectedWorldButton(button);
            UpdateSelectedButtonHighlight();

            if (clearPendingSelection)
            {
                _pendingSelection = null;
            }

            _owner.HandleSelectionChanged();
        }

        private void UpdateSelectedButtonHighlight()
        {
            if (SelectedButton != null)
            {
                SelectedButton.IsSelected = KeyboardSelectionNavigationEnabled;
                SelectedButton.Refresh();
            }
        }

        private void RememberLastSelectedWorldButton(GameButton? button)
        {
            if (button == null || !IsWorldSelectableButton(button))
            {
                return;
            }

            _lastSelectedWorldButton = button;
            _pendingLastSelectedWorldButton = null;
        }

        private void TrySelectInitialGoSpace(GameButton button, bool isWorldButton)
        {
            if (!isWorldButton || SelectedButton != null || _pendingSelection != null)
            {
                return;
            }

            if (button.Tag is not ValueTuple<Board, byte> spaceSelection)
            {
                return;
            }

            Board board = spaceSelection.Item1;
            if (board.Dimension != 0 || board.Month != 0 || spaceSelection.Item2 != _state.Definition.StartSpaceIndex)
            {
                return;
            }

            SetSelectedButtonCore(button, clearPendingSelection: true);
        }

        private void QueueSelection(ButtonSelectionRequest request)
        {
            if (TryResolveSelectionRequest(request, out GameButton? button) && button != null)
            {
                SetSelectedButtonCore(button, clearPendingSelection: true);
                return;
            }

            SetSelectedButtonCore(null, clearPendingSelection: false);
            _pendingSelection = request;
        }

        private bool MatchesSelectionRequest(GameButton button, ButtonSelectionRequest request)
        {
            return TryCreateSelectionRequest(button, out ButtonSelectionRequest existing)
                && existing == request;
        }

        private void PreserveTrackedWorldButtonAsPending(ref GameButton? trackedButton, ref ButtonSelectionRequest? pendingRequest)
        {
            if (trackedButton == null || !IsWorldSelectableButton(trackedButton))
            {
                return;
            }

            if (TryCreateSelectionRequest(trackedButton, out ButtonSelectionRequest request))
            {
                pendingRequest = request;
            }

            trackedButton = null;
        }

        private bool TryResolveTrackedButton(ref GameButton? trackedButton, ref ButtonSelectionRequest? pendingRequest, out GameButton? button)
        {
            if (trackedButton != null
                && _selectableButtons.TryGetValue(trackedButton.Visual, out GameButton? registeredButton)
                && ReferenceEquals(registeredButton, trackedButton))
            {
                button = trackedButton;
                return true;
            }

            trackedButton = null;

            if (pendingRequest is ButtonSelectionRequest request
                && TryResolveSelectionRequest(request, out button)
                && button != null)
            {
                trackedButton = button;
                pendingRequest = null;
                return true;
            }

            button = null;
            return false;
        }

        private void TryPromoteTrackedButton(GameButton button, ref GameButton? trackedButton, ref ButtonSelectionRequest? pendingRequest)
        {
            if (pendingRequest is not ButtonSelectionRequest request || !MatchesSelectionRequest(button, request))
            {
                return;
            }

            trackedButton = button;
            pendingRequest = null;
        }

        private void ClearTrackedButtonIfMatches(ref GameButton? trackedButton, ref ButtonSelectionRequest? pendingRequest, GameButton button)
        {
            if (!ReferenceEquals(trackedButton, button))
            {
                return;
            }

            trackedButton = null;
            if (pendingRequest == null)
            {
                pendingRequest = null;
            }
        }

        private void UpdateTrackedTokenButtonOnRemoval(ref GameButton? trackedButton, ref ButtonSelectionRequest? pendingRequest, Token token)
        {
            if (trackedButton?.Tag is not Token trackedToken || !ReferenceEquals(trackedToken, token))
            {
                return;
            }

            Board? board = token.GetBoard();
            trackedButton = null;

            if (board != null && TryCreateAdvancedTokenSelectionRequest(token, board, out ButtonSelectionRequest advancedRequest))
            {
                pendingRequest = advancedRequest;
                return;
            }

            pendingRequest = board != null
                ? new ButtonSelectionRequest(SelectedButtonKind.Space, board, token.SpaceIndex)
                : null;
        }

        private void UpdateTrackedBoardButtonOnRemoval(ref GameButton? trackedButton, ref ButtonSelectionRequest? pendingRequest, Board board)
        {
            if (trackedButton == null
                || !TryCreateSelectionRequest(trackedButton, out ButtonSelectionRequest current)
                || !ReferenceEquals(GetBoardFromSelectionRequest(current), board))
            {
                return;
            }

            trackedButton = null;
            pendingRequest = TryCreateAdvancedSelectionRequest(current, out ButtonSelectionRequest request)
                ? request
                : null;
        }

        private bool TryResolveSelectionRequest(ButtonSelectionRequest request, out GameButton? button)
        {
            if (request.Kind == SelectedButtonKind.Token)
            {
                if (request.Token != null && _owner.TryGetSelectableTokenButton(request.Token, out button))
                {
                    return true;
                }

                button = null;
                return false;
            }

            return request.Kind switch
            {
                SelectedButtonKind.Board => TryGetBoardButton(request.Board, out button),
                SelectedButtonKind.Space => TryGetSpaceButton(request.Board, request.Index, out button),
                SelectedButtonKind.Bank => TryGetBankButton(request.Board, request.Index, out button),
                _ => TryReturnNoButton(out button)
            };
        }

        private bool TryGetButtonFromPointerSource(DependencyObject? source, out GameButton? button)
        {
            DependencyObject? current = source;
            while (current != null)
            {
                if (current is FrameworkElement element && _selectableButtons.TryGetValue(element, out button))
                {
                    return true;
                }

                current = GetParent(current);
            }

            button = null;
            return false;
        }

        private bool TryCreateAdvancedSelectionRequest(ButtonSelectionRequest current, out ButtonSelectionRequest request)
        {
            request = default;

            Board? selectedBoard = GetBoardFromSelectionRequest(current);
            if (selectedBoard == null)
            {
                return false;
            }

            Board? advancedBoard = GetBoard(selectedBoard.Dimension, selectedBoard.Month + 1);
            if (advancedBoard == null)
            {
                return false;
            }

            request = current.Kind switch
            {
                SelectedButtonKind.Board => new ButtonSelectionRequest(SelectedButtonKind.Board, advancedBoard),
                SelectedButtonKind.Space => new ButtonSelectionRequest(SelectedButtonKind.Space, advancedBoard, current.Index),
                SelectedButtonKind.Bank => new ButtonSelectionRequest(SelectedButtonKind.Bank, advancedBoard, current.Index),
                _ => default
            };

            return request.Board != null;
        }

        private bool TryCreateAdvancedTokenSelectionRequest(Token token, Board board, out ButtonSelectionRequest request)
        {
            request = default;

            Board? advancedBoard = GetBoard(board.Dimension, board.Month + 1);
            if (advancedBoard == null)
            {
                return false;
            }

            foreach (Token candidate in advancedBoard.Tokens)
            {
                if (candidate.PlayerId != token.PlayerId || candidate.Position != token.Position)
                {
                    continue;
                }

                request = candidate.CanRoll
                    ? new ButtonSelectionRequest(SelectedButtonKind.Token, advancedBoard, candidate.SpaceIndex, candidate)
                    : new ButtonSelectionRequest(SelectedButtonKind.Space, advancedBoard, candidate.SpaceIndex);
                return true;
            }

            request = new ButtonSelectionRequest(SelectedButtonKind.Space, advancedBoard, token.SpaceIndex);
            return true;
        }

        private bool TryCreateSelectionRequest(GameButton button, out ButtonSelectionRequest request)
        {
            if (button.Tag is Board board)
            {
                request = new ButtonSelectionRequest(SelectedButtonKind.Board, board);
                return true;
            }

            if (button.Tag is ValueTuple<Board, byte> spaceSelection)
            {
                request = new ButtonSelectionRequest(SelectedButtonKind.Space, spaceSelection.Item1, spaceSelection.Item2);
                return true;
            }

            if (button.Tag is ValueTuple<byte, Board> bankSelection)
            {
                request = new ButtonSelectionRequest(SelectedButtonKind.Bank, bankSelection.Item2, bankSelection.Item1);
                return true;
            }

            if (button.Tag is Token token)
            {
                request = new ButtonSelectionRequest(SelectedButtonKind.Token, token.GetBoard(), token.SpaceIndex, token);
                return true;
            }

            request = default;
            return false;
        }

        private Board? GetBoardFromSelectionRequest(ButtonSelectionRequest request)
        {
            return request.Kind switch
            {
                SelectedButtonKind.Token => request.Token?.GetBoard(),
                _ => request.Board
            };
        }

        private bool TryHandleBoardSelectionKey(Board board, Key key, bool shiftDown)
        {
            if (!IsBoardOnActiveTimeline(board))
            {
                return false;
            }

            switch (key)
            {
                case Key.A:
                    return TryRepeatBoardParentSelection(board, shiftDown ? 5 : 1);
                case Key.D:
                    return shiftDown
                        ? TrySelectBoardButton(_state.Timelines[board.Dimension].Boards[^1])
                        : TrySelectBoardButton(GetBoard(board.Dimension, board.Month + 1));
                case Key.W:
                    return TryRepeatBoardTimelineSelection(board, -1, shiftDown ? 5 : 1);
                case Key.S:
                    return TryRepeatBoardTimelineSelection(board, 1, shiftDown ? 5 : 1);
                case Key.E:
                    return IsPresentBoard(board)
                        && TrySelectSpaceButton(board, _state.Definition.StartSpaceIndex);
                default:
                    return false;
            }
        }

        private bool TryHandleBankSelectionKey(Board board, byte playerId, Key key, bool shiftDown)
        {
            if (!IsBoardOnActiveTimeline(board))
            {
                return false;
            }

            switch (key)
            {
                case Key.A:
                    return TrySelectBankButton(board, (byte)((playerId + _state.NPlayers - 1) % _state.NPlayers));
                case Key.D:
                    return TrySelectBankButton(board, (byte)((playerId + 1) % _state.NPlayers));
                case Key.W:
                    return TrySelectBankInTimeline(board, playerId, -1);
                case Key.S:
                    return TrySelectBankInTimeline(board, playerId, 1);
                case Key.Q:
                    return TrySelectBoardButton(board);
                case Key.E:
                    return IsPresentBoard(board)
                        && TrySelectSpaceButton(board, _state.Definition.StartSpaceIndex);
                default:
                    return false;
            }
        }

        private bool TryHandleSpaceSelectionKey(Board board, byte position, Key key, bool shiftDown)
        {
            if (!IsBoardOnActiveTimeline(board))
            {
                return false;
            }

            switch (key)
            {
                case Key.A:
                    return TrySelectSpaceButton(board, OffsetSpace(position, shiftDown ? -5 : -1));
                case Key.D:
                    return TrySelectSpaceButton(board, OffsetSpace(position, shiftDown ? 5 : 1));
                case Key.W:
                    return TryRepeatSpaceTimelineSelection(board, position, -1, shiftDown ? 5 : 1);
                case Key.S:
                    return TryRepeatSpaceTimelineSelection(board, position, 1, shiftDown ? 5 : 1);
                case Key.Q:
                    return TrySelectBoardButton(board);
                case Key.E:
                    return TrySelectTokenOnSpace(board, position);
                default:
                    return false;
            }
        }

        private bool TryHandleTokenSelectionKey(Token token, Key key, bool shiftDown)
        {
            Board? board = token.GetBoard();
            if (board == null)
            {
                return false;
            }

            return key switch
            {
                Key.A or Key.D or Key.W or Key.S => TryHandleSpaceSelectionKey(board, token.SpaceIndex, key, shiftDown),
                Key.Q => TrySelectSpaceButton(board, token.SpaceIndex),
                Key.E => TrySelectTokenOnSpace(board, token.SpaceIndex, token),
                _ => false
            };
        }

        private bool TryRepeatBoardParentSelection(Board board, int count)
        {
            Board? current = board;
            bool handled = false;

            for (int i = 0; i < count; ++i)
            {
                current = current?.Parent;
                if (current == null)
                {
                    return handled;
                }

                if (IsBoardOnActiveTimeline(current))
                {
                    handled = TrySelectBoardButton(current);
                }
            }

            return handled;
        }

        private bool TryRepeatBoardTimelineSelection(Board board, int direction, int count)
        {
            Board? current = board;
            bool handled = false;

            for (int i = 0; i < count; ++i)
            {
                current = GetBoardAcrossTimeline(current, direction);
                if (current == null)
                {
                    return handled;
                }

                handled = TrySelectBoardButton(current);
            }

            return handled;
        }

        private bool TryRepeatSpaceTimelineSelection(Board board, byte position, int direction, int count)
        {
            Board? current = board;
            bool handled = false;

            for (int i = 0; i < count; ++i)
            {
                current = GetPresentBoardAcrossTimeline(current, direction);
                if (current == null)
                {
                    return handled;
                }

                handled = TrySelectSpaceButton(current, position);
            }

            return handled;
        }

        private bool TrySelectBankInTimeline(Board board, byte playerId, int direction)
        {
            Board? targetBoard = GetPresentBoardAcrossTimeline(board, direction);
            return targetBoard != null && TrySelectBankButton(targetBoard, playerId);
        }

        private bool TrySelectPlayerBankFromSelection(byte playerId)
        {
            if (playerId >= _state.NPlayers || !TryGetPresentBoardFromSelection(SelectedButton, out Board? board) || board == null)
            {
                return false;
            }

            return TrySelectBankButton(board, playerId);
        }

        private bool TryGetPresentBoardFromSelection(GameButton? button, out Board? board)
        {
            board = null;
            if (!TryGetOriginBoard(button, out Board? originBoard) || originBoard == null || !IsPresentBoard(originBoard))
            {
                return false;
            }

            if (button?.Tag is Token)
            {
                return false;
            }

            board = originBoard;
            return true;
        }

        private bool TryGetOriginBoard(GameButton? button, out Board? board)
        {
            board = null;

            if (button == null)
            {
                return false;
            }

            switch (button.Tag)
            {
                case Board taggedBoard:
                    board = taggedBoard;
                    return true;
                case ValueTuple<Board, byte> spaceSelection:
                    board = spaceSelection.Item1;
                    return true;
                case ValueTuple<byte, Board> bankSelection:
                    board = bankSelection.Item2;
                    return true;
                case Token token:
                    board = token.GetBoard();
                    return board != null;
                default:
                    return false;
            }
        }

        public bool TryGetSelectedButtonOriginBoard(out Board? board)
        {
            return TryGetOriginBoard(SelectedButton, out board);
        }

        internal bool TryGetButtonOriginBoard(GameButton? button, out Board? board)
        {
            return TryGetOriginBoard(button, out board);
        }

        public bool IsSelectedButtonOnPresentBoard()
        {
            return TryGetOriginBoard(SelectedButton, out Board? board)
                && board != null
                && IsPresentBoard(board);
        }

        private bool TrySelectBoardButton(Board? board)
        {
            return TryGetBoardButton(board, out GameButton? button) && TrySelectResolvedButton(button);
        }

        private bool TrySelectSpaceButton(Board? board, byte position)
        {
            return TryGetSpaceButton(board, position, out GameButton? button) && TrySelectResolvedButton(button);
        }

        private bool TrySelectBankButton(Board? board, byte playerId)
        {
            return TryGetBankButton(board, playerId, out GameButton? button) && TrySelectResolvedButton(button);
        }

        private bool TrySelectTokenButton(Token token)
        {
            return _owner.TryGetSelectableTokenButton(token, out GameButton? button) && TrySelectResolvedButton(button);
        }

        private bool TrySelectTokenOnSpace(Board board, byte position, Token? currentToken = null)
        {
            List<GameButton> tokenButtons = _owner.GetSelectableTokenButtonsAt(board, position);
            if (tokenButtons.Count == 0)
            {
                return false;
            }

            int index = 0;
            if (currentToken != null)
            {
                int currentIndex = tokenButtons.FindIndex(button => button.Tag is Token token && ReferenceEquals(token, currentToken));
                index = currentIndex >= 0
                    ? (currentIndex + 1) % tokenButtons.Count
                    : 0;
            }

            return TrySelectResolvedButton(tokenButtons[index]);
        }

        private bool TrySelectResolvedButton(GameButton? button)
        {
            if (button == null)
            {
                return false;
            }

            SetSelectedButton(button);
            return true;
        }

        private bool TryGetBoardButton(Board? board, out GameButton? button)
        {
            button = null;
            if (board == null || !_owner.TryGetSelectableBoardButtons(board, out List<GameButton>? buttons) || buttons == null)
            {
                return false;
            }

            foreach (GameButton candidate in buttons)
            {
                if (ReferenceEquals(candidate.Tag, board))
                {
                    button = candidate;
                    return true;
                }
            }

            return false;
        }

        private bool TryGetSpaceButton(Board? board, byte position, out GameButton? button)
        {
            button = null;
            if (board == null || !_owner.TryGetSelectableSpaceButtons(board, out List<GameButton>? buttons) || buttons == null)
            {
                return false;
            }

            foreach (GameButton candidate in buttons)
            {
                if (candidate.Tag is ValueTuple<Board, byte> tag
                    && ReferenceEquals(tag.Item1, board)
                    && tag.Item2 == position)
                {
                    button = candidate;
                    return true;
                }
            }

            return false;
        }

        private bool TryGetBankButton(Board? board, byte playerId, out GameButton? button)
        {
            button = null;
            if (board == null || !_owner.TryGetSelectableBoardButtons(board, out List<GameButton>? buttons) || buttons == null)
            {
                return false;
            }

            foreach (GameButton candidate in buttons)
            {
                if (candidate.Tag is ValueTuple<byte, Board> tag
                    && tag.Item1 == playerId
                    && ReferenceEquals(tag.Item2, board))
                {
                    button = candidate;
                    return true;
                }
            }

            return false;
        }

        private bool IsWorldSelectableButton(GameButton button)
        {
            return _worldSelectableButtons.Contains(button);
        }

        private Board? GetBoardAcrossTimeline(Board board, int direction)
        {
            int timelineCount = _state.Timelines.Count;
            if (timelineCount < 2)
            {
                return null;
            }

            bool presentBoard = IsPresentBoard(board);
            for (int step = 1; step < timelineCount; ++step)
            {
                int dimension = Mod(board.Dimension + direction * step, timelineCount);
                if (IsTimelineEnded(dimension))
                {
                    continue;
                }

                Board? candidate = presentBoard
                    ? _state.Timelines[dimension].Boards[^1]
                    : GetBoard(dimension, board.Month);

                if (candidate != null)
                {
                    return candidate;
                }
            }

            return null;
        }

        private Board? GetPresentBoardAcrossTimeline(Board board, int direction)
        {
            int timelineCount = _state.Timelines.Count;
            if (timelineCount < 2)
            {
                return null;
            }

            for (int step = 1; step < timelineCount; ++step)
            {
                int dimension = Mod(board.Dimension + direction * step, timelineCount);
                if (IsTimelineEnded(dimension) || _state.Timelines[dimension].Boards.Count == 0)
                {
                    continue;
                }

                return _state.Timelines[dimension].Boards[^1];
            }

            return null;
        }

        private Board? GetBoard(int dimension, int month)
        {
            if (dimension < 0 || dimension >= _state.Timelines.Count)
            {
                return null;
            }

            foreach (Board board in _state.Timelines[dimension].Boards)
            {
                if (board.Month == month)
                {
                    return board;
                }
            }

            return null;
        }

        private bool IsPresentBoard(Board board)
        {
            return board.Dimension >= 0
                && board.Dimension < _state.Timelines.Count
                && ReferenceEquals(_state.Timelines[board.Dimension].Boards[^1], board);
        }

        private bool IsBoardOnActiveTimeline(Board board)
        {
            return board.Dimension >= 0
                && board.Dimension < _state.Timelines.Count
                && (_state.IsGameEnded || !_state.Timelines[board.Dimension].Ended);
        }

        private bool IsTimelineEnded(int dimension)
        {
            return dimension < 0
                || dimension >= _state.Timelines.Count
                || _state.Timelines[dimension].Ended;
        }

        private byte OffsetSpace(byte position, int amount)
        {
            return (byte)Mod(position + amount, _state.BoardSize);
        }

        private static int Mod(int value, int modulo)
        {
            if (modulo == 0)
            {
                return 0;
            }

            int result = value % modulo;
            return result < 0 ? result + modulo : result;
        }

        private static bool TryMapPlayerKey(Key key, out byte playerId)
        {
            playerId = key switch
            {
                Key.D1 or Key.NumPad1 => 0,
                Key.D2 or Key.NumPad2 => 1,
                Key.D3 or Key.NumPad3 => 2,
                Key.D4 or Key.NumPad4 => 3,
                Key.D5 or Key.NumPad5 => 4,
                Key.D6 or Key.NumPad6 => 5,
                Key.D7 or Key.NumPad7 => 6,
                Key.D8 or Key.NumPad8 => 7,
                _ => byte.MaxValue
            };

            return playerId != byte.MaxValue;
        }

        private static DependencyObject? GetParent(DependencyObject source)
        {
            return source switch
            {
                Visual visual => VisualTreeHelper.GetParent(visual),
                Visual3D visual3D => VisualTreeHelper.GetParent(visual3D),
                FrameworkContentElement contentElement => contentElement.Parent,
                _ => LogicalTreeHelper.GetParent(source)
            };
        }

        private static bool TryReturnNoButton(out GameButton? button)
        {
            button = null;
            return false;
        }
    }
}
