using System;
using System.Linq;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;

namespace NotesApp.Services
{
    public class ThemeService
    {
        private const string RegistryKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
        private const string RegistryValueName = "AppsUseLightTheme";

        private readonly DispatcherTimer _pollTimer;
        private bool _lastAppliedIsDark;

        public AppTheme Preference { get; private set; } = AppTheme.Auto;

        public bool IsDark { get; private set; }

        public event EventHandler? ThemeChanged;

        public ThemeService()
        {
            _pollTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            _pollTimer.Tick += (_, _) => PollForSystemThemeChange();
        }

        public void Apply(AppTheme preference)
        {
            Preference = preference;
            var resolvedIsDark = preference switch
            {
                AppTheme.Dark => true,
                AppTheme.Light => false,
                _ => IsSystemThemeDark()
            };

            ApplyResolvedTheme(resolvedIsDark);

            if (preference == AppTheme.Auto)
                _pollTimer.Start();
            else
                _pollTimer.Stop();
        }

        private void PollForSystemThemeChange()
        {
            var isDark = IsSystemThemeDark();
            if (isDark != _lastAppliedIsDark)
                ApplyResolvedTheme(isDark);
        }

        private void ApplyResolvedTheme(bool isDark)
        {
            IsDark = isDark;
            _lastAppliedIsDark = isDark;

            var themeName = isDark ? "Dark" : "Light";
            var dict = new ResourceDictionary
            {
                Source = new Uri($"pack://application:,,,/NotesApp;component/Themes/{themeName}.xaml")
            };

            var appResources = Application.Current.Resources.MergedDictionaries;
            var existing = appResources.FirstOrDefault(d =>
                d.Source != null &&
                (d.Source.OriginalString.EndsWith("/Themes/Light.xaml") ||
                 d.Source.OriginalString.EndsWith("/Themes/Dark.xaml")));
            if (existing != null) appResources.Remove(existing);
            appResources.Add(dict);

            ThemeChanged?.Invoke(this, EventArgs.Empty);
        }

        private static bool IsSystemThemeDark()
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(RegistryKeyPath);
                var value = key?.GetValue(RegistryValueName);
                if (value is int lightThemeEnabled)
                    return lightThemeEnabled == 0;
            }
            catch (Exception)
            {
                // Registry unavailable or key missing: default to light.
            }

            return false;
        }
    }
}
