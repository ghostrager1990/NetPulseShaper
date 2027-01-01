using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.Versioning;

namespace NetPulseShaper.Core.Services
{
    [SupportedOSPlatform("windows")]
    public static class WindowsFirewallService
    {
        public const string RulePrefix = "NetPulseShaper_Rule_";

        private const int NetFwRuleDirOut = 2;
        private const int NetFwActionBlock = 0;
        private const int NetFwProfile2All = 0x7FFFFFFF;

        public static void BlockApp(string appPath, bool isBlocked)
        {
            if (string.IsNullOrWhiteSpace(appPath))
                return;

            string appName = Path.GetFileNameWithoutExtension(appPath);
            string fullRuleName = $"{RulePrefix}{appName}";

            if (TryBlockAppViaCom(fullRuleName, appPath, isBlocked))
                return;

            // Fallback to netsh if COM activation fails
            if (isBlocked)
            {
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
            if (TryPurgeRulesViaCom())
                return;

            try
            {
                // netsh does not support wildcards in name=; fallback to PowerShell NetSecurity.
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

        private static bool TryBlockAppViaCom(string ruleName, string appPath, bool isBlocked)
        {
            try
            {
                Type? policyType = Type.GetTypeFromProgID("HNetCfg.FwPolicy2");
                if (policyType == null) return false;

                dynamic? policy = Activator.CreateInstance(policyType);
                if (policy == null) return false;

                // Remove any existing rule with the same name first to avoid duplicates
                try { policy.Rules.Remove(ruleName); } catch { }

                if (isBlocked)
                {
                    Type? ruleType = Type.GetTypeFromProgID("HNetCfg.FWRule");
                    if (ruleType == null) return false;

                    dynamic? rule = Activator.CreateInstance(ruleType);
                    if (rule == null) return false;

                    rule.Name = ruleName;
                    rule.Description = "Managed by NetPulseShaper";
                    rule.ApplicationName = appPath;
                    rule.Direction = NetFwRuleDirOut;
                    rule.Action = NetFwActionBlock;
                    rule.Profiles = NetFwProfile2All;
                    rule.Enabled = true;

                    policy.Rules.Add(rule);
                }

                return true;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Firewall COM API failed: {ex.Message}");
                return false;
            }
        }

        private static bool TryPurgeRulesViaCom()
        {
            try
            {
                Type? policyType = Type.GetTypeFromProgID("HNetCfg.FwPolicy2");
                if (policyType == null) return false;

                dynamic? policy = Activator.CreateInstance(policyType);
                if (policy == null) return false;

                var toRemove = new List<string>();
                foreach (dynamic rule in policy.Rules)
                {
                    try
                    {
                        string name = rule.Name;
                        if (!string.IsNullOrEmpty(name) && name.StartsWith(RulePrefix, StringComparison.OrdinalIgnoreCase))
                        {
                            toRemove.Add(name);
                        }
                    }
                    catch { }
                }

                foreach (var name in toRemove)
                {
                    try { policy.Rules.Remove(name); } catch { }
                }

                return true;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Firewall COM purge failed: {ex.Message}");
                return false;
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
