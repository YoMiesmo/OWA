// OWA.Infrastructure/Catalog/ChampionCatalogService.cs
#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Data.Sqlite;
using OWA.Core.Calculation.Contracts;

namespace OWA.Infrastructure.Catalog
{
    /// <summary>
    /// Carga catálogo mínimo de campeones desde SQLite en un diccionario por slug.
    /// </summary>
    public static class ChampionCatalogService
    {
        public static IReadOnlyDictionary<string, ChampionCatalogEntry> LoadChampionCatalog(string dbPath)
        {
            var dict = new Dictionary<string, ChampionCatalogEntry>(StringComparer.OrdinalIgnoreCase);

            using var con = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = dbPath }.ToString());
            con.Open();

            using var cmd = con.CreateCommand();
            cmd.CommandText = @"SELECT riot_key, slug, damage_phys_pct, damage_magic_pct, damage_true_pct, range_type
                                FROM champion;";
            using var rd = cmd.ExecuteReader();
            while (rd.Read())
            {
                var entry = new ChampionCatalogEntry
                {
                    RiotKey = rd.GetInt32(0),
                    Slug = rd.GetString(1),
                    DamagePhysPct = rd.GetDouble(2),
                    DamageMagicPct = rd.GetDouble(3),
                    DamageTruePct = rd.GetDouble(4),
                    RangeType = rd.GetString(5)
                };
                dict[entry.Slug] = entry;
            }
            return dict;
        }
    }
}
