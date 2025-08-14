// OWA.Core/Calculation/Engines/Deterministic/DeterministicEngine.cs
#nullable enable
using System;
using System.Linq;
using OWA.Core.Calculation.Contracts;

namespace OWA.Core.Calculation.Engines.Deterministic
{
    /// <summary>
    /// Motor determinista v2 (ABI=1).
    /// </summary>
    public sealed class DeterministicEngine : ICalcEngine
    {
        public CalcOutput Compute(CalcInput input)
        {
            var output = new CalcOutput();

            if (!input.ChampionCatalogBySlug.TryGetValue(input.PlayerChampionSlug, out var _))
                return output;

            // Amenaza por enemigo
            foreach (var slug in input.EnemyChampionSlugs)
            {
                if (!input.ChampionCatalogBySlug.TryGetValue(slug, out var enemy))
                    continue;

                double pressure = enemy.RangeType == "RANGED" ? 10.0 : 0.0;
                double concentration = Math.Max(enemy.DamagePhysPct, Math.Max(enemy.DamageMagicPct, enemy.DamageTruePct));
                double concScore = concentration * 60.0;
                double trueScore = enemy.DamageTruePct * 30.0;

                double raw = pressure + concScore + trueScore;
                if (raw > 100.0) raw = 100.0;

                output.Enemies.Add(new EnemyResult { EnemySlug = slug, ThreatScore = Math.Round(raw, 1) });
            }
            output.Enemies.Sort((a, b) => b.ThreatScore.CompareTo(a.ThreatScore));

            // Perfil agregado enemigo (para SURV)
            double aggPhys = 0, aggMagic = 0, aggTrue = 0;
            foreach (var slug in input.EnemyChampionSlugs)
                if (input.ChampionCatalogBySlug.TryGetValue(slug, out var e))
                { aggPhys += e.DamagePhysPct; aggMagic += e.DamageMagicPct; aggTrue += e.DamageTruePct; }

            double denom = Math.Max(1.0, input.EnemyChampionSlugs.Count);
            aggPhys /= denom; aggMagic /= denom; aggTrue /= denom;

            var pool = input.Items.Where(i => i.Purchasable && !i.Removed).ToList();

            static double ScoreDMG(ItemStats s)
                => s.Ad * 1.0 + s.Ap * 1.0
                 + s.AttackSpeedPct * 0.8 + s.CritChancePct * 1.2
                 + s.Lethality * 1.1 + s.ArmorPenPct * 1.1
                 + s.MagicPenFlat * 1.0 + s.MagicPenPct * 1.0
                 + s.AbilityHaste * 0.4;

            double ScoreSURV(ItemStats s)
                => s.Armor * (0.9 + 0.6 * aggPhys)
                 + s.Mr * (0.9 + 0.6 * aggMagic)
                 + s.Hp * (0.4 + 0.8 * aggTrue)
                 + s.LifeStealPct * 0.8 + s.OmnivampPct * 1.0
                 + s.HealShieldPowerPct * 0.6
                 + s.TenacityPct * 1.0;

            static double ScoreUTIL(ItemStats s)
                => s.MoveSpeedFlat * 1.0 + s.MoveSpeedPct * 2.0
                 + s.AbilityHaste * 0.9
                 + s.Mana * 0.3
                 + s.HealShieldPowerPct * 0.6;

            output.MaxDMG = pool.Where(i => i.Category != "boots" && i.Category != "consumable" && i.Category != "elixir")
                                  .Select(i => new ItemSuggestion { RiotId = i.RiotId, Name = i.Name, Score = Math.Round(ScoreDMG(i.Stats), 2), Reason = "Daño (AD/AP/crit/pen/AS)" })
                                  .OrderByDescending(s => s.Score).Take(5).ToList();

            output.MaxSURV = pool.Where(i => i.Category != "consumable" && i.Category != "elixir")
                                  .Select(i => new ItemSuggestion { RiotId = i.RiotId, Name = i.Name, Score = Math.Round(ScoreSURV(i.Stats), 2), Reason = "Supervivencia (AR/MR/HP/tenacidad/vamp)" })
                                  .OrderByDescending(s => s.Score).Take(5).ToList();

            output.MaxUTIL = pool.Select(i => new ItemSuggestion { RiotId = i.RiotId, Name = i.Name, Score = Math.Round(ScoreUTIL(i.Stats), 2), Reason = "Utilidad (MS/haste/mana/soporte)" })
                                  .OrderByDescending(s => s.Score).Take(5).ToList();

            return output;
        }
    }
}
