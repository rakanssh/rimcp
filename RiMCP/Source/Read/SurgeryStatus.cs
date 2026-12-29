using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RiMCP.Bridge;
using RiMCP.Command;
using Verse;

namespace RiMCP.Read
{
    // Why a queued operation is or is not being done now, and its odds, as the game decides them.
    //
    // A doctor does a surgery bill only on a patient in bed (Pawn.CurrentlyUsableForBills: InBed, else
    // "not surgery ready"). The patient lies down for it by itself through Patient work: the
    // non-emergency WorkGiver_PatientGoToBedTreatment, when HealthAIUtility.ShouldSeekMedicalRestUrgent
    // holds, which includes ShouldHaveSurgeryDoneNow: a bill that should be done now and
    // WorkGiver_PatientGoToBedTreatment.AnyAvailableDoctorFor: another player pawn (humanlike or
    // colony mech) that is not downed, awake, not in bed, not in a mental state, not a prisoner, has
    // Doctor work on, can manipulate, and can reach the patient. So the patient goes only when it gets
    // to Patient in its work order, and only while a doctor is up. It takes the bed
    // RestUtility.FindBedFor gives: a medical bed first, else its own bed, else another it may use.
    // The doctor brings the most potent medicine the patient's medical care allows and it can reach
    // (WorkGiver_DoBill.AddEveryMedicineToRelevantThings), and the outcome comes from the recipe's
    // SurgeryOutcomeEffectDef comps: surgeon, bed and room, medicine, recipe, inspiration, clamp.
    internal static class SurgeryStatus
    {
        public static object WhyNotNow(Pawn patient)
        {
            Dictionary<string, object> status = Describe(patient);
            object why;
            return status != null && status.TryGetValue("whyNotNow", out why) ? why : null;
        }

        public static Dictionary<string, object> Describe(Pawn patient, bool full = false)
        {
            BillStack bills = patient.health == null ? null : patient.health.surgeryBills;
            if (bills == null || bills.Count == 0)
            {
                return null;
            }
            List<string> waiting = new List<string>();
            bool shouldDo = bills.AnyShouldDoNow;
            bool inBed = patient.InBed();
            bool doctor = WorkGiver_PatientGoToBedTreatment.AnyAvailableDoctorFor(patient);
            if (!shouldDo)
            {
                waiting.Add("every queued operation is suspended or not to be done now.");
            }
            if (!doctor)
            {
                waiting.Add("no doctor is available now (the patient lies down for an operation only while one is): " + string.Join("; ", DoctorProblems(patient).ToArray()) + ".");
            }
            Building_Bed bed = inBed ? patient.CurrentBed() : SafeFindBed(patient);
            if (!inBed)
            {
                if (patient.Downed)
                {
                    waiting.Add(AgentLog.Name(patient) + " is downed: a colonist must carry it to a bed (rescue) first.");
                }
                else if (patient.Drafted)
                {
                    waiting.Add(AgentLog.Name(patient) + " is drafted.");
                }
                else if (patient.InMentalState)
                {
                    waiting.Add(AgentLog.Name(patient) + " is in a mental state.");
                }
                else
                {
                    string patientWork = PatientWork(patient);
                    if (patientWork != null)
                    {
                        waiting.Add(patientWork);
                    }
                }
                if (bed == null)
                {
                    waiting.Add("no bed " + AgentLog.Name(patient) + " can use (it takes a medical bed first, else its own bed, else another free bed it may use).");
                }
            }
            List<object> bills_ = new List<object>();
            List<string> undoable = new List<string>();
            List<string> doable = new List<string>();
            for (int i = 0; i < bills.Count; i++)
            {
                Bill_Medical bill = bills[i] as Bill_Medical;
                if (bill == null)
                {
                    continue;
                }
                List<string> missing = Ingredients(patient, bill);
                object[] rows = Surgeons(patient, bill.recipe, bill.Part, bill, bed);
                bool anyMay = rows != null && rows.Cast<Dictionary<string, object>>().Any(row => (bool)row["mayDo"]);
                if (!anyMay)
                {
                    undoable.Add(bill.LabelCap.ToString());
                    waiting.Add(bill.LabelCap.ToString() + ": no colonist may ever do it" + (rows == null || rows.Length == 0 ? " (no colonists)" : ": " + string.Join("; ", rows.Cast<Dictionary<string, object>>().Select(row => ((Dictionary<string, object>)row["surgeon"])["name"] + " " + string.Join(", ", (string[])row["whyNot"])).ToArray())) + ". Remove it, or change who may (an ideoligion's precept, Doctor work, the bill's restrictions).");
                }
                else if (shouldDo)
                {
                    doable.Add(bill.LabelCap.ToString());
                }
                bills_.Add(Dto.Obj(
                    Dto.Field("mayBeDone", anyMay),
                    Dto.Field("id", bill.GetUniqueLoadID()),
                    Dto.Field("label", bill.LabelCap.ToString()),
                    Dto.Field("ingredients", missing.Count == 0 ? null : missing.ToArray()),
                    Dto.Field("surgeons", full ? rows : Compact(rows, bill.recipe))));
                waiting.AddRange(missing.Select(line => bill.LabelCap.ToString() + ": " + line));
            }
            bool ready = shouldDo && doctor && waiting.Count == 0;
            bool noneMay = undoable.Count > 0 && doable.Count == 0;
            return Dto.Obj(
                Dto.Field("state", noneMay ? "noDoctorMayDoThis" : inBed ? (doctor && shouldDo ? "inBedWaitingForDoctor" : "inBed") : ready ? "willLieDownWhenPatientWorkComesUp" : "notGoingToBed"),
                Dto.Field("whyNotNow", waiting.Count == 0 ? null : waiting.ToArray()),
                // WorkGiver_DoBill goes down the bills and skips one the doctor may not start, so
                // an undoable bill does not hold up those below it.
                Dto.Field("skipped", undoable.Count > 0 && doable.Count > 0 ? "The doctor skips " + string.Join(", ", undoable.ToArray()) + ", which no colonist may do, and takes " + string.Join(", ", doable.ToArray()) + ": a bill nobody may do does not block the others." : null),
                Dto.Field("bed", bed == null ? null : Bed(patient, bed)),
                Dto.Field("bills", bills_.ToArray()));
        }

