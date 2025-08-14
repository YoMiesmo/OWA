// OWA.App/Views/WelcomeWindow.xaml.cs
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using OWA.App.Resources;
using OWA.Infrastructure.Config;
using OWA.Infrastructure.Data.Sqlite.Migrations;
using OWA.Infrastructure.ETL;
using OWA.Infrastructure.LCU;
using OWA.Infrastructure.Paths;

namespace OWA.App.Views
{
    /// <summary>
    /// Welcome final con i18n .resx para todos los textos.
    /// </summary>
    public partial class WelcomeWindow : Window
    {
        private bool _transitioningToConfig;
        private UserSettings Settings => App.Settings;

        public WelcomeWindow()
        {
            InitializeComponent();
            Loaded += async (_, __) => await RunPipelineAsync();
        }

        protected override void OnClosed(EventArgs e)
        {
            base.OnClosed(e);
            if (!_transitioningToConfig)
                Application.Current.Shutdown();
        }

        private async Task RunPipelineAsync()
        {
            try
            {
                ApplyUICulture(Settings.Ui.Language);

                // 1) Config
                AppendLog(I18n.T("Welcome_LoadingConfig"));
                SetProgress(10);

                // 2) Logging
                AppendLog(I18n.T("Welcome_Logs_Prepare"));
                if (Settings.Logging.Enabled)
                {
                    var logPath = AppPaths.ResolveLogPath(Settings.Logging.Path);
                    var dir = Path.GetDirectoryName(logPath);
                    if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir))
                    {
                        MessageBox.Show(I18n.T("Welcome_Logs_PathError"), "OWA",
                            MessageBoxButton.OK, MessageBoxImage.Error);
                        Application.Current.Shutdown();
                        return;
                    }
                }
                SetProgress(20);

                // 3) FS
                AppendLog(I18n.T("Welcome_FS_Prepare"));
                AppPaths.EnsureBaseFolders();
                SetProgress(30);

                // 4) DB
                AppendLog(I18n.T("Welcome_DB_Migrating_Template", Settings.Ui.Language));
                var dbDir = AppPaths.GetLocaleDbFolder(Settings.Ui.Language);
                Directory.CreateDirectory(dbDir);
                var dbPath = Path.Combine(dbDir, "OWA.db");
                MigrationRunner.EnsureMigrated(dbPath, Settings.Ui.Language);
                AppendLog(I18n.T("Welcome_DB_Ready_Template", Settings.Ui.Language));
                SetProgress(40);

                // 5) Catálogo
                AppendLog(I18n.T("Welcome_Catalog_Updating"));
                SetIndeterminate(true);
                var (updated, latestPatch) = await DDragonCatalogEtl.EnsureChampionsUpToDateAsync(dbPath, Settings.Ui.Language, default);
                SetIndeterminate(false);
                AppendLog(updated
                    ? I18n.T("Welcome_Catalog_Updated_Template", latestPatch)
                    : I18n.T("Welcome_Catalog_NoChanges_Template", latestPatch));
                SetProgress(70);

                // 6) Hotkeys
                AppendLog(I18n.T("Welcome_Hotkeys_Registering"));
                try
                {
                    var hk = App.Hotkeys;
                    hk.RegisterFromString(Settings.Hotkeys.ToggleOverlay);
                    hk.RegisterFromString(Settings.Hotkeys.ToggleInteraction);
                    hk.RegisterFromString(Settings.Hotkeys.ComputeNow);
                    AppendLog(I18n.T("Welcome_Hotkeys_Registered"));
                }
                catch (Exception ex)
                {
                    AppendLog(I18n.T("Welcome_Hotkeys_Warnings_Template", ex.Message));
                }
                SetProgress(85);

                // 7) LCU
                AppendLog(I18n.T("Welcome_LCU_Verifying"));
                if (!LcuProbe.TryReadLockfile(out var _))
                {
                    MessageBox.Show(I18n.T("Welcome_LCU_NotAvailable"), "OWA",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    Application.Current.Shutdown();
                    return;
                }
                AppendLog(I18n.T("Welcome_LCU_Available"));

                // Persistir installPath si está vacío (mejor esfuerzo)
                PersistInstallPathIfEmpty();

                SetProgress(100);

                // 8) Transición
                AppendLog(I18n.T("Welcome_Done"));
                await Task.Delay(250);
                _transitioningToConfig = true;
                new ConfigWindow().Show();
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show(I18n.T("Welcome_CriticalError_Template", ex.Message), "OWA",
                    MessageBoxButton.OK, MessageBoxImage.Error);
                Application.Current.Shutdown();
            }
        }

        private void AppendLog(string message)
        {
            var ts = DateTime.Now.ToString("HH:mm:ss");
            var line = $"[{ts}] {message}";
            if (LogText.Text.Length > 0) LogText.AppendText(Environment.NewLine);
            LogText.AppendText(line);
            LogText.ScrollToEnd();
            Debug.WriteLine(line);
        }

        private void SetProgress(double value)
        {
            MainProgress.IsIndeterminate = false;
            MainProgress.Value = Math.Max(0, Math.Min(100, value));
            DoEvents();
        }

        private void SetIndeterminate(bool on)
        {
            MainProgress.IsIndeterminate = on;
            DoEvents();
        }

        // CA1822: este método no usa estado de instancia → static
        private static void DoEvents()
        {
            Application.Current.Dispatcher.Invoke(
                System.Windows.Threading.DispatcherPriority.Background, new Action(delegate { }));
        }

        // Ya era static, mantiene CA1822 satisfecho
        private static void ApplyUICulture(string locale)
        {
            try
            {
                var culture = new CultureInfo(locale.Replace('_', '-'));
                CultureInfo.DefaultThreadCurrentUICulture = culture;
                CultureInfo.DefaultThreadCurrentCulture = culture;
            }
            catch { /* mantener cultura por defecto si falla */ }
        }

        private void PersistInstallPathIfEmpty()
        {
            try
            {
                if (!string.IsNullOrWhiteSpace(Settings.Lol.InstallPath)) return;

                string[] candidates =
                {
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Riot Games", "League of Legends"),
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Riot Games", "League of Legends"),
                    @"C:\Riot Games\League of Legends"
                };

                foreach (var dir in candidates)
                {
                    if (File.Exists(Path.Combine(dir, "lockfile")))
                    {
                        Settings.Lol.InstallPath = dir;
                        OWA.Infrastructure.Config.JsonConfigStore.Save(AppPaths.UserSettingsPath, Settings);
                        AppendLog(I18n.T("Welcome_LoL_PathDetected_Template", dir));
                        break;
                    }
                }
            }
            catch
            {
                // No crítico
            }
        }
    }
}
