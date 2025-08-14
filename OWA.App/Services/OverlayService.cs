// OWA.App/Services/OverlayService.cs
#nullable enable
using System;
using System.Threading;
using System.Threading.Tasks;
using OWA.Infrastructure.LCDA;

namespace OWA.App.Services
{
    /// <summary>
    /// Servicio de Overlay (estado textual + interacción). Incluye watcher LCDA para detectar fin de partida.
    /// </summary>
    public sealed class OverlayService : IDisposable
    {
        private readonly object _sync = new();
        private string _status = "Listo.";
        private bool _interactionEnabled = true;
        private string _interactionLabel = "Interacción habilitada";

        // Watcher LCDA
        private readonly LcdaClient _lcda = new();
        private CancellationTokenSource? _watcherCts;
        private Task? _watcherTask;

        // Polling "suave"
        private readonly TimeSpan _pollInterval = TimeSpan.FromSeconds(2); // ligero
        private const int MissThreshold = 5; // ~10s (5 * 2s)

        public bool IsVisible { get; private set; }

        /// <summary>Texto actual mostrado en el overlay.</summary>
        public string Status { get { lock (_sync) return _status; } }

        /// <summary>Estado ON/OFF de interacción (para click-through, etc.).</summary>
        public bool InteractionEnabled { get { lock (_sync) return _interactionEnabled; } }

        /// <summary>Etiqueta de interacción mostrada en el overlay.</summary>
        public string InteractionLabel { get { lock (_sync) return _interactionLabel; } }

        /// <summary>Cambia la etiqueta visible de interacción (usado por OverlayWindow).</summary>
        public void SetInteractionLabel(string label)
        {
            lock (_sync) { _interactionLabel = label; }
            // Si quieres que también se refleje en el texto principal:
            // SetStatus(label);
        }

        /// <summary>Señal de final de partida detectada por LCDA.</summary>
        public event EventHandler? EndOfGameDetected;

        /// <summary>Evento cuando cambia InteractionEnabled (true=habilitada, false=deshabilitada).</summary>
        public event EventHandler<bool>? InteractionChanged;

        public void ShowOverlay()
        {
            lock (_sync)
            {
                if (IsVisible) return;
                IsVisible = true;
                StartWatcher_NoLock();
            }
        }

        public void HideOverlay()
        {
            lock (_sync)
            {
                if (!IsVisible) return;
                IsVisible = false;
                StopWatcher_NoLock();
                _status = "Listo.";
            }
        }

        public void ToggleOverlay()
        {
            if (IsVisible) HideOverlay();
            else ShowOverlay();
        }

        public void ToggleInteraction()
        {
            bool value;
            lock (_sync)
            {
                _interactionEnabled = !_interactionEnabled;
                value = _interactionEnabled;
                _interactionLabel = value ? "Interacción habilitada" : "Interacción deshabilitada";
            }
            // Notificar acriptores (OverlayWindow, etc.)
            InteractionChanged?.Invoke(this, value);
            SetStatus(_interactionLabel);
        }

        public void SetStatus(string text)
        {
            lock (_sync) { _status = text; }
            // En un overlay real dispararíamos un refresco visual aquí.
        }

        private void StartWatcher_NoLock()
        {
            _watcherCts?.Cancel();
            _watcherTask = null;

            _watcherCts = new CancellationTokenSource();
            var ct = _watcherCts.Token;

            _watcherTask = Task.Run(async () =>
            {
                bool everAvailable = false;
                int consecutiveMisses = 0;

                while (!ct.IsCancellationRequested && IsVisible)
                {
                    try
                    {
                        var ok = await _lcda.IsAvailableAsync(ct).ConfigureAwait(false);
                        if (ok)
                        {
                            everAvailable = true;
                            consecutiveMisses = 0;
                        }
                        else if (everAvailable)
                        {
                            consecutiveMisses++;
                            if (consecutiveMisses >= MissThreshold)
                            {
                                EndOfGameDetected?.Invoke(this, EventArgs.Empty);
                                return;
                            }
                        }
                    }
                    catch
                    {
                        if (everAvailable)
                        {
                            consecutiveMisses++;
                            if (consecutiveMisses >= MissThreshold)
                            {
                                EndOfGameDetected?.Invoke(this, EventArgs.Empty);
                                return;
                            }
                        }
                    }

                    try { await Task.Delay(_pollInterval, ct).ConfigureAwait(false); }
                    catch { /* cancelación */ }
                }
            }, ct);
        }

        private void StopWatcher_NoLock()
        {
            try
            {
                _watcherCts?.Cancel();
                _watcherTask?.Wait(50);
            }
            catch { /* best-effort */ }
            finally
            {
                _watcherTask = null;
                _watcherCts?.Dispose();
                _watcherCts = null;
            }
        }

        public void Dispose()
        {
            StopWatcher_NoLock();
            _lcda.Dispose();
        }
    }
}
