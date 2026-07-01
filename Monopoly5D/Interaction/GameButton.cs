using System;
using System.Collections.Generic;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Monopoly5D
{
    internal class GameButton : IDisposable
    {
        private static readonly DependencyProperty ButtonInstanceProperty =
            DependencyProperty.RegisterAttached(
                "ButtonInstance",
                typeof(GameButton),
                typeof(GameButton),
                new PropertyMetadata(null));

        public FrameworkElement Visual { get; }

        public object Tag { get; set; } = null!;

        public event Action<object>? Clicked;

        public Brush Normal { get; set; }
        public Brush Hover { get; set; }
        public Brush Pressed { get; set; }
        public bool IsSelected { get; set; }
        public bool IsDeactivated
        {
            get => _isDeactivated;
            set
            {
                if (_isDeactivated == value)
                {
                    return;
                }

                _isDeactivated = value;
                if (_isDeactivated)
                {
                    _isPressed = false;
                    _isProgrammaticallyPressed = false;
                    if (_root.IsMouseCaptured)
                    {
                        _root.ReleaseMouseCapture();
                    }
                }

                Refresh();
            }
        }

        private bool _isPressed;
        private bool _isProgrammaticallyPressed;
        private bool _isDeactivated;
        private readonly UIElement _root;
        private readonly Shape _shape;
        private readonly List<TextBlock>? _texts;
        private readonly MouseEventHandler _mouseEnterHandler;
        private readonly MouseEventHandler _mouseLeaveHandler;
        private readonly MouseButtonEventHandler _mouseLeftButtonDownHandler;
        private readonly MouseButtonEventHandler _mouseLeftButtonUpHandler;
        private bool _isDisposed;

        public GameButton(
            Shape shape,
            Brush[] brushes,
            IEnumerable<TextBlock>? texts = null)
        {
            Normal = brushes[1];
            Hover = brushes[2];
            Pressed = brushes[0];

            _shape = shape;
            shape.Fill = Normal;

            if (texts == null)
            {
                // Fast path: no text
                _root = shape;
                Visual = shape;
            }
            else
            {
                // Text path (only used when needed)
                Canvas canvas = new()
                {
                    Width = shape.Width,
                    Height = shape.Height,
                    IsHitTestVisible = true
                };

                Canvas.SetLeft(shape, 0);
                Canvas.SetTop(shape, 0);

                canvas.Children.Add(shape);

                _texts = new List<TextBlock>();

                foreach (TextBlock text in texts)
                {
                    text.IsHitTestVisible = false;
                    canvas.Children.Add(text);
                    _texts.Add(text);
                }

                _root = canvas;
                Visual = canvas;
            }

            _mouseEnterHandler = OnMouseEnter;
            _mouseLeaveHandler = OnMouseLeave;
            _mouseLeftButtonDownHandler = OnMouseLeftButtonDown;
            _mouseLeftButtonUpHandler = OnMouseLeftButtonUp;
            AttachEvents();
            Visual.SetValue(ButtonInstanceProperty, this);
        }

        internal static bool TryGetButton(DependencyObject? source, out GameButton? button)
        {
            button = source?.GetValue(ButtonInstanceProperty) as GameButton;
            return button != null;
        }

        public void SetText(int index, string value)
        {
            _texts?[index].Text = value;
        }

        public IReadOnlyList<TextBlock> GetTextBlocks()
        {
            return _texts is null ? Array.Empty<TextBlock>() : _texts;
        }

        public void Refresh()
        {
            _shape.Fill = IsDeactivated
                ? Pressed
                : (_isPressed || _isProgrammaticallyPressed)
                ? Pressed
                : ((_root.IsMouseOver || IsSelected) ? Hover : Normal);
        }

        public void SetProgrammaticallyPressed(bool pressed)
        {
            if (IsDeactivated)
            {
                _isProgrammaticallyPressed = false;
                Refresh();
                return;
            }

            _isProgrammaticallyPressed = pressed;
            Refresh();
        }

        public void InvokeClick()
        {
            if (IsDeactivated)
            {
                return;
            }

            Clicked?.Invoke(Tag);
        }

        public void Dispose()
        {
            if (_isDisposed)
            {
                return;
            }

            _root.MouseEnter -= _mouseEnterHandler;
            _root.MouseLeave -= _mouseLeaveHandler;
            _root.MouseLeftButtonDown -= _mouseLeftButtonDownHandler;
            _root.MouseLeftButtonUp -= _mouseLeftButtonUpHandler;

            if (_root.IsMouseCaptured)
            {
                _root.ReleaseMouseCapture();
            }

            Visual.ClearValue(ButtonInstanceProperty);
            Clicked = null;
            _isDisposed = true;
        }

        private void AttachEvents()
        {
            _root.MouseEnter += _mouseEnterHandler;
            _root.MouseLeave += _mouseLeaveHandler;
            _root.MouseLeftButtonDown += _mouseLeftButtonDownHandler;
            _root.MouseLeftButtonUp += _mouseLeftButtonUpHandler;
        }

        private void OnMouseEnter(object sender, MouseEventArgs e)
        {
            if (IsDeactivated)
            {
                return;
            }

            Refresh();
        }

        private void OnMouseLeave(object sender, MouseEventArgs e)
        {
            if (IsDeactivated)
            {
                return;
            }

            _isPressed = false;
            Refresh();
        }

        private void OnMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (IsDeactivated)
            {
                return;
            }

            _isPressed = true;
            Refresh();
            _root.CaptureMouse();
            e.Handled = true;
        }

        private void OnMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (IsDeactivated)
            {
                return;
            }

            if (_isPressed)
            {
                _isPressed = false;
                Refresh();
                Clicked?.Invoke(Tag);
            }

            _root.ReleaseMouseCapture();
        }
    }
}
