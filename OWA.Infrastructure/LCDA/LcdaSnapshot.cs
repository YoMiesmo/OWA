// OWA.Infrastructure/LCDA/LcdaSnapshot.cs
#nullable enable
using System.Collections.Generic;
using System.Linq;

namespace OWA.Infrastructure.LCDA
{
    /// <summary>
    /// Snapshot simplificado de LCDA para consumo por el orquestador/motor.
    /// </summary>
    public sealed class GameSnapshot
    {
        public required PlayerSnapshot ActivePlayer { get; init; }
        public required List<PlayerSnapshot> AllPlayers { get; init; }
        public string PlayerTeam => ActivePlayer.Team;
        public string PlayerChampionSlug => ActivePlayer.ChampionName;
    }

    public sealed class PlayerSnapshot
    {
        public required string ChampionName { get; init; }
        public required string SummonerName { get; init; }
        public required string Team { get; init; }
        public int Level { get; init; }
        public double CurrentGold { get; init; }  // sólo se llena fiable para ActivePlayer
        public List<int> ItemIds { get; init; } = new();
    }

    public static class LcdaSnapshotFactory
    {
        public static GameSnapshot FromAllGameData(LcdaAllGameData data)
        {
            var all = new List<PlayerSnapshot>(capacity: data.AllPlayers.Count);
            foreach (var p in data.AllPlayers)
            {
                all.Add(new PlayerSnapshot
                {
                    ChampionName = p.ChampionName,
                    SummonerName = p.SummonerName,
                    Team = p.Team,
                    Level = p.Level,
                    CurrentGold = 0, // LCDA sólo da gold fiable para ActivePlayer
                    ItemIds = p.Items.Select(i => i.ItemID).ToList()
                });
            }

            // ActivePlayer (gold/level/champion fiables)
            var active = new PlayerSnapshot
            {
                ChampionName = data.ActivePlayer.ChampionName,
                SummonerName = data.ActivePlayer.SummonerName,
                Team = InferTeam(data), // mejor esfuerzo: emparejar por champion/summoner
                Level = data.ActivePlayer.Level,
                CurrentGold = data.ActivePlayer.CurrentGold,
                ItemIds = FindPlayerItems(data)
            };

            return new GameSnapshot { ActivePlayer = active, AllPlayers = all };
        }

        private static string InferTeam(LcdaAllGameData data)
        {
            // Busca por SummonerName; si no, por ChampionName; fallback "ORDER".
            var ap = data.ActivePlayer;
            var byName = data.AllPlayers.FirstOrDefault(p => p.SummonerName == ap.SummonerName);
            if (byName is not null) return byName.Team;
            var byChamp = data.AllPlayers.FirstOrDefault(p => p.ChampionName == ap.ChampionName);
            return byChamp?.Team ?? "ORDER";
        }

        private static List<int> FindPlayerItems(LcdaAllGameData data)
        {
            var ap = data.ActivePlayer;
            var byName = data.AllPlayers.FirstOrDefault(p => p.SummonerName == ap.SummonerName);
            if (byName is not null) return byName.Items.Select(i => i.ItemID).ToList();
            var byChamp = data.AllPlayers.FirstOrDefault(p => p.ChampionName == ap.ChampionName);
            return byChamp?.Items.Select(i => i.ItemID).ToList() ?? new List<int>();
        }
    }
}
