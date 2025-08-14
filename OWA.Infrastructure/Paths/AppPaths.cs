// OWA.Infrastructure/Paths/AppPaths.cs
using System;
using System.IO;

namespace OWA.Infrastructure.Paths
{
    public static class AppPaths
    {
        public static string BaseDir => AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        public static string ConfigDir => Path.Combine(BaseDir, "APP", "config");
        public static string LogsDir => Path.Combine(BaseDir, "APP", "logs");
        public static string DbBaseDir => Path.Combine(BaseDir, "APP", "DataBase");

        public static string UserSettingsPath => Path.Combine(ConfigDir, "user_settings.json");

        public static void EnsureBaseFolders()
        {
            Directory.CreateDirectory(ConfigDir);
            Directory.CreateDirectory(LogsDir);
            Directory.CreateDirectory(DbBaseDir);
        }

        public static string ResolveLogPath(string configuredPath)
        {
            if (Path.IsPathRooted(configuredPath)) return configuredPath;
            var relative = configuredPath.Replace('/', Path.DirectorySeparatorChar);
            return Path.Combine(BaseDir, relative);
        }

        public static string GetLocaleDbFolder(string locale) => Path.Combine(DbBaseDir, locale);
    }
}
