using System;
using System.Globalization;
using System.Runtime.InteropServices;
using Windows.Networking.Connectivity;

namespace DynamicIsland.Services
{
    /// <summary>Small changes that are easy to miss: the keyboard's language, Caps Lock, and the internet going away or coming back.</summary>
    public sealed class SmallThings
    {
        [StructLayout(LayoutKind.Sequential)] struct GUITHREAD { public int Size, Flags; public IntPtr Active, Focus, Capture, Menu, Move, Caret; public int L, T, R, B; }
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, IntPtr pid);
        [DllImport("user32.dll")] static extern bool GetGUIThreadInfo(uint thread, ref GUITHREAD info);
        [DllImport("user32.dll")] static extern IntPtr GetKeyboardLayout(uint thread);
        [DllImport("user32.dll")] static extern short GetKeyState(int key);

        /// <summary>Where the answers come from. Tests put their own here.</summary>
        internal Func<(IntPtr window, long layout)> ReadKeyboard = Keyboard;
        internal Func<bool> ReadCaps = () => (GetKeyState(0x14) & 1) != 0;
        internal Func<bool> ReadOnline = Online;
        /// <summary>How long the internet must be gone before that is news. Waking up and changing Wi-Fi take a few seconds.</summary>
        internal TimeSpan OfflineAfter = TimeSpan.FromSeconds(5);

        public event Action<string, string> LanguageChanged;
        public event Action<bool> CapsChanged, OnlineChanged;

        IntPtr _window;
        long _layout;
        bool _caps, _started, _saidOffline;
        DateTime? _offlineSince;
        int _tick;

        /// <summary>Five times a second: three questions to Windows that cost next to nothing.</summary>
        public void Tick(bool keyboard, bool caps, bool internet)
        {
            if (!_started)
            {
                _started = true;
                (_window, _layout) = ReadKeyboard();
                _caps = ReadCaps();
            }
            if (keyboard)
            {
                var (window, layout) = ReadKeyboard();
                // Windows can keep a language per window. Going to another window is not you switching it.
                if (layout != 0 && layout != _layout && _layout != 0 && window == _window) LanguageChanged?.Invoke(NameOf(layout, own: true), NameOf(layout, own: false));
                if (layout != 0) _layout = layout;
                _window = window;
            }
            else _layout = 0;

            bool now = ReadCaps();
            if (now != _caps) { _caps = now; if (caps) CapsChanged?.Invoke(now); }

            if (!internet) { _offlineSince = null; _saidOffline = false; }
            else if (_tick++ % 5 == 0)
            {
                if (ReadOnline())
                {
                    _offlineSince = null;
                    if (_saidOffline) { _saidOffline = false; OnlineChanged?.Invoke(true); }
                }
                else
                {
                    _offlineSince ??= DateTime.Now;
                    if (!_saidOffline && DateTime.Now - _offlineSince >= OfflineAfter) { _saidOffline = true; OnlineChanged?.Invoke(false); }
                }
            }
        }

        static (IntPtr, long) Keyboard()
        {
            var window = GetForegroundWindow();
            if (window == IntPtr.Zero) return (IntPtr.Zero, 0);
            uint thread = GetWindowThreadProcessId(window, IntPtr.Zero);
            // Store apps sit inside a frame that belongs to someone else: ask the part that has the caret.
            var info = new GUITHREAD { Size = Marshal.SizeOf<GUITHREAD>() };
            if (GetGUIThreadInfo(thread, ref info) && info.Focus != IntPtr.Zero) thread = GetWindowThreadProcessId(info.Focus, IntPtr.Zero);
            return (window, GetKeyboardLayout(thread).ToInt64());
        }

        static bool Online()
        {
            try { return NetworkInformation.GetInternetConnectionProfile()?.GetNetworkConnectivityLevel() is NetworkConnectivityLevel.InternetAccess or NetworkConnectivityLevel.ConstrainedInternetAccess; }
            catch { return true; } // no answer is no reason to worry you
        }

        static string NameOf(long layout, bool own)
        {
            try
            {
                var c = CultureInfo.GetCultureInfo((int)(layout & 0xFFFF));
                if (!c.IsNeutralCulture && c.Parent.Name.Length > 0) c = c.Parent;
                string s = own ? c.NativeName : c.EnglishName;
                return own && s.Length > 0 ? char.ToUpper(s[0], c) + s[1..] : s;
            }
            catch (CultureNotFoundException) { return own ? "Keyboard changed" : ""; }
        }
    }
}
