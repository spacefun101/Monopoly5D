using System;
using System.Windows.Controls;

namespace Monopoly5D
{
    internal sealed class UiOverlay : Canvas
    {
        private static readonly Func<UiOverlayCloseReason, bool> NoCloseHandler = static _ => false;

        private Func<UiOverlayCloseReason, bool> _closeRequested = NoCloseHandler;
        private bool _allowUserClose = true;

        public Action<UiOverlayCloseReason>? OnClose { get; set; }
        public bool AllowUserClose
        {
            get => _allowUserClose;
            set
            {
                if (_allowUserClose == value)
                {
                    return;
                }

                _allowUserClose = value;
                AllowUserCloseChanged?.Invoke(value);
            }
        }

        public bool Close(UiOverlayCloseReason reason = UiOverlayCloseReason.Programmatic)
        {
            return _closeRequested(reason);
        }

        internal void AttachCloseHandler(Func<UiOverlayCloseReason, bool>? closeRequested)
        {
            _closeRequested = closeRequested ?? NoCloseHandler;
        }

        internal void NotifyClosed(UiOverlayCloseReason reason)
        {
            OnClose?.Invoke(reason);
        }

        internal event Action<bool>? AllowUserCloseChanged;
    }
}
