// OWA.Infrastructure/LCU/LcuClient.cs
using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace OWA.Infrastructure.LCU
{
    public sealed class LcuClient : IDisposable
    {
        private readonly HttpClient _http;
        private readonly Uri _base;

        private LcuClient(HttpClient http, Uri @base) { _http = http; _base = @base; }

        public static LcuClient? CreateFromLockfile(LcuProbe.LockfileInfo info)
        {
            var handler = new HttpClientHandler
            {
                ServerCertificateCustomValidationCallback = (_, __, ___, ____) => true
            };
            var http = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(2) };

            var auth = Convert.ToBase64String(Encoding.UTF8.GetBytes($"riot:{info.Token}"));
            http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", auth);

            var proto = info.Protocol == "https" ? "https" : "http";
            var @base = new Uri($"{proto}://127.0.0.1:{info.Port}/");
            return new LcuClient(http, @base);
        }

        public async Task<string?> GetPhaseAsync(CancellationToken ct)
            => await GetStringAsync("lol-gameflow/v1/gameflow-phase", ct);

        private async Task<string?> GetStringAsync(string relative, CancellationToken ct)
        {
            var uri = new Uri(_base, relative);
            using var rsp = await _http.GetAsync(uri, ct);
            if (!rsp.IsSuccessStatusCode) return null;
            var json = await rsp.Content.ReadAsStringAsync(ct);
            try { return JsonSerializer.Deserialize<string>(json) ?? json.Trim('"'); } catch { return json.Trim('"'); }
        }

        public void Dispose() => _http.Dispose();
    }

    /// <summary>
    /// IMPORTANTE: ahora devuelve la CLAVE de recurso .resx, no el literal.
    /// La UI debe resolver la clave con I18n.T.
    /// </summary>
    public static class LcuPhaseMapper
    {
        public static string ToUiLabel(string? lcuPhase) => lcuPhase switch
        {
            null or "" or "None" => "Config_LCU_Phase_None",
            "Lobby" => "Config_LCU_Phase_Lobby",
            "Matchmaking" or "Searching" => "Config_LCU_Phase_Searching",
            "ChampSelect" => "Config_LCU_Phase_ChampSelect",
            "ReadyCheck" => "Config_LCU_Phase_ReadyCheck",
            "Loading" or "LoadingScreen" => "Config_LCU_Phase_Loading",
            "InProgress" => "Config_LCU_Phase_InProgress",
            "EndOfGame" => "Config_LCU_Phase_EndOfGame",
            _ => "Config_LCU_Phase_Unknown"
        };
    }
}
