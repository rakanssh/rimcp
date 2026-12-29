using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RiMCP.Util;
using Verse;

namespace RiMCP.Read
{
    // A pawn's capacities and what lowers each, as the health tab's tooltip finds them
    // (PawnCapacityUtility.CalculateCapacityLevel with impactors), and why the pawn is or would be
    // downed, by the game's own rule (Pawn_HealthTracker.ShouldBeDowned): in pain shock, unable to
    // be awake (consciousness under 0.3), or unable to move (moving at or under its minForCapable).
    internal static class PawnCapacities
    {
        public const float AwakeConsciousness = 0.3f;

        // Every capacity (all) or only those under 100%, each with what lowers it.
        public static object[] Describe(Pawn pawn, bool all)
        {
            if (pawn.health == null || pawn.health.hediffSet == null)
            {
                return null;
            }
            List<object> result = new List<object>();
            foreach (PawnCapacityDef def in DefDatabase<PawnCapacityDef>.AllDefsListForReading.OrderBy(each => each.listOrder))
            {
                if (!PawnCapacityUtility.BodyCanEverDoCapacity(pawn.RaceProps.body, def))
                {
                    continue;
                }
                List<PawnCapacityUtility.CapacityImpactor> impactors = new List<PawnCapacityUtility.CapacityImpactor>();
                float level;
                try
                {
                    level = PawnCapacityUtility.CalculateCapacityLevel(pawn.health.hediffSet, def, impactors);
                }
                catch (Exception)
                {
                    continue;
                }
                if (!all && level >= 0.995f && impactors.Count == 0)
                {
                    continue;
                }
                result.Add(Dto.Obj(
                    Dto.Field("defName", def.defName),
                    Dto.Field("label", ReadUtil.DefLabel(def)),
                    Dto.Field("level", (float)Math.Round(level, 3)),
                    Dto.Field("minForCapable", def.minForCapable > 0f ? (object)def.minForCapable : null),
                    Dto.Field("loweredBy", impactors.Count == 0 ? null : Impactors(pawn, def, impactors))));
            }
            return result.ToArray();
        }

        private static object[] Impactors(Pawn pawn, PawnCapacityDef capacity, List<PawnCapacityUtility.CapacityImpactor> impactors)
        {
            List<object> list = new List<object>();
            HashSet<string> seen = new HashSet<string>();
            foreach (PawnCapacityUtility.CapacityImpactor impactor in impactors)
            {
                object described = Impactor(pawn, capacity, impactor);
                string key = Json.Serialize(described);
                if (described != null && seen.Add(key))
                {
                    list.Add(described);
                }
            }
            return list.ToArray();
        }

        private static object Impactor(Pawn pawn, PawnCapacityDef capacity, PawnCapacityUtility.CapacityImpactor impactor)
        {
            PawnCapacityUtility.CapacityImpactorHediff hediff = impactor as PawnCapacityUtility.CapacityImpactorHediff;
            if (hediff != null && hediff.hediff != null)
            {
                return Dto.Obj(
                    Dto.Field("kind", "hediff"),
                    Dto.Field("hediff", hediff.hediff.def.defName),
                    Dto.Field("label", hediff.hediff.LabelCap),
                    Dto.Field("severity", (float)Math.Round(hediff.hediff.Severity, 3)),
                    Dto.Field("part", hediff.hediff.Part == null ? null : hediff.hediff.Part.LabelCap),
                    Dto.Field("change", CapModText(pawn, hediff.hediff, capacity)));
            }
            PawnCapacityUtility.CapacityImpactorBodyPartHealth part = impactor as PawnCapacityUtility.CapacityImpactorBodyPartHealth;
            if (part != null && part.bodyPart != null)
            {
                return Dto.Obj(
                    Dto.Field("kind", "bodyPart"),
                    Dto.Field("part", part.bodyPart.LabelCap),
                    Dto.Field("efficiency", (float)Math.Round(PawnCapacityUtility.CalculatePartEfficiency(pawn.health.hediffSet, part.bodyPart), 3)));
            }
            PawnCapacityUtility.CapacityImpactorCapacity other = impactor as PawnCapacityUtility.CapacityImpactorCapacity;
            if (other != null && other.capacity != null)
            {
                return Dto.Obj(
                    Dto.Field("kind", "capacity"),
                    Dto.Field("capacity", other.capacity.defName),
                    Dto.Field("level", (float)Math.Round(pawn.health.capacities.GetLevel(other.capacity), 3)));
            }
            if (impactor is PawnCapacityUtility.CapacityImpactorPain)
            {
                return Dto.Obj(Dto.Field("kind", "pain"), Dto.Field("pain", (float)Math.Round(pawn.health.hediffSet.PainTotal, 3)));
            }
            PawnCapacityUtility.CapacityImpactorGene gene = impactor as PawnCapacityUtility.CapacityImpactorGene;
            if (gene != null && gene.gene != null)
            {
                return Dto.Obj(Dto.Field("kind", "gene"), Dto.Field("gene", gene.gene.def.defName), Dto.Field("label", gene.gene.LabelCap));
            }
            return Dto.Obj(Dto.Field("kind", impactor.GetType().Name), Dto.Field("label", impactor.Readable(pawn)));
        }

