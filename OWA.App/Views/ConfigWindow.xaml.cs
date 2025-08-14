// OWA.App/Views/ConfigWindow.xaml.cs
using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;
using OWA.App.Resources;
using OWA.Infrastructure.Config;
using OWA.Infrastructure.LCU;
using OWA.Infrastructure.Paths;
using OWA.Infrastructure.Data.Sqlite; // DataVersionReader

namespace OWA.App.Views
{
    /// <summary>
    /// ConfigWindow final:
    /// - Sin bordes, movible (drag en cabecera).
    /// - Captura de atajos Ctrl+Alt+[tecla], bloqueo de combinaciones conflictivas y sin duplicados.
    /// - Logs: si enabled=true, la carpeta del path debe existir (no crear).
    /// - Idioma: selector con aviso de reinicio (solo nota).
    /// - LCU: fase localizada (via .resx) usando LcuPhaseMonitor.
    /// - "Acerca de": ruta DB por-locale + patch_version actual.
    /// - Guardar: persistir a disco y cerrar. Cerrar: descartar y cerrar.
    /// </summary>
    public partial class ConfigWindow : Window, IDisposable
    {
        private readonly UserSettings _original = App.Settings;
        private readonly EditableSettings _edit;
        private LcuClient? _lcu;
        private LcuPhaseMonitor? _monitor;
        private HotkeyField _captureTarget = HotkeyField.None;

        public ConfigWindow()
        {
            InitializeComponent();
            _edit = EditableSettings.From(_original);
            LocalizeStaticTexts();
            BindInitialValues();
            Loaded += (_, __) => { InitLcuPhaseMonitor(); LoadAboutInfo(); };
            Unloaded += (_, __) => Dispose();
        }

        #region Localización UI
        private void LocalizeStaticTexts()
        {
            LblTitle.Text = I18n.T("Config_Title");
            HdrClientState.Text = I18n.T("Config_ClientState");
            HdrConfig.Text = I18n.T("Config_Header");
            HdrHotkeys.Text = I18n.T("Config_Hotkeys");
            LblHkOverlay.Text = I18n.T("Config_Hk_ToggleOverlay");
            LblHkInteraction.Text = I18n.T("Config_Hk_ToggleInteraction");
            LblHkCompute.Text = I18n.T("Config_Hk_ComputeNow");
            BtnCaptureOverlay.Content = I18n.T("Config_Change");
            BtnCaptureInteraction.Content = I18n.T("Config_Change");
            BtnCaptureCompute.Content = I18n.T("Config_Change");

            HdrEngine.Text = I18n.T("Config_EngineModel");
            CmbEngineDetV1.Content = I18n.T("Config_Engine_DeterministicV1");

            HdrLogs.Text = I18n.T("Config_Logs");
            ChkLogsEnabled.Content = I18n.T("Config_Logs_Enable");
            LblLogsNote.Text = I18n.T("Config_Logs_Note");

            HdrLanguage.Text = I18n.T("Config_Language");
            LangEs.Content = I18n.T("Config_Lang_ES");
            LangEn.Content = I18n.T("Config_Lang_EN");
            LblLanguageNote.Text = I18n.T("Config_LanguageNote");

            HdrAbout.Text = I18n.T("Config_About");

            BtnSave.Content = I18n.T("Config_Save");
            BtnClose.Content = I18n.T("Config_Close");
        }
        #endregion

        #region Bind inicial
        private void BindInitialValues()
        {
            TxtClientPhase.Text = I18n.T("Config_LCU_Phase_Unknown");

            // Hotkeys
            TxtHkOverlay.Text = _edit.HkOverlay;
            TxtHkInteraction.Text = _edit.HkInteraction;
            TxtHkCompute.Text = _edit.HkCompute;

            // Motor
            foreach (ComboBoxItem item in CmbEngine.Items)
                if (string.Equals(item.Tag?.ToString(), _edit.EngineActive, StringComparison.OrdinalIgnoreCase))
                    item.IsSelected = true;

            // Logs
            ChkLogsEnabled.IsChecked = _edit.LogsEnabled;
            TxtLogsPath.Text = _edit.LogsPath;

            // Idioma
            foreach (ComboBoxItem item in CmbLanguage.Items)
                if (string.Equals(item.Tag?.ToString(), _edit.Language, StringComparison.OrdinalIgnoreCase))
                    item.IsSelected = true;
        }
        #endregion

