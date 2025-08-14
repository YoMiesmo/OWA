// OWA.Infrastructure/Config/JsonConfigStore.cs
using System;
using System.IO;
using System.Text;
using System.Text.Json;

namespace OWA.Infrastructure.Config
{
    public static class JsonConfigStore
    {
        private static readonly JsonSerializerOptions Options = new()
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };

        public static UserSettings LoadOrCreateDefault(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    var json = File.ReadAllText(path, Encoding.UTF8);
                    var cfg = JsonSerializer.Deserialize<UserSettings>(json, Options);
                    return cfg ?? CreateAndPersist(path);
                }
                return CreateAndPersist(path);
            }
            catch
            {
                return CreateAndPersist(path);
            }
        }

        public static void Save(string path, UserSettings settings)
        {
            var json = JsonSerializer.Serialize(settings, Options);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, json, Encoding.UTF8);
        }

        private static UserSettings CreateAndPersist(string path)
        {
            var def = new UserSettings();
            Save(path, def);
            return def;
        }
    }
}
