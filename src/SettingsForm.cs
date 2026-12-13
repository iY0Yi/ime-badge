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
    private bool _updating;

    private sealed class PreviewPanel : Panel
    {
        public PreviewPanel() { DoubleBuffered = true; }
    }

    public SettingsForm(Settings current, string path, Action<Settings> apply)
    {
        Text = "外観設定  —  caret-ime-badge";
        Font = SystemFonts.MessageBoxFont;
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        AutoScroll = true;
        ClientSize = new Size(600, 598);

        Caption("日本語", 20, 12);
        Caption("英語", 308, 12);
        _preview.SetBounds(20, 38, 560, 272);
        _preview.BackColor = Color.FromArgb(224, 228, 233);
        _preview.Paint += PaintSamples;
        Controls.Add(_preview);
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
        Controls.Add(_font);
        _opacity = Number("全体の不透明度 (%)", 20, 502, 10, 100, 2, 144);
        Caption("角丸・枠幅・余白の上限はサイズに応じて変わります。", 308, 502);

        Button reset = Command("初期値に戻す", 20, 544, 132);
        reset.Click += delegate { Populate(new Settings()); };
        Button save = Command("保存", 356, 544, 104);
        Button cancel = Command("キャンセル", 472, 544, 108);
        AcceptButton = save;
        CancelButton = cancel;
        cancel.Click += delegate { Close(); };
        save.Click += delegate {
            Settings saved;
            try { saved = Draft().SaveAppearance(path); }
            catch (Exception ex)
            {
                MessageBox.Show(this, "設定を保存できませんでした。\n" + ex.Message,
                    Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            apply(saved);
            Close();
        };
        Populate(current);
    }

    private void Caption(string text, int x, int y)
    {
        Controls.Add(new Label { Text = text, AutoSize = true, Left = x, Top = y + 4 });
    }

    private Button Command(string text, int x, int y, int width)
    {
        Button button = new Button { Text = text };
        button.SetBounds(x, y, width, 32);
        Controls.Add(button);
        return button;
    }

    private Button Swatch(string label, int x, int y, string group = "")
    {
        Caption(label, x, y);
        Button button = Command("", x + 40, y - 3, 88);
        button.AccessibleName = group + label;
        button.FlatStyle = FlatStyle.Flat;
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
        int digits = 0, int offset = 62)
    {
        Caption(label, x, y);
        NumericUpDown n = new NumericUpDown {
            Minimum = min, Maximum = max, DecimalPlaces = digits, AccessibleName = label
        };
        n.SetBounds(x + offset, y, digits > 0 && offset > 62 ? 90 : 68, 26);
        n.ValueChanged += Changed;
        Controls.Add(n);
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
        return new Settings {
            BadgeWidth = (int)_width.Value, BadgeHeight = (int)_height.Value,
            CornerRadius = (int)_radius.Value, BorderWidth = (int)_border.Value,
            BorderOpacity = (double)(_borderOpacity.Value / 100),
            Padding = (int)_padding.Value, BorderColor = _line.BackColor,
            FontName = (string)_font.SelectedItem, FontSize = (float)_size.Value,
            Opacity = (double)(_opacity.Value / 100),
            KanaBackground = _kanaBg.BackColor, KanaForeground = _kanaFg.BackColor,
            AlnumBackground = _alphaBg.BackColor, AlnumForeground = _alphaFg.BackColor
        };
    }

    private void PaintSamples(object sender, PaintEventArgs e)
    {
        Settings s = Draft();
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
