#if CARET_PROBE
using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

// 本体と同じ STA、フォーカスフック、ポーリング、表示判定で計測する。
// 対象外のアプリ、ウィンドウ名、入力文字、画面上の絶対座標は出力しない。
internal static class CaretProbe
{
    internal static string Msaa, Uia, TextPattern, State;
    private static string target;
    private static Rectangle previous;

    [STAThread]
    public static void Main()
    {
        Application.EnableVisualStyles();
        using (var watcher = new InputContextWatcher(new Settings { ExcludeUnlisted = false }))
        using (var timer = new Timer())
        {
            timer.Interval = 180000;
            timer.Tick += delegate { Application.ExitThread(); };
            Console.WriteLine("180s Blender/Codex/Notepad/Explorer. Hook=" + watcher.HookInstalled);
            watcher.Start();
            timer.Start();
            Application.Run();
        }
    }

    internal static bool Begin(int pid)
    {
        target = null;
        Msaa = "missing";
        Uia = "skipped";
        TextPattern = State = "-";
        if (pid <= 0) { return false; }
        try
        {
            using (var process = Process.GetProcessById(pid))
            {
                string name = process.ProcessName.ToLowerInvariant();
                if (name == "blender" || name == "codex" || name == "notepad" || name == "explorer") { target = name; }
            }
        }
        catch (ArgumentException) { }
        catch (InvalidOperationException) { }
        catch (System.ComponentModel.Win32Exception) { }
        return target != null;
    }

    internal static string Describe(Rectangle r)
    {
        return r.Width + "x" + r.Height + (CaretLocator.IsPlausibleCaret(r) ? ":ok" : ":rejected");
    }

    internal static void Report(Sample s, BadgeAction action)
    {
        if (target != null)
        {
            Console.WriteLine("{0:HH:mm:ss.fff} {1} msaa={2} state={3} uia={4} text={5} focus={6} caret={7} moved={8} action={9}",
                DateTime.Now, target, Msaa, State, Uia, TextPattern, s.FocusChanged,
                s.HasCaret, s.HasCaret && !previous.IsEmpty && previous.Location != s.Caret.Location, action);
        }
        previous = s.Caret;
    }
}
#endif
