using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;

namespace DynamicIsland.Interop
{
    internal static class Native
    {
        public const int GWL_EXSTYLE = -20;
        public const long WS_EX_TOOLWINDOW = 0x00000080;
        public const long WS_EX_NOACTIVATE = 0x08000000;
        public const long WS_EX_APPWINDOW = 0x00040000;

        public const int WM_HOTKEY = 0x0312;
        public const int WM_CLIPBOARDUPDATE = 0x031D;
        public const int WM_MOUSEACTIVATE = 0x0021;
        public const int WM_DISPLAYCHANGE = 0x007E;
        public const int WM_DPICHANGED = 0x02E0;
        public const int WM_POWERBROADCAST = 0x0218;
        public const int MA_NOACTIVATE = 3;

        public const uint MOD_ALT = 0x1, MOD_CONTROL = 0x2, MOD_SHIFT = 0x4, MOD_NOREPEAT = 0x4000;
        public const uint VK_I = 0x49;

        static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        const uint SWP_NOSIZE = 0x1, SWP_NOMOVE = 0x2, SWP_NOACTIVATE = 0x10, SWP_NOOWNERZORDER = 0x200;

        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] static extern IntPtr GetWindowLongPtr(IntPtr h, int i);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] static extern IntPtr SetWindowLongPtr(IntPtr h, int i, IntPtr v);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll", EntryPoint = "RegisterHotKey")] static extern bool RegisterHotKeyW(IntPtr h, int id, uint mods, uint vk);
        static readonly bool Test = Environment.GetEnvironmentVariable("DI_TEST_CONTROLS") == "1"; // a test desktop has no shortcuts
        public static bool RegisterHotKey(IntPtr h, int id, uint mods, uint vk) => Test || RegisterHotKeyW(h, id, mods, vk);
        [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h, int id);
        [DllImport("user32.dll")] public static extern bool AddClipboardFormatListener(IntPtr h);
        [DllImport("user32.dll")] public static extern bool RemoveClipboardFormatListener(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr h, uint flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool GetMonitorInfo(IntPtr m, ref MONITORINFO mi);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder sb, int max);
        [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
        [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int state);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SHGetFileInfo(string path, uint attr, ref SHFILEINFO psfi, uint cb, uint flags);
        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);

        [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }

        /// <summary>The window's place, and the screen it is on, in screen pixels.</summary>
        public static (RECT window, RECT monitor) Placement(IntPtr hwnd)
        {
            GetWindowRect(hwnd, out var w);
            var mi = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
            GetMonitorInfo(MonitorFromWindow(hwnd, 2), ref mi);
            return (w, mi.rcMonitor);
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "SystemParametersInfoW")] static extern bool SystemParametersInfoText(uint action, uint size, StringBuilder text, uint flags);

        /// <summary>The desktop picture, how it is laid on the screen (10 fill, 6 fit, 2 stretch, 0 centre or tile) and the plain colour behind it.</summary>
        public static (string path, int style, System.Windows.Media.Color plain) Wallpaper()
        {
            string path = null; int style = 10; var plain = System.Windows.Media.Color.FromRgb(0x1C, 0x2A, 0x44);
            try
            {
                var sb = new StringBuilder(520);
                if (SystemParametersInfoText(0x73, 520, sb, 0) && sb.Length > 0) path = sb.ToString(); // SPI_GETDESKWALLPAPER
                using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop");
                if (int.TryParse(key?.GetValue("WallpaperStyle") as string, out var s)) style = s;
                using var colors = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Control Panel\Colors");
                var rgb = (colors?.GetValue("Background") as string)?.Split(' ');
                if (rgb is { Length: 3 } && byte.TryParse(rgb[0], out var r) && byte.TryParse(rgb[1], out var g) && byte.TryParse(rgb[2], out var b)) plain = System.Windows.Media.Color.FromRgb(r, g, b);
            }
            catch { }
            return (path, style, plain);
        }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct MONITORINFO { public int cbSize; public RECT rcMonitor; public RECT rcWork; public uint dwFlags; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct SHFILEINFO
        {
            public IntPtr hIcon; public int iIcon; public uint dwAttributes;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string szDisplayName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string szTypeName;
        }

        /// <summary>Hide from Alt-Tab and never take focus when clicked.</summary>
        public static void MakeOverlay(IntPtr hwnd)
        {
            long ex = GetWindowLongPtr(hwnd, GWL_EXSTYLE).ToInt64();
            ex |= WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
            ex &= ~WS_EX_APPWINDOW;
            SetWindowLongPtr(hwnd, GWL_EXSTYLE, new IntPtr(ex));
        }

        const long WS_EX_TRANSPARENT = 0x20, WS_EX_LAYERED = 0x80000;
        const uint GW_HWNDNEXT = 2;
        [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint cmd);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int attr, out int value, int size);
        [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }

        /// <summary>Lets every click fall through the island to whatever is underneath.</summary>
        public static void SetClickThrough(IntPtr hwnd, bool on)
        {
            long ex = GetWindowLongPtr(hwnd, GWL_EXSTYLE).ToInt64();
            ex = on ? ex | WS_EX_TRANSPARENT : ex & ~WS_EX_TRANSPARENT;
            SetWindowLongPtr(hwnd, GWL_EXSTYLE, new IntPtr(ex));
        }

        static readonly bool Testing = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DI_TEST_CURSOR"));

        /// <summary>Tests run on a hidden desktop, where Windows calls every window invisible. There the window's own flag counts.</summary>
        static bool Shown(IntPtr h) => IsWindowVisible(h) || (Testing && (GetWindowLongPtr(h, -16 /* GWL_STYLE */).ToInt64() & 0x10000000 /* WS_VISIBLE */) != 0);

        /// <summary>
        /// True when a real app window (not the desktop, and not an invisible overlay like a GPU
        /// overlay or a Rainmeter skin) sits under the given screen point, beneath the island.
        /// </summary>
        public static bool IsAppWindowBelow(IntPtr island, int x, int y)
        {
            for (IntPtr h = GetWindow(island, GW_HWNDNEXT); h != IntPtr.Zero; h = GetWindow(h, GW_HWNDNEXT))
            {
                if (!Shown(h) || IsIconic(h)) continue;
                if (!GetWindowRect(h, out RECT r) || x < r.Left || x >= r.Right || y < r.Top || y >= r.Bottom) continue;
                long ex = GetWindowLongPtr(h, GWL_EXSTYLE).ToInt64();
                if ((ex & WS_EX_TRANSPARENT) != 0 || (ex & WS_EX_TOOLWINDOW) != 0) continue;
                if (DwmGetWindowAttribute(h, 14 /* DWMWA_CLOAKED */, out int cloaked, 4) == 0 && cloaked != 0) continue;
                var sb = new StringBuilder(64);
                GetClassName(h, sb, sb.Capacity);
                string cls = sb.ToString();
                if (cls is "Progman" or "WorkerW") return false; // reached the desktop
                if (cls is "Shell_TrayWnd" or "Shell_SecondaryTrayWnd") continue;
                return true;
            }
            return false;
        }

        /// <summary>Temporarily lets the island take keyboard focus (for typing in Translate).</summary>
        public static void SetActivatable(IntPtr hwnd, bool activatable)
        {
            long ex = GetWindowLongPtr(hwnd, GWL_EXSTYLE).ToInt64();
            ex = activatable ? ex & ~WS_EX_NOACTIVATE : ex | WS_EX_NOACTIVATE;
            SetWindowLongPtr(hwnd, GWL_EXSTYLE, new IntPtr(ex));
        }

        // ---------- displays ----------

        public sealed record Screen(string Id, RECT Area, bool Primary, double Scale);

        delegate bool MonitorProc(IntPtr m, IntPtr dc, IntPtr r, IntPtr data);
        [DllImport("user32.dll")] static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, MonitorProc proc, IntPtr data);
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct MONITORINFOEX { public int cbSize; public RECT rcMonitor, rcWork; public uint dwFlags; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string szDevice; }
        [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW", CharSet = CharSet.Unicode)] static extern bool GetMonitorInfoEx(IntPtr m, ref MONITORINFOEX mi);
        [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr m, int type, out uint x, out uint y);

        public static System.Collections.Generic.List<Screen> Screens()
        {
            var list = new System.Collections.Generic.List<Screen>();
            EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (m, _, _, _) =>
            {
                var mi = new MONITORINFOEX { cbSize = Marshal.SizeOf<MONITORINFOEX>() };
                if (GetMonitorInfoEx(m, ref mi))
                    list.Add(new Screen(mi.szDevice, mi.rcMonitor, (mi.dwFlags & 1) != 0, GetDpiForMonitor(m, 0, out uint x, out _) == 0 ? x / 96.0 : 1));
                return true;
            }, IntPtr.Zero);
            return list;
        }

        public static void MoveTo(IntPtr hwnd, int x, int y) => SetWindowPos(hwnd, IntPtr.Zero, x, y, 0, 0, SWP_NOSIZE | SWP_NOACTIVATE | SWP_NOOWNERZORDER | 0x4 /* SWP_NOZORDER */);

        [DllImport("user32.dll")] static extern bool SetWindowDisplayAffinity(IntPtr h, uint affinity);
        /// <summary>You still see the window; screenshots, recordings and screen sharing do not (Windows 10 2004 and later).</summary>
        public static bool HideFromCapture(IntPtr hwnd, bool hide) => SetWindowDisplayAffinity(hwnd, hide ? 0x11u : 0u);

        public static void KeepTopmost(IntPtr hwnd) =>
            SetWindowPos(hwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_NOOWNERZORDER);

        static readonly string[] ShellClasses =
            { "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "Windows.UI.Core.CoreWindow", "XamlExplorerHostIslandWindow" };

        /// <summary>True when a full-screen game, video or presentation covers the monitor the island lives on.</summary>
        public static bool IsFullscreenAppActive(IntPtr island)
        {
            if (SHQueryUserNotificationState(out int state) == 0 && (state == 3 || state == 4))
                return true; // D3D exclusive full screen or presentation mode

            IntPtr fg = GetForegroundWindow();
            if (fg == IntPtr.Zero || fg == island || fg == GetShellWindow()) return false;
            var sb = new StringBuilder(256);
            GetClassName(fg, sb, sb.Capacity);
            string cls = sb.ToString();
            foreach (var c in ShellClasses) if (c == cls) return false;

            IntPtr mon = MonitorFromWindow(fg, 2);
            if (mon != MonitorFromWindow(island, 2)) return false;
            var mi = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
            if (!GetMonitorInfo(mon, ref mi) || !GetWindowRect(fg, out RECT r)) return false;
            return r.Left <= mi.rcMonitor.Left && r.Top <= mi.rcMonitor.Top &&
                   r.Right >= mi.rcMonitor.Right && r.Bottom >= mi.rcMonitor.Bottom;
        }

        /// <summary>Large shell icon for any file or folder.</summary>
        /// <summary>Changes every time the clipboard does, so we can recognise our own writes.</summary>
        [DllImport("user32.dll")] public static extern uint GetClipboardSequenceNumber();

        public static BitmapSource GetShellIcon(string path)
        {
            var info = new SHFILEINFO();
            const uint SHGFI_ICON = 0x100, SHGFI_LARGEICON = 0x0;
            IntPtr r = SHGetFileInfo(path, 0, ref info, (uint)Marshal.SizeOf<SHFILEINFO>(), SHGFI_ICON | SHGFI_LARGEICON);
            if (r == IntPtr.Zero || info.hIcon == IntPtr.Zero) return null;
            try
            {
                var src = Imaging.CreateBitmapSourceFromHIcon(info.hIcon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                src.Freeze();
                return src;
            }
            finally { DestroyIcon(info.hIcon); }
        }
    }
}
