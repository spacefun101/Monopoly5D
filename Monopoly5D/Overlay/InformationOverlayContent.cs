using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Monopoly5D
{
    internal sealed class InformationOverlaySpec
    {
        public InformationOverlaySpec(string? title = null, IEnumerable<InformationOverlayItem>? items = null)
        {
            Title = title ?? string.Empty;
            if (items != null)
            {
                Items.AddRange(items);
            }
        }

        public string Title { get; set; }
        public List<InformationOverlayItem> Items { get; } = [];
        public Brush? PanelBackground { get; set; }
        public double? PanelWidth { get; set; }
        public double? PanelHeight { get; set; }
        public double? PanelWidthRatio { get; set; }
        public double? PanelHeightRatio { get; set; }
        public bool UseLinearButtonNavigation { get; set; }

        public InformationOverlaySpec Add(InformationOverlayItem item)
        {
            Items.Add(item);
            return this;
        }
    }

    internal abstract class InformationOverlayItem
    {
        public Thickness? Margin { get; set; }
    }

    internal sealed class InformationTextOverlayItem : InformationOverlayItem
    {
        public InformationTextOverlayItem(string text)
        {
            Text = text ?? string.Empty;
        }

        public string Text { get; set; }
        public double? FontSize { get; set; }
        public double? LineHeight { get; set; }
        public FontWeight FontWeight { get; set; } = FontWeights.Normal;
        public TextAlignment TextAlignment { get; set; } = TextAlignment.Left;
        public Brush? Foreground { get; set; }
        public Brush? Background { get; set; }
        public Brush? BorderBrush { get; set; }
        public double BorderThickness { get; set; }
        public double CornerRadius { get; set; } = InformationOverlayLayout.TextBoxCornerRadius;
        public Thickness? Padding { get; set; }
    }

    internal sealed class InformationFigureOverlayItem : InformationOverlayItem
    {
        public InformationFigureOverlayItem(Func<FrameworkElement> createVisual)
        {
            CreateVisual = createVisual ?? throw new ArgumentNullException(nameof(createVisual));
        }

        public Func<FrameworkElement> CreateVisual { get; }
        public double? Width { get; set; }
        public double? Height { get; set; }
        public Brush? Background { get; set; }
        public Brush? BorderBrush { get; set; }
        public double BorderThickness { get; set; } = InformationOverlayLayout.FigureBorderThickness;
        public double CornerRadius { get; set; } = InformationOverlayLayout.FigureCornerRadius;
        public Thickness? Padding { get; set; }
        public HorizontalAlignment HorizontalAlignment { get; set; } = HorizontalAlignment.Center;
        public VerticalAlignment VerticalAlignment { get; set; } = VerticalAlignment.Center;

        public static InformationFigureOverlayItem FromBrush(Brush fill, double width, double height)
        {
            return new InformationFigureOverlayItem(() => new Rectangle
            {
                Fill = fill,
                Width = width,
                Height = height,
                IsHitTestVisible = false
            })
            {
                Width = width,
                Height = height
            };
        }
    }

    internal sealed class InformationVisualOverlayItem : InformationOverlayItem
    {
        public InformationVisualOverlayItem(Func<FrameworkElement> createVisual)
        {
            CreateVisual = createVisual ?? throw new ArgumentNullException(nameof(createVisual));
        }

        public Func<FrameworkElement> CreateVisual { get; }
        public HorizontalAlignment HorizontalAlignment { get; set; } = HorizontalAlignment.Stretch;
        public VerticalAlignment VerticalAlignment { get; set; } = VerticalAlignment.Top;
    }

    internal sealed class InformationRowOverlayItem : InformationOverlayItem
    {
        public InformationRowOverlayItem(IEnumerable<InformationOverlayItem> items)
        {
            foreach (InformationOverlayItem item in items)
            {
                Cells.Add(new InformationOverlayRowCell(item));
            }
        }

        public InformationRowOverlayItem(IEnumerable<InformationOverlayRowCell> cells)
        {
            Cells.AddRange(cells);
        }

        public List<InformationOverlayRowCell> Cells { get; } = [];
        public double ColumnSpacing { get; set; } = InformationOverlayLayout.RowColumnSpacing;
    }

    internal sealed class InformationOverlayRowCell
    {
        public InformationOverlayRowCell(InformationOverlayItem item, double widthWeight = 1.0)
        {
            Item = item;
            WidthWeight = Math.Max(0.01, widthWeight);
        }

        public InformationOverlayItem Item { get; }
        public double WidthWeight { get; }
    }

    internal sealed class InformationSectionOverlayItem : InformationOverlayItem
    {
        public InformationSectionOverlayItem(string title, IEnumerable<InformationOverlayItem>? items = null)
        {
            Title = title ?? string.Empty;
            if (items != null)
            {
                Items.AddRange(items);
            }
        }

        public string Title { get; set; }
        public List<InformationOverlayItem> Items { get; } = [];
        public bool IsExpandedByDefault { get; set; } = true;
        public Brush? BorderBrush { get; set; }
        public Brush? HeaderBackground { get; set; }
        public Brush? Foreground { get; set; }
        public double? HeaderFontSize { get; set; }
        public FontStyle HeaderFontStyle { get; set; } = FontStyles.Normal;
        public FontWeight HeaderFontWeight { get; set; } = FontWeights.SemiBold;
        public string? TrailingText { get; set; }
        public Brush? TrailingForeground { get; set; }
        public double? TrailingFontSize { get; set; }
        public bool HasInvalidWarning { get; set; }
        public bool HasChangedWarning { get; set; }
        public bool MirrorTrailingText { get; set; }
        public Action? TrailingClick { get; set; }
        public Action<bool>? ExpansionChanged { get; set; }

        public InformationSectionOverlayItem Add(InformationOverlayItem item)
        {
            Items.Add(item);
            return this;
        }
    }

    internal sealed class InformationSpacerOverlayItem : InformationOverlayItem
    {
        public InformationSpacerOverlayItem(double height = InformationOverlayLayout.SpacerHeight)
        {
            Height = Math.Max(0.0, height);
        }

        public double Height { get; }
    }
}
