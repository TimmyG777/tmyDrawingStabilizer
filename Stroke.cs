using System.Diagnostics;
using System.Runtime.InteropServices;

internal record Tuning(int Strength = 60, int Response = 55, int Limit = 24, int Corners = 65)
{
    public bool Valid => Strength is >= 0 and <= 100 && Response is >= 0 and <= 100
        && Limit is >= 1 and <= 80 && Corners is >= 0 and <= 100;
}

internal sealed class Stroke(Tuning settings)
{
    readonly AdaptiveStabilizer filter = new(12 * Math.Pow(.06, settings.Strength / 100d),
        .001 + settings.Response * .00022, 5);
    Point2D anchor, direction, output;
    double last;

    public Point2D Start(Point2D p, double t)
    {
        direction = default;
        last = t;
        filter.Reset(p, t);
        return output = anchor = p;
    }

    public Point2D Step(Point2D p, double t)
    {
        if (t - last > .16 || settings.Strength == 0) return Start(p, t);
        if (t <= last) return output;
        last = t;
        var next = filter.Update(p, t);
        var segment = p - anchor;
        if (segment.Magnitude >= 5)
        {
            var unit = segment / segment.Magnitude;
            double turn = direction.Magnitude == 0 ? 0 :
                Math.Clamp(.65 - unit.X * direction.X - unit.Y * direction.Y, 0, 1);
            if (turn > 0)
            {
                next = Point2D.Lerp(next, anchor, turn * settings.Corners / 100);
                filter.Reset(next, t);
            }
            direction = unit;
            anchor = p;
        }
        var gap = p - next;
        if (gap.Magnitude > settings.Limit)
            next = p - gap * (settings.Limit / gap.Magnitude);
        return output = next;
    }
}

// Only intercept physical left drags. Never suppress button transitions.
internal sealed class MouseAssist : IDisposable
{
    delegate nint Callback(int code, nint message, nint data);
    readonly Callback callback;
    nint hook;
    readonly System.Windows.Forms.Timer settle = new() { Interval = 15 };
    double lastMove;
    readonly nint owner;
    readonly Stroke stroke;
    bool dragging;
    Point2D target;
    public static double Now => (double)Stopwatch.GetTimestamp() / Stopwatch.Frequency;

    public MouseAssist(nint window, Tuning settings)
    {
        owner = window;
        stroke = new(settings);
        callback = Handle;
        hook = SetWindowsHookExW(14, callback, GetModuleHandleW(null), 0);
        if (hook == 0) throw new System.ComponentModel.Win32Exception();
        settle.Tick += Settle;
        settle.Start();
    }

    // Let the line catch up during pauses without moving after release.
    void Settle(object? sender, EventArgs args)
    {
        var now = Now;
        if (!dragging || now - lastMove < .018) return;
        if (GetAsyncKeyState(1) >= 0 || !GetCursorPos(out var cursor))
        {
            dragging = false;
            return;
        }
        var p = stroke.Step(target, now);
        int x = (int)Math.Round(p.X), y = (int)Math.Round(p.Y);
        if ((x != cursor.X || y != cursor.Y) && !Move(x, y, SystemInformation.VirtualScreen))
            dragging = false;
    }

    nint Handle(int code, nint message, nint data)
    {
        if (code >= 0 && (Marshal.ReadInt32(data, 12) & 1) == 0)
        {
            var point = Marshal.PtrToStructure<Point>(data);
            if (message == 0x201)
            {
                dragging = GetAncestor(WindowFromPoint(point), 3) != owner;
                lastMove = Now;
                target = stroke.Start(new(point.X, point.Y), lastMove);
            }
            else if (message == 0x202) dragging = false;
            else if (dragging && message == 0x200)
            {
                if (GetAsyncKeyState(1) >= 0 || !GetCursorPos(out var cursor))
                    dragging = false;
                else
                {
                    var area = SystemInformation.VirtualScreen;
                    target = new(Math.Clamp(target.X + point.X - cursor.X, area.Left, area.Right - 1),
                        Math.Clamp(target.Y + point.Y - cursor.Y, area.Top, area.Bottom - 1));
                    lastMove = Now;
                    var p = stroke.Step(target, lastMove);
                    int x = (int)Math.Round(p.X), y = (int)Math.Round(p.Y);
                    if ((cursor.X == x && cursor.Y == y) || Move(x, y, area)) return 1;
                    dragging = false;
                }
            }
        }
        return CallNextHookEx(0, code, message, data);
    }

    [StructLayout(LayoutKind.Sequential)]
    struct MouseInput
    {
        public int X, Y, Data, Flags, Time;
        public nuint Extra;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct Input { public int Type; public MouseInput Mouse; }

    static bool Move(int x, int y, Rectangle bounds)
    {
        var input = new Input
        {
            Mouse = new MouseInput
            {
                X = (int)((x - bounds.Left + .5) * 65536 / bounds.Width),
                Y = (int)((y - bounds.Top + .5) * 65536 / bounds.Height),
                Flags = 0xC001 // absolute move across the virtual desktop
            }
        };
        return SendInput(1, ref input, Marshal.SizeOf<Input>()) == 1;
    }

    public void Dispose()
    {
        settle.Dispose();
        if (hook != 0 && UnhookWindowsHookEx(hook)) hook = 0;
    }

    [DllImport("user32.dll")] static extern uint SendInput(uint count, ref Input input, int size);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] static extern bool GetCursorPos(out Point point);
    [DllImport("user32.dll")] static extern nint WindowFromPoint(Point point);
    [DllImport("user32.dll")] static extern nint GetAncestor(nint window, int mode);
    [DllImport("kernel32.dll")] static extern nint GetModuleHandleW(string? name);
    [DllImport("user32.dll", SetLastError = true)] static extern nint SetWindowsHookExW(int id, Callback cb, nint module, uint thread);
    [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(nint hook);
    [DllImport("user32.dll")] static extern nint CallNextHookEx(nint hook, int code, nint msg, nint data);
    [DllImport("user32.dll")] internal static extern bool RegisterHotKey(nint window, int id, uint modifiers, uint key);
    [DllImport("user32.dll")] internal static extern bool UnregisterHotKey(nint window, int id);
}

