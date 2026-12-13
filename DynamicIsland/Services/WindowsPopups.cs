using System;
using System.Runtime.InteropServices;

namespace DynamicIsland.Services
{
    /// <summary>
    /// Windows' own notification pop-ups, held back with its "Do not disturb". Messages still reach Windows' list, where the island
    /// reads them. The switch is Windows', not ours: the island remembers how it stood and puts that back.
    /// </summary>
    public static class WindowsPopups
    {
        // The bell in the taskbar uses Some. It lets through calls and "priority" apps, and Windows counts the Snipping Tool as one
        // without listing it. Only All keeps those away as well; it leaves alarms.
        const string Off = "Microsoft.QuietHoursProfile.Unrestricted", Some = "Microsoft.QuietHoursProfile.PriorityOnly", All = "Microsoft.QuietHoursProfile.AlarmsOnly";

        // Not documented, but it is what the bell in the taskbar uses since Windows 10. Only the first two functions are needed.
        [ComImport, Guid("6bff4732-81ec-4ffb-ae67-b6c1bc29631f"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IQuietHoursSettings
        {
            [PreserveSig] int GetProfile([MarshalAs(UnmanagedType.LPWStr)] out string profile);
            [PreserveSig] int SetProfile([MarshalAs(UnmanagedType.LPWStr)] string profile);
        }

        /// <summary>What tests see and change in place of Windows. Null: this Windows doesn't have it.</summary>
        internal static string Pretend = Off;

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

        /// <summary>How Do not disturb stands. Null when Windows doesn't say.</summary>
        static string Level => QuickControls.Dry ? Pretend : With(q => q.GetProfile(out string p) == 0 && !string.IsNullOrEmpty(p) ? p : null, null);

        static bool Set(string level)
        {
            if (QuickControls.Dry) { if (Pretend == null) return false; Pretend = level; return true; }
            return With(q => q.SetProfile(level) == 0, false) && Level == level;
        }

        /// <summary>Makes Windows match the setting. False when Windows doesn't let us.</summary>
        public static bool Apply(Settings s, bool running = true)
        {
            bool want = running && s.Notify && s.NotifyOnlyHere;
            if (!want && !s.QuietByIsland) return true;
            string now = Level;
            if (!want)
            {
                // Version 1.1 used Some and didn't write down what was there before. If you chose another level since, yours stays.
                if ((now == All || now == Some && s.QuietBefore == null) && !Set(s.QuietBefore ?? Off)) return false; // still marked as ours, so the next time tries again
                s.QuietByIsland = false;
                s.QuietBefore = null;
                s.Save();
                return true;
            }
            if (now == All) return true; // already, by you or by us
            if (now == null || !Set(All)) return false;
            if (s.QuietByIsland) return true; // it had slipped back, or an older version used the other level
            s.QuietByIsland = true;
            s.QuietBefore = now;
            s.Save();
            return true;
        }

        /// <summary>You turned Do not disturb off in Windows while the island had it on: that is your answer. True when that happened.</summary>
        public static bool TurnedOffByYou(Settings s)
        {
            if (!s.QuietByIsland) return false;
            string now = Level;
            if (now == Some) Apply(s); // off and on again at the bell brings the weaker one back
            if (now != Off) return false;
            s.QuietByIsland = s.NotifyOnlyHere = false;
            s.QuietBefore = null;
            s.Save();
            return true;
        }
    }
}
