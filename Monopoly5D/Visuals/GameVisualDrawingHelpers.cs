using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Collections.Generic;

namespace Monopoly5D
{
    internal static class GameVisualDrawingHelpers
    {
        public static double GetPixelsPerDip(Visual? visual)
        {
            if (visual != null)
            {
                return VisualTreeHelper.GetDpi(visual).PixelsPerDip;
            }

            if (Application.Current?.MainWindow != null)
            {
                return VisualTreeHelper.GetDpi(Application.Current.MainWindow).PixelsPerDip;
            }

            return 1.0;
        }

        public static void SetRotation(FrameworkElement shape, int amount)
        {
            shape.RenderTransformOrigin = new Point(0.5, 0.5);
            shape.RenderTransform = new RotateTransform(90 * amount);
        }

        public static void CenterText(FrameworkElement text, double containerWidth, double containerHeight)
        {
            text.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Size size = text.DesiredSize;

            Canvas.SetLeft(text, (containerWidth - size.Width) / 2);
            Canvas.SetTop(text, (containerHeight - size.Height) / 2);
        }

        public static void FitTextToBox(
            TextBlock textBlock,
            string text,
            double containerWidth,
            double containerHeight,
            double maxFontSize,
            double minFontSize,
            double horizontalPadding = 0.0,
            double verticalPadding = 0.0)
        {
            double availableWidth = System.Math.Max(0.0, containerWidth - 2.0 * horizontalPadding);
            double availableHeight = System.Math.Max(0.0, containerHeight - 2.0 * verticalPadding);

            textBlock.Width = availableWidth;
            textBlock.TextWrapping = TextWrapping.Wrap;
            textBlock.TextAlignment = TextAlignment.Center;

            string bestText = text;
            double bestFontSize = minFontSize;
            double bestHeight = 0.0;
            bool foundFit = false;

            foreach (string candidate in BuildWrappedTextCandidates(text))
            {
                for (double fontSize = maxFontSize; fontSize >= minFontSize; fontSize -= 1.0)
                {
                    Size measuredSize = MeasureText(textBlock, candidate, fontSize, availableWidth);
                    if (measuredSize.Height <= availableHeight + 0.1)
                    {
                        bestText = candidate;
                        bestFontSize = fontSize;
                        bestHeight = measuredSize.Height;
                        foundFit = true;
                        break;
                    }
                }

                if (foundFit)
                {
                    break;
                }
            }

            if (!foundFit)
            {
                bestHeight = MeasureText(textBlock, bestText, bestFontSize, availableWidth).Height;
            }

            textBlock.Text = bestText;
            textBlock.FontSize = bestFontSize;
            textBlock.Width = availableWidth;
            textBlock.TextWrapping = TextWrapping.Wrap;
            textBlock.TextAlignment = TextAlignment.Center;
            textBlock.Measure(new Size(availableWidth, double.PositiveInfinity));

            double actualHeight = System.Math.Min(bestHeight, textBlock.DesiredSize.Height);
            Canvas.SetLeft(textBlock, horizontalPadding);
            Canvas.SetTop(textBlock, (containerHeight - actualHeight) / 2.0);
        }

        public static FormattedText BuildFormattedText(string text, Typeface typeface, double fontSize, Brush brush, double pixelsPerDip)
        {
            return new FormattedText(
                text,
                System.Globalization.CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight,
                typeface,
                fontSize,
                brush,
                pixelsPerDip);
        }

        public static void AddCenteredText(DrawingGroup group, string text, Typeface typeface,
            double fontSize, Brush brush, double containerWidth, double y, double pixelsPerDip)
        {
            FormattedText formatted = BuildFormattedText(text, typeface, fontSize, brush, pixelsPerDip);
            double x = (containerWidth - formatted.Width) / 2;
            Geometry geometry = formatted.BuildGeometry(new Point(x, y));

            GeometryDrawing drawing = new(brush, null, geometry);
            drawing.Freeze();
            group.Children.Add(drawing);
        }

