using System;
using System.ComponentModel;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

public static class TrayIcon
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern uint PrivateExtractIcons(string file, int index, int width, int height,
        out IntPtr icon, IntPtr iconId, uint count, uint flags);

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr icon);

    public static Icon Create()
    {
        return Load(SystemInformation.SmallIconSize);
    }

    internal static Icon Load(Size size)
    {
        // Let Windows decode PNG frames, including the dedicated 16px artwork.
        IntPtr handle;
        if (PrivateExtractIcons(typeof(TrayIcon).Assembly.Location, 0, size.Width, size.Height,
            out handle, IntPtr.Zero, 1, 0) != 1 || handle == IntPtr.Zero)
            throw new Win32Exception(Marshal.GetLastWin32Error());
        try
        {
            using (Icon icon = Icon.FromHandle(handle))
                return (Icon)icon.Clone();
        }
        finally { DestroyIcon(handle); }
    }
}
