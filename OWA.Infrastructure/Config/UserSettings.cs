// OWA.Infrastructure/Config/UserSettings.cs
using System.Text.Json.Serialization;

namespace OWA.Infrastructure.Config
{
    public sealed class UserSettings
    {
        [JsonPropertyName("hotkeys")] public HotkeySettings Hotkeys { get; init; } = new();
        [JsonPropertyName("logging")] public LoggingSettings Logging { get; init; } = new();
        [JsonPropertyName("ui")] public UiSettings Ui { get; init; } = new();
        [JsonPropertyName("db")] public DbSettings Db { get; init; } = new();
        [JsonPropertyName("engine")] public EngineSettings Engine { get; init; } = new();
        [JsonPropertyName("lol")] public LolSettings Lol { get; init; } = new();
    }

    public sealed class HotkeySettings
    {
        [JsonPropertyName("toggleOverlay")] public string ToggleOverlay { get; init; } = "Ctrl+Alt+F9";
        [JsonPropertyName("toggleInteraction")] public string ToggleInteraction { get; init; } = "Ctrl+Alt+F10";
        [JsonPropertyName("computeNow")] public string ComputeNow { get; init; } = "Ctrl+Alt+F12";
    }

    public sealed class LoggingSettings
    {
        [JsonPropertyName("enabled")] public bool Enabled { get; init; } = true;
        [JsonPropertyName("path")] public string Path { get; init; } = "APP/logs/OWA.log";
        [JsonPropertyName("maxFiles")] public int MaxFiles { get; init; } = 5;
        [JsonPropertyName("maxSizeMB")] public int MaxSizeMB { get; init; } = 10;
    }

    public sealed class UiSettings
    {
        [JsonPropertyName("language")] public string Language { get; init; } = "es_ES";
        [JsonPropertyName("overlayClickThroughOnStart")] public bool OverlayClickThroughOnStart { get; init; } = false;
    }

    public sealed class DbSettings
    {
        [JsonPropertyName("basePath")] public string BasePath { get; init; } = "APP/DataBase/";
    }

    public sealed class EngineSettings
    {
        [JsonPropertyName("active")] public string Active { get; init; } = "deterministic";
    }

    public sealed class LolSettings
    {
        // Ruta a la carpeta "League of Legends". Mutable para persistir detecciones automáticas.
        [JsonPropertyName("installPath")] public string InstallPath { get; set; } = "";
    }
}