        public static Geometry CreateCenteredGlyphGeometry(string glyph, Typeface typeface, double fontSize,
            Rect bounds, Brush measureBrush, double pixelsPerDip, double scaleX = 1.0, double scaleY = 1.0, double rotation = 0.0)
        {
            FormattedText formatted = BuildFormattedText(glyph, typeface, fontSize, measureBrush, pixelsPerDip);
            Geometry geometry = formatted.BuildGeometry(new Point(0, 0));
            Rect glyphBounds = geometry.Bounds;

            TransformGroup transform = new();
            transform.Children.Add(new TranslateTransform(
                -(glyphBounds.X + glyphBounds.Width / 2.0),
                -(glyphBounds.Y + glyphBounds.Height / 2.0)));
            transform.Children.Add(new ScaleTransform(scaleX, scaleY));
            if (rotation != 0.0)
            {
                transform.Children.Add(new RotateTransform(rotation));
            }
            transform.Children.Add(new TranslateTransform(
                bounds.X + bounds.Width / 2.0,
                bounds.Y + bounds.Height / 2.0));

            geometry.Transform = transform;
            geometry.Freeze();
            return geometry;
        }

        public static DrawingGroup CreateDieDrawing(int value, Rect bounds, Brush? faceBrush = null, Brush? borderBrush = null,
            Brush? pipBrush = null, double? cornerRadius = null, double? borderThickness = null)
        {
            if (value < 1 || value > 6)
            {
                throw new System.ArgumentOutOfRangeException(nameof(value), value, "Die value must be between 1 and 6.");
            }

            double size = System.Math.Min(bounds.Width, bounds.Height);
            double resolvedBorderThickness = borderThickness ?? System.Math.Max(1.0, size * 0.08);
            double resolvedCornerRadius = cornerRadius ?? System.Math.Max(2.0, size * 0.14);
            double pipRadius = System.Math.Min(
                System.Math.Max(0.0, bounds.Width - 2.0 * resolvedBorderThickness),
                System.Math.Max(0.0, bounds.Height - 2.0 * resolvedBorderThickness)) * 0.095;
            Brush resolvedFaceBrush = faceBrush ?? Brushes.White;
            Brush resolvedBorderBrush = borderBrush ?? Brushes.Black;
            Brush resolvedPipBrush = pipBrush ?? Brushes.Black;

            DrawingGroup group = new();

            RectangleGeometry border = new(bounds, resolvedCornerRadius, resolvedCornerRadius);
            Rect innerBounds = new(
                bounds.X + resolvedBorderThickness,
                bounds.Y + resolvedBorderThickness,
                System.Math.Max(0.0, bounds.Width - 2.0 * resolvedBorderThickness),
                System.Math.Max(0.0, bounds.Height - 2.0 * resolvedBorderThickness));
            RectangleGeometry face = new(
                innerBounds,
                System.Math.Max(0.0, resolvedCornerRadius - resolvedBorderThickness * 0.6),
                System.Math.Max(0.0, resolvedCornerRadius - resolvedBorderThickness * 0.6));

            group.Children.Add(new GeometryDrawing(resolvedBorderBrush, null, border));
            group.Children.Add(new GeometryDrawing(resolvedFaceBrush, null, face));

            foreach (Point pipCenter in GetDiePipCenters(value, innerBounds))
            {
                EllipseGeometry pip = new(pipCenter, pipRadius, pipRadius);
                group.Children.Add(new GeometryDrawing(resolvedPipBrush, null, pip));
            }

            group.Freeze();
            return group;
        }

        public static DrawingBrush CreateDieBrush(int value, double width, double height, Brush? faceBrush = null, Brush? borderBrush = null,
            Brush? pipBrush = null, double? cornerRadius = null, double? borderThickness = null)
        {
            DrawingBrush brush = new(CreateDieDrawing(
                value,
                new Rect(0, 0, width, height),
                faceBrush,
                borderBrush,
                pipBrush,
                cornerRadius,
                borderThickness))
            {
                Stretch = Stretch.Fill
            };
            brush.Freeze();
            return brush;
        }