        public static Building_Bed ExpectedBed(Pawn patient)
        {
            return patient.InBed() ? patient.CurrentBed() : SafeFindBed(patient);
        }

        private static Building_Bed SafeFindBed(Pawn patient)
        {
            try
            {
                return patient.Spawned ? RestUtility.FindBedFor(patient) : null;
            }
            catch
            {
                return null;
            }
        }

        private static object Bed(Pawn patient, Building_Bed bed)
        {
            return Dto.Obj(
                Dto.Field("id", ReadUtil.ThingId(bed)),
                Dto.Field("label", bed.LabelShortCap.StripTags()),
                Dto.Field("position", ReadUtil.Cell(bed.Position)),
                Dto.Field("medical", bed.Medical),
                Dto.Field("own", patient.ownership != null && patient.ownership.OwnedBed == bed),
                Dto.Field("surgerySuccessChanceFactor", BedBreakdown(bed)));
        }

        // The patient's Patient work and what comes before it in its work order.
        private static string PatientWork(Pawn patient)
        {
            WorkTypeDef work = DefDatabase<WorkTypeDef>.GetNamedSilentFail("Patient");
            if (work == null || patient.workSettings == null || !patient.workSettings.EverWork)
            {
                return null;
            }
            string name = AgentLog.Name(patient);
            if (patient.WorkTypeIsDisabled(work) || patient.workSettings.GetPriority(work) == 0)
            {
                return name + "'s Patient work is off, so it never lies down for an operation by itself: turn it on with set_pawn_work_priority.";
            }
            string[] order = WorkReadService.WorkOrder(patient) ?? new string[0];
            int at = Array.IndexOf(order, work.defName);
            if (at <= 0)
            {
                return null;
            }
            string[] ahead = order.Take(at).Select(defName => ReadUtil.DefLabel(DefDatabase<WorkTypeDef>.GetNamed(defName))).ToArray();
            return name + " looks for Patient work (priority " + patient.workSettings.GetPriority(work) + ") only after " + string.Join(", ", ahead.Take(8).ToArray()) + (ahead.Length > 8 ? " and " + (ahead.Length - 8) + " more" : "") +
                "; while any of those has work it will not lie down for the operation. Set Patient to 1 (set_pawn_work_priority) to have it go now.";
        }

