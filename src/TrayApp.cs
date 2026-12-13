using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

public class TrayApp : IDisposable
{
    private readonly string _settingsPath;
    private NotifyIcon _icon;
    // NotifyIcon.Dispose() は割り当てられた Icon を破棄しないので、自前で保持して解放する。
    private Icon _trayIcon;
    private ToolStripMenuItem _pauseItem;
    private Settings _settings;
    private BadgeWindow _badge;
    private InputContextWatcher _watcher;
    private bool _paused;
    private SettingsForm _editor;

    private readonly StartupShortcut _startup;

    public TrayApp(string settingsPath) : this(settingsPath, null) { }

    internal TrayApp(string settingsPath, StartupShortcut startup)
    {
        _startup = startup;
        _settingsPath = settingsPath;
        _paused = false;
    }

    public void Run()
    {
        if (!File.Exists(_settingsPath))
        {
            try
            {
                Settings.WriteDefault(_settingsPath);
                if (_startup != null) ChangeStartup(true);
            }
            catch (Exception ex)
            {
                MessageBox.Show("設定ファイルを作成できないため、自動起動を登録しませんでした。\n" + ex.Message,
                    "IME Badge", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
        _settings = Settings.Load(_settingsPath);

        // アイコンの生成はここで一度だけ行う。BuildPipeline は設定リロードのたびに
        // 走るので、そちらに置くと再読み込みごとに GDI ハンドルを作り直すことになる。
        _trayIcon = TrayIcon.Create();

        _icon = new NotifyIcon();
        _icon.Icon = _trayIcon;
        // Text は BuildPipeline がフック状況込みで設定する（起動時・再読み込み時とも）。
        _icon.Visible = true;

        ContextMenuStrip menu = new ContextMenuStrip();
        _pauseItem = new ToolStripMenuItem("一時停止");
        _pauseItem.Click += OnTogglePause;
        menu.Items.Add(_pauseItem);
        menu.Items.Add(new ToolStripSeparator());

        menu.Items.Add("設定…", null, OnSettings);
        ToolStripMenuItem openItem = new ToolStripMenuItem("設定ファイルを開く");
        openItem.Click += OnOpenSettings;
        menu.Items.Add(openItem);

        ToolStripMenuItem reloadItem = new ToolStripMenuItem("設定を再読み込み");
        reloadItem.Click += OnReloadSettings;
        menu.Items.Add(reloadItem);

        menu.Items.Add(new ToolStripSeparator());
        if (_startup != null)
        {
            var startupItem = new ToolStripMenuItem("サインイン時に起動");
            menu.Opening += delegate {
                try
                {
                    startupItem.Checked = _startup.Registered();
                    startupItem.Text = "サインイン時に起動";
                }
                catch (Exception)
                {
                    startupItem.Checked = false;
                    startupItem.Text = "サインイン時に起動（登録を確認…）";
                }
            };
            startupItem.Click += delegate { ChangeStartup(!startupItem.Checked); };
            menu.Items.Add(startupItem);
        }
        menu.Items.Add("バージョン情報…", null, delegate {
            string version = typeof(TrayApp).Assembly.GetName().Version.ToString(3);
            MessageBox.Show("IME Badge  v" + version + "\n\n原作  caret-ime-badge\nCopyright (c) 2026 fukunagajiro\nMIT License",
                "IME Badge について", MessageBoxButtons.OK, MessageBoxIcon.Information);
        });
        menu.Items.Add(new ToolStripSeparator());
        ToolStripMenuItem exitItem = new ToolStripMenuItem("終了");
        exitItem.Click += OnExit;
        menu.Items.Add(exitItem);

        _icon.ContextMenuStrip = menu;

        BuildPipeline();
        if (_settings.NeedsAppRegistration)
        {
            _icon.ShowBalloonTip(6000, "表示するアプリを登録してください",
                "トレイの「設定…」→「アプリ別」で表示するアプリを追加するか、登録限定を解除してください。", ToolTipIcon.Info);
        }
        Application.Run();
    }

    private void BuildPipeline()
    {
        _badge = new BadgeWindow(_settings);
        _watcher = new InputContextWatcher(_settings);
        _watcher.ShowRequested += OnShow;
        _watcher.MoveRequested += OnMove;
        _watcher.FadeRequested += OnFade;
        _watcher.HideNowRequested += OnHideNow;
        _icon.Text = _watcher.HookInstalled
            ? "IME Badge"
            : "IME Badge (フォーカス検知が無効)";
        if (!_paused)
        {
            _watcher.Start();
        }
    }

    private void TearDownPipeline()
    {
        if (_watcher != null)
        {
            _watcher.Stop();
            _watcher.Dispose();
            _watcher = null;
        }
        if (_badge != null)
        {
            _badge.Dispose();
            _badge = null;
        }
    }

    private Point PlaceFor(Rectangle caret)
    {
        Screen screen = Screen.FromPoint(new Point(caret.X, caret.Y));
        return BadgePlacer.Place(caret, _badge.BadgeSize, screen.WorkingArea,
            _settings.OffsetX, _settings.OffsetY);
    }

    private void OnShow(object sender, BadgeEventArgs e)
    {
        if (_badge == null || _badge.IsDisposed) { return; }
        _badge.ShowBadge(PlaceFor(e.Caret), e.Mode, e.Caret);
    }

    private void OnMove(object sender, BadgeEventArgs e)
    {
        if (_badge == null || _badge.IsDisposed) { return; }
        _badge.MoveBadge(PlaceFor(e.Caret), e.Caret);
    }

    private void OnFade(object sender, EventArgs e)
    {
        if (_badge == null || _badge.IsDisposed) { return; }
        _badge.FadeOut();
    }

    private void OnHideNow(object sender, EventArgs e)
    {
        if (_badge == null || _badge.IsDisposed) { return; }
        _badge.HideNow();
    }

    private void OnTogglePause(object sender, EventArgs e)
    {
        if (_watcher == null) { return; }
        _paused = !_paused;
        _pauseItem.Text = _paused ? "再開" : "一時停止";
        if (_paused)
        {
            _watcher.Stop();
        }
        else
        {
            _watcher.Start();
        }
    }

    private void OnSettings(object sender, EventArgs e)
    {
        if (_editor == null || _editor.IsDisposed)
        {
            _editor = new SettingsForm(_settings, _settingsPath, ApplySettings);
            _editor.Show();
        }
        if (_editor.WindowState == FormWindowState.Minimized)
        {
            _editor.WindowState = FormWindowState.Normal;
        }
        _editor.Activate();
    }

    private void OnOpenSettings(object sender, EventArgs e)
    {
        try
        {
            if (!File.Exists(_settingsPath))
            {
                Settings.WriteDefault(_settingsPath);
            }
            System.Diagnostics.Process.Start("notepad.exe", "\"" + _settingsPath + "\"");
        }
        catch (Exception) { }
    }

    private void OnReloadSettings(object sender, EventArgs e)
    {
        ApplySettings(Settings.Load(_settingsPath));
    }

    private void ApplySettings(Settings settings)
    {
        _settings = settings;
        TearDownPipeline();
        BuildPipeline();
    }

    private void ChangeStartup(bool enabled)
    {
        try { _startup.Set(enabled); }
        catch (Exception ex)
        {
            MessageBox.Show("自動起動を変更できませんでした。\n" + ex.Message,
                "IME Badge", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        try { Settings.SaveStartup(_settingsPath, enabled); }
        catch (Exception ex)
        {
            MessageBox.Show("自動起動は変更しましたが、設定ファイルに記録できませんでした。\n" + ex.Message,
                "IME Badge", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void OnExit(object sender, EventArgs e)
    {
        _icon.Visible = false;
        Application.Exit();
    }

    public void Dispose()
    {
        if (_editor != null) { _editor.Dispose(); }
        TearDownPipeline();
        if (_icon != null)
        {
            _icon.Visible = false;
            if (_icon.ContextMenuStrip != null) _icon.ContextMenuStrip.Dispose();
            _icon.Dispose();
            _icon = null;
        }
        // NotifyIcon より後に破棄する。まだ表示に使われている Icon を先に解放しない。
        if (_trayIcon != null)
        {
            _trayIcon.Dispose();
            _trayIcon = null;
        }
    }
}
