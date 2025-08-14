// OWA.Infrastructure/LCDA/LcdaClient.cs
#nullable enable
using System;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace OWA.Infrastructure.LCDA
{
    /// <summary>
    /// Cliente del Live Client Data API (LCDA) local (https://127.0.0.1:2999/liveclientdata/).
    /// Tolera certificado autofirmado. No requiere credenciales.
    /// </summary>
    public sealed class LcdaClient : IDisposable
    {
        private readonly HttpClient _http;
        private static readonly JsonSerializerOptions _json = new() { PropertyNameCaseInsensitive = true };

        public LcdaClient()
        {
            var handler = new HttpClientHandler
            {
                ServerCertificateCustomValidationCallback = static (_, __, ___, ____) => true
            };
            _http = new HttpClient(handler)
            {
                BaseAddress = new Uri("https://127.0.0.1:2999/liveclientdata/"),
                Timeout = TimeSpan.FromMilliseconds(1200)
            };
        }

        /// <summary>
        /// Devuelve true si LCDA responde y el endpoint allgamedata se puede leer.
        /// </summary>
        public async Task<bool> IsAvailableAsync(CancellationToken ct)
        {
            try
            {
                using var resp = await _http.GetAsync("allgamedata", ct).ConfigureAwait(false);
                if (!resp.IsSuccessStatusCode) return false;
                // leer mínimo para confirmar JSON
                using var s = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
                var _ = await JsonSerializer.DeserializeAsync<LcdaAllGameData>(s, _json, ct).ConfigureAwait(false);
                return _ is not null;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Obtiene el snapshot crudo de LCDA (/allgamedata). Devuelve null si falla.
        /// </summary>
        public async Task<LcdaAllGameData?> GetAllGameDataAsync(CancellationToken ct)
        {
            try
            {
                using var resp = await _http.GetAsync("allgamedata", ct).ConfigureAwait(false);
                if (!resp.IsSuccessStatusCode) return null;
                using var s = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
                var data = await JsonSerializer.DeserializeAsync<LcdaAllGameData>(s, _json, ct).ConfigureAwait(false);
                return data;
            }
            catch
            {
                return null;
            }
        }

        public void Dispose() => _http.Dispose();
    }
}