        // Why each colonist is not an available doctor, in AnyAvailableDoctorFor's order.
        private static List<string> DoctorProblems(Pawn patient)
        {
            List<string> problems = new List<string>();
            Map map = patient.MapHeld;
            if (map == null)
            {
                problems.Add("the patient is not on a map");
                return problems;
            }
            foreach (Pawn pawn in map.mapPawns.SpawnedPawnsInFaction(Faction.OfPlayer))
            {
                if (pawn == patient || !pawn.RaceProps.Humanlike && !pawn.IsColonyMechPlayerControlled)
                {
                    continue;
                }
                string why = pawn.Downed ? "downed"
                    : !pawn.Awake() ? "asleep"
                    : pawn.InBed() ? "in bed"
                    : pawn.InMentalState ? "in a mental state"
                    : pawn.IsPrisoner ? "a prisoner"
                    : pawn.workSettings == null || !pawn.workSettings.EverWork || !pawn.workSettings.WorkIsActive(WorkTypeDefOf.Doctor) ? "Doctor work off"
                    : !pawn.health.capacities.CapableOf(PawnCapacityDefOf.Manipulation) ? "cannot manipulate"
                    : !pawn.CanReach(patient, Verse.AI.PathEndMode.Touch, Danger.Deadly) ? "cannot reach the patient"
                    : null;
                if (why != null)
                {
                    problems.Add(AgentLog.Name(pawn) + " " + why);
                }
            }
            if (problems.Count == 0)
            {
                problems.Add("the colony has no one else who could be a doctor");
            }
            return problems;
        }

        // The ingredients the map lacks for a bill, or has only forbidden or not allowed by the
        // patient's medical care.
        private static List<string> Ingredients(Pawn patient, Bill_Medical bill)
        {
            List<string> lines = new List<string>();
            Map map = patient.MapHeld;
            if (map == null || bill.recipe == null)
            {
                return lines;
            }
            MedicalCareCategory care = WorkGiver_DoBill.GetMedicalCareCategory(patient);
            foreach (IngredientCount ingredient in bill.recipe.ingredients)
            {
                float need = ingredient.GetBaseCount();
                List<Thing> matching = map.listerThings.ThingsInGroup(ThingRequestGroup.HaulableEver)
                    .Where(thing => ingredient.filter.Allows(thing) && bill.ingredientFilter.Allows(thing) && !thing.Position.Fogged(map)).ToList();
                bool medicine = matching.Any(thing => thing.def.IsMedicine);
                float usable = matching.Where(thing => !thing.IsForbidden(Faction.OfPlayer) && (!thing.def.IsMedicine || care.AllowsMedicine(thing.def))).Sum(thing => (float)thing.stackCount);
                if (usable >= need)
                {
                    continue;
                }
                float forbidden = matching.Where(thing => thing.IsForbidden(Faction.OfPlayer)).Sum(thing => (float)thing.stackCount);
                float notAllowed = matching.Where(thing => thing.def.IsMedicine && !care.AllowsMedicine(thing.def) && !thing.IsForbidden(Faction.OfPlayer)).Sum(thing => (float)thing.stackCount);
                string line = "needs " + need + " " + ingredient.filter.Summary + ", has " + usable + " usable";
                if (forbidden > 0)
                {
                    line += ", " + forbidden + " forbidden";
                }
                if (medicine && notAllowed > 0)
                {
                    line += ", " + notAllowed + " that its medical care (" + MedicalCareUtility.GetLabel(care) + ") does not allow";
                }
                lines.Add(line + ".");
            }
            return lines;
        }

