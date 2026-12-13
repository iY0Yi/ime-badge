using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;

internal sealed class SettingsForm : Form
{
    private readonly NumericUpDown _width, _height, _radius, _border, _padding, _opacity, _borderOpacity, _size;
    private readonly Button _kanaBg, _kanaFg, _alphaBg, _alphaFg, _line;
    private readonly ComboBox _font = new ComboBox();
    private readonly Panel _preview = new PreviewPanel();
    private readonly Panel _appearance = new Panel { Name = "Appearance" };
    private readonly Panel _behavior = new Panel { Name = "Behavior" };
    private readonly Panel _apps = new Panel { Name = "Apps" };
    private readonly RadioButton _appsLink;
    private readonly CheckBox _exclude = new CheckBox { Text = "登録したアプリだけに表示する", AutoSize = true };
    private readonly ComboBox _easing = new ComboBox {
        DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "イージング"
    };
    private readonly NumericUpDown _animationDuration, _distance;
    private readonly ComboBox _direction = new ComboBox {
        DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "方向"
    };
    private static readonly Color Ink = Color.FromArgb(49, 49, 46);
    private static readonly Color Muted = Color.FromArgb(103, 103, 99);
    private static readonly Color Line = Color.FromArgb(225, 225, 221);
    private static readonly Color Tint = Color.FromArgb(248, 248, 246);
    private readonly Font _titleFont = new Font(Settings.DefaultFont, 15, FontStyle.Bold);
    private readonly Font _bodyFont = new Font(Settings.DefaultFont, 9.5f);
    private readonly DataGridView _rules = new DataGridView();
    private static readonly string[] DisplayNames = { "全体設定に従う", "通常表示", "常時表示", "除外" };
    private static readonly AppRule[] Displays = { AppRule.Default, AppRule.Normal, AppRule.Always, AppRule.Exclude };
    private readonly CheckBox _always = new CheckBox { Text = "常時表示", AutoSize = true };
    private readonly NumericUpDown _duration, _fade, _threshold, _x, _y;
    private readonly System.Collections.Generic.Dictionary<ImeMode, CheckBox> _modes =
        new System.Collections.Generic.Dictionary<ImeMode, CheckBox>();
    private bool _updating;
    private Settings _current;

    private sealed class PreviewPanel : Panel
    {
        public PreviewPanel() { DoubleBuffered = true; }
    }

