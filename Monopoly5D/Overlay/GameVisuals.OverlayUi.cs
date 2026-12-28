using System;

namespace Monopoly5D
{
    internal sealed partial class GameVisuals
    {
        private OverlayPresenter? _overlayPresenter;

        public UiOverlay ShowUiOverlay(Action<UiOverlayCloseReason>? onClose = null, bool allowUserClose = true)
        {
            if (_mainWindow == null)
            {
                return new UiOverlay
                {
                    OnClose = onClose,
                    AllowUserClose = allowUserClose
                };
            }

            _overlayPresenter ??= new OverlayPresenter(
                _mainWindow,
                LogoWhite,
                UsesLightBackgrounds,
                RegisterUiSelectableButton,
                UnregisterSelectableButton,
                SetSelectedButton,
                () => _waitingForChoiceSequence || _engine?.HasPendingEffectResolution == true);

            if (_overlayPresenter.HasActiveOverlay)
            {
                _overlayPresenter.CloseOverlay(UiOverlayCloseReason.Replaced);
            }

            RememberSelectionBeforeOverlay();
            return _overlayPresenter.ShowOverlay(reason =>
            {
                RestoreSelectionAfterOverlayClose();
                onClose?.Invoke(reason);
                RebuildDeferredScreenHudAfterOverlayClose(reason);
            }, allowUserClose);
        }

        public bool TryCloseActiveUiOverlay(UiOverlayCloseReason reason = UiOverlayCloseReason.Programmatic)
        {
            return _overlayPresenter?.CloseOverlay(reason) == true;
        }

        public bool TrySelectActiveUiOverlayCloseButton()
        {
            return _overlayPresenter?.TrySelectCloseButton() == true;
        }

        public void ClearUiOverlay()
        {
            TryCloseActiveUiOverlay();
        }

        public bool HasActiveUiOverlay => _overlayPresenter?.HasActiveOverlay == true;
    }
}