        // Each colonist who could do the operation, best chance first, with the medicine they would
        // bring and the factors.
        public static object[] Surgeons(Pawn patient, RecipeDef recipe, BodyPartRecord part, Bill bill, Building_Bed bed)
        {
            Map map = patient.MapHeld;
            if (map == null || recipe == null)
            {
                return null;
            }
            List<object> rows = new List<object>();
            foreach (Pawn surgeon in map.mapPawns.SpawnedPawnsInFaction(Faction.OfPlayer)
                .Where(pawn => pawn != patient && (pawn.RaceProps.Humanlike || pawn.IsColonyMechPlayerControlled) && pawn.workSettings != null && pawn.workSettings.EverWork))
            {
                List<string> whyNot = WhyNotSurgeon(surgeon, patient, recipe, bill);
                if (surgeon.WorkTypeIsDisabled(WorkTypeDefOf.Doctor))
                {
                    rows.Add(Dto.Obj(
                        Dto.Field("surgeon", SummaryDto.Pawn(surgeon)),
                        Dto.Field("mayDo", false),
                        Dto.Field("whyNot", whyNot.ToArray())));
                    continue;
                }
                Thing medicine = Medicine(patient, surgeon, recipe, bill);
                List<object> factors = new List<object>();
                float? chance = Chance(patient, surgeon, recipe, part, bill, bed, medicine, factors);
                rows.Add(Dto.Obj(
                    Dto.Field("surgeon", SummaryDto.Pawn(surgeon)),
                    Dto.Field("mayDo", whyNot.Count == 0),
                    Dto.Field("whyNot", whyNot.Count == 0 ? null : whyNot.ToArray()),
                    Dto.Field("doctorWorkOn", surgeon.workSettings.WorkIsActive(WorkTypeDefOf.Doctor)),
                    Dto.Field("meetsSkill", recipe.PawnSatisfiesSkillRequirements(surgeon)),
                    Dto.Field("successChance", chance),
                    Dto.Field("medicine", medicine == null ? null : medicine.def.defName),
                    Dto.Field("whyNotBetterMedicine", WhyNotBetter(patient, surgeon, recipe, bill, medicine)),
                    Dto.Field("factors", factors.Count == 0 ? null : factors.ToArray())));
            }
            // Those who may do it first, best chance first.
            return rows.Cast<Dictionary<string, object>>()
                .OrderByDescending(row => (bool)row["mayDo"])
                .ThenByDescending(row => row.ContainsKey("successChance") ? (float)row["successChance"] : 2f)
                .Cast<object>().ToArray();
        }

        // Why this colonist may never carry the operation out, by the checks the Doctor work giver
        // makes (WorkGiver_DoBill.StartOrResumeBillJob): doctoring disabled or off, the bill's own
        // restrictions (Bill.PawnAllowedToStartAnew), the doer's ideoligion for administering a drug
        // (Bill_Medical.PawnAllowedToStartAnew: AdministeredDrug, AdministeredHardDrug,
        // AdministeredRecreationalDrug), the recipe's skill, and a surgery on a fellow member of the
        // doer's home or mini faction. Empty when it may.
        public static List<string> WhyNotSurgeon(Pawn surgeon, Pawn patient, RecipeDef recipe, Bill bill)
        {
            List<string> why = new List<string>();
            if (surgeon.WorkTypeIsDisabled(WorkTypeDefOf.Doctor))
            {
                why.Add("will never do doctoring");
                return why;
            }
            if (surgeon.workSettings != null && !surgeon.workSettings.WorkIsActive(WorkTypeDefOf.Doctor))
            {
                why.Add("Doctor work is off");
            }
            if (bill != null)
            {
                if (bill.PawnRestriction != null && bill.PawnRestriction != surgeon)
                {
                    why.Add("the bill is restricted to " + AgentLog.Name(bill.PawnRestriction));
                }
                else if (bill.SlavesOnly && !surgeon.IsSlave)
                {
                    why.Add("the bill is for slaves only");
                }
                else if (bill.MechsOnly && !surgeon.IsColonyMechPlayerControlled)
                {
                    why.Add("the bill is for mechanoids only");
                }
                else if (bill.NonMechsOnly && surgeon.IsColonyMechPlayerControlled)
                {
                    why.Add("the bill is for non-mechanoids only");
                }
                else if (recipe.workSkill != null && surgeon.skills != null)
                {
                    int level = surgeon.skills.GetSkill(recipe.workSkill).Level;
                    if (level < bill.allowedSkillRange.min || level > bill.allowedSkillRange.max)
                    {
                        why.Add(recipe.workSkill.LabelCap + " " + level + " is outside the bill's allowed range " + bill.allowedSkillRange.min + "-" + bill.allowedSkillRange.max);
                    }
                }
            }
            why.AddRange(IdeoForbids(surgeon, recipe));
            SkillRequirement skill = recipe.FirstSkillRequirementPawnDoesntSatisfy(surgeon);
            if (skill != null)
            {
                why.Add("needs " + skill.skill.LabelCap + " " + skill.minLevel + " (has " + (surgeon.skills == null ? 0 : surgeon.skills.GetSkill(skill.skill).Level) + ")");
            }
            Bill_Medical medical = bill as Bill_Medical;
            try
            {
                if (medical != null && medical.IsSurgeryViolationOnExtraFactionMember(surgeon))
                {
                    why.Add("it would harm a fellow member of " + AgentLog.Name(surgeon) + "'s own faction");
                }
            }
            catch (Exception)
            {
            }
            return why;
        }