    public SettingsForm(Settings current, string path, Action<Settings> apply)
    {
        _current = current;
        Text = "IME Badge 設定";
        Icon = TrayIcon.Load(SystemInformation.IconSize);
        Font = _bodyFont;
        BackColor = Color.White;
        ForeColor = Ink;
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        AutoScroll = true;
        ClientSize = new Size(790, 660);
        Panel sidebar = new Panel { BackColor = Color.White };
        sidebar.SetBounds(0, 0, 166, 660);
        Controls.Add(sidebar);
        Label title = new Label { AutoSize = true, Font = _titleFont, Location = new Point(196, 20) };
        Controls.Add(title);
        RadioButton appearance = Section(sidebar, title, "外観", _appearance, 18);
        Section(sidebar, title, "表示動作", _behavior, 60);
        _appsLink = Section(sidebar, title, "アプリ別", _apps, 102);
        appearance.Checked = true;
        BuildApps();
        Controls.Add(new Panel { BackColor = Line, Left = 198, Top = 600, Width = 560, Height = 1 });

        Caption("日本語", 20, 12);
        Caption("英語", 308, 12);
        _preview.SetBounds(20, 38, 560, 272);
        _preview.BackColor = Color.FromArgb(243, 243, 241);
        _preview.Paint += PaintSamples;
        _appearance.Controls.Add(_preview);
        _kanaBg = Swatch("背景", 20, 320, "日本語");
        _kanaFg = Swatch("文字", 160, 320, "日本語");
        _alphaBg = Swatch("背景", 308, 320, "英語");
        _alphaFg = Swatch("文字", 448, 320, "英語");

        _width = Number("幅 (px)", 20, 370, 16, 256);
        _height = Number("高さ (px)", 164, 370, 16, 256);
        _radius = Number("角丸 (px)", 308, 370, 0, 128);
        _padding = Number("余白 (px)", 452, 370, 0, 124);
        _border = Number("枠幅 (px)", 20, 414, 0, 124);
        _line = Swatch("枠色", 164, 414);
        _borderOpacity = Number("枠線の不透明度 (%)", 308, 414, 0, 100, 2, 144);
        _size = Number("文字 (pt)", 20, 458, 4, 72, 2);
        Caption("フォント", 164, 458);
        _font.SetBounds(228, 458, 352, 26);
        _font.DropDownStyle = ComboBoxStyle.DropDownList;
        foreach (FontFamily family in FontFamily.Families)
        {
            using (family) { _font.Items.Add(family.Name); }
        }
        _font.SelectedIndexChanged += Changed;
        _appearance.Controls.Add(_font);
        _opacity = Number("全体の不透明度 (%)", 20, 502, 10, 100, 2, 144);
        Caption("上限はバッジのサイズに応じて変わります。", 308, 502);

        _always.Location = new Point(24, 22);
        _behavior.Controls.Add(_always);
        Caption("入力中もキャレットに追従します。", 150, 18, _behavior);
        _duration = BehaviorNumber("表示時間 (ms)", 24, 66, 0);
        _fade = BehaviorNumber("フェード時間 (ms)", 312, 66, 0);
        _threshold = BehaviorNumber("移動しきい値 (px)", 24, 110, 0);
        Caption("0 で移動による非表示を無効にします。", 312, 110, _behavior);
        Caption("表示時のアニメーション", 24, 148, _behavior);
        Caption("イージング", 24, 184, _behavior);
        _easing.SetBounds(160, 184, 126, 26);
        foreach (AttentionEasing mode in Enum.GetValues(typeof(AttentionEasing))) { _easing.Items.Add(mode); }
        _behavior.Controls.Add(_easing);
        _animationDuration = BehaviorNumber("再生時間 (ms)", 312, 184, 0);
        Caption("方向", 24, 222, _behavior);
        _direction.SetBounds(160, 222, 126, 26);
        _direction.Items.AddRange(new object[] { "上", "下", "左", "右" });
        _behavior.Controls.Add(_direction);
        _distance = BehaviorNumber("移動量 (px)", 312, 222, 0);
        _easing.SelectedIndexChanged += delegate {
            _direction.Enabled = _distance.Enabled = _animationDuration.Enabled = !Equals(_easing.SelectedItem, AttentionEasing.None);
        };
        _always.CheckedChanged += delegate {
            _duration.Enabled = _fade.Enabled = _threshold.Enabled = !_always.Checked;
        };
        Caption("キャレットからの位置", 24, 260, _behavior);
        _x = BehaviorNumber("横方向 (px)", 24, 292, int.MinValue);
        _y = BehaviorNumber("縦方向 (px)", 312, 292, int.MinValue);
        Caption("キャレットの左上を基準に、バッジの左下を右・下が正の方向にずらします。", 24, 320, _behavior);
        Caption("表示する入力モード", 24, 355, _behavior);
        AddMode(global::ImeMode.Hiragana, "ひらがな（あ）", 24, 393);
        AddMode(global::ImeMode.FullKatakana, "全角カタカナ（ア）", 24, 427);
        AddMode(global::ImeMode.HalfKatakana, "半角カタカナ（ｱ）", 24, 461);
        AddMode(global::ImeMode.Off, "直接入力（A）", 312, 393);
        AddMode(global::ImeMode.FullAlnum, "全角英数（Ａ）", 312, 427);
        AddMode(global::ImeMode.HalfAlnum, "半角英数（A）", 312, 461);
        AddMode(global::ImeMode.Unknown, "状態不明（?）", 312, 495);

        Button reset = Command("このページを初期値に戻す", 198, 614, 184);
        reset.Click += delegate {
            Settings defaults = Settings.CreateDefault();
            if (appearance.Checked) { Populate(defaults); }
            else if (_appsLink.Checked) { PopulateApps(defaults); }
            else { PopulateBehavior(defaults); }
        };
        Button cancel = Command("キャンセル", 444, 614, 104);
        Button commit = Command("適用", 558, 614, 94);
        Button save = Command("保存", 662, 614, 96);
        save.BackColor = Ink;
        save.ForeColor = Color.White;
        save.FlatAppearance.BorderSize = 0;
        save.FlatAppearance.MouseOverBackColor = Muted;
        save.FlatAppearance.MouseDownBackColor = Color.Black;
        AcceptButton = save;
        CancelButton = cancel;
        cancel.Click += delegate { Close(); };
        EventHandler persist = delegate(object sender, EventArgs args) {
            Settings saved;
            try { saved = SaveChanges(path); }
            catch (Exception ex)
            {
                MessageBox.Show(this, "設定を保存できませんでした。\n" + ex.Message,
                    Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            apply(saved);
            if (sender == save) { Close(); }
        };
        commit.Click += persist;
        save.Click += persist;
        PopulateApps(current);
        PopulateBehavior(current);
        Populate(current);
        if (current.NeedsAppRegistration) { _appsLink.Checked = true; }
    }

    internal Settings SaveChanges(string path)
    {
        // 外部編集をマージした結果を次の差分比較と画面の両方に使う。
        _current = Draft().SaveEditor(path, _current);
        Populate(_current);
        PopulateBehavior(_current);
        PopulateApps(_current);
        return _current;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            if (Icon != null) Icon.Dispose();
            _bodyFont.Dispose();
            _titleFont.Dispose();
        }
    }

    private RadioButton Section(Panel sidebar, Label title, string name, Panel page, int y)
    {
        page.SetBounds(178, 58, 604, 538);
        page.Visible = false;
        Controls.Add(page);
        RadioButton link = new RadioButton {
            Appearance = Appearance.Button, FlatStyle = FlatStyle.Flat, Text = name,
            Padding = new Padding(12, 0, 0, 0), TextAlign = ContentAlignment.MiddleLeft,
            UseVisualStyleBackColor = false, BackColor = Color.White
        };
        link.SetBounds(10, y, 146, 36);
        link.FlatAppearance.BorderSize = 0;
        link.FlatAppearance.CheckedBackColor = Tint;
        link.FlatAppearance.MouseOverBackColor = Tint;
        link.FlatAppearance.MouseDownBackColor = Tint;
        link.CheckedChanged += delegate {
            page.Visible = link.Checked;
            if (link.Checked) { title.Text = name; }
        };
        sidebar.Controls.Add(link);
        return link;
    }

    private void PopulateApps(Settings current)
    {
        _exclude.Checked = current.ExcludeUnlisted;
        _rules.Rows.Clear();
        foreach (var pair in current.Apps)
        {
            int index = Array.IndexOf(Displays, pair.Value & ~AppRule.CaretOnly);
            _rules.Rows.Add(pair.Key, DisplayNames[index], (pair.Value & AppRule.CaretOnly) == 0);
        }
    }

    private void BuildApps()
    {
        _exclude.Location = new Point(20, 12);
        _apps.Controls.Add(_exclude);
        Caption("オンの場合、未登録のアプリや名前を取得できないアプリでは表示しません。", 20, 36, _apps);
        Caption("「追加」でプロセス名を入力してください。例  notepad.exe（.exe は省略可）", 20, 68, _apps);
        _rules.SetBounds(20, 106, 560, 282);
        _rules.BackgroundColor = Tint;
        _rules.BorderStyle = BorderStyle.None;
        _rules.GridColor = Line;
        _rules.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        _rules.EnableHeadersVisualStyles = false;
        _rules.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
        _rules.ColumnHeadersDefaultCellStyle.BackColor = Tint;
        _rules.ColumnHeadersDefaultCellStyle.ForeColor = Muted;
        _rules.ColumnHeadersHeight = 34;
        _rules.RowTemplate.Height = 32;
        _rules.DefaultCellStyle.SelectionBackColor = Color.FromArgb(225, 239, 252);
        _rules.DefaultCellStyle.SelectionForeColor = Ink;
        _rules.AllowUserToAddRows = false;
        _rules.AllowUserToResizeRows = false;
        _rules.RowHeadersVisible = false;
        _rules.MultiSelect = false;
        _rules.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        _rules.EditMode = DataGridViewEditMode.EditOnEnter;
        _rules.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        _rules.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "プロセス名", FillWeight = 45,
            SortMode = DataGridViewColumnSortMode.NotSortable });
        var display = new DataGridViewComboBoxColumn { HeaderText = "表示方法", FillWeight = 30 };
        display.Items.AddRange(DisplayNames);
        _rules.Columns.Add(display);
        _rules.Columns.Add(new DataGridViewCheckBoxColumn { HeaderText = "代替表示を許可", FillWeight = 25 });
        _apps.Controls.Add(_rules);
        Command("追加", 20, 400, 104, _apps).Click += delegate {
            int row = _rules.Rows.Add("", DisplayNames[0], true);
            _rules.CurrentCell = _rules[0, row];
            _rules.Focus();
            _rules.BeginEdit(true);
        };
        Command("選択行を削除", 136, 400, 136, _apps).Click += delegate {
            if (_rules.CurrentRow != null) { _rules.Rows.RemoveAt(_rules.CurrentRow.Index); }
        };
        Caption("代替表示は、キャレット位置を取得できないときに入力欄を基準に表示します。", 20, 448, _apps);
        Caption("対象はエクスプローラーの検索欄とアドレスバーです。除外時は表示しません。", 20, 474, _apps);
        Caption("「表示動作」で非表示にした入力モードは、常時表示でも表示しません。", 20, 500, _apps);
    }

    private NumericUpDown BehaviorNumber(string label, int x, int y, int min)
    {
        return Number(label, x, y, min, int.MaxValue, 0, 136, _behavior);
    }

    private void AddMode(ImeMode mode, string text, int x, int y)
    {
        CheckBox box = new CheckBox { Text = text, AutoSize = true, Left = x, Top = y };
        _behavior.Controls.Add(box);
        _modes.Add(mode, box);
    }

    private void PopulateBehavior(Settings s)
    {
        _updating = true;
        _easing.SelectedItem = s.Easing;
        _animationDuration.Value = s.AnimationDurationMs;
        _distance.Value = s.AnimationDistancePx;
        _direction.SelectedIndex = (int)s.Direction;
        _always.Checked = s.AlwaysVisible;
        _duration.Value = s.ShowDurationMs;
        _fade.Value = s.FadeDurationMs;
        _threshold.Value = s.CaretMoveThresholdPx;
        _x.Value = s.OffsetX;
        _y.Value = s.OffsetY;
        foreach (var pair in _modes) { pair.Value.Checked = !s.HiddenModes.Contains(pair.Key); }
        _updating = false;
    }

    private void Caption(string text, int x, int y, Control page = null)
    {
        (page ?? _appearance).Controls.Add(new Label { ForeColor = Muted, Text = text, AutoSize = true, Left = x, Top = y + 4 });
    }

    private Button Command(string text, int x, int y, int width, Control page = null)
    {
        Button button = new Button { Text = text, FlatStyle = FlatStyle.Flat, BackColor = Color.White };
        button.FlatAppearance.BorderColor = Line;
        button.SetBounds(x, y, width, 32);
        (page ?? this).Controls.Add(button);
        return button;
    }

    private Button Swatch(string label, int x, int y, string group = "")
    {
        Caption(label, x, y);
        Button button = Command("", x + 40, y - 3, 88, _appearance);
        button.AccessibleName = group + label;
        button.FlatAppearance.BorderColor = Color.Gray;
        button.Click += delegate {
            using (ColorDialog picker = new ColorDialog { Color = button.BackColor, FullOpen = true })
            {
                if (picker.ShowDialog(this) != DialogResult.OK) { return; }
                SetColor(button, picker.Color);
                _preview.Invalidate();
            }
        };
        return button;
    }

    private static void SetColor(Button button, Color color)
    {
        button.BackColor = color;
        button.ForeColor = (299 * color.R + 587 * color.G + 114 * color.B < 128000)
            ? Color.White : Color.Black;
        button.Text = "#" + (color.ToArgb() & 0xffffff).ToString("X6");
    }

    private NumericUpDown Number(string label, int x, int y, int min, int max,
        int digits = 0, int offset = 62, Control page = null)
    {
        Caption(label, x, y, page);
        NumericUpDown n = new NumericUpDown {
            BorderStyle = BorderStyle.FixedSingle, Minimum = min, Maximum = max, DecimalPlaces = digits, AccessibleName = label
        };
        n.SetBounds(x + offset, y, page == _behavior ? 126 : offset > 62 ? 90 : 68, 26);
        n.ValueChanged += Changed;
        (page ?? _appearance).Controls.Add(n);
        return n;
    }

    private void Populate(Settings s)
    {
        _updating = true;
        _width.Value = s.BadgeWidth;
        _height.Value = s.BadgeHeight;
        _radius.Maximum = 128;
        _border.Maximum = _padding.Maximum = 124;
        _radius.Value = s.CornerRadius;
        _border.Value = s.BorderWidth;
        _borderOpacity.Value = (decimal)s.BorderOpacity * 100;
        _padding.Value = s.Padding;
        _size.Value = (decimal)s.FontSize;
        _opacity.Value = (decimal)s.Opacity * 100;
        int index = _font.Items.IndexOf(s.FontName);
        _font.SelectedIndex = index < 0 ? _font.Items.Add(s.FontName) : index;
        SetColor(_kanaBg, s.KanaBackground);
        SetColor(_kanaFg, s.KanaForeground);
        SetColor(_alphaBg, s.AlnumBackground);
        SetColor(_alphaFg, s.AlnumForeground);
        SetColor(_line, s.BorderColor);
        _updating = false;
        Changed(this, EventArgs.Empty);
    }

    private void Changed(object sender, EventArgs e)
    {
        if (_updating) { return; }
        _updating = true;
        // 貼り付け等で表示桁数を超えた入力だけを、表示と同じ精度に揃える。
        // 編集していない INI の小数値はそのまま保持する。
        NumericUpDown edited = sender as NumericUpDown;
        if (edited != null)
        {
            edited.Value = Math.Round(edited.Value, edited.DecimalPlaces, MidpointRounding.AwayFromZero);
        }
        int half = (int)Math.Min(_width.Value, _height.Value) / 2;
        _radius.Maximum = half;
        _border.Maximum = half - 4;
        _padding.Maximum = half - 4 - _border.Value;
        _updating = false;
        _preview.Invalidate();
    }

    internal Settings Draft()
    {
        Settings draft = DisplayDraft();
        _rules.EndEdit();
        foreach (DataGridViewRow row in _rules.Rows)
        {
            string name = AppRules.Name((string)row.Cells[0].Value);
            if (name == null || draft.Apps.ContainsKey(name))
            {
                _appsLink.Checked = true;
                _rules.CurrentCell = row.Cells[0];
                throw new FormatException((row.Index + 1) + " 行目：" + (name == null
                    ? "パスや = を含まないプロセス名を入力してください。" : "プロセス名が重複しています。"));
            }
            int display = Array.IndexOf(DisplayNames, row.Cells[1].Value);
            if (display < 0) { throw new FormatException((row.Index + 1) + " 行目の表示方法を選択してください。"); }
            AppRule rule = Displays[display];
            if (!Equals(row.Cells[2].Value, true)) { rule |= AppRule.CaretOnly; }
            draft.Apps.Add(name, rule);
        }
        return draft;
    }

    private Settings DisplayDraft()
    {
        Settings draft = new Settings {
            ExcludeUnlisted = _exclude.Checked, Easing = (AttentionEasing)_easing.SelectedItem,
            AnimationDurationMs = (int)_animationDuration.Value,
            Direction = (AnimationDirection)_direction.SelectedIndex, AnimationDistancePx = (int)_distance.Value,
            AlwaysVisible = _always.Checked, ShowDurationMs = (int)_duration.Value,
            FadeDurationMs = (int)_fade.Value, CaretMoveThresholdPx = (int)_threshold.Value,
            OffsetX = (int)_x.Value, OffsetY = (int)_y.Value,
            BadgeWidth = (int)_width.Value, BadgeHeight = (int)_height.Value,
            CornerRadius = (int)_radius.Value, BorderWidth = (int)_border.Value,
            BorderOpacity = (double)(_borderOpacity.Value / 100),
            Padding = (int)_padding.Value, BorderColor = _line.BackColor,
            FontName = (string)_font.SelectedItem, FontSize = (float)_size.Value,
            Opacity = (double)(_opacity.Value / 100),
            KanaBackground = _kanaBg.BackColor, KanaForeground = _kanaFg.BackColor,
            AlnumBackground = _alphaBg.BackColor, AlnumForeground = _alphaFg.BackColor
        };
        foreach (var pair in _modes)
        {
            if (!pair.Value.Checked) { draft.HiddenModes.Add(pair.Key); }
        }
        return draft;
    }

    private void PaintSamples(object sender, PaintEventArgs e)
    {
        Settings s = DisplayDraft();
        int w = _preview.ClientSize.Width, h = _preview.ClientSize.Height;
        e.Graphics.DrawLine(SystemPens.ControlLightLight, w / 2, 0, w / 2, h);
        using (ImageAttributes attributes = new ImageAttributes())
        {
            ColorMatrix matrix = new ColorMatrix();
            matrix.Matrix33 = (float)Math.Round(255 * s.Opacity) / 255;
            attributes.SetColorMatrix(matrix);
            for (int i = 0; i < 2; i++)
            {
                ImeMode mode = i == 0 ? global::ImeMode.Hiragana : global::ImeMode.Off;
                using (Bitmap image = BadgeRenderer.Render(s, mode, e.Graphics.DpiY))
                {
                    Rectangle rect = new Rectangle((2 * i + 1) * w / 4 - image.Width / 2,
                        (h - image.Height) / 2, image.Width, image.Height);
                    e.Graphics.DrawImage(image, rect, 0, 0, image.Width, image.Height,
                        GraphicsUnit.Pixel, attributes);
                }
            }
        }
    }
}
