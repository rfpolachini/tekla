using System;
using System.IO;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace Tekla
{
    public class AppConfig
    {
        public string ApiKey { get; set; }
        public string PrimaryModel { get; set; }
        public string FallbackModel { get; set; }
        public string SpeedProfile { get; set; }
        public string StyleProfile { get; set; }
        public uint HotkeyModifiers { get; set; }
        public uint HotkeyKey { get; set; }
        public string Theme { get; set; }
        public bool CloseOnCopy { get; set; }
        public bool AutoCheckUpdates { get; set; }
        public string GitHubRepo { get; set; }
        public double WindowLeft { get; set; }
        public double WindowTop { get; set; }

        public AppConfig()
        {
            ApiKey = "";
            PrimaryModel = AppInfo.DefaultPrimaryModel;
            FallbackModel = AppInfo.DefaultFallbackModel;
            SpeedProfile = "fast";
            StyleProfile = AppInfo.DefaultStyleProfile;
            HotkeyModifiers = GlobalHotkey.MOD_CONTROL | GlobalHotkey.MOD_ALT;
            HotkeyKey = GlobalHotkey.VK_SPACE;
            Theme = "paper";
            CloseOnCopy = true;
            AutoCheckUpdates = true;
            GitHubRepo = AppInfo.DefaultGitHubRepo;
            WindowLeft = double.NaN;
            WindowTop = double.NaN;
        }
    }

    public static class ConfigManager
    {
        private const string StartupRunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

        public static string ConfigDirectory
        {
            get
            {
                string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                return Path.Combine(appData, AppInfo.Name);
            }
        }

        public static string ConfigPath
        {
            get { return Path.Combine(ConfigDirectory, "config.json"); }
        }

        public static AppConfig Load()
        {
            AppConfig defaults = new AppConfig();
            try
            {
                if (!File.Exists(ConfigPath))
                {
                    return defaults;
                }

                string json = File.ReadAllText(ConfigPath);
                JavaScriptSerializer serializer = new JavaScriptSerializer();
                AppConfig loaded = serializer.Deserialize<AppConfig>(json);
                if (loaded == null)
                {
                    return defaults;
                }

                if (loaded.SpeedProfile != "fast" && loaded.SpeedProfile != "balanced")
                    loaded.SpeedProfile = "fast";

                if (string.IsNullOrWhiteSpace(loaded.PrimaryModel) || IsLegacyOrSlowModel(loaded.PrimaryModel))
                    loaded.PrimaryModel = "";
                if (string.IsNullOrWhiteSpace(loaded.FallbackModel) || IsLegacyOrSlowModel(loaded.FallbackModel))
                    loaded.FallbackModel = "";
                if (string.IsNullOrWhiteSpace(loaded.StyleProfile))
                    loaded.StyleProfile = AppInfo.DefaultStyleProfile;
                if (loaded.HotkeyKey == 0)
                {
                    loaded.HotkeyModifiers = GlobalHotkey.MOD_CONTROL | GlobalHotkey.MOD_ALT;
                    loaded.HotkeyKey = GlobalHotkey.VK_SPACE;
                }
                if (loaded.Theme != "paper" && loaded.Theme != "graphite")
                    loaded.Theme = "paper";
                if (string.IsNullOrWhiteSpace(loaded.GitHubRepo))
                    loaded.GitHubRepo = AppInfo.DefaultGitHubRepo;

                return loaded;
            }
            catch
            {
                return defaults;
            }
        }

        private static bool IsLegacyOrSlowModel(string model)
        {
            if (string.IsNullOrWhiteSpace(model)) return true;
            string lower = model.ToLowerInvariant();
            if (lower.StartsWith("gemini-2.5")) return true;
            if (lower.Contains("-pro") || lower.Contains("carbon") ||
                lower.Contains("neon") || lower.Contains("ultra") ||
                lower.Contains("argon"))
            {
                return true;
            }
            return false;
        }

        public static void Save(AppConfig config)
        {
            if (config == null) return;
            try
            {
                if (!Directory.Exists(ConfigDirectory))
                {
                    Directory.CreateDirectory(ConfigDirectory);
                }

                JavaScriptSerializer serializer = new JavaScriptSerializer();
                string json = serializer.Serialize(config);
                File.WriteAllText(ConfigPath, json);
            }
            catch
            {
                // Ignore transient IO failures gracefully
            }
        }

        public static bool IsStartupEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(StartupRunKey, false))
                {
                    if (key == null) return false;
                    object val = key.GetValue(AppInfo.Name);
                    return val != null && !string.IsNullOrWhiteSpace(val.ToString());
                }
            }
            catch
            {
                return false;
            }
        }

        public static bool SetStartupEnabled(bool enable)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(StartupRunKey, true))
                {
                    if (key == null) return false;
                    if (enable)
                    {
                        string exePath = System.Reflection.Assembly.GetExecutingAssembly().Location;
                        key.SetValue(AppInfo.Name, "\"" + exePath + "\" --minimized");
                    }
                    else
                    {
                        if (key.GetValue(AppInfo.Name) != null)
                        {
                            key.DeleteValue(AppInfo.Name, false);
                        }
                    }
                    return true;
                }
            }
            catch
            {
                return false;
            }
        }
    }
}
