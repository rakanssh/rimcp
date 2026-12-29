using System;
using RiMCP.Bridge;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using RimWorld;
using RiMCP.Util;
using Verse;

namespace RiMCP.Read
{
    // What taking one dose of a drug (or anything ingestible that gives hediffs) would do to a pawn,
    // before it is taken, following Thing.Ingested's order:
    // 1. CompDrug.PrePostIngested: an existing addiction gains existingAddictionSeverityOffset and its
    //    need gains needLevelOffset (scaled by tolerance and body size); without one, a new addiction
    //    is rolled at the addictiveness for the tolerance now (only once tolerance reaches
    //    minToleranceToAddict).
    // 2. Each IngestionOutcomeDoer_GiveHediff adds its hediff at its severity (or the hediff's
    //    initial severity), scaled by the pawn's tolerance and body size as the game does; one the
    //    pawn has already is raised by that much.
    // 3. CompDrug.PostIngested adds overdose severity (a large overdose at largeOverdoseChance).
    // The hediffs are put on the pawn for a moment and taken off again, as the game's own
    // WouldBeDownedAfterAddingHediff does, to read the capacities and ShouldBeDowned after.
    internal static class DrugPreview
    {
        private static readonly FieldInfo DivideByBodySize = typeof(IngestionOutcomeDoer_GiveHediff).GetField("divideByBodySize", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

        public static bool Applies(ThingDef def)
        {
            return def != null && def.ingestible != null && (def.IsDrug || def.ingestible.outcomeDoers != null && def.ingestible.outcomeDoers.Any(doer => doer is IngestionOutcomeDoer_GiveHediff));
        }

        internal static readonly FieldInfo NextHediffId = typeof(UniqueIDsManager).GetField("nextHediffID", BindingFlags.Instance | BindingFlags.NonPublic);

        public static object Preview(Pawn pawn, ThingDef def)
        {
            if (!Applies(def) || pawn == null || pawn.health == null || pawn.Dead)
            {
                return null;
            }
            // The preview puts hediffs on the pawn for a moment; in a Multiplayer session that would
            // run on one player's game only.
            if (GameContext.InMultiplayer)
            {
                return Dto.Obj(Dto.Field("drug", def.defName), Dto.Field("unavailable", "Not previewed during a Multiplayer session: it changes the pawn for a moment on this game only."));
            }
            HediffSet set = pawn.health.hediffSet;
            CompProperties_Drug drug = def.GetCompProperties<CompProperties_Drug>();
            ChemicalDef chemical = drug == null ? null : drug.chemical;

            List<object> notes = new List<object>();
            // The addiction and its need, before the dose's hediffs.
            Hediff_Addiction addiction = chemical == null ? null : AddictionUtility.FindAddictionHediff(pawn, chemical);
            Hediff tolerance = chemical == null ? null : AddictionUtility.FindToleranceHediff(pawn, chemical);
            float toleranceNow = tolerance == null ? 0f : tolerance.Severity;
            object addictionDto = null;
            bool endsWithdrawal = false;
            if (drug != null && drug.Addictive && pawn.RaceProps.IsFlesh)
            {
                if (addiction != null)
                {
                    Need_Chemical need = addiction.Need;
                    float offset = drug.needLevelOffset;
                    AddictionUtility.ModifyChemicalEffectForToleranceAndBodySize(pawn, chemical, ref offset, false);
                    float needBefore = need == null ? 0f : need.CurLevel;
                    float needAfter = need == null ? 0f : Math.Min(need.MaxLevel, needBefore + offset);
                    bool withdrawal = addiction.CurStageIndex == 1;
                    endsWithdrawal = withdrawal && needAfter > 0.01f;
                    addictionDto = Dto.Obj(
                        Dto.Field("addicted", true),
                        Dto.Field("addiction", addiction.LabelCap),
                        Dto.Field("severityBefore", Round(addiction.Severity)),
                        Dto.Field("severityAfter", Round(Math.Min(addiction.def.maxSeverity, addiction.Severity + drug.existingAddictionSeverityOffset))),
                        Dto.Field("needBefore", need == null ? null : (object)Round(needBefore)),
                        Dto.Field("needAfter", need == null ? null : (object)Round(needAfter)),
                        Dto.Field("inWithdrawal", withdrawal),
                        Dto.Field("endsWithdrawal", withdrawal ? (object)endsWithdrawal : null));
                }
                else
                {
                    float chance = DrugStatsUtility.GetAddictivenessAtTolerance(def, toleranceNow);
                    if (pawn.genes != null)
                    {
                        chance *= pawn.genes.AddictionChanceFactor(chemical);
                    }
                    bool possible = toleranceNow >= drug.minToleranceToAddict;
                    addictionDto = Dto.Obj(
                        Dto.Field("addicted", false),
                        Dto.Field("chanceNow", Round(possible ? Math.Min(1f, chance) : 0f)),
                        Dto.Field("minToleranceToAddict", drug.minToleranceToAddict),
                        Dto.Field("note", possible ? null : "no addiction until tolerance reaches " + drug.minToleranceToAddict.ToStringPercent()));
                }
            }
            // Other addictions this does not touch, in withdrawal now: they stay.
            foreach (Hediff_Addiction other in set.hediffs.OfType<Hediff_Addiction>().Where(each => each != addiction && each.CurStageIndex == 1))
            {
                notes.Add(other.LabelCap + " stays: this drug does not satisfy it.");
            }

            // The hediffs the dose gives, and the overdose.
            List<KeyValuePair<HediffDef, float>> gains = new List<KeyValuePair<HediffDef, float>>();
            if (def.ingestible.outcomeDoers != null)
            {
                foreach (IngestionOutcomeDoer doer in def.ingestible.outcomeDoers)
                {
                    IngestionOutcomeDoer_GiveHediff give = doer as IngestionOutcomeDoer_GiveHediff;
                    if (give == null || give.hediffDef == null)
                    {
                        continue;
                    }
                    float effect = give.severity > 0f ? give.severity : give.hediffDef.initialSeverity;
                    bool divide = DivideByBodySize != null && (bool)DivideByBodySize.GetValue(give);
                    AddictionUtility.ModifyChemicalEffectForToleranceAndBodySize(pawn, give.toleranceChemical, ref effect, give.multiplyByGeneToleranceFactors, divide);
                    gains.Add(new KeyValuePair<HediffDef, float>(give.hediffDef, effect));
                    if (give.chance < 1f)
                    {
                        notes.Add(give.hediffDef.LabelCap + " only at a " + give.chance.ToStringPercent() + " chance.");
                    }
                }
            }
            object overdose = null;
            if (drug != null && drug.Addictive && pawn.RaceProps.IsFlesh && drug.CanCauseOverdose)
            {
                float od = (drug.overdoseSeverityOffset.min + drug.overdoseSeverityOffset.max) / 2f / pawn.BodySize;
                Hediff current = set.GetFirstHediffOfDef(HediffDefOf.DrugOverdose);
                gains.Add(new KeyValuePair<HediffDef, float>(HediffDefOf.DrugOverdose, od));
                overdose = Dto.Obj(
                    Dto.Field("before", Round(current == null ? 0f : current.Severity)),
                    Dto.Field("added", Round(drug.overdoseSeverityOffset.min / pawn.BodySize) + "-" + Round(drug.overdoseSeverityOffset.max / pawn.BodySize)),
                    Dto.Field("largeOverdoseChance", drug.largeOverdoseChance > 0f ? (object)drug.largeOverdoseChance : null),
                    Dto.Field("note", drug.largeOverdoseChance > 0f ? "a large overdose sets overdose to 85-99%, which can down or kill" : null));
            }

            object before = Snapshot(pawn);
            List<string> downedBefore = PawnCapacities.DownedReasons(pawn);
            List<object> hediffs = new List<object>();
            object after;
            List<string> downedAfter;
            List<Hediff> added = new List<Hediff>();
            List<KeyValuePair<int, Hediff>> replaced = new List<KeyValuePair<int, Hediff>>();
            // HediffMaker.MakeHediff takes the next hediff id; it is given back so the preview
            // leaves the save as it was.
            int nextHediffId = (int)NextHediffId.GetValue(Find.UniqueIDsManager);
            try
            {
                foreach (KeyValuePair<HediffDef, float> gain in gains)
                {
                    Hediff existing = set.hediffs.FirstOrDefault(each => each.def == gain.Key && each.Part == null);
                    Hediff made = HediffMaker.MakeHediff(gain.Key, pawn);
                    made.Severity = (existing == null ? 0f : existing.Severity) + gain.Value;
                    if (existing != null)
                    {
                        int index = set.hediffs.IndexOf(existing);
                        replaced.Add(new KeyValuePair<int, Hediff>(index, existing));
                        set.hediffs[index] = made;
                    }
                    else
                    {
                        set.hediffs.Add(made);
                        added.Add(made);
                    }
                    hediffs.Add(Dto.Obj(
                        Dto.Field("hediff", gain.Key.defName),
                        Dto.Field("label", made.LabelCap),
                        Dto.Field("severityBefore", existing == null ? null : (object)Round(existing.Severity)),
                        Dto.Field("severityAfter", Round(made.Severity)),
                        Dto.Field("stage", made.CurStage == null || string.IsNullOrEmpty(made.CurStage.label) ? null : made.CurStage.label),
                        Dto.Field("capacities", CapacityChanges(pawn, made)),
                        Dto.Field("mood", Mood(made))));
                }
                // An addiction out of withdrawal: its withdrawal stage stops counting.
                if (endsWithdrawal && addiction != null && set.hediffs.Contains(addiction))
                {
                    int index = set.hediffs.IndexOf(addiction);
                    set.hediffs.RemoveAt(index);
                    replaced.Add(new KeyValuePair<int, Hediff>(-index - 1, addiction));
                }
                set.DirtyCache();
                after = Snapshot(pawn);
                downedAfter = PawnCapacities.DownedReasons(pawn);
            }
            finally
            {
                foreach (Hediff made in added)
                {
                    set.hediffs.Remove(made);
                }
                for (int i = replaced.Count - 1; i >= 0; i--)
                {
                    KeyValuePair<int, Hediff> pair = replaced[i];
                    if (pair.Key < 0)
                    {
                        set.hediffs.Insert(Math.Min(-pair.Key - 1, set.hediffs.Count), pair.Value);
                    }
                    else
                    {
                        set.hediffs[pair.Key] = pair.Value;
                    }
                }
                set.DirtyCache();
                NextHediffId.SetValue(Find.UniqueIDsManager, nextHediffId);
            }
            bool downedNow = pawn.Downed;
            bool wouldBeDowned = downedAfter.Count > 0;
            return Dto.Obj(
                Dto.Field("drug", def.defName),
                Dto.Field("label", def.LabelCap.ToString()),
                Dto.Field("wouldBeDowned", wouldBeDowned),
                Dto.Field("warning", wouldBeDowned && !downedNow ? AgentLogName(pawn) + " would be downed: " + string.Join("; ", downedAfter.ToArray()) + "." : null),
                Dto.Field("downedReasonsAfter", downedAfter.Count == 0 ? null : downedAfter.ToArray()),
                Dto.Field("downedNow", downedNow ? (object)true : null),
                Dto.Field("before", before),
                Dto.Field("after", after),
                Dto.Field("hediffs", hediffs.ToArray()),
                Dto.Field("addiction", addictionDto),
                Dto.Field("tolerance", chemical == null || chemical.toleranceHediff == null ? null : Dto.Obj(
                    Dto.Field("hediff", chemical.toleranceHediff.defName),
                    Dto.Field("before", Round(toleranceNow)),
                    Dto.Field("gain", Gain(gains, chemical.toleranceHediff)))),
                Dto.Field("overdose", overdose),
                Dto.Field("joy", def.ingestible.joy > 0f ? (object)Round(def.ingestible.joy) : null),
                Dto.Field("ideoligion", Ideoligion(pawn, def)),
                Dto.Field("notes", notes.Count == 0 ? null : notes.ToArray()));
        }

        // Whether the pawn may take it by its own choice (PawnUtility.CanTakeDrug: a teetotaler, and
        // with Ideology the precepts against IngestedDrug, IngestedRecreationalDrug and
        // IngestedHardDrug), and the mood the pawn's precepts give for taking it
        // (PreceptComp_SelfTookMemoryThought on those events).
        private static object Ideoligion(Pawn pawn, ThingDef def)
        {
            if (!def.IsDrug)
            {
                return null;
            }
            List<HistoryEventDef> events = new List<HistoryEventDef> { HistoryEventDefOf.IngestedDrug };
            if (def.IsNonMedicalDrug)
            {
                events.Add(HistoryEventDefOf.IngestedRecreationalDrug);
            }
            if (def.ingestible.drugCategory == DrugCategory.Hard)
            {
                events.Add(HistoryEventDefOf.IngestedHardDrug);
            }
            List<string> refuses = new List<string>();
            CompProperties_Drug drug = def.GetCompProperties<CompProperties_Drug>();
            bool dependency = PawnUtility.CanTakeDrugForDependency(pawn, def);
            if (!dependency && drug != null && !drug.teetotalerCanConsume && pawn.IsTeetotaler())
            {
                refuses.Add("a teetotaler");
            }
            if (!dependency && ModsConfig.IdeologyActive)
            {
                foreach (HistoryEventDef ev in events)
                {
                    string precept = RiMCP.Read.SurgeryStatus.Unwilling(ev, pawn);
                    if (precept != null)
                    {
                        refuses.Add("ideoligion forbids (" + precept + ")");
                        break;
                    }
                }
            }
            List<object> thoughts = new List<object>();
            if (pawn.Ideo != null)
            {
                foreach (Precept precept in pawn.Ideo.PreceptsListForReading)
                {
                    foreach (PreceptComp_SelfTookMemoryThought comp in precept.def.comps.OfType<PreceptComp_SelfTookMemoryThought>())
                    {
                        if (comp.thought != null && events.Contains(comp.eventDef) && comp.thought.stages != null && comp.thought.stages.Count > 0)
                        {
                            thoughts.Add(Dto.Obj(
                                Dto.Field("precept", precept.LabelCap.ToString()),
                                Dto.Field("thought", comp.thought.defName),
                                Dto.Field("label", comp.thought.stages[0].label ?? comp.thought.label),
                                Dto.Field("mood", comp.thought.stages[0].baseMoodEffect)));
                        }
                    }
                }
            }
            if (refuses.Count == 0 && thoughts.Count == 0)
            {
                return null;
            }
            return Dto.Obj(
                Dto.Field("refusesByChoice", refuses.Count == 0 ? null : refuses.ToArray()),
                Dto.Field("note", refuses.Count == 0 ? null : "the pawn will not take it by its own choice or by an order to consume it; a doctor may still administer it if the doctor's ideoligion allows"),
                Dto.Field("thoughtsIfTaken", thoughts.Count == 0 ? null : thoughts.ToArray()));
        }

        private static string AgentLogName(Pawn pawn)
        {
            return pawn.LabelShortCap;
        }

        private static object Gain(List<KeyValuePair<HediffDef, float>> gains, HediffDef def)
        {
            float total = gains.Where(pair => pair.Key == def).Sum(pair => pair.Value);
            return total == 0f ? null : (object)Round(total);
        }

        private static float Round(float value)
        {
            return (float)Math.Round(value, 3);
        }

        // The capacities that decide downing, plus manipulation, with the thresholds.
        private static object Snapshot(Pawn pawn)
        {
            pawn.health.capacities.Notify_CapacityLevelsDirty();
            return PawnCapacities.Thresholds(pawn);
        }

        private static object[] CapacityChanges(Pawn pawn, Hediff hediff)
        {
            List<PawnCapacityModifier> mods = hediff.CapMods;
            if (mods == null || mods.Count == 0)
            {
                return null;
            }
            return mods.Select(mod => mod.capacity).Distinct().Select(capacity => (object)Dto.Obj(
                Dto.Field("capacity", capacity.defName),
                Dto.Field("change", PawnCapacities.CapModText(pawn, hediff, capacity)))).ToArray();
        }

        // The mood thoughts the hediff gives at its stage (ThoughtWorker_Hediff picks the stage).
        private static object[] Mood(Hediff hediff)
        {
            List<object> thoughts = new List<object>();
            foreach (ThoughtDef thought in DefDatabase<ThoughtDef>.AllDefsListForReading.Where(each => each.hediff == hediff.def && each.stages != null && each.stages.Count > 0))
            {
                if (hediff.def.stages == null)
                {
                    continue;
                }
                int stage = Math.Min(hediff.CurStageIndex, Math.Min(hediff.def.stages.Count - 1, thought.stages.Count - 1));
                ThoughtStage at = thought.stages[stage];
                if (at == null)
                {
                    continue;
                }
                thoughts.Add(Dto.Obj(
                    Dto.Field("thought", thought.defName),
                    Dto.Field("label", string.IsNullOrEmpty(at.label) ? thought.label : at.label),
                    Dto.Field("mood", at.baseMoodEffect)));
            }
            return thoughts.Count == 0 ? null : thoughts.ToArray();
        }
    }
}
