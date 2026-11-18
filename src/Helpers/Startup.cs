using Microsoft.Win32;
using Microsoft.Win32.TaskScheduler;

namespace FwHelper.Helpers
{
    /// <summary>
    /// Auto start via the per-user Run key (HKCU), started with "-tray" so it comes up hidden.
    /// G-Helper uses a Task Scheduler logon task, but creating a logon trigger needs admin
    /// (E_ACCESSDENIED from an unelevated app), and nothing here may need admin (ADR 0016).
    /// </summary>
    public static class Startup
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ValueName = "FwHelper";
        private const string OldTaskName = "FwHelper";
        private static readonly string ExePath = Application.ExecutablePath.Trim();
        private static string Command => $"\"{ExePath}\" -tray";

        public static bool IsScheduled()
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(RunKey);
                return key?.GetValue(ValueName) is string;
            }
            catch (Exception ex)
            {
                Logger.WriteLine("Can't check startup entry: " + ex.Message);
                return false;
            }
        }

        public static void Schedule()
        {
            try
            {
                using var key = Registry.CurrentUser.CreateSubKey(RunKey);
                key.SetValue(ValueName, Command);
                Logger.WriteLine("Startup entry set: " + Command);
            }
            catch (Exception ex)
            {
                Logger.WriteLine("Can't create startup entry: " + ex.Message);
                MessageBox.Show("Can't set FW-Helper to run on startup: " + ex.Message, "FW-Helper", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        public static void UnSchedule()
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
                key?.DeleteValue(ValueName, throwOnMissingValue: false);
                Logger.WriteLine("Startup entry removed");
            }
            catch (Exception ex)
            {
                Logger.WriteLine("Can't remove startup entry: " + ex.Message);
            }
            RemoveOldTask();
        }

        /// <summary>Re-point the entry if the exe moved, and drop a task left by older versions.</summary>
        public static void StartupCheck()
        {
            try
            {
                if (OldTaskExists())
                {
                    // An older version auto-started from a task: carry the choice over to the Run key
                    if (!IsScheduled()) Schedule();
                    RemoveOldTask();
                }

                using var key = Registry.CurrentUser.OpenSubKey(RunKey);
                if (key?.GetValue(ValueName) is string current && !current.Equals(Command, StringComparison.OrdinalIgnoreCase))
                {
                    Logger.WriteLine("Re-pointing startup entry to " + Command);
                    Schedule();
                }
            }
            catch (Exception ex)
            {
                Logger.WriteLine("Startup check failed: " + ex.Message);
            }
        }

        private static bool OldTaskExists()
        {
            try
            {
                using var ts = new TaskService();
                return ts.RootFolder.AllTasks.Any(t => t.Name == OldTaskName);
            }
            catch { return false; }
        }

        /// <summary>Best effort: a task created elevated can't be deleted from here, and then the Run key and the task both start the app (harmless: the second start closes the first).</summary>
        private static void RemoveOldTask()
        {
            try
            {
                using var ts = new TaskService();
                if (ts.RootFolder.AllTasks.Any(t => t.Name == OldTaskName))
                {
                    ts.RootFolder.DeleteTask(OldTaskName, false);
                    Logger.WriteLine("Old startup task removed");
                }
            }
            catch (Exception ex)
            {
                Logger.WriteLine("Can't remove old startup task: " + ex.Message);
            }
        }
    }
}
