using System.Linq;
using System.Windows.Forms;

public static class SettingsFormTests
{
    public static void Run()
    {
        Settings original = new Settings { BadgeHeight = 40, BorderOpacity = 0.123456 };
        using (SettingsForm form = new SettingsForm(original, null, null))
        {
            var tabs = form.Controls.OfType<TabControl>().Single();
            var behavior = tabs.TabPages[1].Controls;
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
            var numbers = tabs.TabPages[0].Controls.OfType<NumericUpDown>();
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
