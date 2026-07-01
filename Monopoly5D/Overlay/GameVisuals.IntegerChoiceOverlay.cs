using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Monopoly5D
{
    internal sealed partial class GameVisuals
    {
        private const double IntegerChoicePanelWidth = 560.0;
        private const double IntegerChoicePanelPadding = 34.0;
        private const double IntegerChoiceTitleFontSize = 34.0;
        private const double IntegerChoiceRangeFontSize = 18.0;
        private const double IntegerChoiceBoxWidth = 260.0;
        private const double IntegerChoiceBoxHeight = 74.0;
        private const double IntegerChoiceBoxFontSize = 34.0;
        private const double IntegerChoiceButtonWidth = 240.0;
        private const double IntegerChoiceButtonHeight = 68.0;
        private const double IntegerChoiceButtonFontSize = 25.0;

        public void ShowIntegerChoiceOverlay(
            string title,
            int min,
            int max,
            Action<int> onSelected,
            bool allowUserClose = true,
            string? detailText = null,
            Func<int, bool>? canConfirm = null)
        {
            min = Math.Max(0, min);
            max = Math.Max(min, max);

            UiOverlay? overlay = null;
            Grid? root = null;
            GameButton? confirmButton = null;
            SizeChangedEventHandler? sizeChangedHandler = null;

            overlay = ShowUiOverlay(reason =>
            {
                if (overlay != null && sizeChangedHandler != null)
                {
                    overlay.SizeChanged -= sizeChangedHandler;
                    sizeChangedHandler = null;
                }

                if (confirmButton != null)
                {
                    UnregisterSelectableButton(confirmButton);
                    confirmButton.Dispose();
                    confirmButton = null;
                }

                if (overlay != null && root != null)
                {
                    overlay.Children.Remove(root);
                    root = null;
                }
            }, allowUserClose);

            root = new Grid
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch,
                Background = Brushes.Transparent
            };

            Border panel = new()
            {
                Width = IntegerChoicePanelWidth,
                Background = InformationPanelBackground,
                BorderBrush = LogoWhite[2],
                BorderThickness = new Thickness(4.0),
                CornerRadius = new CornerRadius(28.0),
                Padding = new Thickness(IntegerChoicePanelPadding),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                LayoutTransform = new ScaleTransform(CurrentUIScale, CurrentUIScale)
            };

            StackPanel layout = new()
            {
                Orientation = Orientation.Vertical,
                HorizontalAlignment = HorizontalAlignment.Center
            };

            layout.Children.Add(new TextBlock
            {
                Text = title,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = IntegerChoiceTitleFontSize,
                FontWeight = FontWeights.Bold,
                Foreground = LogoWhite[2],
                TextAlignment = TextAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Margin = new Thickness(0.0, 0.0, 0.0, 12.0),
                IsHitTestVisible = false
            });

            layout.Children.Add(new TextBlock
            {
                Text = string.IsNullOrWhiteSpace(detailText) ? $"Enter {min} to {max}" : detailText,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = IntegerChoiceRangeFontSize,
                Foreground = LogoWhite[1],
                TextAlignment = TextAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Margin = new Thickness(0.0, 0.0, 0.0, 18.0),
                IsHitTestVisible = false
            });

            TextBox input = CreateIntegerChoiceTextBox(min.ToString());
            layout.Children.Add(input);

            confirmButton = CreateOverlayActionButton(
                "Confirm",
                TradeGreen,
                IntegerChoiceButtonWidth,
                IntegerChoiceButtonHeight,
                IntegerChoiceButtonFontSize);
            confirmButton.Visual.Margin = new Thickness(0.0, 24.0, 0.0, 0.0);
            confirmButton.Clicked += _ => ConfirmIntegerChoice(overlay, input, min, max, onSelected, canConfirm);
            RegisterUiSelectableButton(confirmButton);
            SetSelectedButton(confirmButton);
            layout.Children.Add(confirmButton.Visual);

            input.KeyDown += (_, e) =>
            {
                if (e.Key is Key.Enter or Key.Return)
                {
                    e.Handled = true;
                    ConfirmIntegerChoice(overlay, input, min, max, onSelected, canConfirm);
                }
            };
            input.TextChanged += (_, _) =>
            {
                if (confirmButton != null)
                {
                    UpdateIntegerChoiceConfirmButton(confirmButton, input, min, max, canConfirm);
                }
            };

            panel.Child = layout;
            root.Children.Add(panel);
            overlay.Children.Add(root);

            void UpdateRootSize()
            {
                if (overlay == null || root == null)
                {
                    return;
                }

                root.Width = Math.Max(0.0, overlay.ActualWidth);
                root.Height = Math.Max(0.0, overlay.ActualHeight);

                double scale = GetFitAwareOverlayUIScale(
                    overlay,
                    IntegerChoicePanelWidth + 80.0,
                    360.0);
                panel.LayoutTransform = new ScaleTransform(scale, scale);
            }

            sizeChangedHandler = (_, _) => UpdateRootSize();
            overlay.SizeChanged += sizeChangedHandler;
            UpdateRootSize();
            UpdateIntegerChoiceConfirmButton(confirmButton, input, min, max, canConfirm);
            input.Focus();
            input.SelectAll();
        }

        private TextBox CreateIntegerChoiceTextBox(string initialText)
        {
            TextBox textBox = new()
            {
                Width = IntegerChoiceBoxWidth,
                Height = IntegerChoiceBoxHeight,
                Text = initialText,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = IntegerChoiceBoxFontSize,
                FontWeight = FontWeights.SemiBold,
                Foreground = BorderBlack,
                Background = CardWhite[2],
                BorderBrush = BorderBlack,
                BorderThickness = new Thickness(3.0),
                TextAlignment = TextAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center,
                MaxLength = 6,
                HorizontalAlignment = HorizontalAlignment.Center
            };

            bool isUpdating = false;
            textBox.PreviewTextInput += (_, e) => e.Handled = !e.Text.All(char.IsDigit);
            DataObject.AddPastingHandler(textBox, (_, e) =>
            {
                string? pastedText = e.DataObject.GetData(DataFormats.Text) as string;
                if (string.IsNullOrEmpty(pastedText) || !pastedText.All(char.IsDigit))
                {
                    e.CancelCommand();
                }
            });
            textBox.TextChanged += (_, _) =>
            {
                if (isUpdating)
                {
                    return;
                }

                string sanitized = new(textBox.Text.Where(char.IsDigit).ToArray());
                if (sanitized == textBox.Text)
                {
                    return;
                }

                isUpdating = true;
                textBox.Text = sanitized;
                textBox.CaretIndex = textBox.Text.Length;
                isUpdating = false;
            };

            return textBox;
        }

        private static void ConfirmIntegerChoice(
            UiOverlay? overlay,
            TextBox input,
            int min,
            int max,
            Action<int> onSelected,
            Func<int, bool>? canConfirm)
        {
            int value = ReadIntegerChoiceValue(input, min, max);
            if (canConfirm != null && !canConfirm(value))
            {
                return;
            }

            if (overlay?.Close(UiOverlayCloseReason.Programmatic) == true)
            {
                onSelected(value);
            }
        }

        private static void UpdateIntegerChoiceConfirmButton(
            GameButton confirmButton,
            TextBox input,
            int min,
            int max,
            Func<int, bool>? canConfirm)
        {
            int value = ReadIntegerChoiceValue(input, min, max);
            confirmButton.IsDeactivated = canConfirm != null && !canConfirm(value);
        }

        private static int ReadIntegerChoiceValue(TextBox input, int min, int max)
        {
            int value = int.TryParse(input.Text, out int parsed) ? parsed : min;
            return Math.Clamp(value, min, max);
        }
    }
}
