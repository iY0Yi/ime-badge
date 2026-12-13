using System;
using System.Drawing;
using System.Windows.Automation;
using System.Windows.Automation.Text;

public static class CaretLocator
{
    private static readonly Guid IID_IAccessible =
        new Guid("618736e0-3c3d-11cf-810c-00aa00389b71");

    /// <summary>
    /// UIA が返す矩形がキャレットとして妥当かを判定する。
    /// UIA は行全体や要素全体を返すことがあり(VS Code 1663x19、Edge 548x40)、
    /// そのまま使うとバッジが行頭に飛ぶ。
    /// </summary>
    public static bool IsPlausibleCaret(Rectangle r)
    {
        if (r.Width <= 0 || r.Height <= 0)
        {
            return false;
        }
        return r.Width <= r.Height * 4;
    }

    /// <summary>
    /// 両手段の生の結果から採用する矩形を決める。純粋関数。
    ///
    /// MSAA が「キャレットはあるが面積が無い」と答えた場合、それはテキスト欄に
    /// フォーカスが無いという意味である(Chromium で実測)。この場合 UIA に問い直しては
    /// ならない — Web ページ本体は TextPattern を持つため、別位置にバッジを出してしまう。
    /// </summary>
    public static bool ChooseCaret(bool msaaOk, Rectangle msaa, bool uiaOk, Rectangle uia, out Rectangle rect)
    {
        if (msaaOk)
        {
            if (IsPlausibleCaret(msaa))
            {
                rect = msaa;
                return true;
            }
            rect = Rectangle.Empty;
            return false;
        }
        if (uiaOk && IsPlausibleCaret(uia))
        {
            rect = uia;
            return true;
        }
        rect = Rectangle.Empty;
        return false;
    }

    public static bool TryGetCaret(IntPtr hwndFocus, out Rectangle rect, bool allowFallback = true)
    {
        Rectangle msaa;
        bool msaaOk = TryMsaaCaret(hwndFocus, out msaa);
#if CARET_PROBE
        if (msaaOk) { CaretProbe.Msaa = CaretProbe.Describe(msaa); }
#endif
        if (msaaOk)
        {
            return ChooseCaret(true, msaa, false, Rectangle.Empty, out rect);
        }
        AutomationElement focused;
        Rectangle uia;
        bool uiaOk = TryUiaCaret(out uia, out focused);
#if CARET_PROBE
        CaretProbe.Uia = uiaOk ? CaretProbe.Describe(uia) : "missing";
#endif
        if (ChooseCaret(false, msaa, uiaOk, uia, out rect)) { return true; }
        return allowFallback && TryExplorerAnchor(hwndFocus, focused, out rect);
    }

    // 空欄やパス全選択では文字単位の矩形が得られない。対象を Explorer の
    // 2 つの編集欄に限定し、候補リストを含まない TextBox 自体を基準にする。
    private static bool TryExplorerAnchor(IntPtr hwndFocus, AutomationElement edit, out Rectangle rect)
    {
        rect = Rectangle.Empty;
        if (edit == null || !NativeMethods.HasClass(hwndFocus, "InputSiteWindowClass")) { return false; }
        IntPtr window = NativeMethods.GetForegroundWindow();
        if (!NativeMethods.HasClass(window, "CabinetWClass")) { return false; }
        try
        {
            int pid;
            if (NativeMethods.GetFocusWindow(window, out pid) != hwndFocus ||
                edit.Current.ProcessId != pid || edit.Current.ControlType != ControlType.Edit ||
                !edit.Current.HasKeyboardFocus || !edit.Current.IsEnabled || edit.Current.IsOffscreen)
            {
                return false;
            }
            AutomationElement parent = TreeWalker.ControlViewWalker.GetParent(edit);
            if (parent == null || parent.Current.ClassName != "AutoSuggestBox") { return false; }
            string id = parent.Current.AutomationId;
            System.Windows.Rect bounds = edit.Current.BoundingRectangle;
            return window == NativeMethods.GetForegroundWindow() && ExplorerAnchor(id, bounds, out rect);
        }
        catch (Exception) { return false; } // フォーカス移動中に要素が消える場合がある
    }

