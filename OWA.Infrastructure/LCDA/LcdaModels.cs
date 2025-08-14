// OWA.Infrastructure/LCDA/LcdaModels.cs
#nullable enable
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace OWA.Infrastructure.LCDA
{
    /// <summary>
    /// Modelo del endpoint /liveclientdata/allgamedata (subset necesario).
    /// </summary>
    public sealed class LcdaAllGameData
    {
        [JsonPropertyName("activePlayer")] public LcdaActivePlayer ActivePlayer { get; init; } = new();
        [JsonPropertyName("allPlayers")] public List<LcdaPlayer> AllPlayers { get; init; } = new();
        [JsonPropertyName("events")] public LcdaEvents? Events { get; init; }
        [JsonPropertyName("gameData")] public LcdaGameData? GameData { get; init; }
    }

    public sealed class LcdaActivePlayer
    {
        [JsonPropertyName("championName")] public string ChampionName { get; init; } = "";
        [JsonPropertyName("level")] public int Level { get; init; }
        [JsonPropertyName("currentGold")] public double CurrentGold { get; init; }
        [JsonPropertyName("summonerName")] public string SummonerName { get; init; } = "";
        [JsonPropertyName("abilities")] public LcdaAbilities? Abilities { get; init; }
        [JsonPropertyName("championStats")] public LcdaChampionStats? ChampionStats { get; init; }
    }

    public sealed class LcdaPlayer
    {
        [JsonPropertyName("championName")] public string ChampionName { get; init; } = "";
        [JsonPropertyName("summonerName")] public string SummonerName { get; init; } = "";
        [JsonPropertyName("team")] public string Team { get; init; } = "";
        [JsonPropertyName("level")] public int Level { get; init; }
        [JsonPropertyName("items")] public List<LcdaItem> Items { get; init; } = new();
        [JsonPropertyName("scores")] public LcdaScores? Scores { get; init; }
    }

    public sealed class LcdaItem
    {
        [JsonPropertyName("itemID")] public int ItemID { get; init; }
        [JsonPropertyName("count")] public int Count { get; init; }
        [JsonPropertyName("displayName")] public string DisplayName { get; init; } = "";
        [JsonPropertyName("price")] public int Price { get; init; }
        [JsonPropertyName("slot")] public int Slot { get; init; }
    }

    public sealed class LcdaScores
    {
        [JsonPropertyName("creepScore")] public double CreepScore { get; init; }
        [JsonPropertyName("kills")] public int Kills { get; init; }
        [JsonPropertyName("deaths")] public int Deaths { get; init; }
        [JsonPropertyName("assists")] public int Assists { get; init; }
    }

    public sealed class LcdaChampionStats
    {
        [JsonPropertyName("attackDamage")] public double Ad { get; init; }
        [JsonPropertyName("abilityPower")] public double Ap { get; init; }
        [JsonPropertyName("armor")] public double Armor { get; init; }
        [JsonPropertyName("magicResist")] public double Mr { get; init; }
        [JsonPropertyName("currentHealth")] public double Hp { get; init; }
        [JsonPropertyName("maxHealth")] public double MaxHp { get; init; }
        [JsonPropertyName("attackSpeed")] public double AttackSpeed { get; init; }
        [JsonPropertyName("abilityHaste")] public double AbilityHaste { get; init; }
        [JsonPropertyName("moveSpeed")] public double MoveSpeed { get; init; }
        [JsonPropertyName("critChance")] public double CritChance { get; init; }
        [JsonPropertyName("lifeSteal")] public double LifeSteal { get; init; }
        [JsonPropertyName("omnivamp")] public double Omnivamp { get; init; }
        [JsonPropertyName("tenacity")] public double Tenacity { get; init; }
    }

    public sealed class LcdaAbilities
    {
        [JsonPropertyName("Q")] public LcdaAbility? Q { get; init; }
        [JsonPropertyName("W")] public LcdaAbility? W { get; init; }
        [JsonPropertyName("E")] public LcdaAbility? E { get; init; }
        [JsonPropertyName("R")] public LcdaAbility? R { get; init; }
    }

    public sealed class LcdaAbility
    {
        [JsonPropertyName("abilityLevel")] public int AbilityLevel { get; init; }
        [JsonPropertyName("displayName")] public string DisplayName { get; init; } = "";
        [JsonPropertyName("id")] public string Id { get; init; } = "";
    }

    public sealed class LcdaEvents
    {
        [JsonPropertyName("Events")] public List<LcdaEvent> Items { get; init; } = new();
    }

    public sealed class LcdaEvent
    {
        [JsonPropertyName("EventID")] public int EventId { get; init; }
        [JsonPropertyName("EventName")] public string EventName { get; init; } = "";
        [JsonPropertyName("EventTime")] public double EventTime { get; init; }
    }

    public sealed class LcdaGameData
    {
        [JsonPropertyName("gameTime")] public double GameTime { get; init; }
        [JsonPropertyName("gameMode")] public string GameMode { get; init; } = "";
        [JsonPropertyName("mapName")] public string MapName { get; init; } = "";
    }
}
