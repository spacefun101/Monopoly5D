using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using static Monopoly5D.InformationOverlayLayout;

namespace Monopoly5D
{
    internal enum InformationOverlayNavigationTargetKind
    {
        Section,
        Button
    }

    internal sealed class InformationOverlayNavigationTarget
    {
        private static readonly DependencyProperty SectionTargetProperty =
            DependencyProperty.RegisterAttached(
                "SectionTarget",
                typeof(InformationOverlayNavigationTarget),
                typeof(InformationOverlayNavigationTarget),
                new PropertyMetadata(null));

        private static readonly Brush SelectedSectionBackground = CreateSelectedSectionBackground();

        private InformationOverlayNavigationTarget(
            InformationOverlayNavigationTargetKind kind,
            FrameworkElement visual,
            int depth,
            GameButton? button = null,
            Border? sectionHeader = null,
            Brush? normalSectionBackground = null,
            Action? toggleSection = null)
        {
            Kind = kind;
            Visual = visual;
            Depth = depth;
            Button = button;
            SectionHeader = sectionHeader;
            NormalSectionBackground = normalSectionBackground;
            ToggleSection = toggleSection;
        }

        public InformationOverlayNavigationTargetKind Kind { get; }
        public FrameworkElement Visual { get; }
        public int Depth { get; }
        public GameButton? Button { get; }
        private Border? SectionHeader { get; }
        private Brush? NormalSectionBackground { get; }
        private Action? ToggleSection { get; }

        public bool IsInteractive => Kind == InformationOverlayNavigationTargetKind.Section
            || Button?.IsDeactivated == false;

        public static InformationOverlayNavigationTarget ForSection(
            Border sectionHeader,
            Brush normalSectionBackground,
            int depth,
            Action toggleSection)
        {
            InformationOverlayNavigationTarget target = new(
                InformationOverlayNavigationTargetKind.Section,
                sectionHeader,
                depth,
                sectionHeader: sectionHeader,
                normalSectionBackground: normalSectionBackground,
                toggleSection: toggleSection);
            sectionHeader.SetValue(SectionTargetProperty, target);
            return target;
        }

        public static InformationOverlayNavigationTarget ForButton(GameButton button)
        {
            return new InformationOverlayNavigationTarget(
                InformationOverlayNavigationTargetKind.Button,
                button.Visual,
                depth: 0,
                button: button);
        }

        public static bool TryGetSectionTarget(DependencyObject source, out InformationOverlayNavigationTarget? target)
        {
            target = source.GetValue(SectionTargetProperty) as InformationOverlayNavigationTarget;
            return target != null;
        }

        public bool Matches(InformationOverlayNavigationTarget other)
        {
            return Kind == other.Kind
                && (ReferenceEquals(Visual, other.Visual)
                    || (Button != null && ReferenceEquals(Button, other.Button)));
        }

        public void SetSectionSelected(bool isSelected)
        {
            if (SectionHeader == null)
            {
                return;
            }

            SectionHeader.Background = isSelected
                ? SelectedSectionBackground
                : NormalSectionBackground;
        }

        public void Toggle()
        {
            ToggleSection?.Invoke();
        }

        private static Brush CreateSelectedSectionBackground()
        {
            SolidColorBrush brush = new(Color.FromArgb(70, 255, 255, 255));
            brush.Freeze();
            return brush;
        }
    }

    internal sealed class InformationOverlaySurface : IDisposable
    {
        private readonly GameVisuals _owner;
        private readonly Action<InformationOverlaySpec> _rebuild;
        private readonly Func<UiOverlayCloseReason, bool> _close;
        private InformationOverlayNavigationTarget? _selectedNavigationTarget;
        private bool _disposed;

        internal InformationOverlaySurface(
            GameVisuals owner,
            UiOverlay overlay,
            Border panel,
            Grid scrollRoot,
            ScrollViewer scrollViewer,
            Border scrollThumb,
            StackPanel contentHost,
            InformationOverlaySpec spec,
            Action<InformationOverlaySpec> rebuild,
            Func<UiOverlayCloseReason, bool> close)
        {
            _owner = owner;
            Overlay = overlay;
            Panel = panel;
            ScrollRoot = scrollRoot;
            ScrollViewer = scrollViewer;
            ScrollThumb = scrollThumb;
            ContentHost = contentHost;
            Spec = spec;
            _rebuild = rebuild;
            _close = close;
        }

        public UiOverlay Overlay { get; }
        public InformationOverlaySpec Spec { get; private set; }
        internal Border Panel { get; }
        internal Grid ScrollRoot { get; }
        internal ScrollViewer ScrollViewer { get; }
        internal Border ScrollThumb { get; }
        internal StackPanel ContentHost { get; }

