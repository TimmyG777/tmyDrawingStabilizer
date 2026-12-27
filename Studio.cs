using System.Text.Json;

internal sealed class Studio : Form
{
    static readonly string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "tmy-DrawingStabilizer");
    static readonly string file = Path.Combine(folder, "settings.json");
    static readonly Color mint = Color.FromArgb(98, 230, 192);
    readonly Button toggle = new();
    readonly Pad pad = new();
    readonly Label status = new();
    readonly List<TrackBar> bars = [];
    MouseAssist? assist;
    bool shortcut, traceShortcut;
    TraceControls? traceControls;
    Tuning current = new();

    [STAThread]
    static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        if (args.Contains("--self-test"))
        {
            try { Check(); TraceChecks.Run(); }
            catch (Exception ex)
            {
                // Optional report path supports automated checks of the WinExe entry point.
                int report = Array.IndexOf(args, "--test-report");
                if (report >= 0 && report + 1 < args.Length) File.WriteAllText(args[report + 1], ex.ToString());
                Environment.ExitCode = 1;
            }
            return;
        }
        using var single = new Mutex(true, "Local\\tmyDrawingStabilizer", out bool first);
        if (first) Application.Run(new Studio());
    }

    public Studio()
    {
        Text = "tmy  /  Drawing Suite";
        BackColor = Color.FromArgb(24, 28, 36);
        ForeColor = Color.WhiteSmoke;
        Font = new Font("Segoe UI", 10);
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96, 96);
        ClientSize = new(800, 490);
        MinimumSize = Size;
        StartPosition = FormStartPosition.CenterScreen;
        try
        {
            if (File.Exists(file) && JsonSerializer.Deserialize<Tuning>(File.ReadAllText(file)) is { Valid: true } saved)
                current = saved;
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        { status.Text = "Could not load settings. Using Balanced."; }

        void Place(Control c, string title, int x, int y, int w, int h)
        {
            c.Text = title;
            c.SetBounds(x, y, w, h);
            if (c is Button b)
            {
                b.FlatStyle = FlatStyle.Flat;
                b.FlatAppearance.BorderSize = 0;
                b.BackColor = Color.FromArgb(49, 57, 72);
                b.Cursor = Cursors.Hand;
            }
            Controls.Add(c);
        }
        Place(new Label { Font = new Font("Segoe UI", 18, FontStyle.Bold) }, "Drawing suite", 22, 15, 300, 44);
        var tracing = new Button();
        Place(tracing, "Image tracing", 330, 16, 172, 40);
        tracing.Click += (_, _) => OpenTracing();
        Place(toggle, "Enable desktop smoothing", 520, 16, 256, 40);
        toggle.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        toggle.Click += (_, _) => Switch();
        Place(status, status.Text, 24, 65, 750, 30);
        Place(new Label { ForeColor = mint }, "PRESETS", 24, 108, 250, 24);
        int index = 0;
        foreach (var (name, profile) in new[] { ("Sketch", new Tuning(30, 85, 10, 85)), ("Balanced", new Tuning()), ("Ink", new Tuning(88, 28, 44, 50)) })
        {
            var button = new Button();
            Place(button, name, 24 + index++ * 94, 137, 89, 34);
            button.Click += (_, _) =>
            {
                int i = 0;
                foreach (var value in new[] { profile.Strength, profile.Response, profile.Limit, profile.Corners })
                    bars[i++].Value = value;
            };
        }
        void Slider(string title, int value, int min = 0, int max = 100)
        {
            int y = 191 + bars.Count * 69;
            var label = new Label();
            var bar = new TrackBar { Minimum = min, Maximum = max, Value = value, TickStyle = TickStyle.None, AutoSize = false };
            bars.Add(bar);
            void ShowValue() => label.Text = title + "    " + bar.Value + (min == 1 ? " px" : "%");
            Place(label, "", 24, y, 275, 24);
            Place(bar, "", 15, y + 24, 290, 36);
            ShowValue();
            bar.ValueChanged += (_, _) =>
            {
                ShowValue();
                current = new(bars[0].Value, bars[1].Value, bars[2].Value, bars[3].Value);
                pad.Replay(current);
                if (assist != null) { Switch(); Switch(); }
            };
        }
        Slider("Smoothing", current.Strength);
        Slider("Speed response", current.Response);
        Slider("Maximum lag", current.Limit, 1, 80);
        Slider("Corner recovery", current.Corners);
        Place(new Label { ForeColor = mint }, "PREVIEW    /    Mint stroke · Gray input", 325, 109, 360, 25);
        var clear = new Button();
        Place(clear, "Clear", 696, 100, 80, 31);
        clear.Anchor = toggle.Anchor;
        clear.Click += (_, _) => pad.Clear();
        Place(pad, "", 325, 141, 451, 298);
        pad.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        pad.Replay(current);
        Place(new Label { Anchor = AnchorStyles.Left | AnchorStyles.Bottom }, "Drag here to test. Adjust sliders to replay your stroke.", 325, 449, 465, 32);
        toggle.BackColor = mint;
        toggle.ForeColor = BackColor;
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        shortcut = MouseAssist.RegisterHotKey(Handle, 1, 0x4003, 0x53);
        traceShortcut = MouseAssist.RegisterHotKey(Handle, 2, 0x4003, 0x54);
        if (status.Text == "") ShowStatus();
    }
    void OpenTracing()
    {
        if (traceControls is { IsDisposed: false })
        {
            if (traceControls.WindowState == FormWindowState.Minimized) traceControls.WindowState = FormWindowState.Normal;
            traceControls.Activate();
            return;
        }
        traceControls = new TraceControls(traceShortcut);
        traceControls.FormClosed += (_, _) => traceControls = null;
        traceControls.Show(this);
    }

    void ShowStatus() => status.Text = (assist == null ? "Desktop off   /   Preview active" : "Desktop on   /   All external left-button drags")
        + (shortcut ? "      ·      Ctrl + Alt + S to toggle" : "      ·      Shortcut unavailable");
    void Switch()
    {
        if (assist != null) { assist.Dispose(); assist = null; }
        else try { assist = new(Handle, current); }
            catch (System.ComponentModel.Win32Exception ex) { status.Text = ex.Message; return; }
        toggle.Text = assist == null ? "Enable desktop smoothing" : "Disable desktop smoothing";
        toggle.BackColor = assist == null ? mint : Color.LightSalmon;
        ShowStatus();
    }
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x312)
        {
            if (m.WParam == 1) { Switch(); return; }
            if (m.WParam == 2) { traceControls?.ToggleOverlay(); return; }
        }
        base.WndProc(ref m);
    }
    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        assist?.Dispose();
        if (shortcut) MouseAssist.UnregisterHotKey(Handle, 1);
        if (traceShortcut) MouseAssist.UnregisterHotKey(Handle, 2);
        traceControls?.Dispose();
        try
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(file, JsonSerializer.Serialize(current));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        { MessageBox.Show(ex.Message, "Could not save settings"); }
        base.OnFormClosed(e);
    }

    static void Check()
    {
        using var form = new Studio();
        foreach (var bar in form.bars) bar.Value = bar.Maximum;
        using var bmp = new Bitmap(form.pad.Width, form.pad.Height);
        form.pad.DrawToBitmap(bmp, form.pad.ClientRectangle);
        var bypass = new Stroke(new(0));
        bypass.Start(default, 0);
        if (bypass.Step(new(37, 9), .01) != new Point2D(37, 9)) throw new Exception("Bypass");
        foreach (int hz in new[] { 60, 125, 500, 1000 })
        {
            var stroke = new Stroke(new());
            stroke.Start(default, 0);
            double noise = 0;
            for (int i = 1; i <= hz; i++)
            {
                var p = new Point2D(i * 300d / hz, i % 2 == 0 ? 3 : -3);
                var q = stroke.Step(p, (double)i / hz);
                if (!((p - q).Magnitude <= 24.001)) throw new Exception("Lag");
                noise += Math.Abs(q.Y);
            }
            if (noise / hz >= 1.6 || stroke.Step(new(400, 40), 2) != new Point2D(400, 40))
                throw new Exception("Filter");
        }
    }
}

