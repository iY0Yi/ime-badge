using System;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;

public class BadgeWindow : Form
{
    private const int WS_EX_NOACTIVATE = 0x08000000;
    private const int WS_EX_TOOLWINDOW = 0x00000080;
    private const int WS_EX_TRANSPARENT = 0x00000020;
    private const int WS_EX_LAYERED = 0x00080000;

    private readonly Settings _settings;
    private readonly Timer _fadeTimer;
    private IntPtr _bitmap;
    private long _fadeElapsedMs;

    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams cp = base.CreateParams;
            cp.ExStyle |= WS_EX_NOACTIVATE;
            cp.ExStyle |= WS_EX_TOOLWINDOW;
            cp.ExStyle |= WS_EX_TRANSPARENT;
            cp.ExStyle |= WS_EX_LAYERED;
            return cp;
        }
    }

    protected override bool ShowWithoutActivation
    {
        get { return true; }
    }

    public BadgeWindow(Settings settings)
    {
        _settings = settings;
        // PerMonitorV2 宣言下では WinForms の自動スケールが物理ピクセル座標と二重になる
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        Size = new Size(settings.BadgeWidth, settings.BadgeHeight);

        _fadeTimer = new Timer();
        _fadeTimer.Interval = 30;
        _fadeTimer.Tick += OnFadeTick;
    }

    public Size BadgeSize
    {
        get { return Size; }
    }

    /// <summary>
    /// 表示する。いつ消すかは BadgeStateMachine が決めるので、ここでは時間を数えない。
    /// </summary>
    public void ShowBadge(Point location, ImeMode mode)
    {
        _fadeTimer.Stop();
        _fadeElapsedMs = 0;
        Location = location;
        using (Graphics target = CreateGraphics())
        using (Bitmap image = BadgeRenderer.Render(_settings, mode, target.DpiY))
        {
            ReleaseBitmap();
            _bitmap = image.GetHbitmap(Color.FromArgb(0));
        }
        if (!Present(_settings.Opacity))
        {
            HideNow();
            return;
        }
        if (!Visible)
        {
            Show();
        }
    }

    public void MoveBadge(Point location)
    {
        if (Visible)
        {
            Location = location;
        }
    }

    /// <summary>フェードアウトを開始する。既にフェード中なら何もしない。</summary>
    public void FadeOut()
    {
        if (!Visible)
        {
            return;
        }
        if (_settings.FadeDurationMs <= 0)
        {
            HideNow();
            return;
        }
        if (_fadeTimer.Enabled)
        {
            return;
        }
        _fadeElapsedMs = 0;
        _fadeTimer.Start();
    }

    public void HideNow()
    {
        _fadeTimer.Stop();
        _fadeElapsedMs = 0;
        if (Visible)
        {
            Hide();
        }
    }

    private void OnFadeTick(object sender, EventArgs e)
    {
        _fadeElapsedMs += _fadeTimer.Interval;
        double ratio = 1.0 - ((double)_fadeElapsedMs / _settings.FadeDurationMs);
        if (ratio <= 0.0)
        {
            HideNow();
            return;
        }
        if (!Present(_settings.Opacity * ratio)) { HideNow(); }
    }

    // Form.Opacity は SetLayeredWindowAttributes を使い、ピクセル単位の透過と併用できない。
    [StructLayout(LayoutKind.Sequential)]
    private struct BlendFunction
    {
        public byte BlendOp, BlendFlags, SourceConstantAlpha, AlphaFormat;
    }

    [DllImport("user32.dll")]
    private static extern bool UpdateLayeredWindow(IntPtr window, IntPtr screen, ref Point position,
        ref Size size, IntPtr source, ref Point origin, int key, ref BlendFunction blend, int flags);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateCompatibleDC(IntPtr dc);

    [DllImport("gdi32.dll")]
    private static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr obj);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteDC(IntPtr dc);

    private bool Present(double opacity)
    {
        IntPtr dc = CreateCompatibleDC(IntPtr.Zero);
        if (dc == IntPtr.Zero) { return false; }
        IntPtr previous = SelectObject(dc, _bitmap);
        try
        {
            if (previous == IntPtr.Zero) { return false; }
            Point position = Location;
            Point origin = Point.Empty;
            Size size = BadgeSize;
            BlendFunction blend = new BlendFunction();
            blend.SourceConstantAlpha = (byte)Math.Round(255 * opacity);
            blend.AlphaFormat = 1; // AC_SRC_ALPHA
            return UpdateLayeredWindow(Handle, IntPtr.Zero, ref position, ref size,
                dc, ref origin, 0, ref blend, 2); // ULW_ALPHA
        }
        finally
        {
            if (previous != IntPtr.Zero) { SelectObject(dc, previous); }
            DeleteDC(dc);
        }
    }

    private void ReleaseBitmap()
    {
        if (_bitmap == IntPtr.Zero) { return; }
        DeleteObject(_bitmap);
        _bitmap = IntPtr.Zero;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            if (_fadeTimer != null) { _fadeTimer.Dispose(); }
            ReleaseBitmap();
        }
        base.Dispose(disposing);
    }
}