        // The doer's ideoligion against administering the recipe's drug, as Bill_Medical checks it,
        // naming the precept that refuses.
        public static List<string> IdeoForbids(Pawn doer, RecipeDef recipe)
        {
            List<string> why = new List<string>();
            ThingDef drug = AdministeredDrug(recipe);
            if (drug == null)
            {
                return why;
            }
            List<HistoryEventDef> events = new List<HistoryEventDef>();
            if (drug.IsDrug)
            {
                events.Add(HistoryEventDefOf.AdministeredDrug);
            }
            if (drug.IsDrug && drug.ingestible.drugCategory == DrugCategory.Hard)
            {
                events.Add(HistoryEventDefOf.AdministeredHardDrug);
            }
            if (drug.IsNonMedicalDrug)
            {
                events.Add(HistoryEventDefOf.AdministeredRecreationalDrug);
            }
            foreach (HistoryEventDef ev in events)
            {
                string precept = Unwilling(ev, doer);
                if (precept != null)
                {
                    why.Add("ideoligion forbids (" + precept + ")");
                    break;
                }
            }
            return why;
        }

        // The drug an Administer recipe gives, as Bill_Medical reads it; null for other recipes.
        public static ThingDef AdministeredDrug(RecipeDef recipe)
        {
            if (recipe == null || !(recipe.Worker is Recipe_AdministerIngestible) || recipe.ingredients == null || recipe.ingredients.Count == 0)
            {
                return null;
            }
            ThingDef def = recipe.ingredients[0].filter.BestThingRequest.singleDef;
            return def != null && def.ingestible != null ? def : null;
        }

        // Null when the pawn's ideoligion lets it do this (IdeoUtility.DoerWillingToDo); otherwise
        // the precept that refuses, by its label and def.
        public static string Unwilling(HistoryEventDef def, Pawn doer)
        {
            HistoryEvent ev = new HistoryEvent(def, doer.Named(HistoryEventArgsNames.Doer));
            if (doer.Ideo == null || ev.DoerWillingToDo())
            {
                return null;
            }
            foreach (Precept precept in doer.Ideo.PreceptsListForReading)
            {
                if (precept.def.comps.Any(comp => !comp.MemberWillingToDo(ev)))
                {
                    return precept.def.issue != null ? precept.def.issue.LabelCap + ": " + precept.LabelCap + " (" + precept.def.defName + ")" : precept.LabelCap + " (" + precept.def.defName + ")";
                }
            }
            return doer.Ideo.name;
        }

        private static Thing Medicine(Pawn patient, Pawn surgeon, RecipeDef recipe, Bill bill)
        {
            if (!recipe.ingredients.Any(ingredient => ingredient.IsFixedIngredient ? ingredient.FixedIngredient.IsMedicine : ingredient.filter.AllowedThingDefs.Any(def => def.IsMedicine)))
            {
                return null;
            }
            MedicalCareCategory care = WorkGiver_DoBill.GetMedicalCareCategory(patient);
            return patient.MapHeld.listerThings.ThingsInGroup(ThingRequestGroup.Medicine)
                .Where(thing => care.AllowsMedicine(thing.def) && !thing.IsForbidden(surgeon) && recipe.ingredients.Any(ingredient => ingredient.filter.Allows(thing)) && (bill == null || bill.ingredientFilter.Allows(thing)) && surgeon.CanReach(thing, Verse.AI.PathEndMode.ClosestTouch, Danger.Deadly))
                .OrderByDescending(thing => thing.GetStatValue(StatDefOf.MedicalPotency))
                .ThenBy(thing => thing.Position.DistanceToSquared(patient.PositionHeld))
                .FirstOrDefault();
        }

