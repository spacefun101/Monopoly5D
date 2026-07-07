using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using static Monopoly5D.AutorollOverlayLayout;

namespace Monopoly5D
{
    internal sealed partial class GameVisuals
    {
        public UiOverlay ShowAutorollConfirmOverlay(Action onConfirmed, Action<UiOverlayCloseReason>? onClose = null)
        {
            static Brush CreateWarningBrush()
            {
                SolidColorBrush brush = new(Color.FromRgb(220, 44, 44));
                brush.Freeze();
                return brush;
            }

            static Brush[] CreateButtonBrushes(Brush[] fills)
            {
                Brush[] brushes = new Brush[fills.Length];
                for (int i = 0; i < fills.Length; ++i)
                {
                    brushes[i] = fills[i];
                }

                return brushes;
            }

            Brush warningBrush = CreateWarningBrush();
            Brush[] buttonBrushes = CreateButtonBrushes(AutorollOrange);
            UiOverlay? overlay = null;
            Grid? root = null;
            GameButton? confirmButton = null;
            SizeChangedEventHandler? overlaySizeChangedHandler = null;

            overlay = ShowUiOverlay(reason =>
            {
                if (overlay != null && overlaySizeChangedHandler != null)
                {
                    overlay.SizeChanged -= overlaySizeChangedHandler;
                    overlaySizeChangedHandler = null;
                }

                if (confirmButton != null)
                {
                    UnregisterSelectableButton(confirmButton);
                    confirmButton.Dispose();
                    confirmButton = null;
                }

                if (root != null && overlay != null)
                {
                    overlay.Children.Remove(root);
                    root = null;
                }

                onClose?.Invoke(reason);
            }, allowUserClose: true);

            Grid layoutRoot = new()
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch,
                Background = Brushes.Transparent
            };

            StackPanel content = new()
            {
                Orientation = Orientation.Vertical,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                MaxWidth = DescriptionMaxWidth,
                Margin = new Thickness(OuterMargin),
                LayoutTransform = new ScaleTransform(CurrentUIScale, CurrentUIScale)
            };

            TextBlock warningText = new()
            {
                Text = "WARNING",
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = WarningFontSize,
                FontWeight = FontWeights.Bold,
                Foreground = warningBrush,
                HorizontalAlignment = HorizontalAlignment.Center,
                TextAlignment = TextAlignment.Center
            };

            TextBlock descriptionText = new()
            {
                Text = $"Autoroll will roll each token that can currently roll without opening the normal roll screen. Press {GetConfiguredKeyName(GameKeyBindingAction.Autoroll)} to pause, and {GetConfiguredKeyName(GameKeyBindingAction.FastModifier)}+{GetConfiguredKeyName(GameKeyBindingAction.Autoroll)} or a manual token roll to cancel.",
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = DescriptionFontSize,
                FontWeight = FontWeights.SemiBold,
                Foreground = LogoWhite[2],
                HorizontalAlignment = HorizontalAlignment.Center,
                TextAlignment = TextAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
                MaxWidth = DescriptionMaxWidth,
                Margin = new Thickness(0.0, PanelSpacing, 0.0, 0.0)
            };

            Rectangle buttonShape = new()
            {
                Width = ButtonWidth,
                Height = ButtonHeight,
                RadiusX = ButtonCornerRadius,
                RadiusY = ButtonCornerRadius,
                Stroke = BorderBlack,
                StrokeThickness = ButtonBorderThickness,
                SnapsToDevicePixels = true
            };

            TextBlock buttonLabel = new()
            {
                Text = "AUTOROLL",
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = ButtonFontSize,
                FontWeight = FontWeights.Bold,
                Foreground = LogoWhite[2]
            };
            GameVisualDrawingHelpers.CenterText(buttonLabel, ButtonWidth, ButtonHeight);

            confirmButton = new GameButton(buttonShape, buttonBrushes, [buttonLabel]);
            confirmButton.Clicked += _ =>
            {
                if (overlay?.Close(UiOverlayCloseReason.Programmatic) == true)
                {
                    onConfirmed();
                }
            };
            RegisterUiSelectableButton(confirmButton);

            FrameworkElement buttonVisual = confirmButton.Visual;
            buttonVisual.HorizontalAlignment = HorizontalAlignment.Center;
            buttonVisual.VerticalAlignment = VerticalAlignment.Center;
            buttonVisual.Margin = new Thickness(0.0, PanelSpacing * 2.0, 0.0, 0.0);

            content.Children.Add(warningText);
            content.Children.Add(descriptionText);
            content.Children.Add(buttonVisual);

            layoutRoot.Children.Add(content);
            overlay.Children.Add(layoutRoot);
            root = layoutRoot;

            void UpdateLayoutRootSize()
            {
                if (overlay == null || root == null)
                {
                    return;
                }

                root.Width = Math.Max(0.0, overlay.ActualWidth);
                root.Height = Math.Max(0.0, overlay.ActualHeight);

                double designWidth = DescriptionMaxWidth + 2.0 * OuterMargin;
                double designHeight = WarningFontSize
                    + DescriptionFontSize * 4.0
                    + ButtonHeight
                    + PanelSpacing * 4.0
                    + 2.0 * OuterMargin;
                double scale = GetFitAwareOverlayUIScale(overlay, designWidth, designHeight);
                content.LayoutTransform = new ScaleTransform(scale, scale);
            }

            overlaySizeChangedHandler = (_, _) => UpdateLayoutRootSize();
            overlay.SizeChanged += overlaySizeChangedHandler;
            UpdateLayoutRootSize();

            SetSelectedButton(confirmButton);
            return overlay;
        }
    }
}
