using System;
using System.Diagnostics;
using System.IO;

namespace NetPulseShaper.Core.Services
{
    public static class WindowsFirewallService
    {
        public const string RulePrefix = "NetPulseShaper_Rule_";

        public static void BlockApp(string appPath, bool isBlocked)
        {
            if (string.IsNullOrWhiteSpace(appPath))
                return;

            string appName = Path.GetFileNameWithoutExtension(appPath);
            string fullRuleName = $"{RulePrefix}{appName}";

            if (isBlocked)
            {
                // Remove any existing rule with this name first to prevent duplicates
                RunProcess("netsh.exe", $"advfirewall firewall delete rule name=\"{fullRuleName}\"");
                RunProcess("netsh.exe", $"advfirewall firewall add rule name=\"{fullRuleName}\" dir=out action=block program=\"{appPath}\" enable=yes");
            }
            else
            {
                RunProcess("netsh.exe", $"advfirewall firewall delete rule name=\"{fullRuleName}\"");
            }
        }

        public static void ClearAllBlocks()
        {
            PurgeAllAppRules();
        }

        public static void PurgeAllAppRules()
        {
            try
            {
                // netsh does not support wildcards in name=; use PowerShell NetSecurity instead.
                RunProcess(
                    "powershell.exe",
                    $"-NoProfile -NonInteractive -WindowStyle Hidden -Command \"Remove-NetFirewallRule -DisplayName '{RulePrefix}*' -ErrorAction SilentlyContinue\"",
                    timeoutMs: 8000);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Failed to purge firewall rules: {ex.Message}");
            }
        }

        private static void RunProcess(string fileName, string arguments, int timeoutMs = 4000)
        {
            try
            {
                using var proc = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = fileName,
                        Arguments = arguments,
                        CreateNoWindow = true,
                        UseShellExecute = false
                    }
                };
                proc.Start();
                proc.WaitForExit(timeoutMs);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Process '{fileName}' failed: {ex.Message}");
            }
        }
    }
}