        // Why each better medicine the patient's care allows is not the one brought: none on the map,
        // only in pawns' inventories, forbidden, not allowed by the bill, or out of the surgeon's reach.
        private static string[] WhyNotBetter(Pawn patient, Pawn surgeon, RecipeDef recipe, Bill bill, Thing chosen)
        {
            if (!recipe.ingredients.Any(ingredient => ingredient.filter.AllowedThingDefs.Any(def => def.IsMedicine)))
            {
                return null;
            }
            Map map = patient.MapHeld;
            MedicalCareCategory care = WorkGiver_DoBill.GetMedicalCareCategory(patient);
            float chosenPotency = chosen == null ? -1f : chosen.GetStatValue(StatDefOf.MedicalPotency);
            List<string> lines = new List<string>();
            foreach (ThingDef def in DefDatabase<ThingDef>.AllDefsListForReading.Where(def => def.IsMedicine && care.AllowsMedicine(def) && recipe.ingredients.Any(ingredient => ingredient.filter.Allows(def)) && def.GetStatValueAbstract(StatDefOf.MedicalPotency) > chosenPotency + 0.001f))
            {
                // Only stacks the player can see: one spawned under fog is not counted, by Lookup's fog
                // rule, and one sealed in a container is not spawned, so the lister never has it.
                List<Thing> onMap = map.listerThings.ThingsOfDef(def).Where(thing => Lookup.Visible(thing, map)).ToList();
                int held = map.mapPawns.AllPawnsSpawned.Where(pawn => pawn.inventory != null && Lookup.Visible(pawn, map)).Sum(pawn => pawn.inventory.innerContainer.TotalStackCountOfDef(def));
                List<Thing> allowed = onMap.Where(thing => !thing.IsForbidden(surgeon)).ToList();
                bool billAllows = bill == null || bill.ingredientFilter.Allows(def);
                // Pathing only when it decides the answer.
                bool reachable = allowed.Count == 0 || !billAllows || allowed.Any(thing => surgeon.CanReach(thing, Verse.AI.PathEndMode.ClosestTouch, Danger.Deadly));
                string why = MedicineWhy(onMap.Count, onMap.Sum(thing => thing.stackCount), allowed.Count, held, billAllows, reachable, AgentLog.Name(surgeon));
                if (why != null)
                {
                    lines.Add(def.label + ": " + why);
                }
            }
            return lines.Count == 0 ? null : lines.ToArray();
        }

        // Why a doctor does not bring a better medicine, from what the player can see of it: the
        // visible stacks and their count, how many of those are not forbidden to the doctor, the
        // count carried by visible pawns, and whether the bill allows it and the doctor reaches one.
        // Null when nothing stops it. "All forbidden" needs at least one visible stack.
        internal static string MedicineWhy(int stacks, int count, int allowedStacks, int held, bool billAllows, bool reachable, string doctor)
        {
            if (stacks == 0)
            {
                return held > 0 ? "only in pawns' inventories (" + held + "), which a doctor does not take from" : "none on the map";
            }
            if (!billAllows)
            {
                return "the bill's ingredient filter does not allow it";
            }
            if (allowedStacks == 0)
            {
                return "all of it is forbidden (" + count + " in " + stacks + (stacks == 1 ? " stack)" : " stacks)");
            }
            return reachable ? null : doctor + " cannot reach any";
        }

        private static bool ConsumedMedicine(Bill bill)
        {
            Bill_Medical medical = bill as Bill_Medical;
            return medical != null && medical.consumedMedicine != null && medical.consumedMedicine.Count > 0;
        }

