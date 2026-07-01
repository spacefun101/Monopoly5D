using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Monopoly5D
{
    internal sealed class CardDisplayOverlaySurface : IDisposable
    {
        private readonly GameVisuals _owner;
        private readonly List<GameButton> _buttons = [];
        private readonly Func<UiOverlayCloseReason, bool> _closeRequested;
        private GameButton? _defaultButton;
        private bool _disposed;

        internal CardDisplayOverlaySurface(
            GameVisuals owner,
            UiOverlay overlay,
            Border cardBorder,
            Grid cardLayout,
            Canvas contentCanvas,
            StackPanel buttonHost,
            Func<UiOverlayCloseReason, bool>? closeRequested = null)
        {
            _owner = owner;
            Overlay = overlay;
            CardBorder = cardBorder;
            CardLayout = cardLayout;
            ContentCanvas = contentCanvas;
            ButtonHost = buttonHost;
            _closeRequested = closeRequested ?? overlay.Close;
        }

        public UiOverlay Overlay { get; }
        public Border CardBorder { get; }
        public Grid CardLayout { get; }
        public Canvas ContentCanvas { get; }
        public StackPanel ButtonHost { get; }
        public IReadOnlyList<GameButton> Buttons => _buttons;

        public bool Close(UiOverlayCloseReason reason = UiOverlayCloseReason.Programmatic)
        {
            return !_disposed && _closeRequested(reason);
        }

        public void AddButton(GameButton button, double horizontalMargin = CardOverlayLayout.DefaultButtonHorizontalMargin)
        {
            if (_disposed)
            {
                return;
            }

            FrameworkElement visual = button.Visual;
            visual.Margin = new Thickness(horizontalMargin, 0.0, horizontalMargin, 0.0);
            ButtonHost.Children.Add(visual);
            _owner.RegisterUiSelectableButton(button);
            _buttons.Add(button);

            _defaultButton ??= button;
            if (_buttons.Count == 1)
            {
                SelectDefaultButton();
            }
        }

        public void SetDefaultButton(GameButton? button)
        {
            if (_disposed)
            {
                return;
            }

            _defaultButton = button;
        }

        public bool SelectDefaultButton()
        {
            if (_disposed)
            {
                return false;
            }

            if (_buttons.Count == 0)
            {
                return _owner.TrySelectActiveUiOverlayCloseButton();
            }

            GameButton? targetButton = _defaultButton;
            if (targetButton == null || !_buttons.Contains(targetButton))
            {
                targetButton = GetFirstInteractiveButton() ?? _buttons[0];
            }
            else if (targetButton.IsDeactivated)
            {
                targetButton = GetFirstInteractiveButton() ?? targetButton;
            }

            _owner.SetSelectedButton(targetButton);
            return targetButton != null;
        }

        public bool TryHandleSelectionKey(Key key)
        {
            if (_disposed)
            {
                return false;
            }

            int direction = key switch
            {
                Key.A or Key.W => -1,
                Key.D or Key.S => 1,
                _ => 0
            };
            if (direction == 0 || _buttons.Count == 0)
            {
                return false;
            }

            int startIndex = _buttons.IndexOf(_owner.SelectedButton!);
            if (startIndex < 0)
            {
                return SelectDefaultButton();
            }

            int nextIndex = startIndex;
            for (int i = 0; i < _buttons.Count; ++i)
            {
                nextIndex = (nextIndex + direction + _buttons.Count) % _buttons.Count;
                GameButton candidate = _buttons[nextIndex];
                if (!candidate.IsDeactivated)
                {
                    _owner.SetSelectedButton(candidate);
                    return true;
                }
            }

            return SelectDefaultButton();
        }

        private GameButton? GetFirstInteractiveButton()
        {
            foreach (GameButton button in _buttons)
            {
                if (!button.IsDeactivated)
                {
                    return button;
                }
            }

            return null;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            foreach (GameButton button in _buttons)
            {
                _owner.UnregisterSelectableButton(button);
                button.Dispose();
            }

            _buttons.Clear();
            ButtonHost.Children.Clear();
            ContentCanvas.Children.Clear();
        }
    }

    internal sealed partial class GameVisuals
    {
        private CardDisplayOverlaySurface? _activeCardDisplayOverlaySurface;

        public CardDisplayOverlaySurface ShowCardDisplayOverlay(
            Action<UiOverlayCloseReason>? onClose = null,
            bool allowUserClose = true,
            bool reserveButtonArea = true)
        {
            UiOverlay? overlay = null;
            Grid? layoutRoot = null;
            CardDisplayOverlaySurface? surface = null;
            SizeChangedEventHandler? overlaySizeChangedHandler = null;

            overlay = ShowUiOverlay(reason =>
            {
                if (overlay != null && overlaySizeChangedHandler != null)
                {
                    overlay.SizeChanged -= overlaySizeChangedHandler;
                    overlaySizeChangedHandler = null;
                }

                if (ReferenceEquals(_activeCardDisplayOverlaySurface, surface))
                {
                    _activeCardDisplayOverlaySurface = null;
                }

                surface?.Dispose();

                if (layoutRoot != null && overlay != null)
                {
                    overlay.Children.Remove(layoutRoot);
                    layoutRoot = null;
                }

                onClose?.Invoke(reason);
            }, allowUserClose);

            surface = AddCardDisplaySurface(overlay, overlay, out layoutRoot, reserveButtonArea);
            _activeCardDisplayOverlaySurface = surface;
            surface.SelectDefaultButton();

            void UpdateLayoutRootSize()
            {
                if (overlay == null || layoutRoot == null)
                {
                    return;
                }

                layoutRoot.Width = Math.Max(0.0, overlay.ActualWidth);
                layoutRoot.Height = Math.Max(0.0, overlay.ActualHeight);

                double scale = GetFitAwareOverlayUIScale(
                    overlay,
                    CardOverlayLayout.CardWidth + 80.0,
                    CardOverlayLayout.CardHeight + 80.0);
                surface.CardBorder.LayoutTransform = new ScaleTransform(scale, scale);
            }

            overlaySizeChangedHandler = (_, _) => UpdateLayoutRootSize();
            overlay.SizeChanged += overlaySizeChangedHandler;
            UpdateLayoutRootSize();
            return surface;
        }

        internal CardDisplayOverlaySurface ShowCardDisplayOverlayInExistingOverlay(
            UiOverlay overlay,
            Action<UiOverlayCloseReason>? onClose = null,
            bool allowUserClose = true,
            bool reserveButtonArea = true)
        {
            Grid? layoutRoot = null;
            CardDisplayOverlaySurface? surface = null;
            SizeChangedEventHandler? overlaySizeChangedHandler = null;
            MouseButtonEventHandler? backdropMouseDownHandler = null;
            MouseButtonEventHandler? cardMouseDownHandler = null;
            bool closed = false;

            bool CloseSurface(UiOverlayCloseReason reason)
            {
                if (closed)
                {
                    return false;
                }

                closed = true;

                if (overlaySizeChangedHandler != null)
                {
                    overlay.SizeChanged -= overlaySizeChangedHandler;
                    overlaySizeChangedHandler = null;
                }

                if (layoutRoot != null && backdropMouseDownHandler != null)
                {
                    layoutRoot.MouseDown -= backdropMouseDownHandler;
                    backdropMouseDownHandler = null;
                }

                if (surface != null && cardMouseDownHandler != null)
                {
                    surface.CardBorder.MouseDown -= cardMouseDownHandler;
                    cardMouseDownHandler = null;
                }

                if (ReferenceEquals(_activeCardDisplayOverlaySurface, surface))
                {
                    _activeCardDisplayOverlaySurface = null;
                }

                surface?.Dispose();

                if (layoutRoot != null)
                {
                    overlay.Children.Remove(layoutRoot);
                    layoutRoot = null;
                }

                onClose?.Invoke(reason);
                return true;
            }

            surface = AddCardDisplaySurface(overlay, overlay, out layoutRoot, reserveButtonArea, CloseSurface);
            _activeCardDisplayOverlaySurface = surface;
            Panel.SetZIndex(layoutRoot, 500);

            if (allowUserClose)
            {
                backdropMouseDownHandler = (_, e) =>
                {
                    if (surface?.Close(UiOverlayCloseReason.Programmatic) == true)
                    {
                        e.Handled = true;
                    }
                };
                cardMouseDownHandler = (_, e) => e.Handled = true;
                layoutRoot.MouseDown += backdropMouseDownHandler;
                surface.CardBorder.MouseDown += cardMouseDownHandler;
            }

            void UpdateLayoutRootSize()
            {
                if (layoutRoot == null)
                {
                    return;
                }

                layoutRoot.Width = Math.Max(0.0, overlay.ActualWidth);
                layoutRoot.Height = Math.Max(0.0, overlay.ActualHeight);
                double scale = GetFitAwareOverlayUIScale(
                    overlay,
                    CardOverlayLayout.CardWidth + 80.0,
                    CardOverlayLayout.CardHeight + 80.0);
                surface.CardBorder.LayoutTransform = new ScaleTransform(scale, scale);
            }

            overlaySizeChangedHandler = (_, _) => UpdateLayoutRootSize();
            overlay.SizeChanged += overlaySizeChangedHandler;
            UpdateLayoutRootSize();
            return surface;
        }

        private CardDisplayOverlaySurface AddCardDisplaySurface(
            UiOverlay overlay,
            Panel host,
            out Grid layoutRoot,
            bool reserveButtonArea,
            Func<UiOverlayCloseReason, bool>? closeRequested = null)
        {
            Grid root = new()
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch,
                Background = Brushes.Transparent
            };

            Border cardBorder = new()
            {
                Width = CardOverlayLayout.CardWidth,
                Height = CardOverlayLayout.CardHeight,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Background = CardWhite[1],
                BorderBrush = BorderBlack,
                BorderThickness = new Thickness(CardOverlayLayout.CardBorderThickness),
                CornerRadius = new CornerRadius(CardOverlayLayout.CardCornerRadius),
                LayoutTransform = new ScaleTransform(CurrentUIScale, CurrentUIScale),
                SnapsToDevicePixels = true
            };

            Grid cardLayout = new()
            {
                Margin = new Thickness(
                    CardOverlayLayout.CardHorizontalPadding,
                    CardOverlayLayout.CardTopPadding,
                    CardOverlayLayout.CardHorizontalPadding,
                    CardOverlayLayout.CardBottomPadding)
            };
            cardLayout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1.0, GridUnitType.Star) });
            cardLayout.RowDefinitions.Add(new RowDefinition
            {
                Height = new GridLength(reserveButtonArea ? CardOverlayLayout.ButtonAreaHeight : 0.0, GridUnitType.Pixel)
            });

            Canvas contentCanvas = new()
            {
                Background = Brushes.Transparent,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch,
                ClipToBounds = false
            };
            Grid.SetRow(contentCanvas, 0);

            StackPanel buttonHost = new()
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0.0, 0.0, 0.0, CardOverlayLayout.ButtonAreaBottomMargin),
                MaxWidth = CardOverlayLayout.ButtonAreaMaxWidth,
                Visibility = reserveButtonArea ? Visibility.Visible : Visibility.Collapsed
            };
            Grid.SetRow(buttonHost, 1);

            cardLayout.Children.Add(contentCanvas);
            cardLayout.Children.Add(buttonHost);
            cardBorder.Child = cardLayout;
            root.Children.Add(cardBorder);
            host.Children.Add(root);

            layoutRoot = root;
            return new CardDisplayOverlaySurface(this, overlay, cardBorder, cardLayout, contentCanvas, buttonHost, closeRequested);
        }

        public bool TryHandleActiveCardDisplaySelectionKey(Key key, ModifierKeys modifiers)
        {
            return _activeCardDisplayOverlaySurface?.TryHandleSelectionKey(key) == true
                || _activeTravelCarryOverlayPresenter?.TryHandleSelectionKey(key) == true
                || _activeTradeProposalSetupKeyboard?.TryHandleSelectionKey(key, modifiers) == true
                || _activeDiceRollOverlayPresenter?.TryHandleSelectionKey(key, modifiers) == true
                || TryHandleActiveGameOverOverlaySelectionKey(key)
                || TryHandleActiveSettingsOverlaySelectionKey(key)
                || TryHandleActiveCardChoiceSelectionKey(key, modifiers);
        }
    }
}
