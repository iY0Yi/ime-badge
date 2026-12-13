#if PERF_PROBE
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Timer = System.Windows.Forms.Timer;

// 別プロセスの入力欄だけを操作し、測定側では通常の TrayApp を動かす。
internal static class PerfProbe
{
    private static T Field<T>(object owner, string name)
    {
        return (T)owner.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(owner);
    }

    private static int Target(string name)
    {
        using (var ready = EventWaitHandle.OpenExisting(name))
        using (var form = new Form { Text = "IME performance test", StartPosition = FormStartPosition.CenterScreen })
        using (var timer = new Timer { Interval = 50 })
        {
            var box = new TextBox { Dock = DockStyle.Top };
            var second = new TextBox { Dock = DockStyle.Bottom };
            form.Controls.Add(box);
            form.Controls.Add(second);
            var clock = new Stopwatch();
            int count = 0;
            var startup = Stopwatch.StartNew();
            var focused = new Stopwatch();
            bool stalled = false;
            timer.Tick += delegate {
                if (!clock.IsRunning)
                {
                    if (startup.ElapsedMilliseconds > 4000) { form.Close(); return; }
                    if (!box.Focused || NativeMethods.GetForegroundWindow() != form.Handle)
                    {
                        focused.Reset();
                        form.Activate();
                        box.Focus();
                        return;
                    }
                    // 起動直後に前面が戻る場合があるため、安定してから測定を開始する。
                    focused.Start();
                    if (focused.ElapsedMilliseconds < 1000) return;
                    clock.Start();
                    ready.Set();
                }
                long ms = clock.ElapsedMilliseconds;
                if (ms >= 11000 && ms < 19000) box.AppendText("a");
                if (ms >= 19000 && !stalled)
                {
                    stalled = true;
                    Thread.Sleep(3000);
                }
                if (ms >= 25100 && box.Focused) second.Focus();
                if (ms >= 27500) { count = box.TextLength; form.Close(); }
            };
            timer.Start();
            Application.Run(form);
            return count;
        }
    }

    [STAThread]
    public static int Main(string[] args)
    {
        Application.EnableVisualStyles();
        if (args.Length != 0) return Target(args[0]);
        Console.WriteLine("{0} CPUs={1}", Environment.OSVersion, Environment.ProcessorCount);
        bool placementOk = true;
        using (var badge = new BadgeWindow(new Settings()))
        {
            foreach (Screen screen in Screen.AllScreens)
            {
                Rectangle area = screen.WorkingArea;
                var caret = new Rectangle(area.Right - 2, area.Top + 2, 1, 18);
                Point point = BadgePlacer.Place(caret, badge.BadgeSize, area, 6, -4);
                badge.ShowBadge(point, ImeMode.Hiragana);
                placementOk &= badge.Visible && area.Contains(badge.Bounds);
                using (var g = badge.CreateGraphics())
                    Console.WriteLine("screen={0} DPI={1} badge={2} visible={3} inside={4}",
                        area, g.DpiY, badge.Bounds, badge.Visible, area.Contains(badge.Bounds));
                badge.HideNow();
            }
        }
        string id = Guid.NewGuid().ToString("N");
        string path = Path.Combine(Path.GetTempPath(), id + ".ini");
        try
        {
            File.WriteAllText(path, "App." + Path.GetFileName(Application.ExecutablePath) + "=Default");
            using (var ready = new EventWaitHandle(false, EventResetMode.ManualReset, id))
            using (var app = new TrayApp(path))
            using (var timer = new Timer { Interval = 50 })
            using (var self = Process.GetCurrentProcess())
            using (var child = Process.Start(Application.ExecutablePath, id))
            {
                if (!ready.WaitOne(5000)) return 2;
                var clock = Stopwatch.StartNew();
                int phase = 0, lost = 0, visible = 0;
                long last = 0, maxGap = 0, start = 0;
                double cpu = 0;
                int[] ends = { 3000, 11000, 19000, 22000, 25000, 26500 };
                string[] labels = { "warm", "idle", "input", "stall", "recovery", "focus" };
                var ui = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
                long pause = -1;
                bool pausedHidden = false, displayOk = true;
                using (var request = new System.Threading.Timer(delegate {
                    long sent = clock.ElapsedMilliseconds;
                    ui.Post(delegate {
                        var item = Field<ToolStripMenuItem>(app, "_pauseItem");
                        item.PerformClick();
                        pause = clock.ElapsedMilliseconds - sent;
                        pausedHidden = Field<bool>(app, "_paused") && !Field<Form>(app, "_badge").Visible;
                        Console.WriteLine("pause ms={0} pausedHidden={1}", pause, pausedHidden);
                        item.PerformClick();
                    }, null);
                }, null, 19500, Timeout.Infinite))
                {
                    timer.Tick += delegate {
                        long now = clock.ElapsedMilliseconds;
                        maxGap = Math.Max(maxGap, now - last);
                        last = now;
                        int pid;
                        NativeMethods.GetFocusWindow(NativeMethods.GetForegroundWindow(), out pid);
                        if (pid != child.Id) lost++;
                        bool shown = Field<Form>(app, "_badge").Visible;
                        if (shown) visible++;
                        // 復帰時の表示が残ったままなら、別欄への移動成功とはみなさない。
                        if (now >= 24000 && now < 25000 && shown) displayOk = false;
                        if (now < ends[phase]) return;
                        self.Refresh();
                        double current = self.TotalProcessorTime.TotalMilliseconds;
                        Console.WriteLine("{0} ms={1} cpuMs={2:F1} privateMiB={3:F2} wsMiB={4:F2} handles={5} maxGap={6} lost={7} visibleTicks={8}",
                            labels[phase], now-start, current-cpu, self.PrivateMemorySize64/1048576d,
                            self.WorkingSet64/1048576d, self.HandleCount, maxGap, lost, visible);
                        cpu = current;
                        start = now;
                        if (phase == 0 || phase == 4 || phase == 5) displayOk &= visible > 0;
                        if (phase == 1 || phase == 2) displayOk &= visible == 0;
                        visible = 0;
                        maxGap = 0;
                        if (++phase == ends.Length)
                        {
                            Application.ExitThread();
                        }
                    };
                    timer.Start();
                    app.Run();
                }
                if (!child.WaitForExit(4000)) return 3;
                Console.WriteLine("synthetic chars=" + child.ExitCode);
                return lost == 0 && child.ExitCode >= 50 && child.ExitCode <= 170 &&
                    pause >= 0 && pause < 500 && pausedHidden && displayOk && placementOk ? 0 : 1;
            }
        }
        finally { File.Delete(path); }
    }
}
#endif
