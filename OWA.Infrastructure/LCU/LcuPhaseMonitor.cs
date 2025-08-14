// OWA.Infrastructure/LCU/LcuPhaseMonitor.cs
using System;
using System.Threading;
using System.Threading.Tasks;

namespace OWA.Infrastructure.LCU
{
    public sealed class LcuPhaseMonitor : IDisposable
    {
        private readonly LcuClient _client;
        private CancellationTokenSource? _cts;

        public event EventHandler<string>? PhaseChanged;
        public event EventHandler? CriticalFailure;

        public LcuPhaseMonitor(LcuClient client) => _client = client;

        public void Start()
        {
            Stop();
            _cts = new CancellationTokenSource();
            _ = LoopAsync(_cts.Token);
        }

        public void Stop()
        {
            _cts?.Cancel();
            _cts?.Dispose();
            _cts = null;
        }

        private async Task LoopAsync(CancellationToken ct)
        {
            var last = string.Empty;
            var failures = 0;

            while (!ct.IsCancellationRequested)
            {
                try
                {
                    var phase = await _client.GetPhaseAsync(ct) ?? string.Empty;
                    failures = 0;
                    if (!string.Equals(phase, last, StringComparison.Ordinal))
                    {
                        last = phase;
                        PhaseChanged?.Invoke(this, phase);
                    }
                }
                catch
                {
                    failures++;
                    if (failures >= 3)
                    {
                        CriticalFailure?.Invoke(this, EventArgs.Empty);
                        return;
                    }
                }
                try { await Task.Delay(1200, ct); } catch { }
            }
        }

        public void Dispose() => Stop();
    }
}
