using System;
using System.Diagnostics;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;

public class BadgeEventArgs : EventArgs
{
    public Rectangle Caret;
    public ImeMode Mode;

    public BadgeEventArgs(Rectangle caret, ImeMode mode)
    {
        Caret = caret;
        Mode = mode;
    }
}

public class InputContextWatcher : IDisposable
{
    private const int MaxImeFailures = 3;
    private static readonly int OwnProcessId = Process.GetCurrentProcess().Id;

    private readonly Timer _timer;
    private readonly BadgeStateMachine _machine;
    private readonly FocusHook _focusHook;
    private readonly Stopwatch _clock;
    private ImeMode _lastMode;
    private int _imeFailures;
    private readonly Settings _settings;
    private int _pid;
    private AppRule _rule;
    private int _generation;
    private bool _reading;
    private long _started;
    private IntPtr _readingWindow;
    private const int MaxSampleAgeMs = 500;

    private struct Reading
    {
        public bool HasCaret;
        public Rectangle Caret;
        public bool HasMode;
        public ImeMode Mode;
    }

    public event EventHandler<BadgeEventArgs> ShowRequested;
    public event EventHandler<BadgeEventArgs> MoveRequested;
    public event EventHandler FadeRequested;
    public event EventHandler HideNowRequested;

    public InputContextWatcher(Settings settings)
    {
        _settings = settings;
        _machine = new BadgeStateMachine(settings);
        _focusHook = new FocusHook();
        _clock = Stopwatch.StartNew();
        _lastMode = ImeMode.Unknown;
        _imeFailures = 0;
        _timer = new Timer();
        _timer.Interval = settings.PollIntervalMs;
        _timer.Tick += OnTick;
    }

    /// <summary>
    /// フォーカス移動検知(EVENT_OBJECT_FOCUS フック)が有効かどうか。
    /// false の場合、キャレット移動を伴わないフォーカス変更ではバッジが再表示されない。
    /// </summary>
    public bool HookInstalled
    {
        get { return _focusHook.IsInstalled; }
    }

    public void Start()
    {
        _timer.Start();
    }

    public void Stop()
    {
        _timer.Stop();
        _generation++;
        _machine.Reset();
        _pid = 0;
        Raise(HideNowRequested);
    }

    private void Apply(Sample s)
    {
        BadgeAction action = _machine.Next(s, _clock.ElapsedMilliseconds);
#if CARET_PROBE
        if (!_reading) CaretProbe.Report(s, action);
#endif
        switch (action)
        {
            case BadgeAction.Show:
                if (ShowRequested != null)
                {
                    ShowRequested(this, new BadgeEventArgs(s.Caret, s.Mode));
                }
                break;
            case BadgeAction.Move:
                if (MoveRequested != null)
                {
                    MoveRequested(this, new BadgeEventArgs(s.Caret, s.Mode));
                }
                break;
            case BadgeAction.Fade:
                Raise(FadeRequested);
                break;
            case BadgeAction.HideNow:
                Raise(HideNowRequested);
                break;
        }
    }

    private void Raise(EventHandler h)
    {
        if (h != null)
        {
            h(this, EventArgs.Empty);
        }
    }

    // 外部プロセスの MSAA/UIA と IME は応答待ちになり得る。
    // 取得は一度に 1 件。状態の更新とウィンドウ操作は UI スレッドで行う。
    private static Reading Read(IntPtr focus, bool allowFallback)
    {
        Reading result = new Reading();
        result.HasCaret = CaretLocator.TryGetCaret(focus, out result.Caret, allowFallback);
        if (result.HasCaret)
        {
            result.HasMode = ImeReader.TryRead(focus, out result.Mode);
        }
        return result;
    }

    private async void OnTick(object sender, EventArgs e)
    {
        if (_reading)
        {
            // 読み取り中はフォーカスイベントを次の取得のために残す。
            if (_focusHook.HasPendingChange || NativeMethods.GetForegroundWindow() != _readingWindow ||
                _clock.ElapsedMilliseconds - _started >= MaxSampleAgeMs)
            {
                Apply(new Sample());
            }
            return;
        }

        Sample s = new Sample();
        s.FocusChanged = _focusHook.ConsumeFocusChanged();
        IntPtr fg = NativeMethods.GetForegroundWindow();
        int pid;
        IntPtr focus = NativeMethods.GetFocusWindow(fg, out pid);
#if CARET_PROBE
        if (!CaretProbe.Begin(pid)) { Apply(s); return; }
#endif
        if (pid != _pid)
        {
            _pid = pid;
            _lastMode = ImeMode.Unknown;
            _imeFailures = 0;
            s.FocusChanged = true;
            _rule = ResolveRule(pid);
        }
        s.Rule = _rule;
        if (pid == 0 || pid == OwnProcessId || (_rule & AppRule.Exclude) != 0)
        {
            Apply(s);
            return;
        }

        int generation = _generation;
        bool fallback = (_rule & AppRule.CaretOnly) == 0;
        _reading = true;
        _readingWindow = fg;
        _started = _clock.ElapsedMilliseconds;
        Reading result;
        try
        {
            result = await Task.Run(() => Read(focus, fallback));
        }
        finally { _reading = false; }

        // 一時停止・再開や設定の再読み込みをまたいだ結果は破棄する。
        if (generation != _generation) return;
        int currentPid;
        if (!result.HasCaret || _focusHook.HasPendingChange ||
            _clock.ElapsedMilliseconds - _started >= MaxSampleAgeMs ||
            NativeMethods.GetForegroundWindow() != fg ||
            NativeMethods.GetFocusWindow(fg, out currentPid) != focus || currentPid != pid)
        {
            Apply(s);
            return;
        }

        if (result.HasMode)
        {
            _imeFailures = 0;
            _lastMode = result.Mode;
        }
        else if (++_imeFailures >= MaxImeFailures)
        {
            Apply(s);
            return;
        }
        s.HasCaret = true;
        s.Caret = result.Caret;
        s.Mode = _lastMode;
        Apply(s);
    }

    private AppRule ResolveRule(int pid)
    {
        if (pid == 0 || pid == OwnProcessId || _settings.Apps.Count == 0) { return AppRule.Default; }
        try
        {
            using (Process process = Process.GetProcessById(pid))
            {
                AppRule rule;
                _settings.Apps.TryGetValue(process.ProcessName + ".exe", out rule);
                return rule;
            }
        }
        catch (ArgumentException) { }
        catch (InvalidOperationException) { }
        catch (System.ComponentModel.Win32Exception) { }
        return AppRule.Default;
    }

    public void Dispose()
    {
        _generation++;
        if (_timer != null)
        {
            _timer.Stop();
            _timer.Dispose();
        }
        if (_focusHook != null)
        {
            _focusHook.Dispose();
        }
    }
}
