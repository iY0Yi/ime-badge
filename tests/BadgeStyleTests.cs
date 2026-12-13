using System.Drawing;

public static class BadgeStyleTests
{
    public static void Run()
    {
        Settings s = new Settings();
        Check(s, ImeMode.Hiragana, "あ", Color.White, Color.Black);
        Check(s, ImeMode.FullKatakana, "ア", Color.White, Color.Black);
        Check(s, ImeMode.HalfKatakana, "ｱ", Color.White, Color.Black);
        Check(s, ImeMode.FullAlnum, "Ａ", Color.Black, Color.White);
        Check(s, ImeMode.HalfAlnum, "A", Color.Black, Color.White);
        Check(s, ImeMode.Off, "A", Color.Black, Color.White);
        Check(s, ImeMode.Unknown, "?", Color.White, Color.DimGray);

        Settings custom = Settings.Parse(new string[] {
            "KanaForeground=#112233", "KanaBackground=#AABBCC",
            "AlnumForeground=#FF0000", "AlnumBackground=#ffff00"
        });
        Check(custom, ImeMode.HalfKatakana, "ｱ", Color.FromArgb(17,34,51), Color.FromArgb(170,187,204));
        Check(custom, ImeMode.Off, "A", Color.Red, Color.Yellow);
    }

    private static void Check(Settings s, ImeMode mode, string glyph, Color fore, Color back)
    {
        BadgeStyle style = BadgeStyles.For(mode, s);
        TestRunner.AssertEqual(glyph, style.Glyph, "glyph/" + mode);
        TestRunner.AssertEqual(fore.ToArgb(), style.Fore.ToArgb(), "foreground/" + mode);
        TestRunner.AssertEqual(back.ToArgb(), style.Background.ToArgb(), "background/" + mode);
    }
}
