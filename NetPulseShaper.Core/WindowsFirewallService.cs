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
                RunNetsh($"advfirewall firewall delete rule name=\"{fullRuleName}\"");
                RunNetsh($"advfirewall firewall add rule name=\"{fullRuleName}\" dir=out action=block program=\"{appPath}\" enable=yes");
            }
            else
            {
                RunNetsh($"advfirewall firewall delete rule name=\"{fullRuleName}\"");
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
                RunNetsh($"advfirewall firewall delete rule name=\"{RulePrefix}*\"");
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Failed to purge firewall rules: {ex.Message}");
            }
        }

        private static void RunNetsh(string arguments)
        {
            try
            {
                using var proc = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = "netsh.exe",
                        Arguments = arguments,
                        CreateNoWindow = true,
                        UseShellExecute = false,
                        Verb = "runas"
                    }
                };
                proc.Start();
                proc.WaitForExit(3000);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Netsh command failed: {ex.Message}");
            }
        }
    }
}