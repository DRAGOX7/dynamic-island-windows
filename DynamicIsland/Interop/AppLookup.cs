using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DynamicIsland.Interop
{
    /// <summary>Finds an app's icon and its open window from the name Windows gives it (its AppUserModelID).</summary>
    static class AppLookup
    {
        [StructLayout(LayoutKind.Sequential)] struct SIZE { public int W, H; }
        [StructLayout(LayoutKind.Sequential)] struct BITMAP { public int Type, Width, Height, Stride; public ushort Planes, Bits; public IntPtr Data; }
        [StructLayout(LayoutKind.Sequential)] struct HEADER { public int Size, Width, Height; public short Planes, Bits; public int Compression, ImageSize, X, Y, Used, Important; }
        [StructLayout(LayoutKind.Sequential)] struct KEY { public Guid Id; public uint Pid; }
        [StructLayout(LayoutKind.Sequential)] struct VARIANT { public ushort Type, R1, R2, R3; public IntPtr P, Q; }

        [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellItemImageFactory { [PreserveSig] int GetImage(SIZE size, int flags, out IntPtr bitmap); }

        [ComImport, Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IPropertyStore
        {
            [PreserveSig] int GetCount(out uint n);
            [PreserveSig] int GetAt(uint i, out KEY k);
            [PreserveSig] int GetValue(ref KEY k, out VARIANT v);
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHCreateItemFromParsingName(string path, IntPtr ctx, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory item);
        [DllImport("shell32.dll")] static extern int SHGetPropertyStoreForWindow(IntPtr hwnd, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out IPropertyStore store);
        [DllImport("ole32.dll")] static extern int PropVariantClear(ref VARIANT v);
        [DllImport("gdi32.dll")] static extern int GetObject(IntPtr h, int size, out BITMAP b);
        [DllImport("gdi32.dll")] static extern int GetDIBits(IntPtr dc, IntPtr bmp, uint start, uint lines, byte[] bits, ref HEADER info, uint usage);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
        delegate bool EnumProc(IntPtr h, IntPtr l);
        [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc f, IntPtr l);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int cmd);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")] static extern int GetWindowTextLength(IntPtr h);
        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern int GetApplicationUserModelId(IntPtr process, ref uint length, StringBuilder id);

        static readonly Dictionary<string, ImageSource> Icons = new();

        /// <summary>The app's icon as it looks in Start, or null. Safe to call from any thread.</summary>
        public static ImageSource Icon(string appId) => string.IsNullOrEmpty(appId) ? null : IconOf(@"shell:AppsFolder\" + appId, appId);

        /// <summary>An icon that has been read before, without waiting for the disk.</summary>
        public static bool Known(string key, out ImageSource icon) { lock (Icons) return Icons.TryGetValue(key, out icon); }

        /// <summary>The icon of an app, file or folder. Things with the same key share one, such as all PDFs.</summary>
        public static ImageSource IconOf(string item, string key)
        {
            if (Known(key, out var known)) return known;
            ImageSource icon = null;
            try { icon = Load(item); } catch (Exception ex) { App.Trace("Icon: " + ex.Message); }
            lock (Icons)
            {
                if (Icons.Count > 400) Icons.Clear(); // about 6 MB
                return Icons[key] = icon;
            }
        }

        static ImageSource Load(string name)
        {
            var iid = typeof(IShellItemImageFactory).GUID;
            if (SHCreateItemFromParsingName(name, IntPtr.Zero, ref iid, out var item) != 0 || item == null) return null;
            IntPtr bmp = IntPtr.Zero, dc = IntPtr.Zero;
            try
            {
                if (item.GetImage(new SIZE { W = 64, H = 64 }, 4 /* the icon, not a preview */, out bmp) != 0 || bmp == IntPtr.Zero) return null;
                if (GetObject(bmp, Marshal.SizeOf<BITMAP>(), out var b) == 0 || b.Width <= 0) return null;
                var info = new HEADER { Size = Marshal.SizeOf<HEADER>(), Width = b.Width, Height = -b.Height, Planes = 1, Bits = 32 }; // top row first
                var px = new byte[b.Width * b.Height * 4];
                dc = GetDC(IntPtr.Zero);
                if (GetDIBits(dc, bmp, 0, (uint)b.Height, px, ref info, 0) == 0) return null;
                var img = BitmapSource.Create(b.Width, b.Height, 96, 96, PixelFormats.Pbgra32, null, px, b.Width * 4);
                img.Freeze();
                return img;
            }
            finally
            {
                if (dc != IntPtr.Zero) ReleaseDC(IntPtr.Zero, dc);
                if (bmp != IntPtr.Zero) DeleteObject(bmp);
                Marshal.ReleaseComObject(item);
            }
        }

        static string IdOf(IntPtr hwnd)
        {
            var iid = typeof(IPropertyStore).GUID;
            if (SHGetPropertyStoreForWindow(hwnd, ref iid, out var store) == 0 && store != null)
                try
                {
                    var key = new KEY { Id = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), Pid = 5 };
                    if (store.GetValue(ref key, out var v) == 0)
                    {
                        string s = v.Type == 31 ? Marshal.PtrToStringUni(v.P) : null;
                        PropVariantClear(ref v);
                        if (!string.IsNullOrEmpty(s)) return s;
                    }
                }
                finally { Marshal.ReleaseComObject(store); }
            GetWindowThreadProcessId(hwnd, out uint pid);
            var p = OpenProcess(0x1000, false, pid);
            if (p == IntPtr.Zero) return null;
            try
            {
                uint n = 256;
                var b = new StringBuilder(256);
                return GetApplicationUserModelId(p, ref n, b) == 0 ? b.ToString() : null;
            }
            finally { CloseHandle(p); }
        }

        /// <summary>Brings the app's newest open window to the front. False when it has none.</summary>
        public static bool BringForward(string appId)
        {
            IntPtr found = IntPtr.Zero;
            EnumWindows((h, _) =>
            {
                if (!IsWindowVisible(h) || GetWindowTextLength(h) == 0) return true;
                try { if (!string.Equals(IdOf(h), appId, StringComparison.OrdinalIgnoreCase)) return true; } catch { return true; }
                found = h;
                return false;
            }, IntPtr.Zero);
            if (found == IntPtr.Zero) return false;
            if (IsIconic(found)) ShowWindow(found, 9 /* restore */);
            return SetForegroundWindow(found);
        }
    }
}
