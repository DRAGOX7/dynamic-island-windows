using System;
using System.Linq;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Windows.Graphics.Imaging;
using Windows.Media.Capture;
using Windows.Media.Capture.Frames;

namespace DynamicIsland.Services
{
    /// <summary>Live webcam preview for the "mirror" widget. Frames are copied into a WriteableBitmap.</summary>
    public sealed class CameraService
    {
        readonly Dispatcher _ui;
        MediaCapture _capture;
        MediaFrameReader _reader;
        WriteableBitmap _bitmap;
        byte[] _buffer;
        volatile bool _busy;
        bool _starting, _wanted;

        public event Action<WriteableBitmap> FrameReady;
        public bool Running => _reader != null;

        /// <summary>The camera in use, for diagnostics.</summary>
        public string CameraName { get; private set; } = "";
        /// <summary>Raised while the camera only repeats one still picture: covered, switched off, or a virtual camera with no input.</summary>
        public event Action Blocked;

        long _lastHash;
        int _sameFrames;
        DateTime _sameSince;

        public CameraService(Dispatcher ui) { _ui = ui; }

        /// <summary>
        /// Best mirror first: the built-in camera facing you, then any other real camera, then virtual ones
        /// (OBS, phone and screen-sharing apps), which Windows often lists first and which usually show a placeholder.
        /// </summary>
        static int Rank(MediaFrameSourceGroup g)
        {
            bool isVirtual = g.Id.Contains(@"\ROOT#", StringComparison.OrdinalIgnoreCase) || g.Id.Contains(@"\SWD#", StringComparison.OrdinalIgnoreCase);
            if (isVirtual) return 2;
            bool front = g.SourceInfos.Any(s => s.DeviceInformation?.EnclosureLocation?.Panel == Windows.Devices.Enumeration.Panel.Front);
            return front ? 0 : 1;
        }

        /// <summary>A real sensor always has some noise, so identical frames for two seconds mean there is no live view.</summary>
        bool IsStill(byte[] px)
        {
            long h = 17;
            for (int i = 0; i < px.Length; i += 997) h = h * 31 + px[i];
            if (h != _lastHash || _sameFrames == 0) { _lastHash = h; _sameFrames = 1; _sameSince = DateTime.UtcNow; return false; }
            return ++_sameFrames > 10 && (DateTime.UtcNow - _sameSince).TotalSeconds > 2;
        }

        public async Task<string> StartAsync()
        {
            _wanted = true;
            if (_reader != null || _starting) return null;
            _starting = true;
            try
            {
                var groups = await MediaFrameSourceGroup.FindAllAsync();
                var group = groups.Where(g => g.SourceInfos.Any(s => s.SourceKind == MediaFrameSourceKind.Color))
                                  .OrderBy(Rank).FirstOrDefault();
                if (group == null) return "No camera found";
                CameraName = group.DisplayName;
                _sameFrames = 0;
                // Opening a camera takes a second or two. If the mirror was closed meanwhile, do not leave it on.
                if (!_wanted) return null;
                _capture = new MediaCapture();
                await _capture.InitializeAsync(new MediaCaptureInitializationSettings
                {
                    SourceGroup = group,
                    SharingMode = MediaCaptureSharingMode.ExclusiveControl,
                    MemoryPreference = MediaCaptureMemoryPreference.Cpu,
                    StreamingCaptureMode = StreamingCaptureMode.Video,
                });
                if (!_wanted) { Release(); return null; }
                var source = _capture.FrameSources.Values.FirstOrDefault(s => s.Info.SourceKind == MediaFrameSourceKind.Color);
                if (source == null) { Release(); return "No camera found"; }
                _reader = await _capture.CreateFrameReaderAsync(source);
                _reader.FrameArrived += OnFrame;
                var status = await _reader.StartAsync();
                if (!_wanted) { Release(); return null; }
                if (status != MediaFrameReaderStartStatus.Success) { Release(); return "Camera is busy or unavailable"; }
                return null;
            }
            catch (UnauthorizedAccessException)
            {
                Release();
                return "Allow camera access for desktop apps in Windows Settings";
            }
            catch
            {
                Release();
                return "Camera is busy or unavailable";
            }
            finally { _starting = false; }
        }

        void OnFrame(MediaFrameReader sender, MediaFrameArrivedEventArgs args)
        {
            if (_busy) return;
            using var frame = sender.TryAcquireLatestFrame();
            var sb = frame?.VideoMediaFrame?.SoftwareBitmap;
            if (sb == null) return;
            _busy = true;
            try
            {
                using var bgra = SoftwareBitmap.Convert(sb, BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied);
                int w = bgra.PixelWidth, h = bgra.PixelHeight;
                var buf = _buffer;
                if (buf == null || buf.Length != w * h * 4) buf = _buffer = new byte[w * h * 4];
                bgra.CopyToBuffer(buf.AsBuffer());
                bool still = IsStill(buf);
                _ui.BeginInvoke(() =>
                {
                    try
                    {
                        if (_reader == null || !_wanted) return;
                        if (still) { Blocked?.Invoke(); return; }
                        if (_bitmap == null || _bitmap.PixelWidth != w || _bitmap.PixelHeight != h)
                            _bitmap = new WriteableBitmap(w, h, 96, 96, PixelFormats.Pbgra32, null);
                        _bitmap.WritePixels(new Int32Rect(0, 0, w, h), buf, w * 4, 0);
                        FrameReady?.Invoke(_bitmap);
                    }
                    finally { _busy = false; }
                }, DispatcherPriority.Render);
            }
            catch { _busy = false; }
        }

        public void Stop()
        {
            _wanted = false;
            if (!_starting) Release(); // otherwise StartAsync lets go of it as soon as Windows hands it over
        }

        async void Release()
        {
            var reader = _reader; var cap = _capture;
            _reader = null; _capture = null; _bitmap = null;
            try
            {
                if (reader != null) { reader.FrameArrived -= OnFrame; await reader.StopAsync(); reader.Dispose(); }
            }
            catch { }
            try { cap?.Dispose(); } catch { }
        }
    }
}
