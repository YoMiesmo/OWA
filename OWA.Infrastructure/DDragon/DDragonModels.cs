// OWA.Infrastructure/DDragon/DDragonModels.cs
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace OWA.Infrastructure.DDragon
{
    public sealed class DdChampionFile
    {
        [JsonPropertyName("data")] public Dictionary<string, DdChampion> Data { get; init; } = new();
    }

    public sealed class DdChampion
    {
        [JsonPropertyName("id")] public string Id { get; init; } = "";
        [JsonPropertyName("key")] public string Key { get; init; } = "";
        [JsonPropertyName("name")] public string Name { get; init; } = "";
        [JsonPropertyName("partype")] public string Partype { get; init; } = "None";
        [JsonPropertyName("tags")] public List<string> Tags { get; init; } = new();
        [JsonPropertyName("stats")] public DdStats Stats { get; init; } = new();
    }

    public sealed class DdStats
    {
        [JsonPropertyName("hp")] public double Hp { get; init; }
        [JsonPropertyName("hpperlevel")] public double HpPerLevel { get; init; }
        [JsonPropertyName("mp")] public double Mp { get; init; }
        [JsonPropertyName("mpperlevel")] public double MpPerLevel { get; init; }
        [JsonPropertyName("attackdamage")] public double Ad { get; init; }
        [JsonPropertyName("attackdamageperlevel")] public double AdPerLevel { get; init; }
        [JsonPropertyName("attackspeed")] public double As { get; init; }
        [JsonPropertyName("attackspeedperlevel")] public double AsPerLevel { get; init; }
        [JsonPropertyName("armor")] public double Armor { get; init; }
        [JsonPropertyName("armorperlevel")] public double ArmorPerLevel { get; init; }
        [JsonPropertyName("spellblock")] public double Mr { get; init; }
        [JsonPropertyName("spellblockperlevel")] public double MrPerLevel { get; init; }
        [JsonPropertyName("movespeed")] public double MoveSpeed { get; init; }
        [JsonPropertyName("crit")] public double Crit { get; init; }
        [JsonPropertyName("attackrange")] public double AttackRange { get; init; }
    }
}
