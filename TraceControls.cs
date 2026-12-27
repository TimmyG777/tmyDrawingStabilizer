using System.ComponentModel;
using System.Drawing.Imaging;

internal sealed class TraceControls : Form
{
    private static readonly Color Background = Color.FromArgb(24, 28, 36);
    private static readonly Color Mint = Color.FromArgb(98, 230, 192);
    private readonly TraceOverlay _overlay = new();
    private readonly TrackBar _opacity = new() { Minimum = 0, Maximum = 100, Value = 40, TickStyle = TickStyle.None };
    private readonly TrackBar _scale = new() { Minimum = 10, Maximum = 200, Value = 100, TickStyle = TickStyle.None };
    private readonly NumericUpDown _x = new() { Minimum = -100000, Maximum = 100000, Increment = 10 };
    private readonly NumericUpDown _y = new() { Minimum = -100000, Maximum = 100000, Increment = 10 };
    private readonly Label _file = new() { AutoEllipsis = true };
    private readonly Label _opacityLabel = new(), _scaleLabel = new(), _status = new();
    private readonly Button _visibility = new(), _place = new();
    private readonly System.Windows.Forms.Timer _placement = new() { Interval = 1000 };
    private Bitmap? _image;
    private Size _baseSize, _renderedSize;
    private bool _shown, _updating;
    private int _countdown;

    public TraceControls(bool hotkeyAvailable = false)
    {
        Text = "tmy / Image tracing";
        BackColor = Background;
        ForeColor = Color.WhiteSmoke;
        Font = new Font("Segoe UI", 10);
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96, 96);
        ClientSize = new Size(438, 416);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.CenterParent;

        void Place(Control control, string text, int x, int y, int width, int height)
        {
            control.Text = text;
            control.SetBounds(x, y, width, height);
            if (control is Button button)
            {
                button.FlatStyle = FlatStyle.Flat;
                button.FlatAppearance.BorderSize = 0;
                button.BackColor = Color.FromArgb(49, 57, 72);
                button.Cursor = Cursors.Hand;
            }
            if (control is NumericUpDown number)
            {
                number.BackColor = Color.FromArgb(49, 57, 72);
                number.ForeColor = Color.WhiteSmoke;
            }
            Controls.Add(control);
        }

