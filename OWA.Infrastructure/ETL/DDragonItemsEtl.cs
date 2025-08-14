// OWA.Infrastructure/ETL/DDragonItemsEtl.cs
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions; // Regex compilada para Slugify
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using OWA.Infrastructure.CDragon;
using OWA.Infrastructure.DDragon;
using OWA.Infrastructure.Logging;

// Suprime SYSLIB1045 (preferencia por GeneratedRegex) porque usamos RegexOptions.Compiled por compatibilidad.
#pragma warning disable SYSLIB1045

namespace OWA.Infrastructure.ETL
{
    /// <summary>
    /// ETL de Ítems: DDragon (nombre/gold/recetas/purchasable) + CDragon (stats/tags/icon).
    /// Unicidad de slug garantizada: si el slug base ya existe para otro riot_id, se usa slug-{riot_id}.
    /// </summary>
    public static class DDragonItemsEtl
    {
        // Regex compilada (compatible en todas las versiones del compilador usadas en el proyecto).
        private static readonly Regex NonAlphaNumRegex = new Regex("[^a-z0-9]+", RegexOptions.Compiled);

        public static async Task EnsureItemsUpToDateAsync(string dbPath, string locale, string patchVersion, CancellationToken ct)
        {
            using var con = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = dbPath }.ToString());
            await con.OpenAsync(ct);

            using var dd = new DDragonClient();
            using var cd = new CDragonClient();

            var ddItems = await dd.GetItemsAsync(patchVersion, locale, ct);
            var cdItems = await cd.GetItemsAsync(ct);
            var cdMap = cdItems.ToDictionary(i => i.Id, i => i);

            var liveIds = new HashSet<int>(ddItems.Data.Keys.Select(k => int.Parse(k, CultureInfo.InvariantCulture)));

            using var tx = con.BeginTransaction();

            // Marcar removed=1 para ítems que ya no están presentes
            if (liveIds.Count > 0)
            {
                var placeholders = string.Join(",", liveIds.Select((_, i) => $"@id{i}"));
                using var cmd = con.CreateCommand();
                cmd.CommandText = $"UPDATE item SET removed=1 WHERE riot_id NOT IN ({placeholders});";
                int idx = 0; foreach (var id in liveIds) cmd.Parameters.AddWithValue($"@id{idx++}", id);
                cmd.ExecuteNonQuery();
            }

