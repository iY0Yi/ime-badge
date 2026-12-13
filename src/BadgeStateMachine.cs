using System;
using System.Drawing;

public enum BadgeAction
{
    None,
    Show,
    Move,
    /// <summary>フェードアウトを開始する</summary>
    Fade,
    /// <summary>フェードせず即座に消す</summary>
    HideNow
}

/// <summary>
/// 仕様 §5.1 の表示規則。Win32 に依存せず、時刻も引数で受け取るため単体テストできる。
/// 表示時間の管理をここに置いているのは、BadgeWindow 側に持たせるとフェード完了が
/// 状態機械に伝わらず IsShown が嘘になり、以後の表示判定が全て狂うため。
/// </summary>
public class BadgeStateMachine
{
    private readonly Settings _settings;
    private bool _hasPrev;
    private Sample _prev;
    private bool _shown;
    private Rectangle _anchor;
    private long _shownAtMs;

    public BadgeStateMachine(int moveThresholdPx, int showDurationMs)
    {
        _settings = new Settings { CaretMoveThresholdPx = moveThresholdPx, ShowDurationMs = showDurationMs };
    }

    public BadgeStateMachine(Settings settings)
    {
        _settings = settings;
    }

    public void Reset()
    {
        _hasPrev = false;
        _shown = false;
        _shownAtMs = 0;
    }

    public bool IsShown { get { return _shown; } }

    public BadgeAction Next(Sample s, long nowMs)
    {
        BadgeAction action = Decide(s, nowMs);
        if (action == BadgeAction.Show)
        {
            _shown = true;
            _anchor = s.Caret;
            _shownAtMs = nowMs;
        }
        else if (action == BadgeAction.Fade || action == BadgeAction.HideNow)
        {
            _shown = false;
        }
        _prev = s;
        _hasPrev = true;
        return action;
    }

    private BadgeAction Decide(Sample s, long nowMs)
    {
        if (!s.HasCaret || _settings.HiddenModes.Contains(s.Mode))
        {
            // Fade の後もウィンドウが残り得るため、対象外になった瞬間に消す。
            return _hasPrev && _prev.HasCaret && !_settings.HiddenModes.Contains(_prev.Mode)
                ? BadgeAction.HideNow : BadgeAction.None;
        }
        // 入力可能になった
        if (!_hasPrev || !_prev.HasCaret)
        {
            return BadgeAction.Show;
        }
        // モード変化とフォーカス移動は移動判定より先に評価する。
        // これが仕様 §5.1 の競合解決（未確定文字の変換中に切り替えた場合など）。
        if (s.Mode != _prev.Mode)
        {
            return BadgeAction.Show;
        }
        if (s.FocusChanged)
        {
            return BadgeAction.Show;
        }
        if (!_shown)
        {
            return BadgeAction.None;
        }
        AppRule display = s.Rule & ~AppRule.CaretOnly;
        if (display == AppRule.Always || (display == AppRule.Default && _settings.AlwaysVisible))
        {
            return BadgeAction.Move;
        }
        int threshold = _settings.CaretMoveThresholdPx;
        if (threshold > 0 && (Math.Abs((long)s.Caret.X - _anchor.X) >= threshold ||
            Math.Abs((long)s.Caret.Y - _anchor.Y) >= threshold))
        {
            return BadgeAction.Fade;
        }
        if (nowMs - _shownAtMs >= _settings.ShowDurationMs)
        {
            return BadgeAction.Fade;
        }
        return BadgeAction.Move;
    }
}
