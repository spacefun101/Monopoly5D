using System;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace Monopoly5D
{
    public partial class MainWindow
    {
        private Grid? _loadingOverlayRoot;
        private Dispatcher? _loadingWindowDispatcher;
        private Window? _loadingWindow;
        private Thread? _loadingWindowThread;
        private readonly object _loadingWindowLock = new();

        private void RunWithLoadingScreen(string message, Action action)
        {
            RunWithLoadingScreen(message, progress =>
            {
                progress.Report(0.08);
                action();
                progress.Report(0.96);
            });
        }

        private void RunWithLoadingScreen(string message, Action<IProgress<double>> action)
        {
            ShowLoadingScreen(message);
            IProgress<double> progress = new LoadingProgressReporter(ReportLoadingProgress);
            Dispatcher.BeginInvoke(new Action(() =>
            {
                try
                {
                    action(progress);
                }
                finally
                {
                    HideLoadingScreen();
                }
            }), DispatcherPriority.Background);
        }

        private void ShowLoadingScreen(string message)
            => ShowLoadingScreen(message, showProgressBar: true);

        private void ShowLoadingScreen(string message, bool showProgressBar)
        {
            HideLoadingScreen();

            string displayMessage = NormalizeLoadingMessage(message);
            if (!TryShowThreadedLoadingScreen(displayMessage, showProgressBar))
            {
                ShowFallbackLoadingScreen(displayMessage, showProgressBar);
            }
        }

        private static string NormalizeLoadingMessage(string message)
        {
            string normalized = string.IsNullOrWhiteSpace(message) ? "Loading" : message.Trim();
            normalized = normalized.TrimEnd('.');
            return string.IsNullOrWhiteSpace(normalized) ? "Loading" : normalized;
        }

        private bool TryShowThreadedLoadingScreen(string message, bool showProgressBar)
        {
            try
            {
                Point screenOrigin = PointToScreen(new Point(0.0, 0.0));
                double width = Math.Max(ActualWidth, Width);
                double height = Math.Max(ActualHeight, Height);
                GameVisualThemeKind themeKind = AppSettingsStore.Current.VisualTheme;
                double pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
                using ManualResetEventSlim ready = new(false);

                Thread thread = new(() =>
                {
                    Window? window = null;
                    try
                    {
                        Dispatcher dispatcher = Dispatcher.CurrentDispatcher;
                        lock (_loadingWindowLock)
                        {
                            _loadingWindowDispatcher = dispatcher;
                        }

                        window = CreateLoadingWindow(screenOrigin, width, height, themeKind, pixelsPerDip, message, showProgressBar);
                        lock (_loadingWindowLock)
                        {
                            _loadingWindow = window;
                        }

                        window.Closed += (_, _) =>
                        {
                            if (window.Tag is LoadingWindowState state)
                            {
                                state.Dispose();
                            }

                            dispatcher.BeginInvokeShutdown(DispatcherPriority.Background);
                        };
                        window.Show();
                        ready.Set();
                        Dispatcher.Run();
                    }
                    catch
                    {
                        ready.Set();
                        try
                        {
                            window?.Close();
                        }
                        catch
                        {
                        }
                    }
                })
                {
                    IsBackground = true,
                    Name = "Monopoly5D Loading Screen"
                };
                thread.SetApartmentState(ApartmentState.STA);
                thread.Start();

                lock (_loadingWindowLock)
                {
                    _loadingWindowThread = thread;
                }

                return ready.Wait(TimeSpan.FromMilliseconds(500));
            }
            catch
            {
                return false;
            }
        }

        private static Window CreateLoadingWindow(
            Point screenOrigin,
            double width,
            double height,
            GameVisualThemeKind themeKind,
            double pixelsPerDip,
            string message,
            bool showProgressBar)
        {
            FrameworkElement content = CreateLoadingContent(themeKind, pixelsPerDip, message, showProgressBar);
            Window window = new()
            {
                WindowStyle = WindowStyle.None,
                ResizeMode = ResizeMode.NoResize,
                ShowInTaskbar = false,
                Topmost = true,
                Background = Brushes.Black,
                Left = screenOrigin.X,
                Top = screenOrigin.Y,
                Width = width,
                Height = height,
                Content = content,
                Tag = content.Tag
            };
            return window;
        }

        private static FrameworkElement CreateLoadingContent(
            GameVisualThemeKind themeKind,
            double pixelsPerDip,
            string message,
            bool showProgressBar)
        {
            Grid root = new()
            {
                Background = Brushes.Black,
                IsHitTestVisible = true,
                Focusable = true
            };

            StackPanel stack = new()
            {
                Orientation = Orientation.Vertical,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };

            Border iconHost = new()
            {
                Width = 130.0,
                Height = 130.0,
                Background = Brushes.Black,
                BorderBrush = Brushes.Transparent,
                BorderThickness = new Thickness(0.0),
                CornerRadius = new CornerRadius(0.0),
                HorizontalAlignment = HorizontalAlignment.Center,
                RenderTransformOrigin = new Point(0.5, 0.5),
                RenderTransform = new RotateTransform(0.0)
            };

            iconHost.Child = new Rectangle
            {
                Width = 94.0,
                Height = 94.0,
                Fill = CreateLoadingTimeMachineBrush(themeKind, pixelsPerDip),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };

            TextBlock label = new()
            {
                Text = message,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 30.0,
                FontWeight = FontWeights.Bold,
                Foreground = Brushes.White,
                TextAlignment = TextAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0.0, 20.0, 0.0, 0.0)
            };

            FrameworkElement? progressBar = showProgressBar ? CreateLoadingProgressBar() : null;

            stack.Children.Add(iconHost);
            stack.Children.Add(label);
            if (progressBar != null)
            {
                stack.Children.Add(progressBar);
            }
            root.Children.Add(stack);

            root.Tag = StartLoadingAnimations(iconHost, label, progressBar, message);
            Keyboard.Focus(root);
            return root;
        }

        private static FrameworkElement CreateLoadingProgressBar()
        {
            Grid track = new()
            {
                Width = 260.0,
                Height = 16.0,
                ClipToBounds = true,
                Margin = new Thickness(0.0, 16.0, 0.0, 0.0),
                RenderTransformOrigin = new Point(0.5, 0.5)
            };

            Border border = new()
            {
                BorderBrush = Brushes.White,
                BorderThickness = new Thickness(2.0),
                CornerRadius = new CornerRadius(8.0),
                Background = new SolidColorBrush(Color.FromRgb(8, 22, 12))
            };
            Rectangle fill = new()
            {
                Width = track.Width,
                Height = 12.0,
                Fill = new SolidColorBrush(Color.FromRgb(27, 230, 48)),
                RadiusX = 6.0,
                RadiusY = 6.0,
                RenderTransformOrigin = new Point(0.0, 0.5),
                RenderTransform = new ScaleTransform(0.0, 1.0)
            };
            Canvas fillCanvas = new()
            {
                Width = track.Width - 4.0,
                Height = 12.0,
                Margin = new Thickness(2.0)
            };
            fillCanvas.Children.Add(fill);

            track.Children.Add(border);
            track.Children.Add(fillCanvas);
            return track;
        }

        private static LoadingWindowState StartLoadingAnimations(
            Border iconHost,
            TextBlock label,
            FrameworkElement? progressBar,
            string message)
        {
            DoubleAnimation spin = new(0.0, 360.0, TimeSpan.FromSeconds(3.2))
            {
                RepeatBehavior = RepeatBehavior.Forever
            };
            if (iconHost.RenderTransform is RotateTransform rotate)
            {
                rotate.BeginAnimation(RotateTransform.AngleProperty, spin);
            }

            int dotCount = 0;
            DispatcherTimer dotsTimer = new()
            {
                Interval = TimeSpan.FromMilliseconds(760)
            };
            dotsTimer.Tick += (_, _) =>
            {
                dotCount = (dotCount + 1) % 4;
                label.Text = message + new string('.', dotCount);
            };
            dotsTimer.Start();

            ScaleTransform? progressScale = null;
            if (progressBar is Grid track
                && track.Children.Count > 1
                && track.Children[1] is Canvas canvas
                && canvas.Children.Count > 0
                && canvas.Children[0] is Rectangle fill
                && fill.RenderTransform is ScaleTransform scale)
            {
                progressScale = scale;
            }

            return new LoadingWindowState(dotsTimer, progressScale);
        }

        private void ShowFallbackLoadingScreen(string message, bool showProgressBar)
        {
            Grid root = (Grid)CreateLoadingContent(
                AppSettingsStore.Current.VisualTheme,
                VisualTreeHelper.GetDpi(this).PixelsPerDip,
                message,
                showProgressBar);
            Panel.SetZIndex(root, 50000);
            Overlay.Children.Add(root);
            _loadingOverlayRoot = root;
            Keyboard.Focus(root);
        }

        private void HideLoadingScreen()
        {
            Dispatcher? loadingDispatcher;
            lock (_loadingWindowLock)
            {
                loadingDispatcher = _loadingWindowDispatcher;
                _loadingWindowDispatcher = null;
                _loadingWindowThread = null;
            }

            if (loadingDispatcher != null && !loadingDispatcher.HasShutdownStarted)
            {
                loadingDispatcher.BeginInvoke(new Action(() =>
                {
                    Window? window;
                    lock (_loadingWindowLock)
                    {
                        window = _loadingWindow;
                        _loadingWindow = null;
                    }

                    if (window == null)
                    {
                        return;
                    }

                    if (window.Tag is LoadingWindowState state)
                    {
                        state.Complete();
                    }

                    DispatcherTimer closeTimer = new()
                    {
                        Interval = TimeSpan.FromMilliseconds(140)
                    };
                    closeTimer.Tick += (_, _) =>
                    {
                        closeTimer.Stop();
                        window.Close();
                    };
                    closeTimer.Start();
                }));
            }

            if (_loadingOverlayRoot != null)
            {
                if (_loadingOverlayRoot.Tag is LoadingWindowState state)
                {
                    state.Dispose();
                }

                Overlay.Children.Remove(_loadingOverlayRoot);
                _loadingOverlayRoot = null;
            }

            RestoreInputFocusAfterLoading();
        }

        private void ReportLoadingProgress(double progress)
        {
            Dispatcher? loadingDispatcher;
            lock (_loadingWindowLock)
            {
                loadingDispatcher = _loadingWindowDispatcher;
            }

            if (loadingDispatcher == null || loadingDispatcher.HasShutdownStarted)
            {
                return;
            }

            double clampedProgress = Math.Clamp(progress, 0.0, 1.0);
            loadingDispatcher.BeginInvoke(new Action(() =>
            {
                Window? window;
                lock (_loadingWindowLock)
                {
                    window = _loadingWindow;
                }

                if (window?.Tag is LoadingWindowState state)
                {
                    state.SetProgress(clampedProgress);
                }
            }));
        }

        private static IProgress<double> MapLoadingProgress(IProgress<double> progress, double start, double end)
        {
            return new MappedLoadingProgress(progress, start, end);
        }

        private static Brush CreateLoadingTimeMachineBrush(GameVisualThemeKind themeKind, double pixelsPerDip)
        {
            GameVisualLayout layout = new();
            GameVisualTheme theme = new(
                layout,
                [0, 1, 2, 3, 4, 5, 6, 7],
                ["", "", "", "", "", "", "", ""],
                themeKind,
                pixelsPerDip);
            SpaceBrushFactory factory = new(new GameState(), layout, theme, pixelsPerDip);
            Brush brush = factory.DrawSpaceIcon(SpaceCategory.TimeMachine, 1, Brushes.Black);
            if (brush.CanFreeze)
            {
                brush.Freeze();
            }

            return brush;
        }

        private void RestoreInputFocusAfterLoading()
        {
            DispatcherTimer focusTimer = new()
            {
                Interval = TimeSpan.FromMilliseconds(180)
            };
            focusTimer.Tick += (_, _) =>
            {
                focusTimer.Stop();
                Activate();
                Focus();
                Keyboard.Focus(this);
            };
            focusTimer.Start();
        }

        private sealed class LoadingWindowState : IDisposable
        {
            private readonly DispatcherTimer _dotsTimer;
            private readonly ScaleTransform? _progressScale;
            private double _progress;

            public LoadingWindowState(DispatcherTimer dotsTimer, ScaleTransform? progressScale)
            {
                _dotsTimer = dotsTimer;
                _progressScale = progressScale;
            }

            public void SetProgress(double progress)
            {
                _progress = Math.Max(_progress, Math.Clamp(progress, 0.0, 1.0));
                if (_progressScale != null)
                {
                    DoubleAnimation animation = new(_progress, TimeSpan.FromMilliseconds(120))
                    {
                        FillBehavior = FillBehavior.HoldEnd
                    };
                    _progressScale.BeginAnimation(ScaleTransform.ScaleXProperty, animation);
                }
            }

            public void Complete()
            {
                if (_progressScale != null)
                {
                    DoubleAnimation finish = new(1.0, TimeSpan.FromMilliseconds(120))
                    {
                        FillBehavior = FillBehavior.HoldEnd
                    };
                    _progressScale.BeginAnimation(ScaleTransform.ScaleXProperty, finish);
                }
            }

            public void Dispose()
            {
                _dotsTimer.Stop();
            }
        }

        private sealed class LoadingProgressReporter : IProgress<double>
        {
            private readonly Action<double> _report;

            public LoadingProgressReporter(Action<double> report)
            {
                _report = report;
            }

            public void Report(double value)
            {
                _report(value);
            }
        }

        private sealed class MappedLoadingProgress : IProgress<double>
        {
            private readonly IProgress<double> _innerProgress;
            private readonly double _start;
            private readonly double _end;

            public MappedLoadingProgress(IProgress<double> innerProgress, double start, double end)
            {
                _innerProgress = innerProgress;
                _start = Math.Clamp(start, 0.0, 1.0);
                _end = Math.Clamp(end, 0.0, 1.0);
            }

            public void Report(double value)
            {
                double clampedValue = Math.Clamp(value, 0.0, 1.0);
                _innerProgress.Report(_start + ((_end - _start) * clampedValue));
            }
        }
    }
}