        public void Rebuild(InformationOverlaySpec spec)
        {
            if (_disposed)
            {
                return;
            }

            double previousVerticalOffset = ScrollViewer.VerticalOffset;
            ClearSelectedSection();
            _selectedNavigationTarget = null;
            _owner.SetSelectedButton(null);
            Spec = spec;
            _rebuild(spec);
            ScrollViewer.ScrollToVerticalOffset(previousVerticalOffset);
            ScrollViewer.Dispatcher.BeginInvoke(() =>
            {
                if (_disposed)
                {
                    return;
                }

                ScrollViewer.ScrollToVerticalOffset(Math.Min(previousVerticalOffset, ScrollViewer.ScrollableHeight));
            }, DispatcherPriority.Loaded);
        }

        public bool Close(UiOverlayCloseReason reason = UiOverlayCloseReason.Programmatic)
        {
            return !_disposed && _close(reason);
        }

        internal bool TryHandleKey(Key key, ModifierKeys modifiers, bool isRepeat)
        {
            if (_disposed)
            {
                return false;
            }

            bool shiftDown = modifiers.HasFlag(ModifierKeys.Shift);
            if (key is Key.Up or Key.Down)
            {
                double scrollAmount = shiftDown ? KeyboardFastScrollAmount : KeyboardScrollAmount;
                ScrollViewer.ScrollToVerticalOffset(ScrollViewer.VerticalOffset + (key == Key.Down ? scrollAmount : -scrollAmount));
                return true;
            }

            if (key is Key.W or Key.S)
            {
                if (!isRepeat)
                {
                    if (Spec.UseLinearButtonNavigation)
                    {
                        MoveAnySelection(key == Key.S ? 1 : -1, shiftDown ? KeyboardFastSelectionStep : 1);
                    }
                    else
                    {
                        MoveSectionSelection(key == Key.S ? 1 : -1, topLevelOnly: shiftDown);
                    }
                }

                return true;
            }

            if (key is Key.A or Key.D)
            {
                if (!isRepeat)
                {
                    MoveAnySelection(key == Key.D ? 1 : -1, shiftDown ? KeyboardFastSelectionStep : 1);
                }

                return true;
            }

            return false;
        }

        internal bool TryHandleEnterKey()
        {
            if (_disposed)
            {
                return false;
            }

            List<InformationOverlayNavigationTarget> targets = GetVisibleNavigationTargets();
            int currentIndex = FindCurrentNavigationIndex(targets);
            if (currentIndex < 0 || targets[currentIndex].Kind != InformationOverlayNavigationTargetKind.Section)
            {
                return false;
            }

            InformationOverlayNavigationTarget target = targets[currentIndex];
            target.Toggle();
            SelectNavigationTarget(target);
            return true;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            ClearSelectedSection();
            ContentHost.Children.Clear();
        }

        private bool MoveSectionSelection(int direction, bool topLevelOnly)
        {
            List<InformationOverlayNavigationTarget> allTargets = GetVisibleNavigationTargets();
            List<InformationOverlayNavigationTarget> sectionTargets = [];
            foreach (InformationOverlayNavigationTarget target in allTargets)
            {
                if (target.Kind == InformationOverlayNavigationTargetKind.Section
                    && (!topLevelOnly || target.Depth == 0))
                {
                    sectionTargets.Add(target);
                }
            }

            if (sectionTargets.Count == 0)
            {
                return false;
            }

            int currentAllIndex = FindCurrentNavigationIndex(allTargets);
            int currentSectionIndex = FindMatchingTargetIndex(sectionTargets, _selectedNavigationTarget);
            if (currentSectionIndex >= 0)
            {
                int nextIndex = WrapIndex(currentSectionIndex + direction, sectionTargets.Count);
                SelectNavigationTarget(sectionTargets[nextIndex]);
                return true;
            }

            int selectedIndex = direction > 0
                ? FindFirstSectionAfter(sectionTargets, allTargets, currentAllIndex)
                : FindLastSectionBefore(sectionTargets, allTargets, currentAllIndex);
            SelectNavigationTarget(sectionTargets[selectedIndex]);
            return true;
        }

        private bool MoveAnySelection(int direction, int steps)
        {
            List<InformationOverlayNavigationTarget> targets = GetVisibleNavigationTargets();
            targets.RemoveAll(target => !target.IsInteractive);
            if (targets.Count == 0)
            {
                return false;
            }

            int currentIndex = FindCurrentNavigationIndex(targets);
            if (currentIndex < 0)
            {
                SelectNavigationTarget(direction > 0 ? targets[0] : targets[^1]);
                return true;
            }

            int nextIndex = currentIndex;
            for (int i = 0; i < steps; ++i)
            {
                nextIndex = WrapIndex(nextIndex + direction, targets.Count);
            }

            SelectNavigationTarget(targets[nextIndex]);
            return true;
        }

        private void SelectNavigationTarget(InformationOverlayNavigationTarget target)
        {
            ClearSelectedSection();
            _selectedNavigationTarget = target;

            if (target.Kind == InformationOverlayNavigationTargetKind.Section)
            {
                _owner.SetSelectedButton(null);
                target.SetSectionSelected(true);
            }
            else if (target.Button != null)
            {
                _owner.SetSelectedButton(target.Button);
            }

            target.Visual.BringIntoView();
        }

