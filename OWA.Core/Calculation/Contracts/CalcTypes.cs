// OWA.Core/Calculation/Contracts/CalcTypes.cs
#nullable enable
using System.Collections.Generic;

namespace OWA.Core.Calculation.Contracts
{
    public sealed class CalcInput
    {
        public required string PlayerChampionSlug { get; init; }
        public required IReadOnlyList<string> EnemyChampionSlugs { get; init; }
        public required IReadOnlyDictionary<string, ChampionCatalogEntry> ChampionCatalogBySlug { get; init; }
        public required IReadOnlyList<ItemCatalogEntry> Items { get; init; }
    }

    public sealed class ChampionCatalogEntry
    {
        public required int RiotKey { get; init; }
        public required string Slug { get; init; }
        public required double DamagePhysPct { get; init; }
        public required double DamageMagicPct { get; init; }
        public required double DamageTruePct { get; init; }
        public required string RangeType { get; init; }
    }

    public sealed class ItemCatalogEntry
    {
        public required int RiotId { get; init; }
        public required string Slug { get; init; }
        public required string Name { get; init; }
        public required bool Purchasable { get; init; }
        public required bool Removed { get; init; }
        public required int Tier { get; init; }
        public required string Category { get; init; }
        public required string IconPath { get; init; }
        public required int GoldTotal { get; init; }
        public required int GoldSell { get; init; }
        public required ItemStats Stats { get; init; }
    }

    public sealed class ItemStats
    {
        public double Ad { get; init; }
        public double Ap { get; init; }
        public double AbilityHaste { get; init; }
        public double Armor { get; init; }
        public double Mr { get; init; }
        public double Hp { get; init; }
        public double Mana { get; init; }
        public double AttackSpeedPct { get; init; }
        public double CritChancePct { get; init; }
        public double Lethality { get; init; }
        public double ArmorPenPct { get; init; }
        public double MagicPenFlat { get; init; }
        public double MagicPenPct { get; init; }
        public double LifeStealPct { get; init; }
        public double OmnivampPct { get; init; }
        public double HealShieldPowerPct { get; init; }
        public double MoveSpeedFlat { get; init; }
        public double MoveSpeedPct { get; init; }
        public double TenacityPct { get; init; }
    }

    public sealed class CalcOutput
    {
        // NOTA: setters normales + valores por defecto para evitar CS9035/CS8852
        public List<EnemyResult> Enemies { get; set; } = new();
        public List<ItemSuggestion> MaxDMG { get; set; } = new();
        public List<ItemSuggestion> MaxSURV { get; set; } = new();
        public List<ItemSuggestion> MaxUTIL { get; set; } = new();
    }

    public sealed class EnemyResult
    {
        public required string EnemySlug { get; init; }
        public required double ThreatScore /*0..100*/ { get; init; }
    }

    public sealed class ItemSuggestion
    {
        public required int RiotId { get; init; }
        public required string Name { get; init; }
        public required double Score { get; init; }
        public required string Reason { get; init; }
    }
}
