using System.Runtime.InteropServices;
using System.Drawing.Imaging;

internal static class TraceChecks
{
    public static void Run()
    {
        using (var controls = new TraceControls())
        using (var preview = new Bitmap(controls.Width, controls.Height))
            controls.DrawToBitmap(preview, new Rectangle(Point.Empty, preview.Size));
        if (TraceControls.FitSize(new Size(1920, 1080), new Size(960, 540), 50) != new Size(480, 270))
            throw new InvalidOperationException("Trace aspect ratio");
        var large = TraceControls.FitSize(new Size(16000, 16000), new Size(8000, 8000), 200);
        if ((long)large.Width * large.Height > 16_000_000)
            throw new InvalidOperationException("Trace pixel budget");

        string path = Path.Combine(Path.GetTempPath(), $"tmy-trace-{Guid.NewGuid():N}.png");
        try
        {
            using (var png = new Bitmap(24, 24, PixelFormat.Format32bppArgb))
            {
                using var g = Graphics.FromImage(png);
                g.Clear(Color.FromArgb(170, 255, 70, 35));
                png.Save(path, ImageFormat.Png);
            }
            using var image = TraceControls.LoadImage(path);
            File.Delete(path); // must not keep the source locked
            if (image.Width != 24 || image.GetPixel(5, 5).A != 170)
                throw new InvalidOperationException("Trace alpha or file loading");

            // Exercise a real layered HWND without sending mouse or keyboard input.
            // Two tiny temporary test windows are shown without activating them.
            Rectangle screen = Screen.PrimaryScreen!.WorkingArea;
            Point location = new(screen.Left + screen.Width / 2, screen.Top + screen.Height / 2);
            using var target = new TestTarget(location);
            nint foreground = GetForegroundWindow();
            using var overlay = new TraceOverlay();
            overlay.SetImage(image, new Size(24, 24));
            overlay.Present(location, 40);
            if (!IsWindowVisible(overlay.Handle) || (GetWindowLongW(overlay.Handle, -20) & TraceOverlay.ExtendedStyles) != TraceOverlay.ExtendedStyles)
                throw new InvalidOperationException("Trace window styles");
            if (WindowFromPoint(new Point(location.X + 12, location.Y + 12)) != target.Handle)
                throw new InvalidOperationException("Trace input pass-through");
            if (GetForegroundWindow() != foreground)
                throw new InvalidOperationException("Trace stole focus");

            overlay.SetImage(image, new Size(36, 18));
            overlay.Present(location, 80);
            if (!GetWindowRect(overlay.Handle, out var rect) || rect.Right - rect.Left != 36 || rect.Bottom - rect.Top != 18)
                throw new InvalidOperationException("Trace resize");
            overlay.Hide();
            if (IsWindowVisible(overlay.Handle))
                throw new InvalidOperationException("Trace hide");
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    private sealed class TestTarget : NativeWindow, IDisposable
    {
        public TestTarget(Point location)
        {
            CreateHandle(new CreateParams
            {
                Style = unchecked((int)0x80000000),
                ExStyle = 0x08000088,
                X = location.X, Y = location.Y, Width = 48, Height = 48
            });
            ShowWindow(Handle, 4);
        }
        public void Dispose() => DestroyHandle();
    }

    [StructLayout(LayoutKind.Sequential)] private struct Rect { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] private static extern nint WindowFromPoint(Point point);
    [DllImport("user32.dll")] private static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] private static extern bool ShowWindow(nint hwnd, int command);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(nint hwnd);
    [DllImport("user32.dll")] private static extern int GetWindowLongW(nint hwnd, int index);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(nint hwnd, out Rect rect);
}