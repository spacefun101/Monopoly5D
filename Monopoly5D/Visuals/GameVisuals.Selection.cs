using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Input;

namespace Monopoly5D
{
    internal sealed partial class GameVisuals
    {
        public GameButton? SelectedButton => _selectionController.SelectedButton;
        public GameButton? LastSelectedWorldButton => _selectionController.LastSelectedWorldButton;

        public bool KeyboardSelectionNavigationEnabled
        {
            get => _selectionController.KeyboardSelectionNavigationEnabled;
            set => _selectionController.KeyboardSelectionNavigationEnabled = value;
        }

        internal void ClearSelectableButtonState()
        {
            _selectionController.ClearSelectableButtonState();
        }

        internal void ClearWorldSelectableButtonState()
        {
            _selectionController.ClearWorldSelectableButtonState();
        }

        internal void RegisterSelectableButton(GameButton button)
        {
            _selectionController.RegisterSelectableButton(button);
        }

        internal void RegisterUiSelectableButton(GameButton button)
        {
            _selectionController.RegisterUiSelectableButton(button);
        }

        internal void UnregisterSelectableButton(GameButton button)
        {
            _selectionController.UnregisterSelectableButton(button);
        }

        public void SetSelectedButton(GameButton? button)
        {
            _selectionController.SetSelectedButton(button);
        }

        public void RememberSelectionBeforeOverlay()
        {
            _selectionController.RememberSelectionBeforeOverlay();
        }

        public void RestoreSelectionAfterOverlayClose()
        {
            _selectionController.RestoreSelectionAfterOverlayClose();
        }

        public bool TryRestoreLastSelectedWorldButton()
        {
            return _selectionController.TryRestoreLastSelectedWorldButton();
        }

        public void UpdateSelectedButtonFromPointerSource(DependencyObject? source)
        {
            _selectionController.UpdateSelectedButtonFromPointerSource(source);
        }

        public bool TryGetSelectableButtonFromPointerSource(DependencyObject? source, out GameButton? button)
        {
            return _selectionController.TryGetSelectableButtonFromPointerSource(source, out button);
        }

        public bool BeginSelectedButtonKeyboardPress()
        {
            return _selectionController.BeginSelectedButtonKeyboardPress();
        }

        public void EndSelectedButtonKeyboardPress()
        {
            _selectionController.EndSelectedButtonKeyboardPress();
        }

        public bool TrySelectAdjacentActiveToken(int direction, out Token? token)
        {
            return _selectionController.TrySelectAdjacentActiveToken(direction, out token);
        }

        public bool TryCycleFocusableActiveToken(int direction, out Token? token)
        {
            token = null;

            int attempts = Math.Max(1, _state.ActiveTokens.Count);
            for (int i = 0; i < attempts; ++i)
            {
                if (!_state.TryCycleActiveToken(direction, out token) || token == null)
                {
                    return false;
                }

                if (CanControlPlayer(token.PlayerId))
                {
                    return true;
                }
            }

            return false;
        }

        public bool TrySelectOriginBoard()
        {
            return _selectionController.TrySelectOriginBoard();
        }

        public bool TryHandleSelectionNavigationKey(Key key, ModifierKeys modifiers)
        {
            return _selectionController.TryHandleSelectionNavigationKey(key, modifiers);
        }

        public bool TryHandleHudSelectionKey(Key key, ModifierKeys modifiers)
        {
            return _screenHudPresenter?.TryHandleSelectionKey(key, modifiers) == true;
        }

        public bool TryQuickSelectHudCard(int cardIndex)
        {
            return _screenHudPresenter?.TryQuickSelectCard(cardIndex) == true;
        }

        public bool TryHandleHudCardFocusRequest()
        {
            return _screenHudPresenter?.TryHandleCardFocusRequest() == true;
        }

        public bool TrySyncHudTimelineToSelectedBoard()
        {
            return _screenHudPresenter?.TrySyncTimelineToSelectedBoard() == true;
        }

        public bool TrySelectHudSubmitButton()
        {
            return _screenHudPresenter?.TrySelectSubmitButton() == true;
        }

        public bool TryActivateHudSubmitButton()
        {
            return _screenHudPresenter?.TryActivateSubmitButton() == true;
        }

        public bool TryActivateHudTradeButton()
        {
            return _screenHudPresenter?.TryActivateTradeButton() == true;
        }

        public bool TryActivateHudPortfolioButton()
        {
            return _screenHudPresenter?.TryActivatePortfolioButton() == true;
        }

        public bool TryActivateHudAutorollButton()
        {
            return _screenHudPresenter?.TryActivateAutorollButton() == true;
        }

        public bool TryActivateHudHelpButton()
        {
            return _screenHudPresenter?.TryActivateHelpButton() == true;
        }

        public bool TryActivateHudSettingsButton()
        {
            return _screenHudPresenter?.TryActivateSettingsButton() == true;
        }

        internal void HandleSelectionChanged()
        {
            _screenHudPresenter?.HandleSelectionChanged();
        }

        internal void HandleTokenButtonRemoved(Token token)
        {
            _selectionController.HandleTokenButtonRemoved(token);
        }

        internal void HandleBoardButtonsBeingRemoved(Board board)
        {
            _selectionController.HandleBoardButtonsBeingRemoved(board);
        }

        public bool TryGetSelectedButtonOriginBoard(out Board? board)
        {
            return _selectionController.TryGetSelectedButtonOriginBoard(out board);
        }

        public bool TryGetButtonOriginBoard(GameButton? button, out Board? board)
        {
            return _selectionController.TryGetButtonOriginBoard(button, out board);
        }

        public bool IsHudButton(GameButton? button)
        {
            return _screenHudPresenter?.ContainsButton(button) == true;
        }

        public bool IsHudAutorollButton(GameButton? button)
        {
            return _screenHudPresenter?.IsAutorollButton(button) == true;
        }

        public bool IsSelectedButtonOnPresentBoard()
        {
            return _selectionController.IsSelectedButtonOnPresentBoard();
        }

        public bool HasActiveTokenMovementAnimation()
        {
            return _tokenVisualsRenderer.HasActiveTokenMovementAnimation;
        }

        public bool TrySkipActiveTokenMovementAnimation()
        {
            return _tokenVisualsRenderer.TrySkipMovementAnimationToEnd();
        }

        internal bool TryGetSelectableTokenButton(Token token, out GameButton? button)
        {
            return _tokenVisualsRenderer.TryGetTokenButton(token, out button);
        }

        internal List<GameButton> GetSelectableTokenButtonsAt(Board board, byte position)
        {
            return _tokenVisualsRenderer.GetTokenButtonsAt(board, position);
        }

        internal bool TryGetSelectableBoardButtons(Board board, out List<GameButton>? buttons)
        {
            return _boardVisualRegistry.TryGetBoardButtons(board, out buttons);
        }

        internal bool TryGetSelectableSpaceButtons(Board board, out List<GameButton>? buttons)
        {
            return _boardVisualRegistry.TryGetSpaceButtons(board, out buttons);
        }
    }
}
