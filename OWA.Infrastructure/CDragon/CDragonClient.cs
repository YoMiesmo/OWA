// OWA.Infrastructure/CDragon/CDragonClient.cs
using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace OWA.Infrastructure.CDragon
{
    public sealed class CDragonClient : IDisposable
    {
        private readonly HttpClient _http;
        private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNameCaseInsensitive = true };

        public CDragonClient(HttpClient? http = null)
            => _http = http ?? new HttpClient { Timeout = TimeSpan.FromSeconds(8) };

        // Champions
        public async Task<CdChampion?> GetChampionAsync(int riotKey, CancellationToken ct)
        {
            var url = $"https://raw.communitydragon.org/latest/plugins/rcp-be-lol-game-data/global/default/v1/champions/{riotKey}.json";
            using var rsp = await _http.GetAsync(url, ct);
            if (!rsp.IsSuccessStatusCode) return null;
            var json = await rsp.Content.ReadAsStringAsync(ct);
            return JsonSerializer.Deserialize<CdChampion>(json, JsonOpts);
        }

        public static (double phys, double magic, double trueDmg) ComputeDamageProfile(CdChampion data)
        {
            double wP = 0.5, wQ = 1.0, wW = 1.0, wE = 1.0, wR = 1.5;
            double sPhys = 0, sMagic = 0, sTrue = 0;

            if (!string.IsNullOrWhiteSpace(data.Passive?.Description))
            {
                var (p, m, t) = ScoreOfText(data.Passive.Description, wP);
                sPhys += p; sMagic += m; sTrue += t;
            }

            if (data.Spells != null)
            {
                foreach (var sp in data.Spells)
                {
                    double w = sp.SpellKey?.ToUpperInvariant() switch { "Q" => wQ, "W" => wW, "E" => wE, "R" => wR, _ => 1.0 };
                    var (p, m, t) = ScoreOfText(sp.Description ?? string.Empty, w);
                    sPhys += p; sMagic += m; sTrue += t;
                }
            }

            double sum = sPhys + sMagic + sTrue;
            if (sum <= 0) return (0.34, 0.33, 0.33);
            return (sPhys / sum, sMagic / sum, sTrue / sum);
        }

        private static (double p, double m, double t) ScoreOfText(string text, double weight)
        {
            bool hasP = Regex.IsMatch(text, "<physicalDamage>", RegexOptions.IgnoreCase);
            bool hasM = Regex.IsMatch(text, "<magicDamage>", RegexOptions.IgnoreCase);
            bool hasT = Regex.IsMatch(text, "<trueDamage>", RegexOptions.IgnoreCase);

            int types = (hasP ? 1 : 0) + (hasM ? 1 : 0) + (hasT ? 1 : 0);
            if (types == 0) return (0, 0, 0);

            double share = weight / types;
            return (hasP ? share : 0, hasM ? share : 0, hasT ? share : 0);
        }

        // Items
        public async Task<List<CdItem>> GetItemsAsync(CancellationToken ct)
        {
            var url = "https://raw.communitydragon.org/latest/plugins/rcp-be-lol-game-data/global/default/v1/items.json";
            using var rsp = await _http.GetAsync(url, ct);
            rsp.EnsureSuccessStatusCode();
            var json = await rsp.Content.ReadAsStringAsync(ct);
            return JsonSerializer.Deserialize<List<CdItem>>(json, JsonOpts) ?? new();
        }

        public void Dispose() => _http.Dispose();
    }

    // Models
    public sealed class CdChampion
    {
        public int Id { get; init; }
        public string? Name { get; init; }
        public double AttackRange { get; init; }
        public CdPassive? Passive { get; init; }
        public CdSpell[]? Spells { get; init; }
    }

    public sealed class CdPassive
    {
        public string? Name { get; init; }
        public string? Description { get; init; }
    }

    public sealed class CdSpell
    {
        public string? SpellKey { get; init; }
        public string? Name { get; init; }
        public string? Description { get; init; }
    }

    public sealed class CdItem
    {
        public int Id { get; init; }
        public string Name { get; init; } = "";
        public string IconPath { get; init; } = "";
        public string[]? ShopTags { get; init; }
        public CdItemStats? Stats { get; init; }
    }

    public sealed class CdItemStats
    {
        public double? Ad { get; init; }
        public double? Ap { get; init; }
        public double? AbilityHaste { get; init; }
        public double? Armor { get; init; }
        public double? Mr { get; init; }
        public double? Hp { get; init; }
        public double? Mana { get; init; }
        public double? AttackSpeed { get; init; }
        public double? CritChance { get; init; }
        public double? Lethality { get; init; }
        public double? ArmorPenetrationPercent { get; init; }
        public double? MagicPenetration { get; init; }
        public double? MagicPenetrationPercent { get; init; }
        public double? LifeSteal { get; init; }
        public double? Omnivamp { get; init; }
        public double? HealAndShieldPower { get; init; }
        public double? MoveSpeed { get; init; }
        public double? MoveSpeedPercent { get; init; }
        public double? Tenacity { get; init; }
    }
}
