using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace NetPulseShaper.UI.Services
{
    public class AppSettings
    {
        public bool StartWithWindows { get; set; }
        public bool StartHidden { get; set; }
        public bool MinimizeToTray { get; set; }
        public string LanguageCode { get; set; } = "en-US";
        public HashSet<string> BlockedApplications { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    }

    public static class RulePersistenceManager
    {
        private static readonly string SettingsFolder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "NetPulseShaper");
        private static readonly string SettingsFilePath = Path.Combine(SettingsFolder, "config.json");

        private static AppSettings _cachedSettings = new();

        static RulePersistenceManager()
        {
            _cachedSettings = Load();
        }

        public static bool IsAppBlocked(string executablePath)
        {
            return _cachedSettings.BlockedApplications.Contains(executablePath);
        }

        public static AppSettings Load()
        {
            try
            {
                if (File.Exists(SettingsFilePath))
                {
                    string json = File.ReadAllText(SettingsFilePath);
                    var loaded = JsonSerializer.Deserialize<AppSettings>(json);
                    if (loaded != null)
                    {
                        _cachedSettings = loaded;
                        return loaded;
                    }
                }
            }
            catch { }

            _cachedSettings = new AppSettings();
            return _cachedSettings;
        }

        public static void Save(AppSettings settings)
        {
            try
            {
                _cachedSettings = settings;
                if (!Directory.Exists(SettingsFolder))
                {
                    Directory.CreateDirectory(SettingsFolder);
                }

                string json = JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(SettingsFilePath, json);
            }
            catch { }
        }
    }
}