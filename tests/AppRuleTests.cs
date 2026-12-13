using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;

public static class AppRuleTests
{
    public static void Run()
    {
        string[] lines = {
            "App.Editor=Normal", "app.EDITOR.exe=always", "App.explorer=CaretOnly",
            "App.日本語 Test=Normal, CaretOnly", "App.invalid=Normal, Always",
            "App.*=Exclude", "App.C:\\bad.exe=Exclude", "App.test=3", "App.=Exclude"
        };
        Settings original = Settings.Parse(lines);
        TestRunner.AssertEqual(3, original.Apps.Count, "app/valid");
        TestRunner.AssertEqual(AppRule.Always, original.Apps["editor.exe"], "app/last");
        TestRunner.AssertEqual(AppRule.CaretOnly, original.Apps["EXPLORER.EXE"], "app/fallback");
        TestRunner.AssertEqual(AppRule.Normal | AppRule.CaretOnly, original.Apps["日本語 Test.exe"], "app/combined");
        TestRunner.AssertEqual(AppRule.Exclude, original.RuleFor("other.exe"), "app/legacy-unlisted");
        TestRunner.AssertEqual(AppRule.Exclude, new Settings().RuleFor(null), "app/unknown");
        TestRunner.AssertEqual(AppRule.Always, original.RuleFor("EDITOR.exe"), "app/registered");
        var open = Settings.Parse(new[] { "ExcludeUnlisted=False", "App.editor=Exclude" });
        TestRunner.AssertEqual(AppRule.Default, open.RuleFor(null), "app/allow-unknown");
        TestRunner.AssertEqual(AppRule.Default, open.RuleFor("other.exe"), "app/allow-unlisted");
        TestRunner.AssertEqual(AppRule.Exclude, open.RuleFor("editor.exe"), "app/explicit-exclude");
        var flags = Settings.Parse(new string[] {
            "App.editor=Exclude,CaretOnly", "App.browser=CaretOnly , always",
            "App.default=Default, CaretOnly", "App.conflict=Default, Always",
            "App.numeric=1", "App.duplicate=Normal,Normal", "App.empty=Exclude,"
        }).Apps;
        TestRunner.AssertTrue(flags.ContainsKey("editor.exe") &&
            flags["editor.exe"] == (AppRule.Exclude | AppRule.CaretOnly), "app/compact-exclude");
        TestRunner.AssertTrue(flags.ContainsKey("browser.exe") &&
            flags["browser.exe"] == (AppRule.Always | AppRule.CaretOnly), "app/reverse-order");
        TestRunner.AssertTrue(flags.ContainsKey("default.exe") &&
            flags["default.exe"] == AppRule.CaretOnly, "app/explicit-default");
        TestRunner.AssertEqual(3, flags.Count, "app/reject-invalid-flags");
        using (SettingsForm form = new SettingsForm(original, null, null))
        {
            var grid = form.Controls["Apps"].Controls.OfType<DataGridView>().Single();
            TestRunner.AssertEqual(AppRule.CaretOnly, form.Draft().Apps["explorer.exe"], "app/gui-read");
            grid.Rows.Add("Editor", "除外", true);
            bool rejected = false;
            try { form.Draft(); } catch (FormatException) { rejected = true; }
            TestRunner.AssertTrue(rejected, "app/gui-duplicate");
            grid.Rows.Clear();
            grid.Rows.Add("", "通常表示", true);
            rejected = false;
            try { form.Draft(); } catch (FormatException) { rejected = true; }
            TestRunner.AssertTrue(rejected, "app/gui-empty");
            grid.Rows.Clear();
            grid.Rows.Add(" Test.EXE ", "常時表示", false);
            TestRunner.AssertEqual(AppRule.Always | AppRule.CaretOnly, form.Draft().Apps["test.exe"], "app/gui-write");
            TestRunner.AssertEqual(3, original.Apps.Count, "app/gui-isolated");
        }
        string path = Path.GetTempFileName();
        try
        {
            File.WriteAllLines(path, new[] { "ShowDurationMs=2000", "App.blender.exe=Exclude" });
            Settings legacy = Settings.Load(path);
            TestRunner.AssertEqual(AppRule.Default, legacy.RuleFor("notepad.exe"), "legacy/unlisted-visible");
            TestRunner.AssertEqual(AppRule.Exclude, legacy.RuleFor("blender.exe"), "legacy/exclusion-kept");
            TestRunner.AssertEqual(AppRule.Default, Settings.Parse(new[] { "Opacity=1" }).RuleFor("editor.exe"),
                "legacy/no-apps");
            foreach (string value in new[] { "", "invalid" })
            {
                var invalid = Settings.Parse(new[] { "ExcludeUnlisted=" + value, "App.blender=Exclude" });
                TestRunner.AssertEqual(AppRule.Default, invalid.RuleFor("editor.exe"), "legacy/invalid-policy-" + value);
            }
            var explicitOpen = Settings.Parse(new[] { "ExcludeUnlisted=False", "ExcludeUnlisted=bad", "App.editor=Always" });
            TestRunner.AssertTrue(!explicitOpen.ExcludeUnlisted, "policy/last-valid-wins");
            File.AppendAllText(path, "ExcludeUnlisted=invalid\r\n");
            Settings migrated = Settings.Load(path);
            migrated.Apps.Add("editor.exe", AppRule.Always);
            migrated.SaveEditor(path, legacy);
            TestRunner.AssertEqual(AppRule.Default, Settings.Load(path).RuleFor("other.exe"), "legacy/keep-after-add");
            TestRunner.AssertTrue(File.ReadAllText(path).Contains("ExcludeUnlisted=False"), "legacy/persist");
            File.AppendAllText(path, "ExcludeUnlisted=True\r\n");
            migrated.SaveEditor(path, migrated);
            TestRunner.AssertTrue(Settings.Load(path).ExcludeUnlisted, "legacy/external-policy");
            var strict = Settings.Parse(new[] { "ExcludeUnlisted=True", "App.blender=Exclude,CaretOnly" });
            TestRunner.AssertEqual(AppRule.Exclude, strict.RuleFor("editor.exe"), "strict/only-exclusions");
            TestRunner.AssertTrue(strict.NeedsAppRegistration, "strict/notify-exclusions-only");
            TestRunner.AssertTrue(!legacy.NeedsAppRegistration, "legacy/no-notice");
            TestRunner.AssertTrue(!original.NeedsAppRegistration, "strict/registered-no-notice");
            File.WriteAllText(path, "App.editor=Default\r\n");
            Settings limited = Settings.Load(path);
            Settings empty = Settings.Load(path);
            empty.Apps.Clear();
            empty.SaveEditor(path, limited);
            TestRunner.AssertTrue(Settings.Load(path).NeedsAppRegistration, "strict/remove-last-keeps-policy");
            File.WriteAllLines(path, lines);
            File.AppendAllText(path, "App.explorer=Exclude\r\nApp.other=Normal\r\n");
            Settings draft = Settings.Parse(lines);
            draft.Apps.Remove("editor.exe");
            draft.Apps.Add("new.exe", AppRule.Always | AppRule.CaretOnly);
            draft.SaveEditor(path, original);
            Settings saved = Settings.Load(path);
            TestRunner.AssertTrue(!saved.Apps.ContainsKey("Editor.exe"), "app/remove-duplicates");
            TestRunner.AssertEqual(AppRule.Exclude, saved.Apps["explorer.exe"], "app/external-edit");
            TestRunner.AssertEqual(AppRule.Normal, saved.Apps["other.exe"], "app/external-new");
            TestRunner.AssertEqual(draft.Apps["new.exe"], saved.Apps["new.exe"], "app/reload");
            File.Delete(path);
            saved.SaveEditor(path, saved);
            TestRunner.AssertEqual(4, Settings.Load(path).Apps.Count, "app/recreate");
        }
        finally { File.Delete(path); }

        var settings = new Settings { AlwaysVisible = true, ShowDurationMs = 100 };
        settings.HiddenModes.Add(ImeMode.Off);
        var machine = new BadgeStateMachine(settings);
        var sample = new Sample { HasCaret = true, Mode = ImeMode.Hiragana, Rule = AppRule.Normal | AppRule.CaretOnly };
        TestRunner.AssertEqual(BadgeAction.Show, machine.Next(sample, 0), "app/start");
        TestRunner.AssertEqual(BadgeAction.Fade, machine.Next(sample, 100), "app/normal");
        sample.HasCaret = false;
        TestRunner.AssertEqual(BadgeAction.HideNow, machine.Next(sample, 110), "app/excluded-during-fade");
        sample.HasCaret = true;
        sample.Rule = AppRule.Default;
        TestRunner.AssertEqual(BadgeAction.Show, machine.Next(sample, 120), "app/resume");
        TestRunner.AssertEqual(BadgeAction.Move, machine.Next(sample, 240), "app/global");
        settings.AlwaysVisible = false;
        sample.Rule = AppRule.Always;
        TestRunner.AssertEqual(BadgeAction.Move, machine.Next(sample, 260), "app/always");
        sample.Mode = ImeMode.Off;
        TestRunner.AssertEqual(BadgeAction.HideNow, machine.Next(sample, 280), "app/mode-priority");
    }
}
