// OWA.Infrastructure/DDragon/DDragonItemsModels.cs
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace OWA.Infrastructure.DDragon
{
    public sealed class DdItemFile
    {
        [JsonPropertyName("data")] public Dictionary<string, DdItem> Data { get; init; } = new();
    }

    public sealed class DdItem
    {
        [JsonPropertyName("name")] public string Name { get; init; } = "";
        [JsonPropertyName("gold")] public DdGold Gold { get; init; } = new();
        [JsonPropertyName("tags")] public List<string> Tags { get; init; } = new();
        [JsonPropertyName("from")] public List<string>? From { get; init; }
        [JsonPropertyName("into")] public List<string>? Into { get; init; }
    }

    public sealed class DdGold
    {
        [JsonPropertyName("total")] public int Total { get; init; }
        [JsonPropertyName("sell")] public int Sell { get; init; }
        [JsonPropertyName("purchasable")] public bool Purchasable { get; init; }
    }
}
