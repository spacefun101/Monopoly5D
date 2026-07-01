using System;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Monopoly5D
{
    public partial class MainWindow
    {
        private const int PlayerCursorSize = 32;
        private const int PlayerCursorHotspotX = 1;
        private const int PlayerCursorHotspotY = 1;
        private const double PlayerCursorBorderThickness = 1.75;

        private Cursor? _activePlayerCursor;
        private MemoryStream? _activePlayerCursorStream;
        private Color? _activePlayerCursorColor;

        internal void RefreshGameCursor()
        {
            if (ShouldHideGameCursor())
            {
                Cursor = Cursors.None;
                Overlay.Cursor = Cursors.None;
                return;
            }

            if (_session?.Renderer?.TryGetCurrentPlayerCursorColor(out Color color) != true)
            {
                ClearGameCursor();
                return;
            }

            if (_activePlayerCursor == null || _activePlayerCursorColor != color)
            {
                TryCreateActivePlayerCursor(color);
            }

            RestoreDefaultCursor();
        }

        private void ClearGameCursor()
        {
            _activePlayerCursor = null;
            _activePlayerCursorStream = null;
            _activePlayerCursorColor = null;
            Cursor = Cursors.Arrow;
            Overlay.Cursor = Cursors.Arrow;
        }

        private void RestoreDefaultCursor()
        {
            if (ShouldHideGameCursor())
            {
                Cursor = Cursors.None;
                Overlay.Cursor = Cursors.None;
                return;
            }

            Cursor cursor = _activePlayerCursor ?? Cursors.Arrow;
            Cursor = cursor;
            Overlay.Cursor = cursor;
        }

        private bool ShouldHideGameCursor()
        {
            return _session != null
                && !AppSettingsStore.Current.HudVisible;
        }

        private void TryCreateActivePlayerCursor(Color color)
        {
            try
            {
                MemoryStream cursorStream = CreatePlayerCursorStream(color);
                _activePlayerCursor = new Cursor(cursorStream);
                _activePlayerCursorStream = cursorStream;
                _activePlayerCursorColor = color;
            }
            catch
            {
                _activePlayerCursor = Cursors.Arrow;
                _activePlayerCursorStream = null;
                _activePlayerCursorColor = color;
            }
        }

        private static MemoryStream CreatePlayerCursorStream(Color fillColor)
        {
            byte[] bitmapPixels = RenderCursorPixels(fillColor);
            int width = PlayerCursorSize;
            int height = PlayerCursorSize;
            int xorStride = width * 4;
            int andStride = ((width + 31) / 32) * 4;
            int xorSize = xorStride * height;
            int andSize = andStride * height;
            int imageSize = 40 + xorSize + andSize;
            int imageOffset = 6 + 16;

            MemoryStream stream = new();
            using BinaryWriter writer = new(stream, System.Text.Encoding.UTF8, leaveOpen: true);

            writer.Write((ushort)0); // Reserved.
            writer.Write((ushort)2); // Cursor resource.
            writer.Write((ushort)1); // One image.
            writer.Write((byte)width);
            writer.Write((byte)height);
            writer.Write((byte)0);
            writer.Write((byte)0);
            writer.Write((ushort)PlayerCursorHotspotX);
            writer.Write((ushort)PlayerCursorHotspotY);
            writer.Write((uint)imageSize);
            writer.Write((uint)imageOffset);

            writer.Write((uint)40); // BITMAPINFOHEADER size.
            writer.Write((int)width);
            writer.Write((int)(height * 2));
            writer.Write((ushort)1);
            writer.Write((ushort)32);
            writer.Write((uint)0);
            writer.Write((uint)(xorSize + andSize));
            writer.Write((int)0);
            writer.Write((int)0);
            writer.Write((uint)0);
            writer.Write((uint)0);

            for (int y = height - 1; y >= 0; --y)
            {
                writer.Write(bitmapPixels, y * xorStride, xorStride);
            }

            for (int y = height - 1; y >= 0; --y)
            {
                for (int byteX = 0; byteX < andStride; ++byteX)
                {
                    byte maskByte = 0;
                    for (int bit = 0; bit < 8; ++bit)
                    {
                        int x = byteX * 8 + bit;
                        if (x >= width)
                        {
                            continue;
                        }

                        byte alpha = bitmapPixels[y * xorStride + x * 4 + 3];
                        if (alpha == 0)
                        {
                            maskByte |= (byte)(0x80 >> bit);
                        }
                    }

                    writer.Write(maskByte);
                }
            }

            writer.Flush();
            stream.Position = 0;
            return stream;
        }

        private static byte[] RenderCursorPixels(Color fillColor)
        {
            DrawingVisual visual = new();
            using (DrawingContext context = visual.RenderOpen())
            {
                StreamGeometry geometry = CreateCursorGeometry();
                context.DrawGeometry(
                    new SolidColorBrush(fillColor),
                    new Pen(Brushes.Black, PlayerCursorBorderThickness),
                    geometry);
            }

            RenderTargetBitmap bitmap = new(
                PlayerCursorSize,
                PlayerCursorSize,
                96.0,
                96.0,
                PixelFormats.Pbgra32);
            bitmap.Render(visual);

            int stride = PlayerCursorSize * 4;
            byte[] pixels = new byte[stride * PlayerCursorSize];
            bitmap.CopyPixels(pixels, stride, 0);
            return pixels;
        }

        private static StreamGeometry CreateCursorGeometry()
        {
            StreamGeometry geometry = new()
            {
                FillRule = FillRule.Nonzero
            };

            using StreamGeometryContext context = geometry.Open();
            context.BeginFigure(new Point(2.5, 1.5), isFilled: true, isClosed: true);
            context.LineTo(new Point(2.5, 25.0), isStroked: true, isSmoothJoin: true);
            context.LineTo(new Point(8.7, 18.7), isStroked: true, isSmoothJoin: true);
            context.LineTo(new Point(13.3, 30.5), isStroked: true, isSmoothJoin: true);
            context.LineTo(new Point(18.7, 28.4), isStroked: true, isSmoothJoin: true);
            context.LineTo(new Point(14.1, 16.8), isStroked: true, isSmoothJoin: true);
            context.LineTo(new Point(22.8, 16.8), isStroked: true, isSmoothJoin: true);
            geometry.Freeze();
            return geometry;
        }
    }
}
