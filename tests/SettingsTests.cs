using System;
using System.Drawing;
using System.IO;

public static class SettingsTests
{
    private static void EditorRoundTrip()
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
            draft.SaveEditor(path, new Settings());
            TestRunner.AssertEqual(99, Settings.Load(path).BadgeWidth, "save/create");
            File.WriteAllLines(path, new string[] {
                "; コメント", "OffsetX = -17", "Other=a=b", "Opacity = 0.8", "Opacity=1"
            });
            Settings applied = draft.SaveEditor(path, new Settings());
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
            draft.AlwaysVisible = true;
            draft.ShowDurationMs = 350;
            draft.FadeDurationMs = 0;
            draft.CaretMoveThresholdPx = 0;
            draft.OffsetY = -70;
            foreach (ImeMode mode in Enum.GetValues(typeof(ImeMode))) { draft.HiddenModes.Add(mode); }
            draft.SaveEditor(path, new Settings());
            Settings behavior = Settings.Load(path);
            TestRunner.AssertTrue(behavior.AlwaysVisible, "save/always");
            TestRunner.AssertEqual(350, behavior.ShowDurationMs, "save/duration");
            TestRunner.AssertEqual(0, behavior.FadeDurationMs, "save/no-fade");
            TestRunner.AssertEqual(0, behavior.CaretMoveThresholdPx, "save/no-threshold");
            TestRunner.AssertEqual(-17, behavior.OffsetX, "save/keep-external");
            TestRunner.AssertEqual(-70, behavior.OffsetY, "save/y");
            TestRunner.AssertTrue(behavior.HiddenModes.SetEquals(draft.HiddenModes), "save/all-excluded");
            // 設定画面を開いた後に INI がなくなっても、編集中の値から復元する。
            behavior.PollIntervalMs = 75;
            File.Delete(path);
            Settings restored = draft.SaveEditor(path, behavior);
            TestRunner.AssertTrue(restored.AlwaysVisible, "save/recreate-always");
            TestRunner.AssertEqual(350, restored.ShowDurationMs, "save/recreate-duration");
            TestRunner.AssertTrue(Settings.Load(path).HiddenModes.SetEquals(draft.HiddenModes), "save/recreate-modes");
            TestRunner.AssertEqual(75, restored.PollIntervalMs, "save/recreate-poll");
            draft.HiddenModes.Clear();
            draft.AlwaysVisible = false;
            draft.SaveEditor(path, behavior);
            TestRunner.AssertEqual(0, Settings.Load(path).HiddenModes.Count, "save/show-all");
            TestRunner.AssertTrue(!Settings.Load(path).AlwaysVisible, "save/normal");
            bool failed = false;
            using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                try { new Settings().SaveEditor(path, new Settings()); }
                catch (IOException) { failed = true; }
            }
            TestRunner.AssertTrue(failed, "save/locked");
            TestRunner.AssertEqual(99, Settings.Load(path).BadgeWidth, "save/unchanged");
            new Settings().SaveEditor(path, new Settings());
            TestRunner.AssertEqual(28, Settings.Load(path).BadgeWidth, "save/retry");
        }
        finally { File.Delete(path); }
    }

    public static void Run()
    {
        EditorRoundTrip();
        TestRunner.AssertEqual(AttentionEasing.None, Settings.Parse(new[] { "Bounce=False" }).Easing, "animation/legacy-off");
        TestRunner.AssertEqual(AttentionEasing.Bounce, Settings.Parse(new[] { "Bounce=True" }).Easing, "animation/legacy-on");
        Settings animation = Settings.Parse(new[] { "Easing=linear", "Bounce=False", "Easing=3",
            "AnimationDirection=right", "AnimationDirection=99", "AnimationDurationMs=-5", "AnimationDistancePx=-1" });
        TestRunner.AssertEqual(AttentionEasing.Linear, animation.Easing, "animation/new-precedence");
        TestRunner.AssertEqual(AnimationDirection.Right, animation.Direction, "animation/named-direction");
        TestRunner.AssertEqual(0, animation.AnimationDistancePx, "animation/clamp-distance");
        TestRunner.AssertEqual(0, animation.AnimationDurationMs, "animation/clamp-duration");
        TestRunner.AssertEqual(1.0, Settings.Parse(new string[] { "Opacity=0.5" }).BorderOpacity, "border/legacy");
        TestRunner.AssertEqual(0.0, Settings.Parse(new string[] { "BorderOpacity=-1" }).BorderOpacity, "border/min");
        TestRunner.AssertEqual(1.0, Settings.Parse(new string[] { "BorderOpacity=2" }).BorderOpacity, "border/max");
        TestRunner.AssertEqual(1.0, Settings.Parse(new string[] { "BorderOpacity=NaN" }).BorderOpacity, "border/invalid");
        // 空入力なら全て既定値
        Settings d = Settings.Parse(new string[0]);
        TestRunner.AssertEqual(1.0, d.Opacity, "settings/default-opacity");
        TestRunner.AssertTrue(!d.AlwaysVisible && d.HiddenModes.Count == 0, "settings/old-behavior");
        Settings modes = Settings.Parse(new string[] { "ShowOff=false", "ShowOff=invalid",
            "ShowHalfAlnum=False", "ShowHalfAlnum=true", "AlwaysVisible=invalid" });
        TestRunner.AssertTrue(!modes.AlwaysVisible && modes.HiddenModes.SetEquals(new[] { ImeMode.Off }), "settings/modes");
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
            TestRunner.AssertEqual(2, loaded.BorderWidth, "settings/file-border");
            TestRunner.AssertEqual(0.1, loaded.BorderOpacity, "settings/file-border-opacity");
            TestRunner.AssertEqual(2000, loaded.ShowDurationMs, "settings/file-show");
            TestRunner.AssertEqual(1000, loaded.FadeDurationMs, "settings/file-fade");
            TestRunner.AssertEqual(1, loaded.OffsetX, "settings/file-offset");
            TestRunner.AssertEqual(AttentionEasing.Bounce, loaded.Easing, "settings/file-easing");
            TestRunner.AssertEqual(AnimationDirection.Up, loaded.Direction, "settings/file-direction");
            TestRunner.AssertEqual(24, loaded.AnimationDistancePx, "settings/file-distance");
            TestRunner.AssertEqual(150, loaded.AnimationDurationMs, "settings/file-duration");
            TestRunner.AssertEqual(AppRule.Default, loaded.RuleFor("other.exe"), "settings/file-unlisted");
            TestRunner.AssertEqual(AppRule.Exclude, loaded.RuleFor("blender.exe"), "settings/file-blender");
            loaded.Apps.Clear();
            File.Delete(path);
            Settings missing = Settings.Load(path);
            TestRunner.AssertEqual(150, missing.AnimationDurationMs, "settings/missing-duration");
            TestRunner.AssertEqual(AppRule.Exclude, missing.RuleFor("blender.exe"), "settings/missing-blender");
            Settings recreated = loaded.SaveEditor(path, loaded);
            TestRunner.AssertEqual(0, recreated.Apps.Count, "settings/recreate-without-blender");
            TestRunner.AssertEqual(2, loaded.Padding, "settings/file-padding");
            TestRunner.AssertEqual(Color.FromArgb(129, 129, 129).ToArgb(), loaded.BorderColor.ToArgb(), "settings/file-border-color");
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
