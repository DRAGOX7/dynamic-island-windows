using System;
using System.Runtime.InteropServices;

namespace DynamicIsland.Services
{
    /// <summary>
    /// Windows' own notification pop-ups, held back with its "Do not disturb". Messages still reach Windows' list, where the island
    /// reads them. The switch is Windows', not ours: it is only turned off again when the island is the one that turned it on.
    /// </summary>
    public static class WindowsPopups
    {
        const string Off = "Microsoft.QuietHoursProfile.Unrestricted", On = "Microsoft.QuietHoursProfile.PriorityOnly";

        // Not documented, but it is what the bell in the taskbar uses since Windows 10. Only the first two functions are needed.
        [ComImport, Guid("6bff4732-81ec-4ffb-ae67-b6c1bc29631f"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IQuietHoursSettings
        {
            [PreserveSig] int GetProfile([MarshalAs(UnmanagedType.LPWStr)] out string profile);
            [PreserveSig] int SetProfile([MarshalAs(UnmanagedType.LPWStr)] string profile);
        }

        /// <summary>What tests see and change in place of Windows. Null: this Windows doesn't have it.</summary>
        internal static bool? Pretend = false;

        static T With<T>(Func<IQuietHoursSettings, T> use, T otherwise)
        {
            object o = null;
            try
            {
                o = Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("f53321fa-34f8-4b7f-b9a3-361877cb94cf"), true));
                return use((IQuietHoursSettings)o);
            }
            catch (Exception ex) { App.Trace("Do not disturb: " + ex.Message); return otherwise; }
            finally { if (o != null) Marshal.ReleaseComObject(o); }
        }

        /// <summary>Whether Do not disturb is on. Null when Windows doesn't say.</summary>
        public static bool? Quiet => QuickControls.Dry ? Pretend
            : With<bool?>(q => q.GetProfile(out string p) == 0 && !string.IsNullOrEmpty(p) ? p != Off : null, null);

        static bool Set(bool quiet)
        {
            if (QuickControls.Dry) { if (Pretend == null) return false; Pretend = quiet; return true; }
            return With(q => q.SetProfile(quiet ? On : Off) == 0, false) && Quiet == quiet;
        }

        /// <summary>Makes Windows match the setting. False when Windows doesn't let us.</summary>
        public static bool Apply(Settings s, bool running = true)
        {
            bool want = running && s.Notify && s.NotifyOnlyHere;
            if (!want)
            {
                if (!s.QuietByIsland) return true;
                if (Quiet == true && !Set(false)) return false; // still marked as ours, so the next time tries again
                s.QuietByIsland = false;
                s.Save();
                return true;
            }
            if (Quiet == true) return true; // on already, by you or by us
            if (!Set(true)) return false;
            s.QuietByIsland = true;
            s.Save();
            return true;
        }

        /// <summary>You turned Do not disturb off in Windows while the island had it on: that is your answer. True when that happened.</summary>
        public static bool TurnedOffByYou(Settings s)
        {
            if (!s.QuietByIsland || Quiet != false) return false;
            s.QuietByIsland = s.NotifyOnlyHere = false;
            s.Save();
            return true;
        }
    }
}
