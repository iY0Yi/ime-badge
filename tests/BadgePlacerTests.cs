using System.Drawing;

public static class BadgePlacerTests
{
    public static void Run()
    {
        Rectangle area = new Rectangle(-100, -100, 200, 200);
        Rectangle bounds = new Rectangle(-97, -96, 28, 28);
        Rectangle caret = new Rectangle(-90, -64, 1, 18);
        TestRunner.AssertEqual(new Point(0, 4), BadgeWindow.AnimationTravel(bounds, area, caret, AnimationDirection.Down, 32), "animation/caret");
        TestRunner.AssertEqual(new Point(0, -4), BadgeWindow.AnimationTravel(bounds, area, caret, AnimationDirection.Up, 32), "animation/top");
        TestRunner.AssertEqual(new Point(-3, 0), BadgeWindow.AnimationTravel(bounds, area, caret, AnimationDirection.Left, 32), "animation/left");
        TestRunner.AssertEqual(new Point(169, 0), BadgeWindow.AnimationTravel(bounds, area, caret, AnimationDirection.Right, int.MaxValue), "animation/right");
        TestRunner.AssertEqual(new Point(0, 32), BadgeWindow.AnimationTravel(bounds, area, Rectangle.Empty, AnimationDirection.Down, 32), "animation/distance");
        TestRunner.AssertEqual(new Point(0, -4), BadgeWindow.AnimationTravel(new Rectangle(106, 24, 28, 28),
            new Rectangle(0, 0, 800, 600), new Rectangle(100, 2, 1, 18), AnimationDirection.Up, 32), "animation/flipped-below-line");
        Point anchor = new Point(-100, -30);
        Point startOffset = new Point(0, 32);
        foreach (AttentionEasing mode in System.Enum.GetValues(typeof(AttentionEasing)))
        {
            Point start = mode == AttentionEasing.None ? anchor : new Point(-100, 2);
            TestRunner.AssertEqual(start, BadgeWindow.AnimationPosition(anchor, startOffset, mode, 0, 600), "animation/start-" + mode);
            TestRunner.AssertEqual(anchor, BadgeWindow.AnimationPosition(anchor, startOffset, mode, 600, 600), "animation/end-" + mode);
            TestRunner.AssertEqual(anchor, BadgeWindow.AnimationPosition(anchor, startOffset, mode, 100, 0), "animation/zero-" + mode);
            if (mode == AttentionEasing.Bounce) continue;
            int previous = start.Y;
            bool monotonic = true;
            for (int ms = 0; ms <= 650; ms++)
            {
                int y = BadgeWindow.AnimationPosition(anchor, startOffset, mode, ms, 600).Y;
                if (y > previous || y < anchor.Y) monotonic = false;
                previous = y;
            }
            TestRunner.AssertTrue(monotonic, "animation/no-overshoot-" + mode);
        }
        TestRunner.AssertEqual(-6, BadgeWindow.AnimationPosition(anchor, startOffset, AttentionEasing.Linear, 100, 400).Y, "animation/linear");
        TestRunner.AssertEqual(0, BadgeWindow.AnimationPosition(anchor, startOffset, AttentionEasing.EaseIn, 100, 400).Y, "animation/in");
        TestRunner.AssertEqual(-12, BadgeWindow.AnimationPosition(anchor, startOffset, AttentionEasing.EaseOut, 100, 400).Y, "animation/out");
        TestRunner.AssertEqual(-73, BadgeWindow.AnimationPosition(anchor, new Point(32, 0), AttentionEasing.EaseInOut, 100, 400).X, "animation/in-out");
        Point peak = new Point(0, -8);
        TestRunner.AssertEqual(anchor, BadgeWindow.AnimationPosition(anchor, startOffset, AttentionEasing.Bounce, 100, 400, peak), "bounce/cross");
        TestRunner.AssertEqual(-38, BadgeWindow.AnimationPosition(anchor, startOffset, AttentionEasing.Bounce, 200, 400, peak).Y, "bounce/peak");
        TestRunner.AssertEqual(-34, BadgeWindow.AnimationPosition(anchor, startOffset, AttentionEasing.Bounce, 300, 400, peak).Y, "bounce/return");
        TestRunner.AssertEqual(anchor, BadgeWindow.AnimationPosition(anchor, startOffset, AttentionEasing.Bounce, 400, 400, peak), "bounce/settled");
        TestRunner.AssertEqual(new Point(0, 4), BadgeWindow.AnimationTravel(bounds, area, caret, AnimationDirection.Up, 32, true), "animation/up-from-below");
        Rectangle work = new Rectangle(0, 0, 1920, 1040);
        Size badge = new Size(64, 22);

        Point extreme = BadgePlacer.Place(new Rectangle(500, 300, 1, 20), badge, work, int.MaxValue, int.MinValue);
        TestRunner.AssertEqual(new Point(0, work.Bottom - badge.Height), extreme, "place/extreme");

        // 通常: キャレットの右上
        Point p = BadgePlacer.Place(new Rectangle(500, 300, 1, 20), badge, work, 6, -4);
        TestRunner.AssertEqual(506, p.X, "place/normal-x");
        TestRunner.AssertEqual(274, p.Y, "place/normal-y");

        // 右端: 左へ反転
        Point r = BadgePlacer.Place(new Rectangle(1900, 300, 1, 20), badge, work, 6, -4);
        TestRunner.AssertEqual(1830, r.X, "place/flip-left-x");

        Settings custom = Settings.Parse(new string[] { "BadgeWidth=90", "BadgeHeight=36" });
        Size resized = new Size(custom.BadgeWidth, custom.BadgeHeight);
        Point flipped = BadgePlacer.Place(new Rectangle(1870, 300, 1, 20), resized, work, 6, -4);
        TestRunner.AssertEqual(new Point(1774, 260), flipped, "place/custom-size");

        // 上端: 下へ反転
        Point t = BadgePlacer.Place(new Rectangle(500, 2, 1, 20), badge, work, 6, -4);
        TestRunner.AssertEqual(26, t.Y, "place/flip-down-y");

        // 反転してもなお収まらない場合は作業領域内にクランプする
        Point c = BadgePlacer.Place(new Rectangle(0, 0, 1, 20), badge, work, 6, -4);
        TestRunner.AssertTrue(c.X >= work.Left, "place/clamp-left");
        TestRunner.AssertTrue(c.Y >= work.Top, "place/clamp-top");
        TestRunner.AssertTrue(c.X + badge.Width <= work.Right, "place/clamp-right");
        TestRunner.AssertTrue(c.Y + badge.Height <= work.Bottom, "place/clamp-bottom");

        // 原点が (0,0) でないモニタ（マルチモニタの副画面）でも作業領域を尊重する
        Rectangle work2 = new Rectangle(1920, 0, 1280, 1024);
        Point m = BadgePlacer.Place(new Rectangle(3190, 500, 1, 20), badge, work2, 6, -4);
        TestRunner.AssertTrue(m.X >= work2.Left, "place/second-monitor-left");
        TestRunner.AssertTrue(m.X + badge.Width <= work2.Right, "place/second-monitor-right");

        Rectangle left = new Rectangle(-2560, -360, 2560, 1400);
        Point corner = BadgePlacer.Place(new Rectangle(-2, -359, 1, 32), badge, left, 6, -4);
        TestRunner.AssertEqual(new Point(-72, -323), corner, "place/negative-monitor-flip");
    }
}