internal sealed class Pad : Panel
{
    readonly List<(Point2D p, double t)> samples = [];
    readonly List<PointF> smooth = [];
    Stroke stroke = new(new());
    public Pad()
    {
        DoubleBuffered = true;
        BackColor = Color.FromArgb(15, 18, 25);
        Cursor = Cursors.Cross;
        for (int i = 0; i < 200; i++)
            samples.Add((new(22 + i * 2, 145 + 73 * Math.Sin(i * .053) + 5 * Math.Sin(i * 1.8)), i * .009));
    }
    public void Clear() { samples.Clear(); smooth.Clear(); Invalidate(); }
    public void Replay(Tuning settings)
    {
        stroke = new(settings);
        smooth.Clear();
        foreach (var s in samples) Append(s.p, s.t);
        Invalidate();
    }
    void Append(Point2D p, double t)
    {
        var q = smooth.Count == 0 ? stroke.Start(p, t) : stroke.Step(p, t);
        smooth.Add(new((float)q.X, (float)q.Y));
    }
    void Add(Point point)
    {
        var p = new Point2D(point.X, point.Y);
        var t = MouseAssist.Now;
        samples.Add((p, t));
        Append(p, t);
        Invalidate();
    }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Left) { Clear(); Capture = true; Add(e.Location); }
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (Capture && e.Button == MouseButtons.Left) Add(e.Location);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        using var dot = new SolidBrush(Color.FromArgb(46, 53, 66));
        for (int x = 16; x < Width; x += 20)
            for (int y = 16; y < Height; y += 20) g.FillRectangle(dot, x, y, 2, 2);
        if (samples.Count < 2) return;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using var raw = new Pen(Color.SlateGray, 1.4f);
        using var ink = new Pen(Color.FromArgb(98, 230, 192), 3) { LineJoin = System.Drawing.Drawing2D.LineJoin.Round };
        g.DrawLines(raw, samples.Select(s => new PointF((float)s.p.X, (float)s.p.Y)).ToArray());
        g.DrawLines(ink, smooth.ToArray());
    }
}

