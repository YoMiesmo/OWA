// OWA.App/Views/OverlayWindow.xaml.cs
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using OWA.Infrastructure.LCDA;

namespace OWA.App.Views
{
    public partial class OverlayWindow : Window
    {
        private CancellationTokenSource? _cts;
        private readonly LcdaClient _lcda = new();

        public OverlayWindow()
        {
            InitializeComponent();
            Loaded += OnLoaded;
            Unloaded += OnUnloaded;
            MouseLeftButtonDown += (_, __) => { if (App.Overlay.InteractionEnabled) DragMove(); };
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            DataContext = App.Overlay;
            _cts = new CancellationTokenSource();
            _ = MonitorLcdaAsync(_cts.Token);
            ApplyInteraction(App.Overlay.InteractionEnabled);
            App.Overlay.InteractionChanged += (_, enabled) => ApplyInteraction(enabled);
        }

        private void OnUnloaded(object sender, RoutedEventArgs e)
        {
            _cts?.Cancel();
            _cts?.Dispose();
        }

        private void ApplyInteraction(bool enabled)
        {
            RootGrid.IsHitTestVisible = enabled;
            App.Overlay.SetInteractionLabel(App.Overlay.InteractionEnabled ? "Interacción habilitada" : "Interacción deshabilitada");

        }

        private async Task MonitorLcdaAsync(CancellationToken ct)
        {
            int fails = 0;
            while (!ct.IsCancellationRequested)
            {
                bool ok = await _lcda.IsAvailableAsync(ct);
                if (ok) fails = 0; else fails++;
                if (fails >= 5)
                {
                    Dispatcher.Invoke(() =>
                    {
                        Close();
                        var cfg = new ConfigWindow();
                        cfg.Show();
                    });
                    return;
                }
                try { await Task.Delay(1500, ct); } catch { }
            }
        }
    }
}