        // The hediff's stage modifiers on this capacity, as the stage states them.
        public static string CapModText(Pawn pawn, Hediff hediff, PawnCapacityDef capacity)
        {
            List<PawnCapacityModifier> mods = hediff.CapMods;
            if (mods == null)
            {
                return null;
            }
            List<string> parts = new List<string>();
            foreach (PawnCapacityModifier mod in mods.Where(each => each.capacity == capacity))
            {
                if (mod.offset != 0f)
                {
                    parts.Add((mod.offset > 0f ? "+" : "") + mod.offset.ToStringPercent());
                }
                if (mod.postFactor != 1f)
                {
                    parts.Add("x" + mod.postFactor.ToString("0.##"));
                }
                float max = mod.EvaluateSetMax(pawn);
                if (max < 999f)
                {
                    parts.Add("max " + max.ToStringPercent());
                }
            }
            return parts.Count == 0 ? null : string.Join(", ", parts.ToArray());
        }

        // Why the game would have the pawn downed now, by ShouldBeDowned; empty when it would not.
        public static List<string> DownedReasons(Pawn pawn)
        {
            List<string> reasons = new List<string>();
            if (pawn.health == null)
            {
                return reasons;
            }
            if (pawn.health.InPainShock)
            {
                reasons.Add("in pain shock: pain " + pawn.health.hediffSet.PainTotal.ToStringPercent() + " is at or over the threshold " + pawn.GetStatValue(StatDefOf.PainShockThreshold).ToStringPercent());
            }
            if (!pawn.health.capacities.CanBeAwake)
            {
                reasons.Add("cannot be awake: consciousness " + pawn.health.capacities.GetLevel(PawnCapacityDefOf.Consciousness).ToStringPercent() + " is under " + AwakeConsciousness.ToStringPercent());
            }
            else if (!pawn.RaceProps.doesntMove && !pawn.health.capacities.CapableOf(PawnCapacityDefOf.Moving))
            {
                reasons.Add("cannot move: moving " + pawn.health.capacities.GetLevel(PawnCapacityDefOf.Moving).ToStringPercent() + " is at or under " + PawnCapacityDefOf.Moving.minForCapable.ToStringPercent());
            }
            if (reasons.Count == 0 && pawn.ageTracker != null && pawn.ageTracker.CurLifeStage != null && pawn.ageTracker.CurLifeStage.alwaysDowned)
            {
                reasons.Add("its life stage is always downed (a baby)");
            }
            return reasons;
        }

        // The levels that decide downing, next to their thresholds.
        public static object Thresholds(Pawn pawn)
        {
            return Dto.Obj(
                Dto.Field("consciousness", (float)Math.Round(pawn.health.capacities.GetLevel(PawnCapacityDefOf.Consciousness), 3)),
                Dto.Field("consciousnessToBeAwake", AwakeConsciousness),
                Dto.Field("moving", (float)Math.Round(pawn.health.capacities.GetLevel(PawnCapacityDefOf.Moving), 3)),
                Dto.Field("movingMinForCapable", PawnCapacityDefOf.Moving.minForCapable),
                Dto.Field("pain", (float)Math.Round(pawn.health.hediffSet.PainTotal, 3)),
                Dto.Field("painShockThreshold", (float)Math.Round(pawn.GetStatValue(StatDefOf.PainShockThreshold), 3)));
        }
    }
}