    internal static bool ExplorerAnchor(string parentId, System.Windows.Rect bounds, out Rectangle rect)
    {
        rect = Rectangle.Empty;
        if (parentId != "FileExplorerSearchBox" && parentId != "PART_AutoSuggestBox") { return false; }
        // UIA の座標は double。NaN や無限大を除外し、画面端での反転に使う
        // Rectangle.Bottom も int の範囲に収める。
        if (!(bounds.Width >= 1 && bounds.Height >= 1 && bounds.Height <= int.MaxValue &&
              bounds.Left >= int.MinValue && bounds.Right <= int.MaxValue &&
              bounds.Top >= int.MinValue && bounds.Bottom <= int.MaxValue))
        {
            return false;
        }
        rect = new Rectangle((int)bounds.X, (int)bounds.Y, 1, (int)bounds.Height);
        return true;
    }

    /// <summary>MSAA の生の結果。妥当性判定は行わない。</summary>
    public static bool TryMsaaCaret(IntPtr hwnd, out Rectangle rect)
    {
        rect = Rectangle.Empty;
        if (hwnd == IntPtr.Zero)
        {
            return false;
        }
        try
        {
            Guid iid = IID_IAccessible;
            object acc;
            int hr = NativeMethods.AccessibleObjectFromWindow(hwnd, NativeMethods.OBJID_CARET, ref iid, out acc);
            if (hr != 0 || acc == null)
            {
                return false;
            }
            Accessibility.IAccessible ia = acc as Accessibility.IAccessible;
            if (ia == null)
            {
                return false;
            }
            int x, y, w, h;
            ia.accLocation(out x, out y, out w, out h, (object)0);
#if CARET_PROBE
            try { CaretProbe.State = Convert.ToInt32(ia.get_accState(0)).ToString("X"); }
            catch (Exception) { } // 診断の失敗で矩形を捨てない
#endif
            if (x == 0 && y == 0 && w == 0 && h == 0)
            {
#if CARET_PROBE
                CaretProbe.Msaa = "all-zero";
#endif
                return false;
            }
            rect = new Rectangle(x, y, w, h);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>UIA の生の結果。妥当性判定は行わない。</summary>
    public static bool TryUiaCaret(out Rectangle rect)
    {
        AutomationElement focused;
        return TryUiaCaret(out rect, out focused);
    }

    private static bool TryUiaCaret(out Rectangle rect, out AutomationElement el)
    {
        rect = Rectangle.Empty;
        el = null;
        try
        {
            el = AutomationElement.FocusedElement;
            if (el == null)
            {
                return false;
            }
            object pattern;
            if (!el.TryGetCurrentPattern(TextPattern.Pattern, out pattern))
            {
#if CARET_PROBE
                CaretProbe.TextPattern = "no";
#endif
                return false;
            }
#if CARET_PROBE
            CaretProbe.TextPattern = "yes";
#endif
            TextPattern tp = pattern as TextPattern;
            if (tp == null)
            {
                return false;
            }
            TextPatternRange[] sel = tp.GetSelection();
            if (sel == null || sel.Length == 0)
            {
                return false;
            }
            System.Windows.Rect[] rects = sel[0].GetBoundingRectangles();
            if (rects.Length < 1)
            {
                // 折りたたまれたキャレットは矩形を返さないので 1 文字分広げる
                TextPatternRange widened = sel[0].Clone();
                widened.MoveEndpointByUnit(TextPatternRangeEndpoint.End, TextUnit.Character, 1);
                rects = widened.GetBoundingRectangles();
            }
            if (rects.Length < 1)
            {
                return false;
            }
            System.Windows.Rect r0 = rects[0];
            rect = new Rectangle(
                (int)r0.X, (int)r0.Y, (int)r0.Width, (int)r0.Height);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }
}
