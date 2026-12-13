using System.Drawing;

public static class BadgeRendererTests
{
    public static void Run()
    {
        Settings s = new Settings();
        foreach (ImeMode mode in System.Enum.GetValues(typeof(ImeMode)))
        {
            BadgeStyle style = BadgeStyles.For(mode, s);
            using (Bitmap image = BadgeRenderer.Render(s, mode, 96))
            {
                TestRunner.AssertEqual(new Size(28, 28), image.Size, "render/size/" + mode);
                TestRunner.AssertEqual((byte)0, image.GetPixel(0, 0).A, "render/corner/" + mode);
                TestRunner.AssertEqual(s.BorderColor.ToArgb(), image.GetPixel(14, 0).ToArgb(), "render/border/" + mode);
                TestRunner.AssertEqual(style.Background.ToArgb(), image.GetPixel(14, 2).ToArgb(), "render/fill/" + mode);
                CheckInk(image, s, style.Background, 3, "render/ink/" + mode);
            }
            foreach (int dpi in new int[] { 120, 144, 192 })
            {
                using (Bitmap image = BadgeRenderer.Render(s, mode, dpi))
                {
                    CheckInk(image, s, style.Background, 3, "render/" + dpi + "/" + mode);
                }
            }
        }

        foreach (double opacity in new double[] { 0, 0.5 })
        {
            Settings faded = new Settings { BorderOpacity = opacity, Opacity = 0.6 };
            using (Bitmap image = BadgeRenderer.Render(faded, ImeMode.Hiragana, 96))
            using (Bitmap original = BadgeRenderer.Render(s, ImeMode.Hiragana, 96))
            {
                TestRunner.AssertEqual((byte)(opacity == 0 ? 0 : 128), image.GetPixel(14, 0).A, "border/alpha/" + opacity);
                bool same = true;
                for (int y = 6; y < 22; y++)
                {
                    for (int x = 1; x < 27; x++)
                    {
                        same &= image.GetPixel(x, y) == original.GetPixel(x, y);
                    }
                }
                TestRunner.AssertTrue(same, "border/interior/" + opacity);
            }
        }

        Settings round = Settings.Parse(new string[] {
            "BadgeWidth=16", "BadgeHeight=16", "CornerRadius=8", "Padding=0", "FontSize=72"
        });
        using (Bitmap image = BadgeRenderer.Render(round, ImeMode.Off, 96))
        {
            CheckInk(image, round, Color.White, 3, "render/circle");
        }

        Settings custom = Settings.Parse(new string[] {
            "BadgeWidth=48", "BadgeHeight=20", "CornerRadius=0", "BorderWidth=0",
            "FontName=Missing Font 13579", "FontSize=72", "Padding=4", "KanaBackground=#FF00FF"
        });
        using (Bitmap image = BadgeRenderer.Render(custom, ImeMode.Hiragana, 192))
        {
            TestRunner.AssertEqual(new Size(48, 20), image.Size, "render/custom-size");
            TestRunner.AssertEqual(Color.Magenta.ToArgb(), image.GetPixel(0, 0).ToArgb(), "render/square");
            CheckInk(image, custom, Color.Magenta, 4, "render/fit-fallback");
        }
    }

    private static void CheckInk(Bitmap image, Settings settings, Color background, int inset, string label)
    {
        // 角のアンチエイリアスを字面に含めないよう、同じ枠と背景だけの画像から差を取る。
        BadgeStyle blank = new BadgeStyle("", background, background);
        using (Bitmap reference = BadgeRenderer.Render(settings, blank, 96))
        {
            CheckBounds(image, reference, inset, label);
        }
    }

    private static void CheckBounds(Bitmap image, Bitmap reference, int inset, string label)
    {
        int left = image.Width, top = image.Height, right = -1, bottom = -1;
        for (int y = 0; y < image.Height; y++)
        {
            for (int x = 0; x < image.Width; x++)
            {
                if (image.GetPixel(x, y).ToArgb() == reference.GetPixel(x, y).ToArgb()) { continue; }
                left = System.Math.Min(left, x);
                right = System.Math.Max(right, x);
                top = System.Math.Min(top, y);
                bottom = System.Math.Max(bottom, y);
            }
        }
        TestRunner.AssertTrue(right >= left && bottom >= top, label + "/visible");
        TestRunner.AssertTrue(left >= inset && top >= inset && right < image.Width - inset &&
            bottom < image.Height - inset, label + "/inside");
        TestRunner.AssertTrue(System.Math.Abs(left + right + 1 - image.Width) <= 1 &&
            System.Math.Abs(top + bottom + 1 - image.Height) <= 1, label + "/center");
    }
}
