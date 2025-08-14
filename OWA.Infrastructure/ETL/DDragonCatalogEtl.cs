// OWA.Infrastructure/ETL/DDragonCatalogEtl.cs
using System;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using OWA.Infrastructure.CDragon;
using OWA.Infrastructure.DDragon;
using OWA.Infrastructure.Logging;

namespace OWA.Infrastructure.ETL
{
    public static class DDragonCatalogEtl
    {
        public static async Task<(bool updated, string latestPatch)> EnsureChampionsUpToDateAsync(string dbPath, string locale, CancellationToken ct)
        {
            using var con = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = dbPath }.ToString());
            await con.OpenAsync(ct);

            string currentPatch = await GetCurrentPatchAsync(con, ct);

            using var dd = new DDragonClient();
            // IDE0270: simplificar null-check con coalesce + throw
            var latestPatch = await dd.GetLatestVersionAsync(ct)
                ?? throw new InvalidOperationException("No se pudo obtener versión DDragon.");

            if (currentPatch == latestPatch)
            {
                Log.Info($"ETL Campeones: sin cambios (patch={latestPatch})");
                return (false, latestPatch);
            }

            var champs = await dd.GetChampionsAsync(latestPatch, locale, ct);
            Log.Info($"ETL Campeones: descargados {champs.Data.Count} campeones (patch={latestPatch})");

            using var cd = new CDragonClient();
            using var tx = con.BeginTransaction();

            int inserted = 0;
            foreach (var kv in champs.Data)
            {
                var ddChamp = kv.Value;

                if (!int.TryParse(ddChamp.Key, NumberStyles.Integer, CultureInfo.InvariantCulture, out int riotKey))
                    continue;

                var cdChamp = await cd.GetChampionAsync(riotKey, ct);
                double attackRange = cdChamp?.AttackRange > 0 ? cdChamp!.AttackRange : ddChamp.Stats.AttackRange;
                string rangeType = attackRange < 300 ? "MELEE" : "RANGED";
                var (phys, magic, trueDmg) = cdChamp is null ? (0.34, 0.33, 0.33) : CDragonClient.ComputeDamageProfile(cdChamp);

                Exec(con, @"
INSERT INTO champion(riot_key, slug, range_type, damage_phys_pct, damage_magic_pct, damage_true_pct, resource, icon_path)
VALUES($rk,$slug,$rt,$p,$m,$t,$res,$icon)
ON CONFLICT(riot_key) DO UPDATE SET
    slug=excluded.slug,
    range_type=excluded.range_type,
    damage_phys_pct=excluded.damage_phys_pct,
    damage_magic_pct=excluded.damage_magic_pct,
    damage_true_pct=excluded.damage_true_pct,
    resource=excluded.resource,
    icon_path=excluded.icon_path;",
                    ("$rk", riotKey), ("$slug", ddChamp.Id), ("$rt", rangeType),
                    ("$p", Math.Round(phys, 4)), ("$m", Math.Round(magic, 4)), ("$t", Math.Round(trueDmg, 4)),
                    ("$res", ddChamp.Partype), ("$icon", $"assets/champions/{riotKey}.png"));

                long championId = (long)(Scalar(con, "SELECT id FROM champion WHERE riot_key=$rk;", ("$rk", riotKey)) ?? 0);

                Exec(con, @"
INSERT INTO champion_stats(champion_id,hp_base,hp_per_lvl,mana_base,mana_per_lvl,ad_base,ad_per_lvl,as_base,as_per_lvl,armor_base,armor_per_lvl,mr_base,mr_per_lvl,move_speed,crit_base,attack_range,notes)
VALUES($cid,$hp,$hppl,$mp,$mppl,$ad,$adpl,$as,$aspl,$ar,$arpl,$mr,$mrpl,$ms,$crit,$range,NULL)
ON CONFLICT(champion_id) DO UPDATE SET
    hp_base=excluded.hp_base,
    hp_per_lvl=excluded.hp_per_lvl,
    mana_base=excluded.mana_base,
    mana_per_lvl=excluded.mana_per_lvl,
    ad_base=excluded.ad_base,
    ad_per_lvl=excluded.ad_per_lvl,
    as_base=excluded.as_base,
    as_per_lvl=excluded.as_per_lvl,
    armor_base=excluded.armor_base,
    armor_per_lvl=excluded.armor_per_lvl,
    mr_base=excluded.mr_base,
    mr_per_lvl=excluded.mr_per_lvl,
    move_speed=excluded.move_speed,
    crit_base=excluded.crit_base,
    attack_range=excluded.attack_range;",
                    ("$cid", championId),
                    ("$hp", ddChamp.Stats.Hp), ("$hppl", ddChamp.Stats.HpPerLevel),
                    ("$mp", ddChamp.Stats.Mp), ("$mppl", ddChamp.Stats.MpPerLevel),
                    ("$ad", ddChamp.Stats.Ad), ("$adpl", ddChamp.Stats.AdPerLevel),
                    ("$as", ddChamp.Stats.As), ("$aspl", ddChamp.Stats.AsPerLevel),
                    ("$ar", ddChamp.Stats.Armor), ("$arpl", ddChamp.Stats.ArmorPerLevel),
                    ("$mr", ddChamp.Stats.Mr), ("$mrpl", ddChamp.Stats.MrPerLevel),
                    ("$ms", ddChamp.Stats.MoveSpeed), ("$crit", ddChamp.Stats.Crit),
                    ("$range", attackRange));

                Exec(con, @"
INSERT INTO i18n(entity_type, entity_id, locale, name)
VALUES('champion',$cid,$loc,$name)
ON CONFLICT(entity_type,entity_id,locale) DO UPDATE SET
    name=excluded.name;",
                    ("$cid", championId), ("$loc", locale), ("$name", ddChamp.Name));

                Exec(con, "DELETE FROM champion__champion_tag WHERE champion_id=$cid;", ("$cid", championId));
                foreach (var tag in ddChamp.Tags.Distinct(StringComparer.OrdinalIgnoreCase))
                {
                    Exec(con, "INSERT OR IGNORE INTO champion_tag(name) VALUES($n);", ("$n", tag));
                    Exec(con, @"INSERT OR IGNORE INTO champion__champion_tag(champion_id, tag_name) VALUES($cid,$n);",
                        ("$cid", championId), ("$n", tag));
                }

                inserted++;
            }

            Exec(con, @"UPDATE data_version SET patch_version=$p, source='DDragon', updated_at=datetime('now') WHERE id=1;",
                ("$p", latestPatch));

            tx.Commit();

            Log.Info($"ETL Campeones: upsert={inserted}, patch={latestPatch}");
            return (true, latestPatch);
        }

        private static async Task<string> GetCurrentPatchAsync(SqliteConnection con, CancellationToken ct)
        {
            await using var cmd = con.CreateCommand();
            cmd.CommandText = "SELECT patch_version FROM data_version WHERE id=1;";
            var obj = await cmd.ExecuteScalarAsync(ct);
            return obj?.ToString() ?? "0.0";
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