            int upserts = 0;
            foreach (var (idStr, ddi) in ddItems.Data)
            {
                if (!int.TryParse(idStr, NumberStyles.Integer, CultureInfo.InvariantCulture, out var riotId))
                    continue;

                var purchasable = ddi.Gold.Purchasable ? 1 : 0;
                var goldTotal = ddi.Gold.Total;
                var goldSell = ddi.Gold.Sell;

                var intoLen = ddi.Into?.Count ?? 0;
                var fromLen = ddi.From?.Count ?? 0;

                int tier; string category;
                if (ddi.Tags.Any(t => t.Equals("Boots", StringComparison.OrdinalIgnoreCase)))
                { tier = 1; category = "boots"; }
                else if (ddi.Tags.Any(t => t.Equals("Consumable", StringComparison.OrdinalIgnoreCase)))
                { tier = 1; category = "consumable"; }
                else if (ddi.Tags.Any(t => t.Equals("Elixir", StringComparison.OrdinalIgnoreCase)))
                { tier = 1; category = "elixir"; }
                else if (fromLen > 0 && intoLen == 0)
                { tier = 3; category = "completed"; }
                else if (fromLen > 0 && intoLen > 0)
                { tier = 2; category = "component"; }
                else
                { tier = 1; category = "basic"; }

                // Slug único
                var baseSlug = Slugify(ddi.Name);
                var slug = EnsureUniqueSlug(con, baseSlug, riotId);
                string iconRelPath = $"assets/items/{riotId}.png";

                Exec(con, @"
INSERT INTO item(riot_id, slug, purchasable, removed, tier, category, icon_path, gold_total, gold_sell)
VALUES($id,$slug,$purch,0,$tier,$cat,$icon,$gt,$gs)
ON CONFLICT(riot_id) DO UPDATE SET
    slug=excluded.slug,
    purchasable=excluded.purchasable,
    removed=0,
    tier=excluded.tier,
    category=excluded.category,
    icon_path=excluded.icon_path,
    gold_total=excluded.gold_total,
    gold_sell=excluded.gold_sell;",
                    ("$id", riotId), ("$slug", slug), ("$purch", purchasable),
                    ("$tier", tier), ("$cat", category), ("$icon", iconRelPath),
                    ("$gt", goldTotal), ("$gs", goldSell));

                long itemId = (long)(Scalar(con, "SELECT id FROM item WHERE riot_id=$id;", ("$id", riotId)) ?? 0);

                Exec(con, @"
INSERT INTO i18n(entity_type, entity_id, locale, name)
VALUES('item',$iid,$loc,$name)
ON CONFLICT(entity_type,entity_id,locale) DO UPDATE SET
    name=excluded.name;",
                    ("$iid", itemId), ("$loc", locale), ("$name", ddi.Name));

                var tagSet = new HashSet<string>(ddi.Tags, StringComparer.OrdinalIgnoreCase);
                if (cdMap.TryGetValue(riotId, out var cdi) && cdi.ShopTags != null)
                    foreach (var t in cdi.ShopTags) tagSet.Add(t);

                Exec(con, "DELETE FROM item__item_tag WHERE item_id=$iid;", ("$iid", itemId));
                foreach (var t in tagSet)
                {
                    var tn = t.Trim();
                    if (tn.Length == 0) continue;
                    Exec(con, "INSERT OR IGNORE INTO item_tag(name) VALUES($n);", ("$n", tn));
                    Exec(con, "INSERT OR IGNORE INTO item__item_tag(item_id, tag_name) VALUES($iid,$n);", ("$iid", itemId), ("$n", tn));
                }

                Exec(con, "DELETE FROM item__component WHERE parent_item_id=$pid;", ("$pid", itemId));
                if (ddi.From != null)
                {
                    foreach (var f in ddi.From)
                    {
                        if (!int.TryParse(f, out var compRiotId)) continue;
                        var compId = Scalar(con, "SELECT id FROM item WHERE riot_id=$rid;", ("$rid", compRiotId));
                        if (compId is null)
                        {
                            var placeholderSlug = EnsureUniqueSlug(con, $"item-{compRiotId}", compRiotId);
                            Exec(con, @"INSERT OR IGNORE INTO item(riot_id, slug, purchasable, removed, tier, category, icon_path, gold_total, gold_sell)
                                        VALUES($rid,$slug,0,0,1,'basic',$icon,0,0);",
                                ("$rid", compRiotId), ("$slug", placeholderSlug), ("$icon", $"assets/items/{compRiotId}.png"));
                            compId = Scalar(con, "SELECT id FROM item WHERE riot_id=$rid;", ("$rid", compRiotId));
                        }
                        Exec(con, @"INSERT OR IGNORE INTO item__component(parent_item_id, component_item_id)
                                    VALUES($pid,$cid);",
                            ("$pid", itemId), ("$cid", compId!));
                    }
                }

                // Stats desde CDragon
                double val(double? x) => x ?? 0;
                double pct(double? x) => x ?? 0;

                double ad = 0, ap = 0, ah = 0, armor = 0, mr = 0, hp = 0, mana = 0, asPct = 0, crit = 0,
                       leth = 0, arpenPct = 0, mpFlat = 0, mpPct = 0, ls = 0, omni = 0, hsp = 0, msFlat = 0, msPct = 0, ten = 0;

                if (cdMap.TryGetValue(riotId, out var cdItem) && cdItem.Stats is not null)
                {
                    var s = cdItem.Stats;
                    ad = val(s.Ad);
                    ap = val(s.Ap);
                    ah = val(s.AbilityHaste);
                    armor = val(s.Armor);
                    mr = val(s.Mr);
                    hp = val(s.Hp);
                    mana = val(s.Mana);
                    asPct = pct(s.AttackSpeed);
                    crit = pct(s.CritChance);
                    leth = val(s.Lethality);
                    arpenPct = pct(s.ArmorPenetrationPercent);
                    mpFlat = val(s.MagicPenetration);
                    mpPct = pct(s.MagicPenetrationPercent);
                    ls = pct(s.LifeSteal);
                    omni = pct(s.Omnivamp);
                    hsp = pct(s.HealAndShieldPower);
                    msFlat = val(s.MoveSpeed);
                    msPct = pct(s.MoveSpeedPercent);
                    ten = pct(s.Tenacity);
                }

                Exec(con, @"
INSERT INTO item_stats(item_id,ad,ap,ability_haste,armor,mr,hp,mana,attack_speed_pct,crit_chance_pct,lethality,armor_pen_pct,magic_pen_flat,magic_pen_pct,life_steal_pct,omnivamp_pct,heal_shield_power_pct,move_speed_flat,move_speed_pct,tenacity_pct)
VALUES($iid,$ad,$ap,$ah,$ar,$mr,$hp,$ma,$as,$cr,$le,$apct,$mpf,$mpp,$ls,$om,$hsp,$msf,$msp,$ten)
ON CONFLICT(item_id) DO UPDATE SET
    ad=excluded.ad, ap=excluded.ap, ability_haste=excluded.ability_haste, armor=excluded.armor, mr=excluded.mr,
    hp=excluded.hp, mana=excluded.mana, attack_speed_pct=excluded.attack_speed_pct, crit_chance_pct=excluded.crit_chance_pct,
    lethality=excluded.lethality, armor_pen_pct=excluded.armor_pen_pct, magic_pen_flat=excluded.magic_pen_flat, magic_pen_pct=excluded.magic_pen_pct,
    life_steal_pct=excluded.life_steal_pct, omnivamp_pct=excluded.omnivamp_pct, heal_shield_power_pct=excluded.heal_shield_power_pct,
    move_speed_flat=excluded.move_speed_flat, move_speed_pct=excluded.move_speed_pct, tenacity_pct=excluded.tenacity_pct;",
                    ("$iid", itemId),
                    ("$ad", ad), ("$ap", ap), ("$ah", ah), ("$ar", armor), ("$mr", mr),
                    ("$hp", hp), ("$ma", mana), ("$as", asPct), ("$cr", crit),
                    ("$le", leth), ("$apct", arpenPct), ("$mpf", mpFlat), ("$mpp", mpPct),
                    ("$ls", ls), ("$om", omni), ("$hsp", hsp), ("$msf", msFlat), ("$msp", msPct), ("$ten", ten));

                upserts++;
            }

