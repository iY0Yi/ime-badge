using System;
using System.Collections.Generic;
using System.IO;

[Flags]
public enum AppRule
{
    Default = 0,
    Normal = 1,
    Always = 2,
    Exclude = 4,
    CaretOnly = 8
}

internal static class AppRules
{
    // 拡張子を含む形に統一し、foo.exe.exe のような名前も往復できるようにする。
    internal static string Name(string input)
    {
        string name = (input ?? "").Trim();
        if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            name = name.Substring(0, name.Length - 4);
        if (name.Length == 0 || name.Length > 251 || name.Contains("=") ||
            name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) { return null; }
        return name + ".exe";
    }

    internal static string KeyName(string key)
    {
        return key.StartsWith("App.", StringComparison.OrdinalIgnoreCase) ? Name(key.Substring(4)) : null;
    }

    internal static void Read(Dictionary<string, AppRule> rules, string name, string value)
    {
        // 表示方法は 1 つ、CaretOnly は独立。数値や重複指定は受け付けない。
        AppRule rule = AppRule.Default;
        bool hasDisplay = false;
        foreach (string part in value.Split(','))
        {
            string token = part.Trim();
            AppRule flag;
            if (!Enum.TryParse(token, true, out flag) ||
                !String.Equals(Enum.GetName(typeof(AppRule), flag), token, StringComparison.OrdinalIgnoreCase))
                return;
            if (flag == AppRule.CaretOnly)
            {
                if ((rule & flag) != 0) return;
            }
            else
            {
                if (hasDisplay) return;
                hasDisplay = true;
            }
            rule |= flag;
        }
        rules[name] = rule;
    }

    // 編集した名前の行だけ置換する。重複行を残すと削除した設定が復活する。
    internal static void Merge(List<string> lines, Dictionary<string, AppRule> before,
        Dictionary<string, AppRule> after)
    {
        var changed = new HashSet<string>(before.Keys, StringComparer.OrdinalIgnoreCase);
        changed.UnionWith(after.Keys);
        changed.RemoveWhere(delegate(string name) {
            AppRule a, b;
            return before.TryGetValue(name, out a) && after.TryGetValue(name, out b) && a == b;
        });
        if (changed.Count == 0) { return; }
        lines.RemoveAll(delegate(string line) {
            int eq = line.IndexOf('=');
            return eq > 0 && changed.Contains(KeyName(line.Substring(0, eq).Trim()));
        });
        foreach (var pair in after)
            if (changed.Contains(pair.Key)) { lines.Add("App." + pair.Key + "=" + pair.Value); }
    }
}
