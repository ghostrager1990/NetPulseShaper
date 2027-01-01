using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.Versioning;
using Microsoft.Win32;

namespace NetPulseShaper.UI.Services
{
    [SupportedOSPlatform("windows")]
    public static class StartupManager
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string AppName = "NetPulseShaper";

        public static bool IsStartWithWindowsEnabled()
        {
            if (RunSchtasks($"/Query /TN \"{AppName}\"")) return true;

            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(RunKey, false);
                return key?.GetValue(AppName) != null;
            }
            catch { return false; }
        }

        public static void SetStartWithWindows(bool enable, bool startMinimized)
        {
            if (enable)
            {
                string exePath = Environment.ProcessPath
                                 ?? Process.GetCurrentProcess().MainModule?.FileName
                                 ?? Path.Combine(AppContext.BaseDirectory, "NetPulseShaper.exe");
                string command = startMinimized ? $"\"{exePath}\" --minimized" : $"\"{exePath}\"";

                // Prefer Task Scheduler with HIGHEST privileges so elevated startup runs silently without UAC prompt
                if (RunSchtasks($"/Create /F /SC ONLOGON /RL HIGHEST /TN \"{AppName}\" /TR \"{command}\""))
                {
                    RemoveRegistryEntry();
                    return;
                }

                // Fallback to HKCU Run registry key
                try
                {
                    using var key = Registry.CurrentUser.OpenSubKey(RunKey, true);
                    key?.SetValue(AppName, command);
                }
                catch { }
            }
            else
            {
                RunSchtasks($"/Delete /F /TN \"{AppName}\"");
                RemoveRegistryEntry();
            }
        }

        private static bool RunSchtasks(string arguments)
        {
            try
            {
                using var process = Process.Start(new ProcessStartInfo
                {
                    FileName = "schtasks.exe",
                    Arguments = arguments,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                });

                if (process == null) return false;
                if (!process.WaitForExit(5000))
                {
                    try { process.Kill(entireProcessTree: true); } catch { }
                    return false;
                }

                return process.ExitCode == 0;
            }
            catch
            {
                return false;
            }
        }

        private static void RemoveRegistryEntry()
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(RunKey, true);
                key?.DeleteValue(AppName, false);
            }
            catch { }
        }
    }
}
