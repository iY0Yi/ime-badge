using System;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Collections.Generic;
using System.Text;

public class Settings
{
    public double Opacity = 1.0;
    public int ShowDurationMs = 800;
    public int FadeDurationMs = 200;
    public int CaretMoveThresholdPx = 2;
    public bool AlwaysVisible;
    public readonly Dictionary<string, AppRule> Apps =
        new Dictionary<string, AppRule>(StringComparer.OrdinalIgnoreCase);
    public readonly HashSet<ImeMode> HiddenModes = new HashSet<ImeMode>();
    public int PollIntervalMs = 120;
    public int OffsetX = 6;
    public int OffsetY = -4;
    public const string DefaultFont = "Yu Gothic UI";
    public string FontName = DefaultFont;
    public float FontSize = 12f;
    public int BadgeWidth = 28;
    public int BadgeHeight = 28;
    public int CornerRadius = 6;
    public int BorderWidth = 1;
    public double BorderOpacity = 1.0;
    public int Padding = 2;
    public Color BorderColor = Color.FromArgb(192, 192, 192);
    public Color KanaBackground = Color.Black;
    public Color KanaForeground = Color.White;
    public Color AlnumBackground = Color.White;
    public Color AlnumForeground = Color.Black;

    public static Settings Parse(string[] lines)
    {
        Settings s = new Settings();
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].Trim();
            if (line.Length == 0 || line[0] == '#' || line[0] == ';' || line[0] == '[')
            {
                continue;
            }
            int eq = line.IndexOf('=');
            if (eq <= 0)
            {
                continue;
            }
            string key = line.Substring(0, eq).Trim();
            string val = line.Substring(eq + 1).Trim();
            if (val.Length == 0)
            {
                continue;
            }
            string app = AppRules.KeyName(key);
            if (app != null) { AppRules.Read(s.Apps, app, val); }
            else { Apply(s, key, val); }
        }
        if (s.Opacity > 1.0) { s.Opacity = 1.0; }
        if (s.Opacity < 0.1) { s.Opacity = 0.1; }
        if (s.PollIntervalMs < 16) { s.PollIntervalMs = 16; }
        if (s.PollIntervalMs > 5000) { s.PollIntervalMs = 5000; }
        if (s.FontSize < 4f) { s.FontSize = 4f; }
        if (s.FontSize > 72f) { s.FontSize = 72f; }
        if (s.ShowDurationMs < 0) { s.ShowDurationMs = 0; }
        if (s.FadeDurationMs < 0) { s.FadeDurationMs = 0; }
        if (s.CaretMoveThresholdPx < 0) { s.CaretMoveThresholdPx = 0; }
        s.BadgeWidth = Math.Max(16, Math.Min(256, s.BadgeWidth));
        s.BadgeHeight = Math.Max(16, Math.Min(256, s.BadgeHeight));
        int half = Math.Min(s.BadgeWidth, s.BadgeHeight) / 2;
        s.CornerRadius = Math.Max(0, Math.Min(half, s.CornerRadius));
        // 内側には文字用に最低 8px 残す。
        s.BorderWidth = Math.Max(0, Math.Min(half - 4, s.BorderWidth));
        s.Padding = Math.Max(0, Math.Min(half - 4 - s.BorderWidth, s.Padding));
        return s;
    }

    private static Color ParseColor(string value, Color fallback)
    {
        int rgb;
        if (value.Length != 7 || value[0] != '#' ||
            !int.TryParse(value.Substring(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out rgb))
        {
            return fallback;
        }
        return Color.FromArgb(255, Color.FromArgb(rgb));
    }

    private static void Apply(Settings s, string key, string val)
    {
        CultureInfo inv = CultureInfo.InvariantCulture;
        int iv;
        double dv;
        float fv;
        bool enabled;
        if (key == "AlwaysVisible")
        {
            if (bool.TryParse(val, out enabled)) { s.AlwaysVisible = enabled; }
            return;
        }
        if (key.StartsWith("Show", StringComparison.Ordinal) && bool.TryParse(val, out enabled))
        {
            foreach (ImeMode mode in Enum.GetValues(typeof(ImeMode)))
            {
                if (key != "Show" + mode) { continue; }
                if (enabled) { s.HiddenModes.Remove(mode); }
                else { s.HiddenModes.Add(mode); }
                return;
            }
        }
        switch (key)
        {
            case "Opacity":
                if (double.TryParse(val, NumberStyles.Float, inv, out dv) && !double.IsNaN(dv) && !double.IsInfinity(dv)) { s.Opacity = dv; }
                break;
            case "BorderOpacity":
                if (double.TryParse(val, NumberStyles.Float, inv, out dv) && !double.IsNaN(dv) && !double.IsInfinity(dv))
                {
                    s.BorderOpacity = Math.Max(0, Math.Min(1, dv));
                }
                break;
            case "ShowDurationMs":
                if (int.TryParse(val, NumberStyles.Integer, inv, out iv)) { s.ShowDurationMs = iv; }
                break;
            case "FadeDurationMs":
                if (int.TryParse(val, NumberStyles.Integer, inv, out iv)) { s.FadeDurationMs = iv; }
                break;
            case "CaretMoveThresholdPx":
                if (int.TryParse(val, NumberStyles.Integer, inv, out iv)) { s.CaretMoveThresholdPx = iv; }
                break;
            case "PollIntervalMs":
                if (int.TryParse(val, NumberStyles.Integer, inv, out iv)) { s.PollIntervalMs = iv; }
                break;
            case "OffsetX":
                if (int.TryParse(val, NumberStyles.Integer, inv, out iv)) { s.OffsetX = iv; }
                break;
            case "OffsetY":
                if (int.TryParse(val, NumberStyles.Integer, inv, out iv)) { s.OffsetY = iv; }
                break;
            case "FontName": s.FontName = val; break;
            case "BadgeWidth":
                if (int.TryParse(val, NumberStyles.Integer, inv, out iv)) { s.BadgeWidth = iv; }
                break;
            case "BadgeHeight":
                if (int.TryParse(val, NumberStyles.Integer, inv, out iv)) { s.BadgeHeight = iv; }
                break;
            case "CornerRadius":
                if (int.TryParse(val, NumberStyles.Integer, inv, out iv)) { s.CornerRadius = iv; }
                break;
            case "BorderWidth":
                if (int.TryParse(val, NumberStyles.Integer, inv, out iv)) { s.BorderWidth = iv; }
                break;
            case "Padding":
                if (int.TryParse(val, NumberStyles.Integer, inv, out iv)) { s.Padding = iv; }
                break;
            case "BorderColor": s.BorderColor = ParseColor(val, s.BorderColor); break;
            case "KanaBackground": s.KanaBackground = ParseColor(val, s.KanaBackground); break;
            case "KanaForeground": s.KanaForeground = ParseColor(val, s.KanaForeground); break;
            case "AlnumBackground": s.AlnumBackground = ParseColor(val, s.AlnumBackground); break;
            case "AlnumForeground": s.AlnumForeground = ParseColor(val, s.AlnumForeground); break;
            case "FontSize":
                if (float.TryParse(val, NumberStyles.Float, inv, out fv) && !float.IsNaN(fv) && !float.IsInfinity(fv)) { s.FontSize = fv; }
                break;
        }
    }

    public static Settings Load(string path)
    {
        try
        {
            if (!File.Exists(path))
            {
                return new Settings();
            }
            return Parse(File.ReadAllLines(path));
        }
        catch (Exception)
        {
            return new Settings();
        }
    }

    private static string ColorValue(Color color)
    {
        return "#" + (color.ToArgb() & 0xffffff).ToString("X6");
    }

    public Settings SaveEditor(string path, Settings original)
    {
        CultureInfo inv = CultureInfo.InvariantCulture;
        Dictionary<string, string> values = new Dictionary<string, string> {
            { "Opacity", Opacity.ToString("R", inv) },
            { "FontName", FontName },
            { "FontSize", FontSize.ToString("R", inv) },
            { "BadgeWidth", BadgeWidth.ToString(inv) },
            { "BadgeHeight", BadgeHeight.ToString(inv) },
            { "CornerRadius", CornerRadius.ToString(inv) },
            { "BorderWidth", BorderWidth.ToString(inv) },
            { "BorderOpacity", BorderOpacity.ToString("R", inv) },
            { "Padding", Padding.ToString(inv) },
            { "BorderColor", ColorValue(BorderColor) },
            { "KanaBackground", ColorValue(KanaBackground) },
            { "KanaForeground", ColorValue(KanaForeground) },
            { "AlnumBackground", ColorValue(AlnumBackground) },
            { "AlnumForeground", ColorValue(AlnumForeground) }
        };
        bool exists = File.Exists(path);
        // 既存 INI の外部編集を保持する。再作成時は既定値との差分を反映し、
        // 画面で編集できない監視間隔も元の設定から復元する。
        if (!exists)
        {
            values["PollIntervalMs"] = original.PollIntervalMs.ToString(inv);
            original = new Settings();
        }
        if (ShowDurationMs != original.ShowDurationMs) { values["ShowDurationMs"] = ShowDurationMs.ToString(inv); }
        if (FadeDurationMs != original.FadeDurationMs) { values["FadeDurationMs"] = FadeDurationMs.ToString(inv); }
        if (CaretMoveThresholdPx != original.CaretMoveThresholdPx) { values["CaretMoveThresholdPx"] = CaretMoveThresholdPx.ToString(inv); }
        if (OffsetX != original.OffsetX) { values["OffsetX"] = OffsetX.ToString(inv); }
        if (OffsetY != original.OffsetY) { values["OffsetY"] = OffsetY.ToString(inv); }
        if (AlwaysVisible != original.AlwaysVisible) { values["AlwaysVisible"] = AlwaysVisible.ToString(); }
        foreach (ImeMode mode in Enum.GetValues(typeof(ImeMode)))
        {
            if (HiddenModes.Contains(mode) != original.HiddenModes.Contains(mode))
            {
                values["Show" + mode] = (!HiddenModes.Contains(mode)).ToString();
            }
        }
        // 読み取りに失敗したファイルを既定値で上書きしない。
        List<string> lines = new List<string>(exists
            ? File.ReadAllLines(path, new UTF8Encoding(false, true)) : DefaultLines());
        AppRules.Merge(lines, original.Apps, Apps);
        HashSet<string> found = new HashSet<string>();
        for (int i = 0; i < lines.Count; i++)
        {
            int eq = lines[i].IndexOf('=');
            if (eq < 1) { continue; }
            string key = lines[i].Substring(0, eq).Trim();
            string value;
            if (values.TryGetValue(key, out value))
            {
                lines[i] = key + "=" + value;
                found.Add(key);
            }
        }
        foreach (var pair in values)
        {
            if (!found.Contains(pair.Key)) { lines.Add(pair.Key + "=" + pair.Value); }
        }
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllLines(temp, lines);
            if (exists) { File.Replace(temp, path, null); }
            else { File.Move(temp, path); }
        }
        finally
        {
            if (File.Exists(temp)) { File.Delete(temp); }
        }
        return Parse(lines.ToArray());
    }

    public static void WriteDefault(string path)
    {
        File.WriteAllLines(path, DefaultLines());
    }

    private static string[] DefaultLines()
    {
        return new string[] {
            "# caret-ime-badge 設定ファイル",
            "# 値を変更したらトレイメニューの「設定を再読み込み」を実行してください。",
            "",
            "# バッジの不透明度 (0.1 - 1.0)",
            "Opacity=1.0",
            "# バッジを表示し続ける時間 (ミリ秒)",
            "ShowDurationMs=800",
            "# フェードアウトにかける時間 (ミリ秒)",
            "FadeDurationMs=200",
            "# 入力開始とみなすキャレット移動量 (ピクセル、0 で移動判定なし)",
            "CaretMoveThresholdPx=2",
            "# 常時表示とモード別の表示可否",
            "AlwaysVisible=False",
            "ShowOff=True",
            "ShowHiragana=True",
            "ShowFullKatakana=True",
            "ShowHalfKatakana=True",
            "ShowFullAlnum=True",
            "ShowHalfAlnum=True",
            "ShowUnknown=True",
            "# ポーリング間隔 (ミリ秒)",
            "PollIntervalMs=120",
            "# キャレットからのバッジ位置オフセット",
            "OffsetX=6",
            "OffsetY=-4",
            "# 外観 (px)。文字サイズは pt、色は #RRGGBB",
            "FontName=" + DefaultFont,
            "FontSize=12",
            "BadgeWidth=28",
            "BadgeHeight=28",
            "CornerRadius=6",
            "BorderWidth=1",
            "BorderOpacity=1.0",
            "Padding=2",
            "BorderColor=#C0C0C0",
            "KanaBackground=#000000",
            "KanaForeground=#FFFFFF",
            "AlnumBackground=#FFFFFF",
            "AlnumForeground=#000000"
        };
    }
}
