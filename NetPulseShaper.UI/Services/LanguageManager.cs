using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;

namespace NetPulseShaper.UI.Services
{
    public static class LanguageManager
    {
        public static readonly Dictionary<string, string> SupportedLanguages = new(StringComparer.OrdinalIgnoreCase)
        {
            { "English", "en" },
            { "Deutsch", "de" },
            { "Español", "es" },
            { "Français", "fr" },
            { "Italiano", "it" },
            { "日本語", "ja" },
            { "Polski", "pl" },
            { "Português", "pt" },
            { "Русский", "ru" },
            { "中文", "zh-Hans" }
        };

        public static string CurrentLanguage { get; private set; } = "English";
        public static event Action? LanguageChanged;

        public static void SetLanguage(string languageName)
        {
            if (string.IsNullOrWhiteSpace(languageName) || !SupportedLanguages.TryGetValue(languageName, out var cultureCode))
            {
                cultureCode = "en";
                languageName = "English";
            }

            try
            {
                var newDict = new ResourceDictionary
                {
                    Source = new Uri($"Locales/Strings.{cultureCode}.xaml", UriKind.Relative)
                };

                // Overwrite keys directly on Application.Current.Resources to fire instant DynamicResource updates
                foreach (var key in newDict.Keys)
                {
                    Application.Current.Resources[key] = newDict[key];
                }

                CurrentLanguage = languageName;
                LanguageChanged?.Invoke();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Locale load error: {ex.Message}");
            }
        }
    }
}