        #region Cabecera / botones
        private void Header_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.LeftButton == MouseButtonState.Pressed) DragMove();
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            Close(); // descarta cambios
        }

        private void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            // Actualizar desde UI a _edit
            _edit.HkOverlay = TxtHkOverlay.Text.Trim();
            _edit.HkInteraction = TxtHkInteraction.Text.Trim();
            _edit.HkCompute = TxtHkCompute.Text.Trim();

            _edit.LogsEnabled = ChkLogsEnabled.IsChecked == true;
            _edit.LogsPath = TxtLogsPath.Text.Trim();

            _edit.EngineActive = (CmbEngine.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "deterministic";
            _edit.Language = (CmbLanguage.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? _original.Ui.Language;

            // Validaciones
            if (!ValidateHotkeys(out var hkError))
            {
                MessageBox.Show(hkError, "OWA", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (_edit.LogsEnabled && !LogsFolderExists(_edit.LogsPath))
            {
                MessageBox.Show(I18n.T("Config_Logs_PathError"), "OWA", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            // Persistir a disco (set de App.Settings es privado → no reasignar aquí)
            var newSettings = _edit.ToUserSettings(_original);
            JsonConfigStore.Save(AppPaths.UserSettingsPath, newSettings);

            Close();
        }

        private void BtnBrowseLogs_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new SaveFileDialog
            {
                Title = I18n.T("Config_Logs_SelectFile"),
                Filter = "Log (*.log)|*.log|Todos (*.*)|*.*",
                FileName = Path.GetFileName(string.IsNullOrWhiteSpace(TxtLogsPath.Text) ? "OWA.log" : TxtLogsPath.Text),
                InitialDirectory = TryGetInitialDirForLogs()
            };

            if (dlg.ShowDialog(this) == true)
            {
                var dir = Path.GetDirectoryName(dlg.FileName);
                if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                    TxtLogsPath.Text = dlg.FileName;
                else
                    MessageBox.Show(I18n.T("Config_Logs_PathError"), "OWA", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
        #endregion

        #region Hotkeys: captura y validación
        private void BtnCaptureOverlay_Click(object sender, RoutedEventArgs e) => StartCapture(HotkeyField.ToggleOverlay);
        private void BtnCaptureInteraction_Click(object sender, RoutedEventArgs e) => StartCapture(HotkeyField.ToggleInteraction);
        private void BtnCaptureCompute_Click(object sender, RoutedEventArgs e) => StartCapture(HotkeyField.ComputeNow);

        private void StartCapture(HotkeyField field)
        {
            _captureTarget = field;
            var tb = GetHotkeyTextBox(field);
            tb.Focus();
            tb.Text = I18n.T("Config_Hk_PressCombo");
        }

        private void Hk_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (_captureTarget == HotkeyField.None) return;

            var mods = Keyboard.Modifiers;
            var key = e.Key == Key.System ? e.SystemKey : e.Key;

            if ((mods & (ModifierKeys.Control | ModifierKeys.Alt)) != (ModifierKeys.Control | ModifierKeys.Alt))
            {
                e.Handled = true; return; // Requerimos Ctrl+Alt
            }

            // Teclas que no aceptamos por conflictos comunes del SO
            if (key is Key.F4 or Key.Delete or Key.Tab or Key.Space)
            {
                MessageBox.Show(I18n.T("Config_Hk_NotAllowed"), "OWA", MessageBoxButton.OK, MessageBoxImage.Warning);
                e.Handled = true; return;
            }

            // Normalizar nombres
            if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LWin or Key.RWin)
            { e.Handled = true; return; }

            var combo = $"Ctrl+Alt+{key}";
            var tb = GetHotkeyTextBox(_captureTarget);
            tb.Text = combo;

            if (!ValidateHotkeys(out var hkError))
            {
                MessageBox.Show(hkError, "OWA", MessageBoxButton.OK, MessageBoxImage.Warning);
                tb.Text = GetOriginalHotkeyText(_captureTarget);
                _captureTarget = HotkeyField.None;
                e.Handled = true; return;
            }

            _captureTarget = HotkeyField.None;
            e.Handled = true;
        }

        private bool ValidateHotkeys(out string error)
        {
            var a = TxtHkOverlay.Text.Trim();
            var b = TxtHkInteraction.Text.Trim();
            var c = TxtHkCompute.Text.Trim();

            if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b) || string.IsNullOrEmpty(c))
            { error = I18n.T("Config_Hk_Empty"); return false; }

            if (new[] { a, b, c }.GroupBy(x => x, StringComparer.OrdinalIgnoreCase).Any(g => g.Count() > 1))
            { error = I18n.T("Config_Hk_Duplicated"); return false; }

            error = "";
            return true;
        }

        private TextBox GetHotkeyTextBox(HotkeyField field) => field switch
        {
            HotkeyField.ToggleOverlay => TxtHkOverlay,
            HotkeyField.ToggleInteraction => TxtHkInteraction,
            HotkeyField.ComputeNow => TxtHkCompute,
            _ => TxtHkOverlay
        };

        private string GetOriginalHotkeyText(HotkeyField field) => field switch
        {
            HotkeyField.ToggleOverlay => _original.Hotkeys.ToggleOverlay,
            HotkeyField.ToggleInteraction => _original.Hotkeys.ToggleInteraction,
            HotkeyField.ComputeNow => _original.Hotkeys.ComputeNow,
            _ => _original.Hotkeys.ToggleOverlay
        };
        #endregion

        #region LCU y About
        private void InitLcuPhaseMonitor()
        {
            if (!LcuProbe.TryReadLockfile(out var info, _original.Lol.InstallPath))
            {
                TxtClientPhase.Text = I18n.T("Config_LCU_NotAvailable");
                return;
            }

            _lcu = LcuClient.CreateFromLockfile(info!);
            if (_lcu == null)
            {
                TxtClientPhase.Text = I18n.T("Config_LCU_NotAvailable");
                return;
            }

            _monitor = new LcuPhaseMonitor(_lcu);
            _monitor.PhaseChanged += (_, phase) =>
            {
                var resKey = LcuPhaseMapper.ToUiLabel(phase); // devuelve CLAVE .resx
                var label = I18n.T(resKey);
                Dispatcher.Invoke(() => TxtClientPhase.Text = label);
            };
            _monitor.CriticalFailure += (_, __) =>
            {
                Dispatcher.Invoke(() => TxtClientPhase.Text = I18n.T("Config_LCU_NotAvailable"));
            };
            _monitor.Start();
        }

        private void LoadAboutInfo()
        {
            var dbDir = AppPaths.GetLocaleDbFolder(_original.Ui.Language);
            var dbPath = Path.Combine(dbDir, "OWA.db");
            TxtDbPath.Text = I18n.T("Config_About_DbPath", dbPath);

            var patch = DataVersionReader.TryGetPatchVersion(dbPath);
            TxtPatch.Text = I18n.T("Config_About_Patch", patch ?? I18n.T("Config_Unknown"));
        }
        #endregion

        #region Utils / Dispose
        private bool LogsFolderExists(string path)
        {
            try
            {
                var dir = Path.GetDirectoryName(path);
                return !string.IsNullOrWhiteSpace(dir) && Directory.Exists(dir);
            }
            catch { return false; }
        }

        private string TryGetInitialDirForLogs()
        {
            try
            {
                var current = TxtLogsPath.Text;
                var dir = Path.GetDirectoryName(current);
                if (!string.IsNullOrWhiteSpace(dir) && Directory.Exists(dir)) return dir;
                return Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            }
            catch { return Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments); }
        }

        public void Dispose()
        {
            _monitor?.Dispose();
            _lcu?.Dispose();
        }
        #endregion
    }

    internal enum HotkeyField { None, ToggleOverlay, ToggleInteraction, ComputeNow }

    internal sealed class EditableSettings
    {
        public string HkOverlay { get; set; } = "";
        public string HkInteraction { get; set; } = "";
        public string HkCompute { get; set; } = "";
        public bool LogsEnabled { get; set; }
        public string LogsPath { get; set; } = "";
        public string EngineActive { get; set; } = "deterministic";
        public string Language { get; set; } = "es_ES";

        public static EditableSettings From(UserSettings s) => new()
        {
            HkOverlay = s.Hotkeys.ToggleOverlay,
            HkInteraction = s.Hotkeys.ToggleInteraction,
            HkCompute = s.Hotkeys.ComputeNow,
            LogsEnabled = s.Logging.Enabled,
            LogsPath = s.Logging.Path,
            EngineActive = s.Engine.Active,
            Language = s.Ui.Language
        };

        public UserSettings ToUserSettings(UserSettings original) => new UserSettings
        {
            Hotkeys = new HotkeySettings
            {
                ToggleOverlay = HkOverlay,
                ToggleInteraction = HkInteraction,
                ComputeNow = HkCompute
            },
            Logging = new LoggingSettings
            {
                Enabled = LogsEnabled,
                Path = LogsPath,
                MaxFiles = original.Logging.MaxFiles,
                MaxSizeMB = original.Logging.MaxSizeMB
            },
            Ui = new UiSettings
            {
                Language = Language,
                OverlayClickThroughOnStart = original.Ui.OverlayClickThroughOnStart
            },
            Db = original.Db,
            Engine = new EngineSettings { Active = EngineActive },
            Lol = new LolSettings { InstallPath = original.Lol.InstallPath }
        };
    }
}
