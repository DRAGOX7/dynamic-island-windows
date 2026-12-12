using System;
using System.Linq;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;

namespace DynamicIsland.Services
{
    /// <summary>Processor, memory and network use. Only read while the Widgets tab is open.</summary>
    public sealed class SystemPulse
    {
        [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
        [StructLayout(LayoutKind.Sequential)]
        struct MEMORYSTATUSEX
        {
            public uint Length, Load;
            public ulong TotalPhys, AvailPhys, TotalPage, AvailPage, TotalVirtual, AvailVirtual, AvailExtended;
        }
        [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX m);

        long _idle, _total, _down, _up;
        DateTime _at;
        NetworkInterface _net;

        public double Cpu { get; private set; }
        public double Memory { get; private set; }
        public double MemoryUsedGb { get; private set; }
        public double DownPerSecond { get; private set; }
        public double UpPerSecond { get; private set; }
        public bool Online => _net != null;

        /// <summary>Starts a fresh measurement, so the first reading is not an average since the last visit.</summary>
        public void Reset()
        {
            // The adapter that reaches the internet. Adding up every adapter would count VPN and virtual ones twice.
            try
            {
                _net = NetworkInterface.GetAllNetworkInterfaces().Where(n => n.OperationalStatus == OperationalStatus.Up
                        && n.NetworkInterfaceType is not (NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel))
                    .Where(n => n.GetIPProperties().GatewayAddresses.Any(g => !g.Address.Equals(System.Net.IPAddress.Any)))
                    .OrderByDescending(n => n.GetIPStatistics().BytesReceived).FirstOrDefault();
            }
            catch { _net = null; }
            _total = 0; _at = default; Cpu = DownPerSecond = UpPerSecond = 0;
            Sample();
        }

        public void Sample()
        {
            if (GetSystemTimes(out long idle, out long kernel, out long user))
            {
                long total = kernel + user; // kernel time already includes idle time
                if (_total > 0 && total > _total) Cpu = Math.Clamp(1 - (double)(idle - _idle) / (total - _total), 0, 1);
                _idle = idle; _total = total;
            }
            var m = new MEMORYSTATUSEX { Length = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
            if (GlobalMemoryStatusEx(ref m) && m.TotalPhys > 0)
            {
                Memory = 1 - (double)m.AvailPhys / m.TotalPhys;
                MemoryUsedGb = (m.TotalPhys - m.AvailPhys) / 1073741824.0;
            }
            if (_net == null) return;
            try
            {
                var s = _net.GetIPStatistics();
                var now = DateTime.UtcNow;
                double secs = (now - _at).TotalSeconds;
                if (_at != default && secs > 0.05)
                {
                    DownPerSecond = Math.Max(0, (s.BytesReceived - _down) / secs);
                    UpPerSecond = Math.Max(0, (s.BytesSent - _up) / secs);
                }
                _down = s.BytesReceived; _up = s.BytesSent; _at = now;
            }
            catch { _net = null; }
        }

        public static string Size(double bytes) =>
            bytes >= 1073741824 ? $"{bytes / 1073741824:0.0} GB" : bytes >= 1048576 ? $"{bytes / 1048576:0.0} MB"
            : bytes >= 1024 ? $"{bytes / 1024:0} KB" : $"{bytes:0} B";
    }
}