        // Compact: the best surgeon and chance, each surgeon's chance, and the recipe's own factor.
        public static object Compact(object[] rows, RecipeDef recipe, bool chances = true)
        {
            if (rows == null || rows.Length == 0)
            {
                return null;
            }
            Dictionary<string, object> best = (Dictionary<string, object>)rows[0];
            if (!(bool)best["mayDo"])
            {
                return Dto.Obj(
                    Dto.Field("nobodyMayDo", true),
                    Dto.Field("whyNot", rows.Cast<Dictionary<string, object>>().Select(row => (object)(((Dictionary<string, object>)row["surgeon"])["name"] + ": " + string.Join("; ", (string[])row["whyNot"]))).ToArray()));
            }
            // An operation without an outcome effect, such as administering a drug, has no success roll
            // (Recipe_Surgery.CheckSurgeryFail returns false; Recipe_AdministerIngestible never calls it),
            // and its 99999 success factor is only a marker.
            bool rolls = recipe.surgeryOutcomeEffect != null;
            if (!rolls)
            {
                return Dto.Obj(
                    Dto.Field("cannotFail", true),
                    Dto.Field("best", Dto.Obj(
                        Dto.Field("surgeon", ((Dictionary<string, object>)best["surgeon"])["name"]),
                        Dto.Field("medicine", best.ContainsKey("medicine") ? best["medicine"] : null))),
                    Dto.Field("mayDo", rows.Cast<Dictionary<string, object>>().Select(row => (object)(((Dictionary<string, object>)row["surgeon"])["name"] + ((bool)row["mayDo"] ? "" : " may not: " + string.Join("; ", (string[])row["whyNot"])))).ToArray()));
            }
            return Dto.Obj(
                Dto.Field("best", Dto.Obj(
                    Dto.Field("surgeon", ((Dictionary<string, object>)best["surgeon"])["name"]),
                    Dto.Field("chance", best.ContainsKey("successChance") ? best["successChance"] : null),
                    // Without chances (list_surgeries' summary) the medicine is given once per
                    // surgeon in surgeons, not again for every operation.
                    Dto.Field("medicine", chances && best.ContainsKey("medicine") ? best["medicine"] : null),
                    Dto.Field("whyNotBetterMedicine", chances && best.ContainsKey("whyNotBetterMedicine") ? best["whyNotBetterMedicine"] : null))),
                Dto.Field("chances", rows.Length < 2 || !chances ? null : rows.Cast<Dictionary<string, object>>().Select(row => (object)(((Dictionary<string, object>)row["surgeon"])["name"] + " " + ((bool)row["mayDo"] ? (row.ContainsKey("successChance") ? row["successChance"] : "(no chance roll)") : "may not: " + string.Join("; ", (string[])row["whyNot"])))).ToArray()),
                Dto.Field("recipeFactor", Math.Abs(recipe.surgerySuccessChanceFactor - 1f) > 0.0001f ? (object)recipe.surgerySuccessChanceFactor : null));
        }

        // The factors that are the same for every operation: per surgeon all but the recipe's own.
        public static object SharedFactors(object[] rows)
        {
            if (rows == null)
            {
                return null;
            }
            return rows.Cast<Dictionary<string, object>>().Select(row => (object)Dto.Obj(
                Dto.Field("surgeon", row["surgeon"]),
                Dto.Field("doctorWorkOn", row.ContainsKey("doctorWorkOn") ? row["doctorWorkOn"] : null),
                Dto.Field("whyNot", row.ContainsKey("whyNot") ? row["whyNot"] : null),
                Dto.Field("meetsSkill", row.ContainsKey("meetsSkill") ? row["meetsSkill"] : null),
                Dto.Field("medicine", row.ContainsKey("medicine") ? row["medicine"] : null),
                Dto.Field("whyNotBetterMedicine", row.ContainsKey("whyNotBetterMedicine") ? row["whyNotBetterMedicine"] : null),
                Dto.Field("factors", row.ContainsKey("factors") && row["factors"] != null ? ((object[])row["factors"]).Cast<Dictionary<string, object>>()
                    .Where(factor => (string)factor["factor"] != "RecipeSuccessChance" && (string)factor["factor"] != "ClampToRange")
                    .Select(factor => (object)(factor["factor"] + (factor.ContainsKey("times") ? " x" + factor["times"] : " " + factor["from"] + " to " + factor["to"]))).ToArray() : null))).ToArray();
        }

