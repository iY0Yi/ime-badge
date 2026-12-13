using System;
using System.Drawing;
using System.IO;

internal static class DistributionTests
{
    internal static void Run()
    {
        foreach (int size in new[] { 16, 20, 24, 32, 40, 48, 64, 96, 128, 256 })
        using (Icon icon = TrayIcon.Load(new Size(size, size)))
        using (Bitmap bmp = icon.ToBitmap())
        {
            TestRunner.AssertEqual(new Size(size, size), bmp.Size, "icon/size/" + size);
            TestRunner.AssertTrue(bmp.GetPixel(0, 0).A == 0 && bmp.GetPixel(size / 3, 1).R > 230 &&
                bmp.GetPixel(size * 2 / 3, 1).R < 25, "icon/design/" + size);
        }

        string folder = Path.Combine(Path.GetTempPath(), "IME 検証 " + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        string ini = Path.Combine(folder, "settings.ini");
        string link = Path.Combine(folder, "IME Badge.lnk");
        try
        {
            var startup = new StartupShortcut(folder, typeof(TrayApp).Assembly.Location);
            TestRunner.AssertTrue(!startup.Registered(), "startup/empty");
            startup.Set(true);
            startup.Set(true);
            TestRunner.AssertTrue(startup.Registered(), "startup/registered");
            var other = new StartupShortcut(folder, Path.Combine(folder, "other.exe"));
            foreach (bool enabled in new[] { true, false })
            {
                bool blocked = false;
                try { other.Set(enabled); }
                catch (IOException) { blocked = true; }
                TestRunner.AssertTrue(blocked && startup.Registered(), "startup/protect/" + enabled);
            }
            startup.Set(false);
            TestRunner.AssertTrue(!File.Exists(link), "startup/unregistered");
            Settings.WriteDefault(ini);
            Settings original = Settings.Load(ini);
            Settings.SaveStartup(ini, true);
            Settings.SaveStartup(ini, false);
            original.SaveEditor(ini, original);
            string saved = File.ReadAllText(ini);
            TestRunner.AssertTrue(saved.Contains("StartAtSignIn=False") && !saved.Contains("StartAtSignIn=True"),
                "startup/keep-choice");
            File.Delete(ini);
            try { Settings.SaveStartup(ini, false); }
            catch (FileNotFoundException) { }
            TestRunner.AssertTrue(File.Exists(ini) && File.ReadAllText(ini).Contains("StartAtSignIn=False")
                && Settings.Load(ini).ShowDurationMs == Settings.CreateDefault().ShowDurationMs,
                "startup/disable-after-ini-deleted");
        }
        finally
        {
            File.Delete(link);
            File.Delete(ini);
            Directory.Delete(folder);
        }
    }
}
