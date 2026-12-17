using System;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using Windows.UI.Composition;
using Windows.UI.Composition.Desktop;
using WinRT;

namespace DynamicIsland.Interop
{
    [ComImport, Guid("29E691FA-4567-4DCA-B319-D0F207EB6807"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ICompositorDesktopInterop
    {
        void CreateDesktopWindowTarget(IntPtr hwnd, [MarshalAs(UnmanagedType.Bool)] bool topmost, out IntPtr target);
        void EnsureOnThread(uint threadId);
    }

    /// <summary>The Glass look's glass: a window of its own just under the island that shows what is really behind it, blurred
    /// by Windows, cut to the island's shape with smooth edges. Windows does the drawing; nothing here runs while the island is still.
    /// Only the island's shape takes clicks, and the island above it answers those.</summary>
    sealed class GlassPane : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)] struct QueueOptions { public int Size, Thread, Apartment; }
        [DllImport("CoreMessaging.dll")] static extern int CreateDispatcherQueueController(QueueOptions o, out IntPtr controller);
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int value, int size);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] static extern int SetWindowRgn(IntPtr h, IntPtr region, bool redraw);
        [DllImport("gdi32.dll")] static extern IntPtr CreateRoundRectRgn(int x0, int y0, int x1, int y1, int w, int h);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int cmd);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] static extern IntPtr GetWindowLongPtr(IntPtr h, int i);

        static IntPtr _queue; // one per thread, kept for the life of the app

        readonly HwndSource _window;
        readonly Compositor _comp;
        readonly DesktopWindowTarget _target;
        readonly ContainerVisual _root;
        readonly SpriteVisual _glass;
        readonly CompositionRoundedRectangleGeometry _shape;
        (int x, int y, int w, int h) _place = (-1, -1, -1, -1);
        Rect _hit = Rect.Empty;

        public IntPtr Handle => _window.Handle;
        /// <summary>Its own "shown" flag (on a desktop nobody is looking at, Windows calls every window unseen).</summary>
        public bool Shown => ((long)GetWindowLongPtr(Handle, -16) & 0x10000000) != 0;

        public static GlassPane TryMake()
        {
            try { return new GlassPane(); }
            catch (Exception e) { App.Trace("Glass: no live glass here: " + e.Message); return null; }
        }

        GlassPane()
        {
            if (Windows.System.DispatcherQueue.GetForCurrentThread() == null && _queue == IntPtr.Zero)
                Marshal.ThrowExceptionForHR(CreateDispatcherQueueController(new QueueOptions { Size = 12, Thread = 2, Apartment = 2 }, out _queue));
            // a bare pop-up: nothing of WPF's drawn in it, no surface of its own, never takes the focus, not in the task switcher
            _window = new HwndSource(new HwndSourceParameters("Island glass")
            {
                WindowStyle = unchecked((int)0x80000000),
                ExtendedWindowStyle = 0x00200000 | 0x08000000 | 0x80 | 0x8,
                Width = 1, Height = 1,
            });
            int on = 1;
            DwmSetWindowAttribute(Handle, 17, ref on, 4); // DWMWA_USE_HOSTBACKDROPBRUSH
            int square = 1;
            DwmSetWindowAttribute(Handle, 33, ref square, 4); // no rounded window corners of Windows' own
            _comp = new Compositor();
            _comp.As<ICompositorDesktopInterop>().CreateDesktopWindowTarget(Handle, false, out var raw);
            _target = DesktopWindowTarget.FromAbi(raw);
            _root = _comp.CreateContainerVisual();
            _target.Root = _root;
            _glass = _comp.CreateSpriteVisual();
            _glass.Brush = _comp.CreateHostBackdropBrush();
            _shape = _comp.CreateRoundedRectangleGeometry();
            _glass.Clip = _comp.CreateGeometricClip(_shape);
            _root.Children.InsertAtTop(_glass);
        }

        /// <summary>Where the island's window is, in screen pixels; the glass sits just under it.</summary>
        public void Place(IntPtr island, int x, int y, int w, int h, bool show)
        {
            const uint NoActivate = 0x10, NoMove = 0x2, NoSize = 0x1, NoOwnerZ = 0x200;
            bool same = _place == (x, y, w, h);
            _place = (x, y, w, h);
            if (!show) { if (Shown) ShowWindow(Handle, 0); return; } // SW_HIDE
            SetWindowPos(Handle, island, x, y, w, h, NoActivate | NoOwnerZ | (same ? NoMove | NoSize : 0));
            if (!Shown) ShowWindow(Handle, 4); // SW_SHOWNOACTIVATE
        }

        /// <summary>The island's body in the window's pixels, and how round its corners are.</summary>
        public void Shape(Rect body, double radius)
        {
            if (body.Width < 1 || body.Height < 1) { _glass.IsVisible = false; return; }
            _glass.IsVisible = true;
            _glass.Offset = new Vector3((float)body.X, (float)body.Y, 0);
            _glass.Size = new Vector2((float)body.Width, (float)body.Height);
            _shape.Size = _glass.Size;
            _shape.CornerRadius = new Vector2((float)Math.Min(radius, Math.Min(body.Width, body.Height) / 2));
            // Clicks: only the island's shape, a pixel wider so the island's smooth edge is never cut. Elsewhere they go to whatever is below.
            var hit = new Rect(Math.Floor(body.X) - 1, Math.Floor(body.Y) - 1, Math.Ceiling(body.Width) + 3, Math.Ceiling(body.Height) + 3);
            if (hit == _hit) return;
            _hit = hit;
            int d = (int)Math.Ceiling(Math.Min(radius, Math.Min(body.Width, body.Height) / 2) * 2) + 2;
            SetWindowRgn(Handle, CreateRoundRectRgn((int)hit.X, (int)hit.Y, (int)hit.Right, (int)hit.Bottom, d, d), false); // Windows owns the region now
        }

        /// <summary>Fades the glass with the island (the ghost, a full-screen app).</summary>
        public void Fade(double to, double ms)
        {
            var a = _comp.CreateScalarKeyFrameAnimation();
            a.InsertKeyFrame(1, (float)to);
            a.Duration = TimeSpan.FromMilliseconds(Math.Max(1, ms));
            _root.StartAnimation("Opacity", a);
            FadedTo = to;
        }

        public double FadedTo { get; private set; } = 1;

        public void Dispose()
        {
            try { _target.Root = null; _glass.Dispose(); _root.Dispose(); _target.Dispose(); _comp.Dispose(); } catch { }
            _window.Dispose();
        }
    }
}
