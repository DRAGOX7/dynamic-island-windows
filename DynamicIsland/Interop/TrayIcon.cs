using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DynamicIsland.Interop
{
    /// <summary>
    /// Notification-area icon over raw Shell_NotifyIcon, so the app doesn't need to load
    /// WinForms and System.Drawing just for a tray icon.
    /// </summary>
    internal sealed class TrayIcon : IDisposable
    {
        const int WM_APP_TRAY = 0x8000 + 41;
        const int NIM_ADD = 0, NIM_DELETE = 2, NIF_MESSAGE = 1, NIF_ICON = 2, NIF_TIP = 4;
        const int WM_LBUTTONUP = 0x0202, WM_RBUTTONUP = 0x0205, WM_CONTEXTMENU = 0x007B, WM_NULL = 0;
        const uint MF_STRING = 0, MF_SEPARATOR = 0x800, TPM_RETURNCMD = 0x100, TPM_RIGHTBUTTON = 2, TPM_BOTTOMALIGN = 0x20;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct NOTIFYICONDATA
        {
            public int cbSize; public IntPtr hWnd; public int uID; public int uFlags; public int uCallbackMessage; public IntPtr hIcon;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string szTip;
            public int dwState, dwStateMask;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string szInfo;
            public int uVersion;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string szInfoTitle;
            public int dwInfoFlags; public Guid guidItem; public IntPtr hBalloonIcon;
        }
        [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern bool Shell_NotifyIcon(int msg, ref NOTIFYICONDATA d);
        [DllImport("user32.dll")] static extern IntPtr CreatePopupMenu();
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool AppendMenu(IntPtr m, uint f, UIntPtr id, string text);
        [DllImport("user32.dll")] static extern int TrackPopupMenuEx(IntPtr m, uint f, int x, int y, IntPtr hwnd, IntPtr p);
        [DllImport("user32.dll")] static extern bool DestroyMenu(IntPtr m);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] static extern bool GetCursorPos(out POINT p);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int RegisterWindowMessage(string s);
        [DllImport("user32.dll")] static extern IntPtr CreateIcon(IntPtr inst, int w, int h, byte planes, byte bpp, byte[] and, byte[] xor);
        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);

        readonly IntPtr _hwnd;
        readonly IntPtr _icon;
        readonly string _tip;
        readonly int _taskbarCreated;
        readonly List<(int id, string text)> _menu = new();
        bool _added;

        public event Action LeftClick;
        public event Action<int> Command;

        public TrayIcon(IntPtr hwnd, string tip)
        {
            _hwnd = hwnd;
            _tip = tip;
            _icon = MakeIcon();
            _taskbarCreated = RegisterWindowMessage("TaskbarCreated");
            Add();
        }

        public void AddItem(int id, string text) => _menu.Add((id, text));
        public void SetText(int id, string text)
        {
            int i = _menu.FindIndex(m => m.id == id && m.text != null);
            if (i >= 0) _menu[i] = (id, text);
        }
        public void AddSeparator() => _menu.Add((0, null));

        void Add()
        {
            var d = Data();
            d.uFlags = NIF_MESSAGE | NIF_ICON | NIF_TIP;
            _added = Shell_NotifyIcon(NIM_ADD, ref d);
        }

        NOTIFYICONDATA Data() => new()
        {
            cbSize = Marshal.SizeOf<NOTIFYICONDATA>(), hWnd = _hwnd, uID = 1,
            uCallbackMessage = WM_APP_TRAY, hIcon = _icon, szTip = _tip,
            szInfo = "", szInfoTitle = "",
        };

        /// <summary>Call from the owner window's WndProc. Returns true when the message was ours.</summary>
        public bool HandleMessage(int msg, IntPtr lParam)
        {
            if (msg == _taskbarCreated) { Add(); return true; }  // Explorer restarted
            if (msg != WM_APP_TRAY) return false;
            int evt = lParam.ToInt32() & 0xFFFF;
            if (evt == WM_LBUTTONUP) LeftClick?.Invoke();
            else if (evt == WM_RBUTTONUP || evt == WM_CONTEXTMENU) ShowMenu();
            return true;
        }

        void ShowMenu()
        {
            IntPtr m = CreatePopupMenu();
            foreach (var (id, text) in _menu)
                AppendMenu(m, text == null ? MF_SEPARATOR : MF_STRING, (UIntPtr)(uint)id, text);
            GetCursorPos(out var p);
            SetForegroundWindow(_hwnd); // required so the menu closes when clicking elsewhere
            int cmd = TrackPopupMenuEx(m, TPM_RETURNCMD | TPM_RIGHTBUTTON | TPM_BOTTOMALIGN, p.X, p.Y, _hwnd, IntPtr.Zero);
            PostMessage(_hwnd, WM_NULL, IntPtr.Zero, IntPtr.Zero);
            DestroyMenu(m);
            if (cmd != 0) Command?.Invoke(cmd);
        }

        /// <summary>Draws the icon (white rounded square with a black pill) with WPF, then makes an HICON.</summary>
        static IntPtr MakeIcon()
        {
            const int S = 32;
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                // The Skerry mark, drawn on a 64 grid: the island at the top of a screen, and a rock below
                dc.PushTransform(new ScaleTransform(S / 64.0, S / 64.0));
                dc.DrawRoundedRectangle(Brushes.White, null, new Rect(0, 0, 64, 64), 15, 15);
                dc.DrawRoundedRectangle(Brushes.Black, null, new Rect(20, 9, 24, 9), 4.5, 4.5);
                dc.DrawGeometry(Brushes.Black, null, Geometry.Parse("M9 52c5-6 9-9 14-10 3-.6 5-4 9-4s6 3 9 4c5 1 9 4 14 10z"));
                dc.Pop();
            }
            var rtb = new RenderTargetBitmap(S, S, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            var px = new byte[S * S * 4];
            rtb.CopyPixels(px, S * 4, 0);
            for (int i = 0; i < px.Length; i += 4) // premultiplied → straight alpha
            {
                byte a = px[i + 3];
                if (a is > 0 and < 255)
                    for (int c = 0; c < 3; c++) px[i + c] = (byte)Math.Min(255, px[i + c] * 255 / a);
            }
            return CreateIcon(IntPtr.Zero, S, S, 1, 32, new byte[S * S / 8], px);
        }

        public void Dispose()
        {
            if (_added)
            {
                var d = Data();
                Shell_NotifyIcon(NIM_DELETE, ref d);
                _added = false;
            }
            DestroyIcon(_icon);
        }
    }
}
