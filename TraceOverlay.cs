using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

// A top-level layered window, independent of the suite's controls.
// WS_EX_TRANSPARENT + WS_EX_LAYERED passes input to other applications.
internal sealed class TraceOverlay : NativeWindow, IDisposable
{
    internal const int ExtendedStyles = 0x00080000 | 0x00000020 | 0x08000000
        | 0x00000080 | 0x00000008; // layered, transparent, no activate, tool, topmost

    private nint _dc, _bitmap, _previousBitmap;
    private Size _size;
    private bool _visible;

    public TraceOverlay()
    {
        CreateHandle(new CreateParams
        {
            Caption = "tmy tracing overlay",
            Style = unchecked((int)0x80000000), // WS_POPUP
            ExStyle = ExtendedStyles,
            Width = 1,
            Height = 1
        });
    }

    public void SetImage(Image image, Size size)
    {
        if (size.Width < 1 || size.Height < 1 || (long)size.Width * size.Height > 16_000_000)
            throw new ArgumentOutOfRangeException(nameof(size));

        // Scale into a premultiplied BGRA surface, as required by UpdateLayeredWindow.
        using var scaled = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb);
        using (var graphics = Graphics.FromImage(scaled))
        {
            graphics.CompositingMode = CompositingMode.SourceCopy;
            graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            using var attributes = new ImageAttributes();
            attributes.SetWrapMode(WrapMode.TileFlipXY);
            graphics.DrawImage(image, new Rectangle(Point.Empty, size), 0, 0,
                image.Width, image.Height, GraphicsUnit.Pixel, attributes);
        }

        nint dc = CreateCompatibleDC(0), bitmap = 0, previous = 0;
        if (dc == 0) throw new Win32Exception();
        try
        {
            var info = new BitmapInfo
            {
                HeaderSize = 40, Width = size.Width, Height = -size.Height,
                Planes = 1, BitsPerPixel = 32
            };
            bitmap = CreateDIBSection(dc, ref info, 0, out nint pixels, 0, 0);
            if (bitmap == 0 || pixels == 0) throw new Win32Exception();
            previous = SelectObject(dc, bitmap);
            if (previous == 0 || previous == -1) throw new Win32Exception();

            var data = scaled.LockBits(new Rectangle(Point.Empty, size), ImageLockMode.ReadOnly,
                PixelFormat.Format32bppPArgb);
            try
            {
                int rowBytes = size.Width * 4;
                byte[] row = new byte[rowBytes];
                for (int y = 0; y < size.Height; y++)
                {
                    Marshal.Copy(data.Scan0 + y * data.Stride, row, 0, rowBytes);
                    Marshal.Copy(row, 0, pixels + y * rowBytes, rowBytes);
                }
            }
            finally { scaled.UnlockBits(data); }

            ReleaseSurface();
            _dc = dc; _bitmap = bitmap; _previousBitmap = previous; _size = size;
            dc = bitmap = previous = 0;
        }
        finally
        {
            if (dc != 0 && previous != 0 && previous != -1) SelectObject(dc, previous);
            if (bitmap != 0) DeleteObject(bitmap);
            if (dc != 0) DeleteDC(dc);
        }
    }

    public void Present(Point position, int opacity)
    {
        if (_dc == 0) return;
        var size = _size;
        Point source = Point.Empty;
        var blend = new BlendFunction { Alpha = (byte)Math.Round(Math.Clamp(opacity, 0, 100) * 255d / 100), Format = 1 };
        if (!UpdateLayeredWindow(Handle, 0, ref position, ref size, _dc, ref source, 0, ref blend, 2))
            throw new Win32Exception();
        if (!_visible)
        {
            ShowWindow(Handle, 4); // SW_SHOWNOACTIVATE
            _visible = true;
        }
    }

    public void Hide()
    {
        if (_visible) ShowWindow(Handle, 0);
        _visible = false;
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x84) { m.Result = -1; return; } // HTTRANSPARENT, additional safeguard
        if (m.Msg == 0x21) { m.Result = 3; return; } // MA_NOACTIVATE
        base.WndProc(ref m);
    }

    private void ReleaseSurface()
    {
        if (_dc != 0)
        {
            SelectObject(_dc, _previousBitmap);
            DeleteObject(_bitmap);
            DeleteDC(_dc);
            _dc = _bitmap = _previousBitmap = 0;
        }
    }

    public void Dispose()
    {
        Hide();
        ReleaseSurface();
        if (Handle != 0) DestroyHandle();
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfo
    {
        public uint HeaderSize;
        public int Width, Height;
        public ushort Planes, BitsPerPixel;
        public uint Compression, ImageSize;
        public int XPixelsPerMeter, YPixelsPerMeter;
        public uint ColorsUsed, ColorsImportant, FirstColor;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct BlendFunction
    {
        public byte Operation, Flags, Alpha, Format;
    }

    [DllImport("gdi32.dll", SetLastError = true)] private static extern nint CreateCompatibleDC(nint dc);
    [DllImport("gdi32.dll", SetLastError = true)] private static extern nint CreateDIBSection(nint dc, ref BitmapInfo info, uint usage, out nint pixels, nint section, uint offset);
    [DllImport("gdi32.dll", SetLastError = true)] private static extern nint SelectObject(nint dc, nint obj);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(nint obj);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(nint dc);
    [DllImport("user32.dll")] private static extern bool ShowWindow(nint hwnd, int command);
    [DllImport("user32.dll", SetLastError = true)] private static extern bool UpdateLayeredWindow(nint hwnd, nint destinationDc, ref Point destination, ref Size size, nint sourceDc, ref Point source, uint colorKey, ref BlendFunction blend, uint flags);
}