        private void ClearSelectedSection()
        {
            if (_selectedNavigationTarget?.Kind == InformationOverlayNavigationTargetKind.Section)
            {
                _selectedNavigationTarget.SetSectionSelected(false);
            }
        }

        private List<InformationOverlayNavigationTarget> GetVisibleNavigationTargets()
        {
            List<InformationOverlayNavigationTarget> targets = [];
            HashSet<GameButton> buttons = [];
            CollectVisibleNavigationTargets(ContentHost, targets, buttons);
            return targets;
        }

        private void CollectVisibleNavigationTargets(
            DependencyObject current,
            List<InformationOverlayNavigationTarget> targets,
            HashSet<GameButton> buttons)
        {
            if (current is FrameworkElement element && IsVisibleWithinContent(element))
            {
                if (InformationOverlayNavigationTarget.TryGetSectionTarget(element, out InformationOverlayNavigationTarget? sectionTarget)
                    && sectionTarget != null)
                {
                    targets.Add(sectionTarget);
                }

                if (GameButton.TryGetButton(element, out GameButton? button)
                    && button != null
                    && buttons.Add(button))
                {
                    targets.Add(InformationOverlayNavigationTarget.ForButton(button));
                }
            }

            int childCount = VisualTreeHelper.GetChildrenCount(current);
            for (int i = 0; i < childCount; ++i)
            {
                CollectVisibleNavigationTargets(VisualTreeHelper.GetChild(current, i), targets, buttons);
            }
        }

        private bool IsVisibleWithinContent(FrameworkElement element)
        {
            DependencyObject? current = element;
            while (current != null)
            {
                if (current is FrameworkElement currentElement && currentElement.Visibility != Visibility.Visible)
                {
                    return false;
                }

                if (ReferenceEquals(current, ContentHost))
                {
                    return true;
                }

                current = VisualTreeHelper.GetParent(current);
            }

            return false;
        }

        private int FindCurrentNavigationIndex(IReadOnlyList<InformationOverlayNavigationTarget> targets)
        {
            int selectedTargetIndex = FindMatchingTargetIndex(targets, _selectedNavigationTarget);
            if (selectedTargetIndex >= 0)
            {
                return selectedTargetIndex;
            }

            GameButton? selectedButton = _owner.SelectedButton;
            if (selectedButton == null)
            {
                return -1;
            }

            for (int i = 0; i < targets.Count; ++i)
            {
                if (ReferenceEquals(targets[i].Button, selectedButton))
                {
                    return i;
                }
            }

            return -1;
        }

        private static int FindMatchingTargetIndex(
            IReadOnlyList<InformationOverlayNavigationTarget> targets,
            InformationOverlayNavigationTarget? selectedTarget)
        {
            if (selectedTarget == null)
            {
                return -1;
            }

            for (int i = 0; i < targets.Count; ++i)
            {
                if (targets[i].Matches(selectedTarget))
                {
                    return i;
                }
            }

            return -1;
        }

        private static int FindFirstSectionAfter(
            IReadOnlyList<InformationOverlayNavigationTarget> sectionTargets,
            IReadOnlyList<InformationOverlayNavigationTarget> allTargets,
            int currentAllIndex)
        {
            for (int i = 0; i < sectionTargets.Count; ++i)
            {
                if (FindMatchingTargetIndex(allTargets, sectionTargets[i]) > currentAllIndex)
                {
                    return i;
                }
            }

            return 0;
        }

        private static int FindLastSectionBefore(
            IReadOnlyList<InformationOverlayNavigationTarget> sectionTargets,
            IReadOnlyList<InformationOverlayNavigationTarget> allTargets,
            int currentAllIndex)
        {
            if (currentAllIndex < 0)
            {
                return sectionTargets.Count - 1;
            }

            for (int i = sectionTargets.Count - 1; i >= 0; --i)
            {
                if (FindMatchingTargetIndex(allTargets, sectionTargets[i]) < currentAllIndex)
                {
                    return i;
                }
            }

            return sectionTargets.Count - 1;
        }

        private static int WrapIndex(int index, int count)
        {
            return (index % count + count) % count;
        }
    }

    internal sealed partial class GameVisuals
    {
        private InformationOverlaySurface? _activeInformationOverlaySurface;

