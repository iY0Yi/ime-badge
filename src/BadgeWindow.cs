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
    private readonly Timer _animationTimer = new Timer { Interval = 15 };
    private readonly System.Diagnostics.Stopwatch _animationClock = new System.Diagnostics.Stopwatch();
    private Point _anchor;
    private Point _startOffset, _overshoot;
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

        _animationTimer.Tick += delegate {
            UpdateAnimation();
        };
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
    public void ShowBadge(Point location, ImeMode mode, Rectangle caret = default(Rectangle))
    {
        _fadeTimer.Stop();
        _fadeElapsedMs = 0;
        StopAnimation();
        bool animate = _settings.Easing != AttentionEasing.None &&
            _settings.AnimationDurationMs > 0 && _settings.AnimationDistancePx > 0;
        // 最初の描画から開始位置を使い、所定位置が一瞬見えるのを防ぐ。
        if (animate) { UpdateAnchor(location, caret); }
        Location = animate ? PositionAt(0) : location;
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
        if (animate)
        {
            _animationClock.Restart();
            _animationTimer.Start();
        }
    }

    private void UpdateAnimation()
    {
        long elapsed = _animationClock.ElapsedMilliseconds;
        Location = PositionAt(elapsed);
        if (elapsed >= _settings.AnimationDurationMs) { StopAnimation(); }
    }

    private Point PositionAt(long elapsed)
    {
        return AnimationPosition(_anchor, _startOffset, _settings.Easing, elapsed,
            _settings.AnimationDurationMs, _overshoot);
    }

    internal static Point AnimationPosition(Point anchor, Point startOffset, AttentionEasing mode,
        long elapsed, int duration, Point overshoot = default(Point))
    {
        if (duration <= 0 || elapsed >= duration || mode == AttentionEasing.None) return anchor;
        double t = Math.Max(0, elapsed) / (double)duration;
        double remaining = 1 - t;
        Point offset = startOffset;
        switch (mode)
        {
            case AttentionEasing.Bounce:
                // 1/4 で所定位置を通過し、1/2 で最も遠くまで進み、終了時に所定位置に戻る。
                remaining *= remaining * (1 - 4 * t);
                if (remaining < 0)
                {
                    offset = overshoot;
                    remaining *= -4;
                }
                break;
            case AttentionEasing.EaseIn: remaining = 1 - t * t; break;
            case AttentionEasing.EaseOut: remaining *= remaining; break;
            case AttentionEasing.EaseInOut: remaining = 1 - t * t * (3 - 2 * t); break;
        }
        return new Point(anchor.X + (int)Math.Round(offset.X * remaining),
            anchor.Y + (int)Math.Round(offset.Y * remaining));
    }

    private void UpdateAnchor(Point location, Rectangle caret)
    {
        _anchor = location;
        Rectangle badge = new Rectangle(location, BadgeSize);
        Rectangle area = Screen.FromPoint(location).WorkingArea;
        int distance = _settings.AnimationDistancePx;
        // 開始位置は進行方向の反対側。通過後の余白は独立に制限する。
        _startOffset = AnimationTravel(badge, area, caret, _settings.Direction, distance, true);
        _overshoot = _settings.Easing == AttentionEasing.Bounce
            ? AnimationTravel(badge, area, caret, _settings.Direction, Math.Max(1, distance / 4))
            : Point.Empty;
    }

    internal static Point AnimationTravel(Rectangle badge, Rectangle area, Rectangle caret,
        AnimationDirection direction, int distance, bool opposite = false)
    {
        bool vertical = direction == AnimationDirection.Up || direction == AnimationDirection.Down;
        bool reverse = direction == AnimationDirection.Up || direction == AnimationDirection.Left;
        if (opposite) reverse = !reverse;
        int start = vertical ? badge.Top : badge.Left;
        int end = vertical ? badge.Bottom : badge.Right;
        int near = vertical ? caret.Top : caret.Left;
        int far = vertical ? caret.Bottom : caret.Right;
        int low = vertical ? area.Top : area.Left;
        int high = vertical ? area.Bottom : area.Right;
        bool overlaps = vertical ? badge.Left < caret.Right && badge.Right > caret.Left
            : badge.Top < caret.Bottom && badge.Bottom > caret.Top;
        // 上端で下側に反転した場合は、横にずれていても入力行を越えない。
        if (!caret.IsEmpty && far <= start && (vertical || overlaps)) low = Math.Max(low, far);
        if (!caret.IsEmpty && near >= end && overlaps) high = Math.Min(high, near);
        long space = reverse ? (long)start - low : (long)high - end;
        int delta = (int)Math.Max(0, Math.Min(distance, space)) * (reverse ? -1 : 1);
        return vertical ? new Point(0, delta) : new Point(delta, 0);
    }

    private void StopAnimation()
    {
        _animationTimer.Stop();
        _animationClock.Reset();
    }

    public void MoveBadge(Point location, Rectangle caret = default(Rectangle))
    {
        if (Visible)
        {
            if (_animationTimer.Enabled)
            {
                UpdateAnchor(location, caret);
                UpdateAnimation();
            }
            else { Location = location; }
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
        if (_animationTimer.Enabled)
        {
            StopAnimation();
            Location = _anchor;
        }
        _fadeTimer.Start();
    }

    public void HideNow()
    {
        StopAnimation();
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
            _animationTimer.Dispose();
            if (_fadeTimer != null) { _fadeTimer.Dispose(); }
            ReleaseBitmap();
        }
        base.Dispose(disposing);
    }
}
