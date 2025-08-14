// OWA.App/Orchestrator/CalculationOrchestrator.cs
#nullable enable
using System;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using OWA.App.Services;
using OWA.Core.Calculation.Contracts;
using OWA.Core.Calculation.Engines.Deterministic;
using OWA.Infrastructure.Catalog;
using OWA.Infrastructure.LCDA;
using OWA.Infrastructure.Paths;

namespace OWA.App.Orchestrator
{
    /// <summary>
    /// Orquestador de cálculo (ABI=1) con bloqueo de solicitudes (debounce) y cola coalescente.
    /// - Bloqueo: ignora activaciones si han pasado < 300 ms desde la última ejecución aceptada cuando está en reposo.
    /// - Cola: si hay una ejecución en curso, marca "pendiente" y al terminar lanza UNA ejecución adicional (si procede).
    /// </summary>
    public sealed class CalculationOrchestrator(OverlayService overlay) : IDisposable
    {
        private readonly OverlayService _overlay = overlay;
        private readonly LcdaClient _lcda = new();
        private readonly SemaphoreSlim _lock = new(1, 1);

        private readonly TimeSpan _throttle = TimeSpan.FromMilliseconds(300);
        private DateTime _lastAcceptedUtc = DateTime.MinValue;
        private volatile bool _pending;

        /// <summary>
        /// Punto de entrada desde F12. Seguro para spam: bloquea por 300 ms y cola una sola ejecución.
        /// </summary>
        public async Task ComputeNowAsync()
        {
            if (!_overlay.IsVisible) return;

            // Si estamos en reposo (lock libre), aplicar bloqueo de 300 ms para no lanzar back-to-back.
            if (_lock.CurrentCount == 1 && (DateTime.UtcNow - _lastAcceptedUtc) < _throttle)
                return;

            // Si hay una ejecución en curso, marcar pendiente y salir (coalesce).
            if (!await _lock.WaitAsync(0))
            {
                _pending = true;
                return;
            }

            try
            {
                // Aceptamos esta ejecución (marca timestamp).
                _lastAcceptedUtc = DateTime.UtcNow;

                // Gating por LCDA
                if (!await _lcda.IsAvailableAsync(default))
                {
                    _overlay.SetStatus("Esperando datos de partida (LCDA)…");
                    return;
                }

                _overlay.SetStatus("Calculando…");

                var data = await _lcda.GetAllGameDataAsync(default);
                if (data is null)
                {
                    _overlay.SetStatus("No se pudo leer datos de la partida.");
                    return;
                }

                var playerSlug = data.ActivePlayer.ChampionName;
                var playerRecord = data.AllPlayers.Find(p => string.Equals(p.ChampionName, playerSlug, StringComparison.OrdinalIgnoreCase));
                var playerTeam = playerRecord?.Team ?? "ORDER";

                var enemies = data.AllPlayers
                    .Where(p => !string.Equals(p.Team, playerTeam, StringComparison.OrdinalIgnoreCase))
                    .Select(p => p.ChampionName)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();

                var dbDir = AppPaths.GetLocaleDbFolder(App.Settings.Ui.Language);
                var dbPath = System.IO.Path.Combine(dbDir, "OWA.db");

                var champBySlug = ChampionCatalogService.LoadChampionCatalog(dbPath);
                var itemCatalog = ItemCatalogService.LoadItemCatalog(dbPath, App.Settings.Ui.Language);

                var input = new CalcInput
                {
                    PlayerChampionSlug = playerSlug,
                    EnemyChampionSlugs = enemies,
                    ChampionCatalogBySlug = champBySlug,
                    Items = itemCatalog
                };

                var engine = new DeterministicEngine(); // ABI=1
                var result = engine.Compute(input);

                var sb = new StringBuilder();
                sb.AppendLine("Amenazas (↑):");
                foreach (var r in result.Enemies.Take(5))
                    sb.AppendLine($"• {r.EnemySlug}: {r.ThreatScore:0.0}");

                sb.AppendLine();
                sb.AppendLine("Top5 DMG:");
                foreach (var it in result.MaxDMG) sb.AppendLine($"• {it.Name}  (+{it.Score:0.0})");

                sb.AppendLine();
                sb.AppendLine("Top5 SURV:");
                foreach (var it in result.MaxSURV) sb.AppendLine($"• {it.Name}  (+{it.Score:0.0})");

                sb.AppendLine();
                sb.AppendLine("Top5 UTIL:");
                foreach (var it in result.MaxUTIL) sb.AppendLine($"• {it.Name}  (+{it.Score:0.0})");

                _overlay.SetStatus(sb.ToString().TrimEnd());
            }
            catch
            {
                _overlay.SetStatus("Error inesperado durante el cálculo.");
            }
            finally
            {
                _lock.Release();
            }

            // Si durante la ejecución se marcó pendiente, lanzar UNA pasada adicional respetando el throttle.
            if (_pending)
            {
                _pending = false;

                var since = DateTime.UtcNow - _lastAcceptedUtc;
                if (since < _throttle)
                    await Task.Delay(_throttle - since);

                // Reintento: si otro hilo ocupó el lock, se marcará pendiente de nuevo y saldrá.
                await ComputeNowAsync();
            }
        }

        public void Dispose()
        {
            _lcda.Dispose();
            _lock.Dispose();
        }
    }
}