        public InformationOverlaySurface ShowInformationOverlay(
            InformationOverlaySpec spec,
            Action<UiOverlayCloseReason>? onClose = null,
            bool allowUserClose = true)
        {
            UiOverlay? overlay = null;
            Grid? root = null;
            InformationOverlaySurface? surface = null;
            SizeChangedEventHandler? overlaySizeChangedHandler = null;
            MouseWheelEventHandler? scrollWheelHandler = null;
            ScrollChangedEventHandler? scrollChangedHandler = null;
            SizeChangedEventHandler? scrollSizeChangedHandler = null;
            SizeChangedEventHandler? contentSizeChangedHandler = null;
            MouseButtonEventHandler? thumbMouseDownHandler = null;
            MouseEventHandler? thumbMouseMoveHandler = null;
            MouseButtonEventHandler? thumbMouseUpHandler = null;
            bool isDraggingThumb = false;
            double dragStartY = 0.0;
            double dragStartOffset = 0.0;

            overlay = ShowUiOverlay(reason =>
            {
                if (overlay != null && overlaySizeChangedHandler != null)
                {
                    overlay.SizeChanged -= overlaySizeChangedHandler;
                    overlaySizeChangedHandler = null;
                }

                if (surface?.ScrollViewer != null && scrollWheelHandler != null)
                {
                    surface.ScrollViewer.PreviewMouseWheel -= scrollWheelHandler;
                    scrollWheelHandler = null;
                }

                if (surface?.ScrollViewer != null && scrollChangedHandler != null)
                {
                    surface.ScrollViewer.ScrollChanged -= scrollChangedHandler;
                    scrollChangedHandler = null;
                }

                if (surface?.ScrollViewer != null && scrollSizeChangedHandler != null)
                {
                    surface.ScrollViewer.SizeChanged -= scrollSizeChangedHandler;
                    scrollSizeChangedHandler = null;
                }

                if (surface?.ContentHost != null && contentSizeChangedHandler != null)
                {
                    surface.ContentHost.SizeChanged -= contentSizeChangedHandler;
                    contentSizeChangedHandler = null;
                }

                if (surface?.ScrollThumb != null && thumbMouseDownHandler != null)
                {
                    surface.ScrollThumb.MouseLeftButtonDown -= thumbMouseDownHandler;
                    thumbMouseDownHandler = null;
                }

                if (surface?.ScrollThumb != null && thumbMouseMoveHandler != null)
                {
                    surface.ScrollThumb.MouseMove -= thumbMouseMoveHandler;
                    thumbMouseMoveHandler = null;
                }

                if (surface?.ScrollThumb != null && thumbMouseUpHandler != null)
                {
                    surface.ScrollThumb.MouseLeftButtonUp -= thumbMouseUpHandler;
                    thumbMouseUpHandler = null;
                }

                surface?.Dispose();
                if (ReferenceEquals(_activeInformationOverlaySurface, surface))
                {
                    _activeInformationOverlaySurface = null;
                }

                if (root != null && overlay != null)
                {
                    overlay.Children.Remove(root);
                    root = null;
                }

                onClose?.Invoke(reason);
            }, allowUserClose);

            root = new Grid
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch,
                Background = Brushes.Transparent
            };

            Border panel = new()
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Background = spec.PanelBackground ?? InformationPanelBackground,
                CornerRadius = new CornerRadius(PanelCornerRadius),
                Padding = new Thickness(PanelHorizontalPadding, 0.0, PanelHorizontalPadding, 0.0),
                ClipToBounds = true,
                SnapsToDevicePixels = true
            };

            Grid scrollRoot = new()
            {
                Background = Brushes.Transparent,
                ClipToBounds = true
            };

