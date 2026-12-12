using System;
using System.Runtime.InteropServices;

namespace DynamicIsland.Interop
{
    /// <summary>
    /// Registers the island as a top-edge "app bar" (the same mechanism the taskbar uses), so
    /// Windows shrinks the work area and maximized windows start below the island.
    /// </summary>
    internal sealed class AppBar : IDisposable
    {
        public const int CallbackMessage = 0x8000 + 42;
        const uint ABM_NEW = 0, ABM_REMOVE = 1, ABM_QUERYPOS = 2, ABM_SETPOS = 3, ABE_TOP = 1;
        const int ABN_POSCHANGED = 1;

        [StructLayout(LayoutKind.Sequential)]
        struct APPBARDATA
        {
            public int cbSize; public IntPtr hWnd; public uint uCallbackMessage; public uint uEdge;
            public Native.RECT rc; public IntPtr lParam;
        }
        [DllImport("shell32.dll")] static extern UIntPtr SHAppBarMessage(uint msg, ref APPBARDATA data);

        readonly IntPtr _hwnd;
        int _heightPx;
        Native.RECT _screen;
        bool _registered;

        public AppBar(IntPtr hwnd) { _hwnd = hwnd; }

        public bool Registered => _registered;

        public void Reserve(int heightPx, Native.RECT screen)
        {
            _heightPx = heightPx;
            _screen = screen;
            var d = Data();
            if (!_registered)
            {
                d.uCallbackMessage = CallbackMessage;
                _registered = SHAppBarMessage(ABM_NEW, ref d) != UIntPtr.Zero;
                if (!_registered) return;
            }
            SetPos();
        }

        void SetPos()
        {
            var d = Data();
            d.uEdge = ABE_TOP;
            d.rc = new Native.RECT { Left = _screen.Left, Top = _screen.Top, Right = _screen.Right, Bottom = _screen.Top + _heightPx };
            SHAppBarMessage(ABM_QUERYPOS, ref d);
            d.rc.Bottom = d.rc.Top + _heightPx;
            SHAppBarMessage(ABM_SETPOS, ref d);
        }

        /// <summary>Call from WndProc. Re-asserts the reserved strip when the shell asks.</summary>
        public bool HandleMessage(int msg, IntPtr wParam)
        {
            if (msg != CallbackMessage) return false;
            if (_registered && wParam.ToInt32() == ABN_POSCHANGED) SetPos();
            return true;
        }

        public void Release()
        {
            if (!_registered) return;
            var d = Data();
            SHAppBarMessage(ABM_REMOVE, ref d);
            _registered = false;
        }

        APPBARDATA Data() => new() { cbSize = Marshal.SizeOf<APPBARDATA>(), hWnd = _hwnd };

        public void Dispose() => Release();
    }
}
