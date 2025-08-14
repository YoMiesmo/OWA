// OWA.Infrastructure/Data/Sqlite/Migrations/MigrationRunner.cs
using System;
using Microsoft.Data.Sqlite;

namespace OWA.Infrastructure.Data.Sqlite.Migrations
{
    public static class MigrationRunner
    {
        public static void EnsureMigrated(string dbPath, string locale)
        {
            var cs = new SqliteConnectionStringBuilder
            {
                DataSource = dbPath,
                Mode = SqliteOpenMode.ReadWriteCreate
            }.ToString();

            using var con = new SqliteConnection(cs);
            con.Open();
            using var tx = con.BeginTransaction();

            Exec(con, @"CREATE TABLE IF NOT EXISTS data_version (
                id            INTEGER PRIMARY KEY CHECK (id = 1),
                patch_version TEXT    NOT NULL,
                locale        TEXT    NOT NULL,
                source        TEXT    NOT NULL,
                updated_at    TEXT    NOT NULL
            );");

            Exec(con, @"CREATE TABLE IF NOT EXISTS champion (
                id                INTEGER PRIMARY KEY,
                riot_key          INTEGER NOT NULL UNIQUE,
                slug              TEXT    NOT NULL UNIQUE,
                range_type        TEXT    NOT NULL CHECK (range_type IN ('MELEE','RANGED')),
                damage_phys_pct   REAL    NOT NULL CHECK (damage_phys_pct  BETWEEN 0 AND 1),
                damage_magic_pct  REAL    NOT NULL CHECK (damage_magic_pct BETWEEN 0 AND 1),
                damage_true_pct   REAL    NOT NULL CHECK (damage_true_pct  BETWEEN 0 AND 1),
                resource          TEXT    NOT NULL,
                icon_path         TEXT    NOT NULL
            );");

            Exec(con, @"CREATE TABLE IF NOT EXISTS champion_stats (
                champion_id   INTEGER PRIMARY KEY REFERENCES champion(id) ON DELETE CASCADE,
                hp_base       REAL NOT NULL,   hp_per_lvl       REAL NOT NULL,
                mana_base     REAL NOT NULL,   mana_per_lvl     REAL NOT NULL,
                ad_base       REAL NOT NULL,   ad_per_lvl       REAL NOT NULL,
                as_base       REAL NOT NULL,   as_per_lvl       REAL NOT NULL,
                armor_base    REAL NOT NULL,   armor_per_lvl    REAL NOT NULL,
                mr_base       REAL NOT NULL,   mr_per_lvl       REAL NOT NULL,
                move_speed    REAL NOT NULL,
                crit_base     REAL NOT NULL DEFAULT 0,
                attack_range  REAL NOT NULL,
                notes         TEXT
            );");

            Exec(con, @"CREATE TABLE IF NOT EXISTS champion_tag ( name TEXT PRIMARY KEY );");

            Exec(con, @"CREATE TABLE IF NOT EXISTS champion__champion_tag (
                champion_id INTEGER NOT NULL REFERENCES champion(id) ON DELETE CASCADE,
                tag_name    TEXT    NOT NULL REFERENCES champion_tag(name) ON DELETE CASCADE,
                PRIMARY KEY (champion_id, tag_name)
            );");

            Exec(con, @"CREATE TABLE IF NOT EXISTS item (
                id            INTEGER PRIMARY KEY,
                riot_id       INTEGER NOT NULL UNIQUE,
                slug          TEXT    NOT NULL UNIQUE,
                purchasable   INTEGER NOT NULL CHECK (purchasable IN (0,1)),
                removed       INTEGER NOT NULL DEFAULT 0 CHECK (removed IN (0,1)),
                tier          INTEGER NOT NULL,
                category      TEXT    NOT NULL,
                icon_path     TEXT    NOT NULL,
                gold_total    INTEGER NOT NULL,
                gold_sell     INTEGER NOT NULL
            );");

            Exec(con, @"CREATE TABLE IF NOT EXISTS item_stats (
                item_id                INTEGER PRIMARY KEY REFERENCES item(id) ON DELETE CASCADE,
                ad                     REAL NOT NULL DEFAULT 0,
                ap                     REAL NOT NULL DEFAULT 0,
                ability_haste          REAL NOT NULL DEFAULT 0,
                armor                  REAL NOT NULL DEFAULT 0,
                mr                     REAL NOT NULL DEFAULT 0,
                hp                     REAL NOT NULL DEFAULT 0,
                mana                   REAL NOT NULL DEFAULT 0,
                attack_speed_pct       REAL NOT NULL DEFAULT 0,
                crit_chance_pct        REAL NOT NULL DEFAULT 0,
                lethality              REAL NOT NULL DEFAULT 0,
                armor_pen_pct          REAL NOT NULL DEFAULT 0,
                magic_pen_flat         REAL NOT NULL DEFAULT 0,
                magic_pen_pct          REAL NOT NULL DEFAULT 0,
                life_steal_pct         REAL NOT NULL DEFAULT 0,
                omnivamp_pct           REAL NOT NULL DEFAULT 0,
                heal_shield_power_pct  REAL NOT NULL DEFAULT 0,
                move_speed_flat        REAL NOT NULL DEFAULT 0,
                move_speed_pct         REAL NOT NULL DEFAULT 0,
                tenacity_pct           REAL NOT NULL DEFAULT 0
            );");

            Exec(con, @"CREATE TABLE IF NOT EXISTS item_tag ( name TEXT PRIMARY KEY );");

            Exec(con, @"CREATE TABLE IF NOT EXISTS item__item_tag (
                item_id INTEGER NOT NULL REFERENCES item(id) ON DELETE CASCADE,
                tag_name TEXT NOT NULL REFERENCES item_tag(name) ON DELETE CASCADE,
                PRIMARY KEY (item_id, tag_name)
            );");

            Exec(con, @"CREATE TABLE IF NOT EXISTS item__component (
                parent_item_id    INTEGER NOT NULL REFERENCES item(id) ON DELETE CASCADE,
                component_item_id INTEGER NOT NULL REFERENCES item(id) ON DELETE CASCADE,
                PRIMARY KEY (parent_item_id, component_item_id)
            );");

            Exec(con, @"CREATE TABLE IF NOT EXISTS item_effect (
                item_id     INTEGER NOT NULL REFERENCES item(id) ON DELETE CASCADE,
                effect_code TEXT    NOT NULL,
                params_json TEXT    NOT NULL,
                PRIMARY KEY (item_id, effect_code)
            );");

            Exec(con, @"CREATE TABLE IF NOT EXISTS i18n (
                entity_type TEXT NOT NULL,
                entity_id   INTEGER NOT NULL,
                locale      TEXT NOT NULL,
                name        TEXT NOT NULL,
                UNIQUE(entity_type, entity_id, locale)
            );");

            Exec(con, "CREATE INDEX IF NOT EXISTS idx_champion_riot_key ON champion(riot_key);");
            Exec(con, "CREATE INDEX IF NOT EXISTS idx_item_riot_id ON item(riot_id);");
            Exec(con, "CREATE INDEX IF NOT EXISTS idx_i18n_entity ON i18n(entity_type, entity_id);");

            Exec(con, @"INSERT INTO data_version (id, patch_version, locale, source, updated_at)
                        VALUES (1, '0.0', $locale, 'DDragon', datetime('now'))
                        ON CONFLICT(id) DO UPDATE SET
                            locale=excluded.locale,
                            updated_at=excluded.updated_at;",
                ("$locale", locale));

            tx.Commit();
        }

        private static void Exec(SqliteConnection con, string sql, params (string name, object? val)[] ps)
        {
            using var cmd = con.CreateCommand();
            cmd.CommandText = sql;
            foreach (var (name, val) in ps)
            {
                var p = cmd.CreateParameter();
                p.ParameterName = name;
                p.Value = val ?? DBNull.Value;
                cmd.Parameters.Add(p);
            }
            cmd.ExecuteNonQuery();
        }
    }
}