        // The bed's SurgerySuccessChanceFactor as the stat builds it: its own base (bed def, stuff),
        // then each StatPart (room cleanliness, light, outdoors, quality), with the cheapest fixes
        // where a part is below what it can be.
        public static object BedBreakdown(Building_Bed bed)
        {
            StatDef stat = StatDefOf.SurgerySuccessChanceFactor;
            StatRequest request = StatRequest.For(bed);
            float value = stat.Worker.GetValueUnfinalized(request, true);
            List<object> parts = new List<object> { Dto.Obj(Dto.Field("part", "bed base (" + bed.def.label + ")"), Dto.Field("value", (float)Math.Round(value, 3))) };
            List<string> fixes = new List<string>();
            if (value < 1.1f - 0.001f)
            {
                ThingDef hospital = DefDatabase<ThingDef>.GetNamedSilentFail("HospitalBed");
                fixes.Add("a hospital bed has base 1.1" + (hospital != null && hospital.researchPrerequisites != null && hospital.researchPrerequisites.Any(project => !project.IsFinished) ? " (needs research: " + string.Join(", ", hospital.researchPrerequisites.Where(project => !project.IsFinished).Select(project => project.label).ToArray()) + ")" : "") + "; a normal bed 1.0, a sleeping spot or bedroll 0.7");
            }
            if (stat.parts != null)
            {
                foreach (StatPart part in stat.parts)
                {
                    float before = value;
                    part.TransformValue(request, ref value);
                    if (Math.Abs(value - before) < 0.0001f)
                    {
                        continue;
                    }
                    float times = before > 0.0001f ? value / before : 0f;
                    string label = part is StatPart_Glow ? "light at the bed" : part is StatPart_RoomStat ? "room cleanliness" : part is StatPart_Outdoors ? "outdoors" : part is StatPart_Quality ? "bed quality" : part.GetType().Name;
                    parts.Add(Dto.Obj(Dto.Field("part", label), Dto.Field("times", (float)Math.Round(times, 3))));
                    if (part is StatPart_Glow && times < 0.999f)
                    {
                        fixes.Add("light: " + Math.Round(bed.Map.glowGrid.GroundGlowAt(bed.Position) * 100f) + "% at the bed now; 50% or more removes the x" + Math.Round(times, 2) + " (a lamp nearby; at night an unlit room drops to x0.75)");
                    }
                    if (part is StatPart_RoomStat && times < 0.999f)
                    {
                        Room room = bed.GetRoom();
                        fixes.Add("cleanliness: the room is at " + (room == null ? "?" : Math.Round(room.GetStat(RoomStatDefOf.Cleanliness), 2).ToString()) + "; 0 gives x1.0, 1 x1.10, 5 x1.15 (clean it, sterile tiles)");
                    }
                    if (part is StatPart_Outdoors && times < 0.999f)
                    {
                        fixes.Add("indoors: a roofed room removes the x0.85");
                    }
                }
            }
            return Dto.Obj(
                Dto.Field("factor", (float)Math.Round(bed.GetStatValue(stat), 3)),
                Dto.Field("parts", parts.ToArray()),
                Dto.Field("fixes", fixes.Count == 0 ? null : fixes.ToArray()));
        }

        // The recipe's SurgeryOutcomeEffectDef comps in order, as GetQuality applies them. A patient
        // not yet in bed is given the bed it would take.
        private static float? Chance(Pawn patient, Pawn surgeon, RecipeDef recipe, BodyPartRecord part, Bill bill, Building_Bed bed, Thing medicine, List<object> factors)
        {
            SurgeryOutcomeEffectDef effect = recipe.surgeryOutcomeEffect;
            if (effect == null)
            {
                return null;
            }
            List<Thing> ingredients = medicine == null ? new List<Thing>() : new List<Thing> { medicine };
            float quality = 1f;
            try
            {
                if (effect.comps != null)
                {
                    foreach (SurgeryOutcomeComp comp in effect.comps)
                    {
                        float before = quality;
                        if (comp is SurgeryOutcomeComp_BedAndRoomQuality && !patient.InBed())
                        {
                            if (recipe.surgeryIgnoreEnvironment || bed == null)
                            {
                                continue;
                            }
                            quality *= bed.GetStatValue(StatDefOf.SurgerySuccessChanceFactor);
                        }
                        else if (comp is SurgeryOutcomeComp_MedicineQuality && !ConsumedMedicine(bill))
                        {
                            // The comp reads Bill_Medical.consumedMedicine, which is empty until the
                            // doctor uses the medicine, and counts as potency 1 without it; the
                            // chance the operation will have is with the medicine the doctor brings.
                            if (medicine != null && comp.Affects(recipe, surgeon, patient, part))
                            {
                                quality *= ((SurgeryOutcomeComp_MedicineQuality)comp).curve.Evaluate(medicine.def.GetStatValueAbstract(StatDefOf.MedicalPotency));
                            }
                        }
                        else if (comp.Affects(recipe, surgeon, patient, part))
                        {
                            comp.AffectQuality(recipe, surgeon, patient, ingredients, part, bill, ref quality);
                        }
                        if (Math.Abs(quality - before) > 0.0001f)
                        {
                            factors.Add(Dto.Obj(
                                Dto.Field("factor", comp.GetType().Name.Replace("SurgeryOutcomeComp_", "")),
                                Dto.Field("times", before > 0.0001f && !(comp is SurgeryOutcomeComp_ClampToRange) ? (object)(float)Math.Round(quality / before, 3) : null),
                                Dto.Field("from", (float)Math.Round(before, 3)),
                                Dto.Field("to", (float)Math.Round(quality, 3))));
                        }
                    }
                }
            }
            catch (Exception)
            {
                return null;
            }
            return (float)Math.Round(quality, 3);
        }
    }
}