            ScrollViewer scrollViewer = new()
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                CanContentScroll = false,
                PanningMode = PanningMode.VerticalOnly,
                Background = Brushes.Transparent
            };

            Border scrollThumb = new()
            {
                Width = ScrollThumbWidth,
                MinHeight = ScrollThumbMinHeight,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                Background = InformationScrollThumb,
                CornerRadius = new CornerRadius(ScrollThumbCornerRadius),
                Cursor = Cursors.Hand,
                Visibility = Visibility.Collapsed
            };
            Panel.SetZIndex(scrollThumb, 20);

            StackPanel contentHost = new()
            {
                Orientation = Orientation.Vertical,
                Background = Brushes.Transparent,
                Margin = new Thickness(
                    0.0,
                    PanelVerticalPadding,
                    ScrollContentRightGap + ScrollThumbWidth,
                    PanelVerticalPadding)
            };
            scrollViewer.Content = contentHost;
            scrollRoot.Children.Add(scrollViewer);
            scrollRoot.Children.Add(scrollThumb);
            panel.Child = scrollRoot;
            root.Children.Add(panel);
            overlay.Children.Add(root);

            surface = new InformationOverlaySurface(
                this,
                overlay,
                panel,
                scrollRoot,
                scrollViewer,
                scrollThumb,
                contentHost,
                spec,
                rebuildSpec =>
                {
                    BuildInformationOverlayContent(surface!, rebuildSpec);
                    UpdateInformationOverlaySize(overlay, root, surface!);
                },
                overlay.Close);
            _activeInformationOverlaySurface = surface;

            scrollWheelHandler = (_, e) =>
            {
                scrollViewer.ScrollToVerticalOffset(scrollViewer.VerticalOffset - e.Delta);
                e.Handled = true;
            };
            scrollViewer.PreviewMouseWheel += scrollWheelHandler;
            scrollChangedHandler = (_, _) => UpdateInformationScrollThumb(surface);
            scrollViewer.ScrollChanged += scrollChangedHandler;
            scrollSizeChangedHandler = (_, _) => UpdateInformationScrollThumb(surface);
            scrollViewer.SizeChanged += scrollSizeChangedHandler;
            contentSizeChangedHandler = (_, _) => UpdateInformationScrollThumb(surface);
            contentHost.SizeChanged += contentSizeChangedHandler;

            thumbMouseDownHandler = (_, e) =>
            {
                isDraggingThumb = true;
                dragStartY = e.GetPosition(scrollViewer).Y;
                dragStartOffset = scrollViewer.VerticalOffset;
                scrollThumb.CaptureMouse();
                e.Handled = true;
            };
            thumbMouseMoveHandler = (_, e) =>
            {
                if (!isDraggingThumb)
                {
                    return;
                }

                double scrollableHeight = Math.Max(0.0, scrollViewer.ExtentHeight - scrollViewer.ViewportHeight);
                double dragRange = Math.Max(1.0, scrollViewer.ActualHeight - scrollThumb.ActualHeight);
                double deltaY = e.GetPosition(scrollViewer).Y - dragStartY;
                scrollViewer.ScrollToVerticalOffset(dragStartOffset + deltaY * scrollableHeight / dragRange);
                e.Handled = true;
            };
            thumbMouseUpHandler = (_, e) =>
            {
                if (!isDraggingThumb)
                {
                    return;
                }

                isDraggingThumb = false;
                scrollThumb.ReleaseMouseCapture();
                e.Handled = true;
            };
            scrollThumb.MouseLeftButtonDown += thumbMouseDownHandler;
            scrollThumb.MouseMove += thumbMouseMoveHandler;
            scrollThumb.MouseLeftButtonUp += thumbMouseUpHandler;

            overlaySizeChangedHandler = (_, _) => UpdateInformationOverlaySize(overlay, root, surface);
            overlay.SizeChanged += overlaySizeChangedHandler;

            surface.Rebuild(spec);
            return surface;
        }

        public bool TryHandleActiveInformationOverlayKey(Key key, ModifierKeys modifiers, bool isRepeat)
        {
            return _activeInformationOverlaySurface?.TryHandleKey(key, modifiers, isRepeat) == true;
        }

        private void RefreshActiveInformationOverlayScale()
        {
            InformationOverlaySurface? surface = _activeInformationOverlaySurface;
            if (surface?.Panel.Parent is Grid root)
            {
                UpdateInformationOverlaySize(surface.Overlay, root, surface);
            }
        }

        private bool TryHandleActiveInformationOverlayEnterKey()
        {
            return _activeInformationOverlaySurface?.TryHandleEnterKey() == true;
        }

        private void UpdateInformationOverlaySize(UiOverlay overlay, Grid root, InformationOverlaySurface surface)
        {
            root.Width = Math.Max(0.0, overlay.ActualWidth);
            root.Height = Math.Max(0.0, overlay.ActualHeight);

            double panelWidth = GetInformationPanelWidth(surface.Spec);
            double scale = GetInformationOverlayScale(overlay.ActualWidth, panelWidth);
            double panelHeight = GetInformationPanelHeight(surface.Spec, overlay.ActualHeight, scale);

            surface.Panel.Width = panelWidth;
            surface.Panel.Height = panelHeight;
            surface.Panel.LayoutTransform = new ScaleTransform(scale, scale);
            UpdateInformationScrollThumb(surface);
        }

        private static void UpdateInformationScrollThumb(InformationOverlaySurface? surface)
        {
            if (surface == null)
            {
                return;
            }

            ScrollViewer scrollViewer = surface.ScrollViewer;
            Border scrollThumb = surface.ScrollThumb;
            double scrollableHeight = Math.Max(0.0, scrollViewer.ExtentHeight - scrollViewer.ViewportHeight);
            double trackHeight = Math.Max(0.0, scrollViewer.ActualHeight);
            if (scrollableHeight <= 0.1 || trackHeight <= 0.1)
            {
                scrollThumb.Visibility = Visibility.Collapsed;
                return;
            }

            double thumbHeight = Math.Max(ScrollThumbMinHeight, trackHeight * scrollViewer.ViewportHeight / Math.Max(scrollViewer.ExtentHeight, 1.0));
            thumbHeight = Math.Min(trackHeight, thumbHeight);
            double travelHeight = Math.Max(0.0, trackHeight - thumbHeight);
            double thumbTop = travelHeight * scrollViewer.VerticalOffset / scrollableHeight;

            scrollThumb.Visibility = Visibility.Visible;
            scrollThumb.Height = thumbHeight;
            scrollThumb.Margin = new Thickness(0.0, thumbTop, ScrollThumbRightMargin, 0.0);
        }

        private static double GetInformationPanelWidth(InformationOverlaySpec spec)
        {
            if (spec.PanelWidth is > 0.0)
            {
                return spec.PanelWidth.Value;
            }

            double widthRatio = Math.Max(0.01, spec.PanelWidthRatio ?? PanelWidthRatio);
            double ratioWidth = PanelDefaultWidth * widthRatio / PanelWidthRatio;
            return Math.Clamp(ratioWidth, PanelMinWidth, PanelMaxWidth);
        }

        private double GetInformationOverlayScale(double overlayWidth, double panelWidth)
        {
            double uiScale = CurrentUIScale;
            if (overlayWidth <= 0.0 || panelWidth <= 0.0)
            {
                return uiScale;
            }

            double availableWidth = Math.Max(1.0, overlayWidth - 2.0 * PanelSideMargin);
            double fitScale = availableWidth / panelWidth;
            return Math.Max(0.01, Math.Min(uiScale, fitScale));
        }

        private static double GetInformationPanelHeight(InformationOverlaySpec spec, double overlayHeight, double scale)
        {
            if (spec.PanelHeight is > 0.0)
            {
                return spec.PanelHeight.Value;
            }

            if (overlayHeight <= 0.0)
            {
                return 0.0;
            }

            double heightRatio = Math.Max(0.01, spec.PanelHeightRatio ?? PanelHeightRatio);
            double scaledHeight = Math.Max(0.0, overlayHeight * heightRatio - 2.0 * PanelTopBottomMargin);
            return Math.Max(PanelMinHeight, scaledHeight / Math.Max(0.01, scale));
        }

        private void BuildInformationOverlayContent(InformationOverlaySurface surface, InformationOverlaySpec spec)
        {
            surface.Panel.Background = spec.PanelBackground ?? InformationPanelBackground;
            surface.ContentHost.Children.Clear();

            if (!string.IsNullOrWhiteSpace(spec.Title))
            {
                surface.ContentHost.Children.Add(CreateInformationTitle(spec.Title));
            }

            foreach (InformationOverlayItem item in spec.Items)
            {
                surface.ContentHost.Children.Add(BuildInformationItem(surface, item));
            }
        }

        private FrameworkElement CreateInformationTitle(string title)
        {
            TextBlock titleText = new()
            {
                Text = title,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = TitleFontSize,
                FontWeight = FontWeights.Bold,
                Foreground = LogoWhite[2],
                TextAlignment = TextAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Margin = new Thickness(0.0, 0.0, 0.0, TitleBottomMargin),
                IsHitTestVisible = false
            };
            return titleText;
        }

        private FrameworkElement BuildInformationItem(
            InformationOverlaySurface surface,
            InformationOverlayItem item,
            bool includeDefaultBottomMargin = true,
            int sectionDepth = 0)
        {
            FrameworkElement element = item switch
            {
                InformationTextOverlayItem textItem => BuildInformationTextItem(textItem),
                InformationFigureOverlayItem figureItem => BuildInformationFigureItem(figureItem),
                InformationVisualOverlayItem visualItem => BuildInformationVisualItem(visualItem),
                InformationRowOverlayItem rowItem => BuildInformationRowItem(surface, rowItem, sectionDepth),
                InformationSectionOverlayItem sectionItem => BuildInformationSectionItem(surface, sectionItem, sectionDepth),
                InformationSpacerOverlayItem spacerItem => BuildInformationSpacerItem(spacerItem),
                _ => new Border { Background = Brushes.Transparent }
            };

            element.Margin = item.Margin ?? (includeDefaultBottomMargin
                ? new Thickness(0.0, 0.0, 0.0, ItemBottomSpacing)
                : new Thickness(0.0));
            return element;
        }

        private FrameworkElement BuildInformationTextItem(InformationTextOverlayItem item)
        {
            TextBlock textBlock = new()
            {
                Text = item.Text,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = item.FontSize ?? TextFontSize,
                LineHeight = item.LineHeight ?? TextLineHeight,
                FontWeight = item.FontWeight,
                Foreground = item.Foreground ?? LogoWhite[2],
                TextWrapping = TextWrapping.Wrap,
                TextAlignment = item.TextAlignment,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                IsHitTestVisible = false
            };

            bool needsWrapper = item.Background != null
                || item.BorderBrush != null
                || item.BorderThickness > 0.0
                || item.Padding != null;
            if (!needsWrapper)
            {
                return textBlock;
            }

            return new Border
            {
                Background = item.Background ?? Brushes.Transparent,
                BorderBrush = item.BorderBrush ?? Brushes.Transparent,
                BorderThickness = new Thickness(item.BorderThickness),
                CornerRadius = new CornerRadius(item.CornerRadius),
                Padding = item.Padding ?? new Thickness(TextBoxPadding),
                Child = textBlock,
                HorizontalAlignment = HorizontalAlignment.Stretch
            };
        }

        private static FrameworkElement BuildInformationVisualItem(InformationVisualOverlayItem item)
        {
            FrameworkElement visual = item.CreateVisual();
            visual.HorizontalAlignment = item.HorizontalAlignment;
            visual.VerticalAlignment = item.VerticalAlignment;
            return visual;
        }

        private FrameworkElement BuildInformationFigureItem(InformationFigureOverlayItem item)
        {
            FrameworkElement visual = item.CreateVisual();
            double width = item.Width ?? InformationOverlayLayout.FigureWidth;
            double height = item.Height ?? InformationOverlayLayout.FigureHeight;

            if (!double.IsNaN(width) && width > 0.0)
            {
                visual.Width = width;
            }

            if (!double.IsNaN(height) && height > 0.0)
            {
                visual.Height = height;
            }

            return new Border
            {
                Width = width,
                Height = height,
                Background = item.Background ?? Brushes.Transparent,
                BorderBrush = item.BorderBrush ?? Brushes.Transparent,
                BorderThickness = new Thickness(item.BorderThickness),
                CornerRadius = new CornerRadius(item.CornerRadius),
                Padding = item.Padding ?? new Thickness(FigurePadding),
                HorizontalAlignment = item.HorizontalAlignment,
                VerticalAlignment = item.VerticalAlignment,
                Child = visual
            };
        }

        private FrameworkElement BuildInformationRowItem(
            InformationOverlaySurface surface,
            InformationRowOverlayItem item,
            int sectionDepth)
        {
            Grid row = new()
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Top
            };

            for (int i = 0; i < item.Cells.Count; ++i)
            {
                row.ColumnDefinitions.Add(new ColumnDefinition
                {
                    Width = new GridLength(item.Cells[i].WidthWeight, GridUnitType.Star)
                });

                FrameworkElement child = BuildInformationItem(
                    surface,
                    item.Cells[i].Item,
                    includeDefaultBottomMargin: false,
                    sectionDepth);
                ContentControl wrapper = new()
                {
                    Content = child,
                    HorizontalContentAlignment = HorizontalAlignment.Stretch,
                    VerticalContentAlignment = VerticalAlignment.Top,
                    Margin = new Thickness(
                        i == 0 ? 0.0 : item.ColumnSpacing / 2.0,
                        0.0,
                        i == item.Cells.Count - 1 ? 0.0 : item.ColumnSpacing / 2.0,
                        0.0)
                };
                Grid.SetColumn(wrapper, i);
                row.Children.Add(wrapper);
            }

            return row;
        }

        private FrameworkElement BuildInformationSectionItem(
            InformationOverlaySurface surface,
            InformationSectionOverlayItem item,
            int sectionDepth)
        {
            StackPanel root = new()
            {
                Orientation = Orientation.Vertical,
                HorizontalAlignment = HorizontalAlignment.Stretch
            };

            Brush headerBackground = item.HeaderBackground ?? Brushes.Transparent;
            Border header = new()
            {
                Height = SectionHeaderHeight,
                BorderBrush = item.BorderBrush ?? InformationSectionDefaultBorder,
                Background = headerBackground,
                BorderThickness = new Thickness(SectionBorderThickness),
                CornerRadius = new CornerRadius(SectionCornerRadius),
                Padding = new Thickness(SectionHeaderHorizontalPadding, 0.0, SectionHeaderHorizontalPadding, 0.0),
                Cursor = Cursors.Hand,
                SnapsToDevicePixels = true
            };

            Grid headerGrid = new();
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) });
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            TextBlock titleText = new()
            {
                Text = item.Title,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = item.HeaderFontSize ?? SectionHeaderFontSize,
                FontStyle = item.HeaderFontStyle,
                FontWeight = item.HeaderFontWeight,
                Foreground = item.Foreground ?? LogoWhite[2],
                TextWrapping = TextWrapping.NoWrap,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false
            };
            Grid.SetColumn(titleText, 0);
            headerGrid.Children.Add(titleText);

            if (!string.IsNullOrWhiteSpace(item.TrailingText))
            {
                TextBlock trailingText = new()
                {
                    Text = item.TrailingText,
                    FontFamily = new FontFamily("Segoe UI Symbol"),
                    FontSize = item.TrailingFontSize ?? item.HeaderFontSize ?? SectionHeaderFontSize,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = item.TrailingForeground ?? item.Foreground ?? LogoWhite[2],
                    VerticalAlignment = VerticalAlignment.Center,
                    Cursor = item.TrailingClick == null ? Cursors.Arrow : Cursors.Hand,
                    IsHitTestVisible = item.TrailingClick != null,
                    LayoutTransform = item.MirrorTrailingText ? new ScaleTransform(-1.0, 1.0) : Transform.Identity
                };
                if (item.TrailingClick != null)
                {
                    trailingText.MouseLeftButtonDown += (_, e) =>
                    {
                        item.TrailingClick.Invoke();
                        e.Handled = true;
                    };
                }

                Grid.SetColumn(trailingText, 1);
                headerGrid.Children.Add(trailingText);
            }

            StackPanel warningPanel = CreateInformationSectionWarningPanel(item.HasInvalidWarning, item.HasChangedWarning);
            Grid.SetColumn(warningPanel, 2);
            headerGrid.Children.Add(warningPanel);

            Canvas glyphCanvas = new()
            {
                Width = SectionChevronBoxSize,
                Height = SectionChevronBoxSize,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(SectionChevronLeftMargin, 0.0, 0.0, 0.0),
                IsHitTestVisible = false
            };
            Polyline glyphLine = new()
            {
                Stroke = item.Foreground ?? LogoWhite[2],
                StrokeThickness = SectionChevronStrokeThickness,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
                IsHitTestVisible = false
            };
            glyphCanvas.Children.Add(glyphLine);
            Grid.SetColumn(glyphCanvas, 3);
            headerGrid.Children.Add(glyphCanvas);
            header.Child = headerGrid;

            Grid bodyShell = new()
            {
                Margin = new Thickness(
                    0.0,
                    SectionBodyTopMargin,
                    SectionBodyRightMargin,
                    SectionBodyBottomMargin)
            };
            bodyShell.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(SectionBodyLeftMargin, GridUnitType.Pixel) });
            bodyShell.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) });

            Border guideLine = new()
            {
                Width = SectionGuideThickness,
                Background = InformationSectionGuide,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Stretch,
                Margin = new Thickness(0.0, SectionGuideTopInset, 0.0, SectionGuideBottomInset),
                IsHitTestVisible = false
            };
            Grid.SetColumn(guideLine, 0);
            bodyShell.Children.Add(guideLine);

            StackPanel body = new()
            {
                Orientation = Orientation.Vertical
            };
            foreach (InformationOverlayItem childItem in item.Items)
            {
                body.Children.Add(BuildInformationItem(surface, childItem, sectionDepth: sectionDepth + 1));
            }
            Grid.SetColumn(body, 1);
            bodyShell.Children.Add(body);

            bool isExpanded = item.IsExpandedByDefault;
            void ApplyExpandedState()
            {
                bodyShell.Visibility = isExpanded ? Visibility.Visible : Visibility.Collapsed;
                glyphLine.Points = CreateSectionChevronPoints(isExpanded);
            }

            void ToggleExpandedState()
            {
                isExpanded = !isExpanded;
                ApplyExpandedState();
                item.ExpansionChanged?.Invoke(isExpanded);
            }

            InformationOverlayNavigationTarget navigationTarget =
                InformationOverlayNavigationTarget.ForSection(header, headerBackground, sectionDepth, ToggleExpandedState);

            header.MouseLeftButtonDown += (_, e) =>
            {
                navigationTarget.Toggle();
                e.Handled = true;
            };

            root.Children.Add(header);
            root.Children.Add(bodyShell);
            ApplyExpandedState();
            return root;
        }

        private static PointCollection CreateSectionChevronPoints(bool isExpanded)
        {
            return isExpanded
                ? new PointCollection
                {
                    new(5.5, 8.5),
                    new(SectionChevronBoxSize / 2.0, 17.0),
                    new(SectionChevronBoxSize - 5.5, 8.5)
                }
                : new PointCollection
                {
                    new(8.5, 5.5),
                    new(17.0, SectionChevronBoxSize / 2.0),
                    new(8.5, SectionChevronBoxSize - 5.5)
                };
        }

        private StackPanel CreateInformationSectionWarningPanel(bool hasInvalidWarning, bool hasChangedWarning)
        {
            StackPanel panel = new()
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(hasInvalidWarning || hasChangedWarning ? 12.0 : 0.0, 0.0, 0.0, 0.0),
                IsHitTestVisible = false
            };

            if (hasInvalidWarning)
            {
                panel.Children.Add(CreateInformationWarningGlyph(TradeRejectRed[1]));
            }

            if (hasChangedWarning)
            {
                panel.Children.Add(CreateInformationWarningGlyph(TradeCounterYellow[1]));
            }

            return panel;
        }

        private FrameworkElement CreateInformationWarningGlyph(Brush foreground)
        {
            FrameworkElement glyph = CreateWarningGlyphVisual(
                foreground,
                SectionHeaderFontSize,
                TradeOverlayLayout.TradeWarningGlyphBorderThickness);
            glyph.Margin = new Thickness(0.0, 0.0, 6.0, 0.0);
            return glyph;
        }

        private FrameworkElement CreateWarningGlyphVisual(Brush foreground, double size, double borderThickness)
        {
            Canvas canvas = new()
            {
                Width = size,
                Height = size,
                ClipToBounds = false,
                IsHitTestVisible = false
            };

            Geometry geometry = GameVisualDrawingHelpers.CreateCenteredGlyphGeometry(
                "\u26A0",
                new Typeface(new FontFamily("Segoe UI Symbol"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal),
                size * 0.95,
                new Rect(0.0, 0.0, size, size),
                BorderBlack,
                PixelsPerDip);

            Path outline = new()
            {
                Data = geometry,
                Fill = BorderBlack,
                Stroke = BorderBlack,
                StrokeThickness = borderThickness,
                StrokeLineJoin = PenLineJoin.Round,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                IsHitTestVisible = false
            };
            canvas.Children.Add(outline);

            Path warning = new()
            {
                Data = geometry,
                Fill = foreground,
                IsHitTestVisible = false
            };
            canvas.Children.Add(warning);
            return canvas;
        }

        private static FrameworkElement BuildInformationSpacerItem(InformationSpacerOverlayItem item)
        {
            return new Border
            {
                Height = item.Height,
                Background = Brushes.Transparent,
                IsHitTestVisible = false
            };
        }
    }
}
