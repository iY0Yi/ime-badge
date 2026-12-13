using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

public static class BadgeRenderer
{
    // 呼び出し側が破棄する。全体の不透明度は表示時に適用する。
    public static Bitmap Render(Settings s, ImeMode mode, float dpi)
    {
        return Render(s, BadgeStyles.For(mode, s), dpi);
    }

    internal static Bitmap Render(Settings s, BadgeStyle style, float dpi)
    {
        Bitmap image = new Bitmap(s.BadgeWidth, s.BadgeHeight, PixelFormat.Format32bppPArgb);
        try
        {
            using (Graphics g = Graphics.FromImage(image))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                Rectangle bounds = new Rectangle(Point.Empty, image.Size);
                if (s.BorderWidth > 0)
                {
                    int alpha = (int)Math.Round(255 * s.BorderOpacity);
                    Fill(g, bounds, s.CornerRadius, Color.FromArgb(alpha, s.BorderColor));
                    bounds.Inflate(-s.BorderWidth, -s.BorderWidth);
                }
                int innerRadius = Math.Max(0, s.CornerRadius - s.BorderWidth);
                Fill(g, bounds, innerRadius, style.Background);
                // 角の円弧に内接する矩形に収め、余白ゼロでも字が枠に重ならないようにする。
                int inset = Math.Max(s.Padding, (int)Math.Ceiling(innerRadius * (1 - 1 / Math.Sqrt(2))));
                bounds.Inflate(-inset, -inset);
                if (!string.IsNullOrEmpty(style.Glyph))
                {
                    DrawGlyph(g, bounds, style, s, dpi);
                }
            }
            return image;
        }
        catch
        {
            image.Dispose();
            throw;
        }
    }

    private static void Fill(Graphics g, Rectangle rect, int radius, Color color)
    {
        using (SolidBrush brush = new SolidBrush(color))
        using (GraphicsPath path = RoundedRect(rect, radius))
        {
            g.FillPath(brush, path);
        }
    }

    private static FontFamily ResolveFont(string name)
    {
        try { return new FontFamily(name); }
        catch (ArgumentException)
        {
            try { return new FontFamily(Settings.DefaultFont); }
            catch (ArgumentException) { return FontFamily.GenericSansSerif; }
        }
    }

    private static void DrawGlyph(Graphics g, Rectangle box, BadgeStyle style, Settings s, float dpi)
    {
        using (FontFamily family = ResolveFont(s.FontName))
        using (GraphicsPath glyph = new GraphicsPath())
        using (SolidBrush brush = new SolidBrush(style.Fore))
        {
            FontStyle weight = family.IsStyleAvailable(FontStyle.Bold) ? FontStyle.Bold : FontStyle.Regular;
            using (StringFormat format = StringFormat.GenericTypographic)
            {
                glyph.AddString(style.Glyph, family, (int)weight, s.FontSize * dpi / 72f,
                    PointF.Empty, format);
            }
            // 全角・半角とも字面の中心を揃え、大きすぎる場合だけ縮小する。
            RectangleF ink = glyph.GetBounds();
            if (ink.Width <= 0 || ink.Height <= 0) { return; }
            float scale = Math.Min(1f, Math.Min(box.Width / ink.Width, box.Height / ink.Height));
            float x = box.X + (box.Width - ink.Width * scale) / 2 - ink.X * scale;
            float y = box.Y + (box.Height - ink.Height * scale) / 2 - ink.Y * scale;
            using (Matrix transform = new Matrix(scale, 0, 0, scale, x, y))
            {
                glyph.Transform(transform);
                g.FillPath(brush, glyph);
            }
        }
    }

    internal static GraphicsPath RoundedRect(RectangleF bounds, float radius)
    {
        float d = radius * 2f;
        GraphicsPath path = new GraphicsPath();
        if (radius == 0)
        {
            path.AddRectangle(bounds);
            return path;
        }
        path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
        path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
        path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}
