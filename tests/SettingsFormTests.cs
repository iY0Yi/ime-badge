using System.IO;
using System.Linq;
using System.Windows.Forms;

public static class SettingsFormTests
{
    public static void Run()
    {
        string path = Path.GetTempFileName();
        try
        {
            Settings.WriteDefault(path);
            using (var editor = new SettingsForm(Settings.Load(path), path, null))
            {
                var exclude = editor.Controls["Apps"].Controls.OfType<CheckBox>().Single();
                var controls = editor.Controls["Behavior"].Controls;
                var easing = controls.OfType<ComboBox>().Single(c => c.AccessibleName == "イージング");
                var direction = controls.OfType<ComboBox>().Single(c => c.AccessibleName == "方向");
                var duration = controls.OfType<NumericUpDown>().Single(n => n.AccessibleName == "再生時間 (ms)");
                var distance = controls.OfType<NumericUpDown>().Single(n => n.AccessibleName == "移動量 (px)");
                TestRunner.AssertTrue(!exclude.Checked && editor.Draft().Easing == AttentionEasing.Bounce, "form/new-defaults");
                exclude.Checked = false;
                easing.SelectedItem = AttentionEasing.None;
                TestRunner.AssertTrue(!direction.Enabled && !duration.Enabled && !distance.Enabled, "form/disabled");
                File.AppendAllText(path, "ShowDurationMs=321\nApp.other=Default\n");
                editor.SaveChanges(path);
                Settings first = Settings.Load(path);
                TestRunner.AssertTrue(first.Easing == AttentionEasing.None && !first.ExcludeUnlisted, "form/apply-off");
                TestRunner.AssertEqual(321, editor.Draft().ShowDurationMs, "form/apply-refresh");
                TestRunner.AssertEqual(2, editor.Draft().Apps.Count, "form/apply-refresh-apps");
                exclude.Checked = true;
                easing.SelectedItem = AttentionEasing.EaseInOut;
                TestRunner.AssertTrue(direction.Enabled && duration.Enabled && distance.Enabled, "form/enabled");
                direction.SelectedItem = "左";
                duration.Value = 680;
                distance.Value = 30;
                editor.SaveChanges(path);
                exclude.Checked = false;
                Settings second = Settings.Load(path);
                TestRunner.AssertTrue(second.Easing == AttentionEasing.EaseInOut && second.ExcludeUnlisted, "form/apply-again");
                TestRunner.AssertEqual(680, second.AnimationDurationMs, "form/duration");
                TestRunner.AssertEqual(30, second.AnimationDistancePx, "form/distance");
                TestRunner.AssertEqual(AnimationDirection.Left, second.Direction, "form/direction");
                TestRunner.AssertEqual(AppRule.Default, second.RuleFor("other.exe"), "form/registered-default");
            }
        }
        finally { File.Delete(path); }
        Settings original = new Settings { BadgeHeight = 40, BorderOpacity = 0.123456 };
        using (SettingsForm form = new SettingsForm(original, null, null))
        {
            var behavior = form.Controls["Behavior"].Controls;
            var always = behavior.OfType<CheckBox>().Single(c => c.Text == "常時表示");
            var threshold = behavior.OfType<NumericUpDown>().Single(n => n.AccessibleName == "移動しきい値 (px)");
            threshold.Value = 0;
            always.Checked = true;
            TestRunner.AssertTrue(!threshold.Enabled && form.Draft().AlwaysVisible, "form/always");
            always.Checked = false;
            TestRunner.AssertTrue(threshold.Enabled && form.Draft().CaretMoveThresholdPx == 0, "form/restore");
            behavior.OfType<CheckBox>().Single(c => c.Text.StartsWith("直接入力")).Checked = false;
            TestRunner.AssertTrue(form.Draft().HiddenModes.SetEquals(new[] { ImeMode.Off }), "form/off-only");
            TestRunner.AssertEqual(0, original.HiddenModes.Count, "form/isolated-modes");
            var numbers = form.Controls["Appearance"].Controls.OfType<NumericUpDown>();
            NumericUpDown width = numbers.Single(n => n.AccessibleName == "幅 (px)");
            NumericUpDown radius = numbers.Single(n => n.AccessibleName == "角丸 (px)");
            NumericUpDown border = numbers.Single(n => n.AccessibleName == "枠幅 (px)");
            NumericUpDown padding = numbers.Single(n => n.AccessibleName == "余白 (px)");
            // 貼り付け時は DecimalPlaces を超える小数が Value に入る。
            width.Value = 29.9m;
            TestRunner.AssertEqual(30, form.Draft().BadgeWidth, "form/rounded-width");
            TestRunner.AssertEqual(15m, radius.Maximum, "form/rounded-radius-limit");
            border.Value = 3.5m;
            TestRunner.AssertEqual(4, form.Draft().BorderWidth, "form/rounded-border");
            TestRunner.AssertEqual(7m, padding.Maximum, "form/rounded-padding-limit");
            TestRunner.AssertEqual(0.123456, form.Draft().BorderOpacity, "form/untouched-precision");
            TestRunner.AssertEqual(28, original.BadgeWidth, "form/isolated-draft");
        }
    }
}