        public static StreamGeometry CreateClosedGeometry(params Point[] points)
        {
            StreamGeometry geometry = new();
            using (StreamGeometryContext context = geometry.Open())
            {
                context.BeginFigure(points[0], true, true);
                for (int i = 1; i < points.Length; ++i)
                {
                    context.LineTo(points[i], true, true);
                }
            }

            geometry.Freeze();
            return geometry;
        }

        public static StreamGeometry CreateDiamondGeometry(Point center, double halfWidth, double halfHeight)
        {
            return CreateClosedGeometry(
                new Point(center.X, center.Y - halfHeight),
                new Point(center.X + halfWidth, center.Y),
                new Point(center.X, center.Y + halfHeight),
                new Point(center.X - halfWidth, center.Y));
        }

        private static Point[] GetDiePipCenters(int value, Rect bounds)
        {
            double left = bounds.X + bounds.Width * 0.28;
            double centerX = bounds.X + bounds.Width * 0.5;
            double right = bounds.X + bounds.Width * 0.72;
            double top = bounds.Y + bounds.Height * 0.28;
            double middle = bounds.Y + bounds.Height * 0.5;
            double bottom = bounds.Y + bounds.Height * 0.72;

            return value switch
            {
                1 => [new Point(centerX, middle)],
                2 => [new Point(left, top), new Point(right, bottom)],
                3 => [new Point(left, top), new Point(centerX, middle), new Point(right, bottom)],
                4 => [new Point(left, top), new Point(right, top), new Point(left, bottom), new Point(right, bottom)],
                5 => [new Point(left, top), new Point(right, top), new Point(centerX, middle), new Point(left, bottom), new Point(right, bottom)],
                6 => [new Point(left, top), new Point(right, top), new Point(left, middle), new Point(right, middle), new Point(left, bottom), new Point(right, bottom)],
                _ => throw new System.ArgumentOutOfRangeException(nameof(value), value, "Die value must be between 1 and 6.")
            };
        }

        private static Size MeasureText(TextBlock textBlock, string text, double fontSize, double width)
        {
            textBlock.Text = text;
            textBlock.FontSize = fontSize;
            textBlock.Width = width;
            textBlock.Measure(new Size(width, double.PositiveInfinity));
            return textBlock.DesiredSize;
        }

        private static IEnumerable<string> BuildWrappedTextCandidates(string text)
        {
            List<string> candidates = [text];
            string[] words = text.Split(' ', System.StringSplitOptions.RemoveEmptyEntries);
            if (words.Length < 2)
            {
                return candidates;
            }

            for (int split = 1; split < words.Length; ++split)
            {
                string candidate = string.Join(" ", words, 0, split)
                    + "\n"
                    + string.Join(" ", words, split, words.Length - split);
                AddIfMissing(candidates, candidate);
            }

            if (words.Length >= 3)
            {
                for (int firstSplit = 1; firstSplit < words.Length - 1; ++firstSplit)
                {
                    for (int secondSplit = firstSplit + 1; secondSplit < words.Length; ++secondSplit)
                    {
                        string candidate = string.Join(" ", words, 0, firstSplit)
                            + "\n"
                            + string.Join(" ", words, firstSplit, secondSplit - firstSplit)
                            + "\n"
                            + string.Join(" ", words, secondSplit, words.Length - secondSplit);
                        AddIfMissing(candidates, candidate);
                    }
                }
            }

            return candidates;
        }

        private static void AddIfMissing(List<string> candidates, string value)
        {
            foreach (string candidate in candidates)
            {
                if (candidate == value)
                {
                    return;
                }
            }

            candidates.Add(value);
        }
    }
}
