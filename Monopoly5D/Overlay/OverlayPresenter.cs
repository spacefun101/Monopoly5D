using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using static Monopoly5D.OverlayChromeLayout;

namespace Monopoly5D
{
    internal sealed class OverlayPresenter
    {
        private static readonly FontFamily CloseGlyphFontFamily = new("Segoe UI Symbol");

        private readonly MainWindow _mainWindow;
        private readonly Brush[] _logoWhite;
        private readonly Brush _overlayBackdropBrush;
        private readonly Brush[] _closeButtonBrushes;
        private readonly Action<GameButton> _registerSelectableButton;
        private readonly Action<GameButton> _unregisterSelectableButton;
        private readonly Action<GameButton?> _setSelectedButton;
        private readonly Func<bool> _shouldKeepHudHidden;

        private Grid? _overlayRoot;
        private UiOverlay? _activeOverlay;
        private GameButton? _closeButton;
        private Action<bool>? _allowUserCloseChangedHandler;

        public OverlayPresenter(
            MainWindow mainWindow,
            Brush[] logoWhite,
            bool usesLightBackgrounds,
            Action<GameButton> registerSelectableButton,
            Action<GameButton> unregisterSelectableButton,
            Action<GameButton?> setSelectedButton,
            Func<bool> shouldKeepHudHidden)
        {
            _mainWindow = mainWindow;
            _logoWhite = logoWhite;
            _overlayBackdropBrush = CreateOverlayBackdropBrush(usesLightBackgrounds);
            _closeButtonBrushes = CreateCloseButtonBrushes(usesLightBackgrounds);
            _registerSelectableButton = registerSelectableButton;
            _unregisterSelectableButton = unregisterSelectableButton;
            _setSelectedButton = setSelectedButton;
            _shouldKeepHudHidden = shouldKeepHudHidden;
        }

        public bool HasActiveOverlay => _activeOverlay != null;

        public bool TrySelectCloseButton()
        {
            if (_activeOverlay == null || _closeButton == null || !_activeOverlay.AllowUserClose)
            {
                return false;
            }

            _setSelectedButton(_closeButton);
            return true;
        }

        public UiOverlay ShowOverlay(Action<UiOverlayCloseReason>? onClose = null, bool allowUserClose = true)
        {
            if (_activeOverlay != null)
            {
                CloseOverlay(UiOverlayCloseReason.Replaced);
                if (_activeOverlay != null)
                {
                    return _activeOverlay;
                }
            }

            _mainWindow.SuspendCameraInputForOverlay();
            _mainWindow.ScreenUi.Visibility = Visibility.Collapsed;
            _mainWindow.ScreenUi.IsHitTestVisible = false;

            Grid overlayRoot = new()
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch,
                Background = Brushes.Transparent
            };

            Rectangle backdrop = new()
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch,
                Fill = _overlayBackdropBrush
            };