            tx.Commit();
            Log.Info($"ETL Ítems: upsert={upserts}, vivos={liveIds.Count}, patch={patchVersion}");
        }

        private static string Slugify(string name)
        {
            string s = name.ToLowerInvariant();
            s = s.Normalize(System.Text.NormalizationForm.FormD);
            var arr = s.Where(c => char.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark).ToArray();
            s = new string(arr);
            s = NonAlphaNumRegex.Replace(s, "-").Trim('-');
            return s;
        }

        private static string EnsureUniqueSlug(SqliteConnection con, string baseSlug, int riotId)
        {
            var existing = Scalar(con, "SELECT riot_id FROM item WHERE slug=$s;", ("$s", baseSlug));
            if (existing is long ex && ex != riotId) return $"{baseSlug}-{riotId}";
            if (existing is int exi && exi != riotId) return $"{baseSlug}-{riotId}";
            return baseSlug;
        }

        private static void Exec(SqliteConnection con, string sql, params (string, object?)[] ps)
        {
            using var cmd = con.CreateCommand();
            cmd.CommandText = sql;
            foreach (var (n, v) in ps)
            {
                var p = cmd.CreateParameter(); p.ParameterName = n; p.Value = v ?? DBNull.Value;
                cmd.Parameters.Add(p);
            }
            cmd.ExecuteNonQuery();
        }

        private static object? Scalar(SqliteConnection con, string sql, params (string, object?)[] ps)
        {
            using var cmd = con.CreateCommand();
            cmd.CommandText = sql;
            foreach (var (n, v) in ps)
            {
                var p = cmd.CreateParameter(); p.ParameterName = n; p.Value = v ?? DBNull.Value;
                cmd.Parameters.Add(p);
            }
            return cmd.ExecuteScalar();
        }
    }
}
