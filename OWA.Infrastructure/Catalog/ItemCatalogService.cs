// OWA.Infrastructure/Catalog/ItemCatalogService.cs
using System;
using System.Collections.Generic;
using Microsoft.Data.Sqlite;
using OWA.Core.Calculation.Contracts;

namespace OWA.Infrastructure.Catalog
{
    public static class ItemCatalogService
    {
        public static IReadOnlyList<ItemCatalogEntry> LoadItemCatalog(string dbPath, string locale)
        {
            var list = new List<ItemCatalogEntry>(512);
            using var con = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = dbPath }.ToString());
            con.Open();

            using var cmd = con.CreateCommand();
            cmd.CommandText = @"
SELECT i.riot_id, i.slug, i.purchasable, i.removed, i.tier, i.category, i.icon_path,
       i.gold_total, i.gold_sell,
       s.ad, s.ap, s.ability_haste, s.armor, s.mr, s.hp, s.mana, s.attack_speed_pct, s.crit_chance_pct,
       s.lethality, s.armor_pen_pct, s.magic_pen_flat, s.magic_pen_pct,
       s.life_steal_pct, s.omnivamp_pct, s.heal_shield_power_pct, s.move_speed_flat, s.move_speed_pct, s.tenacity_pct,
       COALESCE(n.name, i.slug) as name
FROM item i
LEFT JOIN item_stats s ON s.item_id = i.id
LEFT JOIN i18n n ON n.entity_type='item' AND n.entity_id = i.id AND n.locale = $loc
WHERE i.removed=0 AND i.purchasable=1;";
            cmd.Parameters.AddWithValue("$loc", locale);

            using var rd = cmd.ExecuteReader();
            while (rd.Read())
            {
                list.Add(new ItemCatalogEntry
                {
                    RiotId = rd.GetInt32(0),
                    Slug = rd.GetString(1),
                    Purchasable = rd.GetInt32(2) == 1,
                    Removed = rd.GetInt32(3) == 1,
                    Tier = rd.GetInt32(4),
                    Category = rd.GetString(5),
                    IconPath = rd.GetString(6),
                    GoldTotal = rd.GetInt32(7),
                    GoldSell = rd.GetInt32(8),
                    Stats = new ItemStats
                    {
                        Ad = rd.GetDouble(9),
                        Ap = rd.GetDouble(10),
                        AbilityHaste = rd.GetDouble(11),
                        Armor = rd.GetDouble(12),
                        Mr = rd.GetDouble(13),
                        Hp = rd.GetDouble(14),
                        Mana = rd.GetDouble(15),
                        AttackSpeedPct = rd.GetDouble(16),
                        CritChancePct = rd.GetDouble(17),
                        Lethality = rd.GetDouble(18),
                        ArmorPenPct = rd.GetDouble(19),
                        MagicPenFlat = rd.GetDouble(20),
                        MagicPenPct = rd.GetDouble(21),
                        LifeStealPct = rd.GetDouble(22),
                        OmnivampPct = rd.GetDouble(23),
                        HealShieldPowerPct = rd.GetDouble(24),
                        MoveSpeedFlat = rd.GetDouble(25),
                        MoveSpeedPct = rd.GetDouble(26),
                        TenacityPct = rd.GetDouble(27)
                    },
                    Name = rd.GetString(28)
                });
            }

            return list;
        }
    }
}