            UiOverlay overlay = new()
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch,
                ClipToBounds = false,
                Background = Brushes.Transparent,
                OnClose = onClose,
                AllowUserClose = allowUserClose
            };
            overlay.AttachCloseHandler(CloseOverlay);

            Rectangle closeShape = new()
            {
                Width = CloseButtonSize,
                Height = CloseButtonSize,
                RadiusX = CloseButtonCornerRadius,
                RadiusY = CloseButtonCornerRadius,
                Stroke = _logoWhite[1],
                StrokeThickness = 1.0,
                SnapsToDevicePixels = true
            };

            TextBlock closeGlyph = new()
            {
                Text = "\u2573",
                FontFamily = CloseGlyphFontFamily,
                FontSize = CloseGlyphFontSize,
                FontWeight = FontWeights.Bold,
                Foreground = _logoWhite[2]
            };
            GameVisualDrawingHelpers.CenterText(closeGlyph, CloseButtonSize, CloseButtonSize);

            GameButton closeButton = new(closeShape, _closeButtonBrushes, texts: [closeGlyph]);
            closeButton.Clicked += _ => overlay.Close(UiOverlayCloseReason.CloseButton);
            _registerSelectableButton(closeButton);

            FrameworkElement closeVisual = closeButton.Visual;
            closeVisual.HorizontalAlignment = HorizontalAlignment.Right;
            closeVisual.VerticalAlignment = VerticalAlignment.Top;
            closeVisual.Margin = new Thickness(0, CloseButtonMargin, CloseButtonMargin, 0);

            void UpdateCloseButtonState(bool allowUserClose)
            {
                closeVisual.Visibility = allowUserClose ? Visibility.Visible : Visibility.Collapsed;
                closeVisual.IsHitTestVisible = allowUserClose;
            }

            _allowUserCloseChangedHandler = UpdateCloseButtonState;
            overlay.AllowUserCloseChanged += _allowUserCloseChangedHandler;
            UpdateCloseButtonState(overlay.AllowUserClose);

            Panel.SetZIndex(overlay, 1);
            Panel.SetZIndex(closeVisual, 2);

            overlayRoot.Children.Add(backdrop);
            overlayRoot.Children.Add(overlay);
            overlayRoot.Children.Add(closeVisual);

            _mainWindow.Overlay.Children.Clear();
            _mainWindow.Overlay.Children.Add(overlayRoot);

            _overlayRoot = overlayRoot;
            _activeOverlay = overlay;
            _closeButton = closeButton;

            return overlay;
        }

        public bool CloseOverlay(UiOverlayCloseReason reason = UiOverlayCloseReason.Programmatic)
        {
            if (_activeOverlay == null)
            {
                return false;
            }

            UiOverlay overlay = _activeOverlay;
            if (IsUserCloseReason(reason) && !overlay.AllowUserClose)
            {
                return false;
            }

            overlay.AttachCloseHandler(null);
            if (_allowUserCloseChangedHandler != null)
            {
                overlay.AllowUserCloseChanged -= _allowUserCloseChangedHandler;
                _allowUserCloseChangedHandler = null;
            }
            TeardownOverlayVisuals();
            overlay.NotifyClosed(reason);
            return true;
        }

        private void TeardownOverlayVisuals()
        {
            if (_closeButton != null)
            {
                _unregisterSelectableButton(_closeButton);
                _closeButton.Dispose();
                _closeButton = null;
            }

            if (_overlayRoot != null)
            {
                _mainWindow.Overlay.Children.Remove(_overlayRoot);
                _overlayRoot = null;
            }
            else
            {
                _mainWindow.Overlay.Children.Clear();
            }

            bool showHud = !_shouldKeepHudHidden();
            _mainWindow.ScreenUi.Visibility = showHud ? Visibility.Visible : Visibility.Collapsed;
            _mainWindow.ScreenUi.IsHitTestVisible = showHud;
            _activeOverlay = null;
        }

        private static bool IsUserCloseReason(UiOverlayCloseReason reason)
        {
            return reason == UiOverlayCloseReason.EscapeKey
                || reason == UiOverlayCloseReason.CloseButton;
        }

        private static Brush CreateOverlayBackdropBrush(bool usesLightBackgrounds)
        {
            SolidColorBrush brush = usesLightBackgrounds
                ? new SolidColorBrush(Color.FromArgb(168, 255, 255, 255))
                : new SolidColorBrush(Color.FromArgb(168, 0, 0, 0));
            brush.Freeze();
            return brush;
        }

        private static Brush[] CreateCloseButtonBrushes(bool usesLightBackgrounds)
        {
            Brush[] brushes = usesLightBackgrounds
                ?
                [
                    new SolidColorBrush(Color.FromArgb(48, 0, 0, 0)),
                    new SolidColorBrush(Color.FromArgb(0, 0, 0, 0)),
                    new SolidColorBrush(Color.FromArgb(32, 0, 0, 0))
                ]
                :
                [
                    new SolidColorBrush(Color.FromArgb(70, 255, 255, 255)),
                    new SolidColorBrush(Color.FromArgb(0, 255, 255, 255)),
                    new SolidColorBrush(Color.FromArgb(38, 255, 255, 255))
                ];

            foreach (Brush brush in brushes)
            {
                brush.Freeze();
            }

            return brushes;
        }
    }
}