        Place(new Label { Font = new Font("Segoe UI", 17, FontStyle.Bold) }, "Image tracing", 18, 12, 270, 36);
        Place(new Label { ForeColor = Mint }, hotkeyAvailable ? "CLICK-THROUGH  /  CTRL + ALT + T" : "CLICK-THROUGH  /  ALWAYS ON TOP", 20, 50, 390, 23);
        var open = new Button();
        Place(open, "Open image...", 20, 84, 174, 36);
        open.BackColor = Mint;
        open.ForeColor = Background;
        open.Click += (_, _) => OpenImage();
        Place(_visibility, "Show overlay", 204, 84, 214, 36);
        _visibility.Click += (_, _) => ToggleOverlay();
        Place(_file, "No image loaded", 20, 129, 398, 25);
        Place(_opacityLabel, "", 20, 164, 398, 22);
        Place(_opacity, "", 18, 187, 400, 32);
        Place(_scaleLabel, "", 20, 228, 398, 22);
        Place(_scale, "", 18, 252, 400, 32);
        Place(new Label(), "X", 20, 294, 24, 28);
        Place(_x, "", 44, 291, 144, 30);
        Place(new Label(), "Y", 204, 294, 24, 28);
        Place(_y, "", 228, 291, 190, 30);
        var center = new Button();
        Place(center, "Center on monitor", 20, 332, 194, 34);
        center.Click += (_, _) => CenterOnMonitor();
        Place(_place, "Place at cursor (3s)", 224, 332, 194, 34);
        _place.Click += (_, _) => BeginPlacement();
        Place(_status, "Open an image, then draw in your usual app.", 20, 378, 398, 32);
        _opacity.ValueChanged += (_, _) => RefreshOverlay();
        _scale.ValueChanged += (_, _) => RefreshOverlay();
        _x.ValueChanged += (_, _) => RefreshOverlay();
        _y.ValueChanged += (_, _) => RefreshOverlay();
        _placement.Tick += (_, _) => PlacementTick();
        UpdateLabels();
        SetLoaded(false);
    }

    private void SetLoaded(bool loaded)
    {
        foreach (Control c in new Control[] { _visibility, _opacity, _scale, _x, _y, _place })
            c.Enabled = loaded;
    }

    internal static Bitmap LoadImage(string path)
    {
        // Decode and copy; the source file is never locked while tracing.
        using var image = Image.FromFile(path);
        if ((long)image.Width * image.Height > 48_000_000)
            throw new ArgumentException("Choose an image smaller than 48 megapixels.");
        return new Bitmap(image);
    }

    internal static Size FitSize(Size original, Size available, int percent)
    {
        double fit = Math.Min(1d, Math.Min((double)available.Width / original.Width,
            (double)available.Height / original.Height));
        double factor = fit * percent / 100d;
        factor = Math.Min(factor, Math.Min(8192d / original.Width, 8192d / original.Height));
        factor = Math.Min(factor, Math.Sqrt(15_900_000d / ((double)original.Width * original.Height)));
        return new Size(Math.Max(1, (int)Math.Round(original.Width * factor)),
            Math.Max(1, (int)Math.Round(original.Height * factor)));
    }

    private Size TargetSize() => _image == null ? Size.Empty : FitSize(_image.Size, _baseSize, _scale.Value);

    private void OpenImage()
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Choose an image to trace",
            Filter = "Images|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff|All files|*.*",
            CheckFileExists = true
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            Bitmap next = LoadImage(dialog.FileName);
            _image?.Dispose();
            _image = next;
            _renderedSize = Size.Empty;
            _file.Text = Path.GetFileName(dialog.FileName);
            Rectangle area = Screen.FromControl(this).WorkingArea;
            _baseSize = new Size((int)(area.Width * .85), (int)(area.Height * .85));
            _shown = true;
            _updating = true;
            _scale.Value = 100;
            _opacity.Value = 40;
            _updating = false;
            SetLoaded(true);
            CenterOnMonitor();
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException or OutOfMemoryException or System.Runtime.InteropServices.ExternalException)
        {
            _status.Text = "Could not open image: " + ex.Message;
        }
    }

    private void CenterOnMonitor()
    {
        if (_image == null) return;
        Rectangle area = Screen.FromControl(this).WorkingArea;
        Size size = TargetSize();
        SetPosition(new Point(area.Left + (area.Width - size.Width) / 2,
            area.Top + (area.Height - size.Height) / 2));
    }

    private void SetPosition(Point position)
    {
        _updating = true;
        _x.Value = Math.Clamp(position.X, (int)_x.Minimum, (int)_x.Maximum);
        _y.Value = Math.Clamp(position.Y, (int)_y.Minimum, (int)_y.Maximum);
        _updating = false;
        RefreshOverlay();
    }

    private void BeginPlacement()
    {
        if (_image == null) return;
        _countdown = 3;
        _place.Enabled = false;
        _place.Text = "Move cursor... 3";
        _placement.Start();
    }

    private void PlacementTick()
    {
        if (--_countdown > 0) { _place.Text = $"Move cursor... {_countdown}"; return; }
        _placement.Stop();
        _place.Enabled = true;
        _place.Text = "Place at cursor (3s)";
        Size size = TargetSize();
        Point cursor = Cursor.Position;
        SetPosition(new Point(cursor.X - size.Width / 2, cursor.Y - size.Height / 2));
    }

    public void ToggleOverlay()
    {
        if (_image == null) return;
        _shown = !_shown;
        RefreshOverlay();
    }

    private void UpdateLabels()
    {
        _opacityLabel.Text = $"Opacity   {_opacity.Value}%";
        Size size = TargetSize();
        _scaleLabel.Text = $"Scale   {_scale.Value}%   /   {size.Width} x {size.Height} px";
        _visibility.Text = _shown ? "Hide overlay" : "Show overlay";
    }

    private void RefreshOverlay()
    {
        if (_updating) return;
        UpdateLabels();
        if (_image == null || !_shown || _opacity.Value == 0)
        {
            _overlay.Hide();
            if (_image != null) _status.Text = "Overlay hidden. Use Show or raise opacity.";
            return;
        }

        try
        {
            Size size = TargetSize();
            if (_renderedSize != size)
            {
                _overlay.SetImage(_image, size);
                _renderedSize = size;
            }
            _overlay.Present(new Point((int)_x.Value, (int)_y.Value), _opacity.Value);
            _status.Text = "Tracing active. Clicks pass through.";
        }
        catch (Exception ex) when (ex is Win32Exception or ArgumentException or OutOfMemoryException or System.Runtime.InteropServices.ExternalException)
        {
            _overlay.Hide();
            _shown = false;
            UpdateLabels();
            _status.Text = "Overlay error: " + ex.Message;
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _placement.Dispose();
            _overlay.Dispose();
            _image?.Dispose();
        }
        base.Dispose(disposing);
    }
}
