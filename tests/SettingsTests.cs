using System;
using System.Drawing;
using System.IO;

public static class SettingsTests
{
    private static void AppearanceRoundTrip()
    {
        string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".ini");
        try
        {
            Settings draft = new Settings {
                BadgeWidth = 99, BadgeHeight = 52, CornerRadius = 11,
                BorderWidth = 3, BorderOpacity = 0.375, Padding = 5, FontName = "メイリオ",
                FontSize = 13.75f, Opacity = 0.625,
                KanaBackground = Color.Navy, KanaForeground = Color.Azure,
                AlnumBackground = Color.Beige, AlnumForeground = Color.Maroon,
                BorderColor = Color.FromArgb(1, 2, 3)
            };
            draft.SaveAppearance(path);
            TestRunner.AssertEqual(99, Settings.Load(path).BadgeWidth, "save/create");
            File.WriteAllLines(path, new string[] {
                "; コメント", "OffsetX = -17", "Other=a=b", "Opacity = 0.8", "Opacity=1"
            });
            Settings applied = draft.SaveAppearance(path);
            Settings loaded = Settings.Load(path);
            TestRunner.AssertTrue(File.ReadAllText(path).Contains("; コメント"), "save/comment");
            TestRunner.AssertTrue(File.ReadAllText(path).Contains("Other=a=b"), "save/unknown");
            TestRunner.AssertEqual(-17, applied.OffsetX, "save/latest-offset");
            TestRunner.AssertEqual(-17, loaded.OffsetX, "save/offset");
            TestRunner.AssertEqual(0.625, loaded.Opacity, "save/duplicate");
            TestRunner.AssertEqual(99, loaded.BadgeWidth, "save/width");
            TestRunner.AssertEqual(52, loaded.BadgeHeight, "save/height");
            TestRunner.AssertEqual(11, loaded.CornerRadius, "save/radius");
            TestRunner.AssertEqual(3, loaded.BorderWidth, "save/border");
            TestRunner.AssertEqual(0.375, loaded.BorderOpacity, "save/border-opacity");
            TestRunner.AssertEqual(0.375, applied.BorderOpacity, "save/applied-border-opacity");
            TestRunner.AssertEqual(5, loaded.Padding, "save/padding");
            TestRunner.AssertEqual("メイリオ", loaded.FontName, "save/font");
            TestRunner.AssertEqual(13.75f, loaded.FontSize, "save/size");
            TestRunner.AssertEqual(draft.KanaBackground.ToArgb(), loaded.KanaBackground.ToArgb(), "save/kana-bg");
            TestRunner.AssertEqual(draft.KanaForeground.ToArgb(), loaded.KanaForeground.ToArgb(), "save/kana-fg");
            TestRunner.AssertEqual(draft.AlnumBackground.ToArgb(), loaded.AlnumBackground.ToArgb(), "save/alnum-bg");
            TestRunner.AssertEqual(draft.AlnumForeground.ToArgb(), loaded.AlnumForeground.ToArgb(), "save/alnum-fg");
            TestRunner.AssertEqual(draft.BorderColor.ToArgb(), loaded.BorderColor.ToArgb(), "save/line");
            bool failed = false;
            using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                try { new Settings().SaveAppearance(path); }
                catch (IOException) { failed = true; }
            }
            TestRunner.AssertTrue(failed, "save/locked");
            TestRunner.AssertEqual(99, Settings.Load(path).BadgeWidth, "save/unchanged");
            new Settings().SaveAppearance(path);
            TestRunner.AssertEqual(28, Settings.Load(path).BadgeWidth, "save/retry");
        }
        finally { File.Delete(path); }
    }

    public static void Run()
    {
        AppearanceRoundTrip();
        TestRunner.AssertEqual(1.0, Settings.Parse(new string[] { "Opacity=0.5" }).BorderOpacity, "border/legacy");
        TestRunner.AssertEqual(0.0, Settings.Parse(new string[] { "BorderOpacity=-1" }).BorderOpacity, "border/min");
        TestRunner.AssertEqual(1.0, Settings.Parse(new string[] { "BorderOpacity=2" }).BorderOpacity, "border/max");
        TestRunner.AssertEqual(1.0, Settings.Parse(new string[] { "BorderOpacity=NaN" }).BorderOpacity, "border/invalid");
        // 空入力なら全て既定値
        Settings d = Settings.Parse(new string[0]);
        TestRunner.AssertEqual(1.0, d.Opacity, "settings/default-opacity");
        TestRunner.AssertEqual(800, d.ShowDurationMs, "settings/default-show");
        TestRunner.AssertEqual(200, d.FadeDurationMs, "settings/default-fade");
        TestRunner.AssertEqual(2, d.CaretMoveThresholdPx, "settings/default-threshold");
        TestRunner.AssertEqual(120, d.PollIntervalMs, "settings/default-poll");
        TestRunner.AssertEqual(6, d.OffsetX, "settings/default-offsetx");
        TestRunner.AssertEqual(-4, d.OffsetY, "settings/default-offsety");

        Settings legacy = Settings.Parse(new string[] { "Opacity=0.88", "FontSize=10" });
        TestRunner.AssertEqual(0.88, legacy.Opacity, "settings/legacy-opacity");
        TestRunner.AssertEqual(10f, legacy.FontSize, "settings/legacy-font");
        TestRunner.AssertEqual(28, legacy.BadgeWidth, "settings/legacy-width");
        Settings extreme = Settings.Parse(new string[] {
            "BadgeWidth=-1", "BadgeHeight=9999", "CornerRadius=100", "Padding=100",
            "BorderWidth=999", "FontSize=NaN", "Opacity=NaN", "BorderColor=#ABCG00"
        });
        TestRunner.AssertEqual(16, extreme.BadgeWidth, "settings/min-width");
        TestRunner.AssertEqual(256, extreme.BadgeHeight, "settings/max-height");
        TestRunner.AssertEqual(8, extreme.CornerRadius, "settings/short-side");
        TestRunner.AssertEqual(4, extreme.BorderWidth, "settings/max-border");
        TestRunner.AssertEqual(0, extreme.Padding, "settings/max-padding");
        TestRunner.AssertEqual(12f, extreme.FontSize, "settings/nan-font");
        TestRunner.AssertEqual(1.0, extreme.Opacity, "settings/nan-opacity");
        TestRunner.AssertEqual(d.BorderColor, extreme.BorderColor, "settings/bad-rgb");

        string path = System.IO.Path.GetTempFileName();
        try
        {
            Settings.WriteDefault(path);
            Settings loaded = Settings.Parse(System.IO.File.ReadAllLines(path));
            TestRunner.AssertEqual(12f, loaded.FontSize, "settings/file-font");
            TestRunner.AssertEqual(1.0, loaded.Opacity, "settings/file-opacity");
            TestRunner.AssertEqual(6, loaded.CornerRadius, "settings/file-radius");
            TestRunner.AssertEqual(1, loaded.BorderWidth, "settings/file-border");
            TestRunner.AssertEqual(2, loaded.Padding, "settings/file-padding");
            TestRunner.AssertEqual(d.BorderColor.ToArgb(), loaded.BorderColor.ToArgb(), "settings/file-border-color");
        }
        finally { System.IO.File.Delete(path); }

        // 値の上書き
        Settings s = Settings.Parse(new string[] {
            "# コメント行",
            "; これもコメント",
            "",
            "Opacity=0.5",
            "ShowDurationMs = 1500",
            "OffsetY=-10",
            "UnknownKey=whatever"
        });
        TestRunner.AssertEqual(0.5, s.Opacity, "settings/parsed-opacity");
        TestRunner.AssertEqual(1500, s.ShowDurationMs, "settings/parsed-show-with-spaces");
        TestRunner.AssertEqual(-10, s.OffsetY, "settings/parsed-negative");
        TestRunner.AssertEqual(200, s.FadeDurationMs, "settings/unspecified-stays-default");

        // 不正な値は既定値のまま
        Settings bad = Settings.Parse(new string[] { "ShowDurationMs=abc", "Opacity=" });
        TestRunner.AssertEqual(800, bad.ShowDurationMs, "settings/invalid-int-ignored");
        TestRunner.AssertEqual(1.0, bad.Opacity, "settings/empty-value-ignored");

        // Opacity は 0.1〜1.0 にクランプする
        TestRunner.AssertEqual(1.0, Settings.Parse(new string[] { "Opacity=5" }).Opacity, "settings/clamp-high");
        TestRunner.AssertEqual(0.1, Settings.Parse(new string[] { "Opacity=0" }).Opacity, "settings/clamp-low");

        // 範囲外の値はクランプする。ini は利用者が編集する前提で自動生成されるため、
        // 設定ミスがそのまま起動時例外になってはならない。
        TestRunner.AssertEqual(16, Settings.Parse(new string[] { "PollIntervalMs=0" }).PollIntervalMs, "settings/clamp-poll-low");
        TestRunner.AssertEqual(5000, Settings.Parse(new string[] { "PollIntervalMs=999999" }).PollIntervalMs, "settings/clamp-poll-high");
        TestRunner.AssertEqual(4f, Settings.Parse(new string[] { "FontSize=0" }).FontSize, "settings/clamp-font-low");
        TestRunner.AssertEqual(72f, Settings.Parse(new string[] { "FontSize=500" }).FontSize, "settings/clamp-font-high");
        TestRunner.AssertEqual(0, Settings.Parse(new string[] { "ShowDurationMs=-1" }).ShowDurationMs, "settings/clamp-show-negative");
        TestRunner.AssertEqual(0, Settings.Parse(new string[] { "CaretMoveThresholdPx=-5" }).CaretMoveThresholdPx, "settings/clamp-threshold-negative");
    }
}
