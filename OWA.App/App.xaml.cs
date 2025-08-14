// OWA.App/App.xaml.cs
using System.Windows;
using OWA.App.Services;
using OWA.App.Orchestrator;
using OWA.App.Views;
using OWA.Infrastructure.Config;
using OWA.Infrastructure.Paths;
using OWA.Infrastructure.Logging;

namespace OWA.App
{
    /// <summary>
    /// Inicialización de configuración, rutas, hotkeys y servicios globales.
    /// </summary>
    public partial class App : Application
    {
        public static UserSettings Settings { get; private set; } = null!;
        public static GlobalHotkeyService Hotkeys { get; private set; } = null!;
        public static OverlayService Overlay { get; private set; } = null!;
        public static CalculationOrchestrator Orchestrator { get; private set; } = null!;

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            // Rutas base y configuración
            AppPaths.EnsureBaseFolders();
            Settings = OWA.Infrastructure.Config.JsonConfigStore.LoadOrCreateDefault(AppPaths.UserSettingsPath);

            // Configurar logs (si están habilitados)
            var logPath = AppPaths.ResolveLogPath(Settings.Logging.Path);
            Log.Configure(new LogConfig
            {
                Enabled = Settings.Logging.Enabled,
                FilePath = logPath,
                MaxFiles = Settings.Logging.MaxFiles,
                MaxSizeMB = Settings.Logging.MaxSizeMB
            });
            Log.Info("Aplicación iniciada");
            Log.Info($"Idioma UI: {Settings.Ui.Language}");

            // Servicios
            Overlay = new OverlayService();
            Hotkeys = GlobalHotkeyService.CreateAndInitialize();
            Orchestrator = new CalculationOrchestrator(Overlay);

            // Fin de partida → cerrar Overlay y volver a Config
            Overlay.EndOfGameDetected += (_, __) =>
            {
                Dispatcher.Invoke(() =>
                {
                    Log.Info("Fin de partida detectado por LCDA. Cerrando Overlay y volviendo a Config.");
                    Overlay.HideOverlay();
                    new ConfigWindow().Show();
                });
            };

            // Hotkeys
            Hotkeys.HotkeyPressed += async (_, chord) =>
            {
                switch (chord)
                {
                    case "Ctrl+Alt+F9":
                        Log.Debug("Hotkey: ToggleOverlay");
                        Overlay.ToggleOverlay();
                        break;
                    case "Ctrl+Alt+F10":
                        Log.Debug("Hotkey: ToggleInteraction");
                        Overlay.ToggleInteraction();
                        break;
                    case "Ctrl+Alt+F12":
                        Log.Debug("Hotkey: ComputeNow");
                        await Orchestrator.ComputeNowAsync();
                        break;
                }
            };
        }

        protected override void OnExit(ExitEventArgs e)
        {
            Log.Info("Aplicación finalizada");
            Orchestrator.Dispose();
            Hotkeys.Dispose();
            Overlay.Dispose();
            base.OnExit(e);
        }
    }
}
