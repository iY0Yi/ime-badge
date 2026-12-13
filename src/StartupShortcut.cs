using System;
using System.IO;
using System.Runtime.InteropServices;

// The shortcut is authoritative after setup. Never recreate one removed by the user.
internal sealed class StartupShortcut
{
    private readonly string _exe;
    private readonly string _folder;
    private const string Description = "IME Badge (sign-in)";

    internal StartupShortcut(string folder, string exe)
    {
        _folder = folder;
        _exe = Path.GetFullPath(exe);
    }

    private string Link
    {
        get
        {
            if (String.IsNullOrEmpty(_folder) || !Directory.Exists(_folder))
                throw new DirectoryNotFoundException("スタートアップフォルダーが見つかりません。");
            return Path.Combine(_folder, "IME Badge.lnk");
        }
    }

    private void WithShortcut(string path, Action<dynamic> action)
    {
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", true));
        try
        {
            dynamic shortcut = shell.CreateShortcut(path);
            try { action(shortcut); }
            finally { Marshal.ReleaseComObject(shortcut); }
        }
        finally { Marshal.ReleaseComObject(shell); }
    }

    internal bool Registered()
    {
        string path = Link;
        if (!File.Exists(path)) return false;
        WithShortcut(path, delegate(dynamic shortcut) {
            if (!String.Equals((string)shortcut.TargetPath, _exe, StringComparison.OrdinalIgnoreCase) ||
                shortcut.Description != Description || !String.IsNullOrEmpty((string)shortcut.Arguments))
                throw new IOException("別のショートカットがあります。変更せずに残しました。\n" + path);
        });
        return true;
    }

    internal void Set(bool enabled)
    {
        if (Registered() == enabled) return;
        if (!enabled)
        {
            File.Delete(Link);
            return;
        }
        string temp = Path.Combine(_folder, Guid.NewGuid().ToString("N") + ".lnk");
        try
        {
            WithShortcut(temp, delegate(dynamic shortcut) {
                shortcut.TargetPath = _exe;
                shortcut.WorkingDirectory = Path.GetDirectoryName(_exe);
                shortcut.Description = Description;
                shortcut.Save();
            });
            File.Move(temp, Link);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
}
