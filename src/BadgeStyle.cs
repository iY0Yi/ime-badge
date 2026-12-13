using System.Drawing;

public struct BadgeStyle
{
    public string Glyph;
    public Color Fore;
    public Color Background;

    public BadgeStyle(string glyph, Color fore, Color background)
    {
        Glyph = glyph;
        Fore = fore;
        Background = background;
    }
}

public static class BadgeStyles
{
    public static BadgeStyle For(ImeMode mode, Settings settings)
    {
        switch (mode)
        {
            case ImeMode.Hiragana: return new BadgeStyle("あ", settings.KanaForeground, settings.KanaBackground);
            case ImeMode.FullKatakana: return new BadgeStyle("ア", settings.KanaForeground, settings.KanaBackground);
            case ImeMode.HalfKatakana: return new BadgeStyle("ｱ", settings.KanaForeground, settings.KanaBackground);
            case ImeMode.FullAlnum: return new BadgeStyle("Ａ", settings.AlnumForeground, settings.AlnumBackground);
            case ImeMode.HalfAlnum: return new BadgeStyle("A", settings.AlnumForeground, settings.AlnumBackground);
            case ImeMode.Off: return new BadgeStyle("A", settings.AlnumForeground, settings.AlnumBackground);
            default: return new BadgeStyle("?", Color.White, Color.DimGray);
        }
    }
}
