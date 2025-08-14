// OWA.Infrastructure/DDragon/DDragonClient.cs
using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace OWA.Infrastructure.DDragon
{
    public sealed class DDragonClient : IDisposable
    {
        private readonly HttpClient _http;
        public DDragonClient(HttpClient? http = null)
            => _http = http ?? new HttpClient { Timeout = TimeSpan.FromSeconds(8) };

        public async Task<List<string>> GetVersionsAsync(CancellationToken ct)
        {
            using var rsp = await _http.GetAsync("https://ddragon.leagueoflegends.com/api/versions.json", ct);
            rsp.EnsureSuccessStatusCode();
            var json = await rsp.Content.ReadAsStringAsync(ct);
            return JsonSerializer.Deserialize<List<string>>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new();
        }

        public async Task<string?> GetLatestVersionAsync(CancellationToken ct)
        {
            var arr = await GetVersionsAsync(ct);
            if (arr.Count == 0) return null;
            var parts = arr[0].Split('.');
            return parts.Length >= 2 ? $"{parts[0]}.{parts[1]}" : arr[0];
        }

        public async Task<DdChampionFile> GetChampionsAsync(string patch, string locale, CancellationToken ct)
        {
            var varr = await GetVersionsAsync(ct);
            string full = varr.Find(v => v.StartsWith(patch + ".", StringComparison.OrdinalIgnoreCase)) ?? varr[0];

            var url = $"https://ddragon.leagueoflegends.com/cdn/{full}/data/{locale}/champion.json";
            using var rsp = await _http.GetAsync(url, ct);
            rsp.EnsureSuccessStatusCode();
            var json = await rsp.Content.ReadAsStringAsync(ct);
            return JsonSerializer.Deserialize<DdChampionFile>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new DdChampionFile();
        }

        public async Task<DdItemFile> GetItemsAsync(string patch, string locale, CancellationToken ct)
        {
            var varr = await GetVersionsAsync(ct);
            string full = varr.Find(v => v.StartsWith(patch + ".", StringComparison.OrdinalIgnoreCase)) ?? varr[0];

            var url = $"https://ddragon.leagueoflegends.com/cdn/{full}/data/{locale}/item.json";
            using var rsp = await _http.GetAsync(url, ct);
            rsp.EnsureSuccessStatusCode();
            var json = await rsp.Content.ReadAsStringAsync(ct);
            return JsonSerializer.Deserialize<DdItemFile>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new DdItemFile();
        }

        public void Dispose() => _http.Dispose();
    }
}
