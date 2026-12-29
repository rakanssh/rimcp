using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using RimWorld;
using RiMCP.Bridge;
using RiMCP.Read;
using Verse;

namespace RiMCP.Command
{
    // Surgery as the Operations tab of a pawn's Health tab offers it. The tab lists the recipes of
    // the pawn's race that are available now (HealthCardUtility.DrawMedOperationsTab), one per body
    // part the recipe can apply to, greys out those the recipe refuses or whose ingredients the map
    // lacks, and adds a bill to the pawn's own bill stack (HealthCardUtility.CreateSurgeryBill).
    // Here the same list is read, a bill is added from it, and queued bills are removed, moved, or
    // suspended, as the tab's bill list does.
    internal static class SurgeryService
    {

        public static BridgeResponse SetSurgery(BridgeRequest request, RouteMatch route)
        {
            SurgeryBody body = CommandUtil.ReadBody<SurgeryBody>(request);
            string mode = Validate(body);
            string requestId = CommandUtil.ValidateRequestId(body.RequestId);
            CommandContext context = CommandUtil.ContextFor(body.MapId);
            CommandUtil.RequireMap(context);
            RequestKey key = RequestKey.For("set_surgery", requestId, context.Map, route["pawnId"], mode, body.RecipeDefName, body.PartIndex, body.BillId, body.Position, body.Confirm == true, body.XenogermId);
            return CommandReceipts.Once(context, key, () => Run(context, route["pawnId"], mode, body));
        }

        // The fields each mode needs, checked before anything runs.
        internal static string Validate(SurgeryBody body)
        {
            string mode = (body.Mode ?? "").Trim().ToLowerInvariant();
            switch (mode)
            {
                case "add":
                    if (string.IsNullOrWhiteSpace(body.RecipeDefName))
                    {
                        throw new CommandException(400, "mode=add needs recipeDefName from list_surgeries.");
                    }
                    if (body.BillId != null || body.Position.HasValue)
                    {
                        throw new CommandException(400, "mode=add takes recipeDefName and partIndex, not billId or position.");
                    }
                    return mode;
                case "remove":
                case "move":
                case "suspend":
                case "resume":
                    if (string.IsNullOrWhiteSpace(body.BillId))
                    {
                        throw new CommandException(400, "mode=" + mode + " needs billId from list_surgeries or get_pawn.");
                    }
                    if (body.RecipeDefName != null || body.PartIndex.HasValue || body.XenogermId != null)
                    {
                        throw new CommandException(400, "mode=" + mode + " takes billId, not recipeDefName, partIndex or xenogermId.");
                    }
                    if ((mode == "move") != body.Position.HasValue)
                    {
                        throw new CommandException(400, mode == "move" ? "mode=move needs position, counted from 0 at the top." : "position is only for mode=move.");
                    }
                    if (body.Position.HasValue && body.Position.Value < 0)
                    {
                        throw new CommandException(400, "Field 'position' must be 0 or more.");
                    }
                    return mode;
                default:
                    throw new CommandException(400, "Field 'mode' must be add, remove, move, suspend, or resume.");
            }
        }

        internal static CommandResult Run(CommandContext context, string pawnId, string mode, SurgeryBody body)
        {
            Pawn pawn = CommandUtil.ResolveSpawnedPawn(context, pawnId);
            return mode == "add" ? Add(pawn, body) : Change(pawn, mode, body);
        }

        internal static CommandResult Add(Pawn pawn, SurgeryBody body)
        {
            string asked = "Queue surgery on " + AgentLog.Name(pawn);
            AgentLog.About(asked, pawn);
            string refusal = OperationsRefusal(pawn);
            if (refusal != null)
            {
                throw new CommandException(409, refusal);
            }
            RecipeDef recipe = DefDatabase<RecipeDef>.GetNamedSilentFail(body.RecipeDefName.Trim());
            if (recipe == null)
            {
                throw new CommandException(404, "Unknown recipe " + body.RecipeDefName + ".");
            }
            List<SurgeryOption> matches = Options(pawn).Where(option => option.Recipe == recipe).ToList();
            if (matches.Count == 0)
            {
                throw new CommandException(409, recipe.LabelCap + " is not offered for " + pawn.LabelShortCap + " now; list_surgeries lists what is.");
            }
            SurgeryOption chosen;
            if (body.PartIndex.HasValue)
            {
                chosen = matches.FirstOrDefault(option => option.Part != null && option.Part.Index == body.PartIndex.Value);
                if (chosen == null)
                {
                    throw new CommandException(409, recipe.LabelCap + " is not offered on that body part; list_surgeries gives each option's partIndex.");
                }
            }
            else if (matches.Count == 1)
            {
                chosen = matches[0];
            }
            else
            {
                throw new CommandException(400, recipe.LabelCap + " can be done on several body parts; give partIndex from list_surgeries.");
            }
            if (chosen.Reason != null)
            {
                AgentLog.Refused(asked, chosen.Reason, pawn);
                return Rejected(pawn, chosen.Reason);
            }
            if (recipe.Worker is Recipe_ImplantXenogerm)
            {
                return ImplantXenogerm(pawn, body, asked);
            }
            if (pawn.BillStack.Count >= BillStack.MaxCount)
            {
                throw new CommandException(409, pawn.LabelShortCap + " already has the maximum of " + BillStack.MaxCount + " bills.");
            }

            // The tab asks before an operation a royal title forbids, or one the recipe asks about.
            List<string> questions = new List<string>();
            if (recipe.addsHediff != null || recipe.changesHediffLevel != null)
            {
                string royal = CompRoyalImplant.CheckForViolations(pawn, recipe.addsHediff ?? recipe.changesHediffLevel, recipe.hediffLevelOffset).ToString();
                if (!string.IsNullOrWhiteSpace(royal))
                {
                    questions.Add(royal.StripTags());
                }
            }
            string confirmation = recipe.Worker.GetConfirmation(pawn).ToString();
            if (!string.IsNullOrWhiteSpace(confirmation))
            {
                questions.Add(confirmation.StripTags());
            }
            if (questions.Count > 0 && body.Confirm != true)
            {
                string why = string.Join(" ", questions.ToArray()) + " Give confirm=true to queue it anyway.";
                AgentLog.Refused(asked, why, pawn);
                return Rejected(pawn, why);
            }

            List<string> warnings = Warnings(pawn, recipe, chosen.Part);
            Bill_Medical bill = HealthCardUtility.CreateSurgeryBill(pawn, recipe, chosen.Part, null, false);
            AgentLog.Done("Queued " + chosen.Label + " on " + AgentLog.Name(pawn), pawn);
            Dictionary<string, object> data = Result(pawn, "applied");
            data["bill"] = Bill(bill, pawn.BillStack.IndexOf(bill));
            object[] rows = SurgeryStatus.Surgeons(pawn, recipe, chosen.Part, bill, SurgeryStatus.ExpectedBed(pawn));
            if (rows != null && !rows.Cast<Dictionary<string, object>>().Any(row => (bool)row["mayDo"]))
            {
                warnings.Add("No colonist may ever do this: " + string.Join("; ", rows.Cast<Dictionary<string, object>>().Select(row => ((Dictionary<string, object>)row["surgeon"])["name"] + " " + string.Join(", ", (string[])row["whyNot"])).ToArray()) + ". It stays queued and never happens; remove it with set_surgery, or change who may.");
            }
            data["warnings"] = warnings.Count == 0 ? null : warnings.ToArray();
            return new CommandResult(true, data);
        }

        // The xenogerms the selection window offers: those on the pawn's map in unfogged cells.
        internal static List<Xenogerm> Xenogerms(Pawn pawn)
        {
            Map map = pawn.MapHeld;
            return map == null ? new List<Xenogerm>() : map.listerThings.ThingsOfDef(ThingDefOf.Xenogerm).OfType<Xenogerm>().Where(each => !each.PositionHeld.Fogged(map)).ToList();
        }

        // Why Dialog_SelectXenogerm.Accept refuses this xenogerm for the pawn, or null.
        internal static string XenogermRefusal(Pawn pawn, Xenogerm xenogerm)
        {
            int metabolism = GeneUtility.MetabolismAfterImplanting(pawn, xenogerm.GeneSet);
            if (metabolism < GeneTuning.BiostatRange.TrueMin)
            {
                return "ResultingMetTooLow".Translate() + " (" + metabolism + ")";
            }
            if (xenogerm.PawnIdeoDisallowsImplanting(pawn))
            {
                return "IdeoligionForbids".Translate().ToString();
            }
            return null;
        }

        internal static object DescribeXenogerm(Pawn pawn, Xenogerm xenogerm)
        {
            string reason = XenogermRefusal(pawn, xenogerm);
            return Dto.Obj(
                Dto.Field("id", xenogerm.ThingID),
                Dto.Field("label", xenogerm.LabelCap),
                Dto.Field("genes", xenogerm.GeneSet == null ? null : xenogerm.GeneSet.GenesListForReading.Select(gene => (object)gene.defName).ToArray()),
                Dto.Field("metabolismAfter", GeneUtility.MetabolismAfterImplanting(pawn, xenogerm.GeneSet)),
                Dto.Field("available", reason == null),
                Dto.Field("reason", reason));
        }

        // As the Operations tab: the selection window's choice and checks, then Xenogerm.SetTargetPawn,
        // which asks the player to confirm before it queues the bill (and drops any earlier target's).
        internal static CommandResult ImplantXenogerm(Pawn pawn, SurgeryBody body, string asked)
        {
            List<Xenogerm> offered = Xenogerms(pawn);
            if (string.IsNullOrWhiteSpace(body.XenogermId))
            {
                throw new CommandException(400, "Implanting a xenogerm needs xenogermId: one of " + (offered.Count == 0 ? "none on this map" : string.Join(", ", offered.Select(each => each.ThingID).ToArray())) + " (list_surgeries lists them).");
            }
            Xenogerm xenogerm = offered.FirstOrDefault(each => string.Equals(each.ThingID, body.XenogermId.Trim(), StringComparison.OrdinalIgnoreCase));
            if (xenogerm == null)
            {
                throw new CommandException(404, "No xenogerm " + body.XenogermId + " the window would offer; list_surgeries lists them.");
            }
            string reason = XenogermRefusal(pawn, xenogerm);
            if (reason != null)
            {
                AgentLog.Refused(asked, reason, pawn);
                return Rejected(pawn, reason);
            }
            List<Window> before = FollowUps.Snapshot();
            xenogerm.SetTargetPawn(pawn);
            List<Window> opened = FollowUps.OpenedSince(before);
            Dialog_MessageBox box = opened.OfType<Dialog_MessageBox>().FirstOrDefault();
            if (box != null && body.Confirm == true)
            {
                Action accept = box.buttonAAction;
                box.Close(true);
                if (accept != null)
                {
                    accept();
                }
                Bill bill = pawn.BillStack.Bills.FirstOrDefault(each => each.xenogerm == xenogerm);
                AgentLog.Done("Queued implanting " + xenogerm.LabelCap + " in " + AgentLog.Name(pawn), pawn);
                Dictionary<string, object> done = Result(pawn, bill == null ? "rejected" : "applied");
                done["bill"] = bill == null ? null : Bill(bill, pawn.BillStack.IndexOf(bill));
                done["warning"] = box.text.ToString().StripTags();
                return new CommandResult(bill != null, done);
            }
            Dictionary<string, object> data = Result(pawn, "awaitingInput");
            data["reason"] = "The game asks before implanting; answer the dialog with answer_dialog, or give confirm=true.";
            FollowUps.Report(data, "set_surgery", asked, opened, selected: pawn);
            AgentLog.WhenDone("Queued implanting " + xenogerm.LabelCap + " in " + AgentLog.Name(pawn));
            return new CommandResult(false, data);
        }

        internal static CommandResult Change(Pawn pawn, string mode, SurgeryBody body)
        {
            BillStack stack = pawn.BillStack;
            Bill bill = stack == null ? null : stack.Bills.FirstOrDefault(each => each.GetUniqueLoadID() == body.BillId.Trim());
            string name = bill == null ? "a surgery bill" : "the bill '" + bill.LabelCap + "'";
            AgentLog.About(char.ToUpperInvariant(mode[0]) + mode.Substring(1) + " " + name + " on " + AgentLog.Name(pawn), pawn);
            if (bill == null)
            {
                if (mode == "remove")
                {
                    AgentLog.NoChange("No such bill on " + AgentLog.Name(pawn) + "; it is already gone", pawn);
                    return new CommandResult(false, Result(pawn, "alreadySatisfied"));
                }
                throw new CommandException(404, "No such bill on " + pawn.LabelShortCap + "; list_surgeries lists its bills.");
            }
            bool changed;
            switch (mode)
            {
                case "remove":
                    stack.Delete(bill);
                    changed = true;
                    break;
                case "move":
                    int from = stack.IndexOf(bill);
                    int to = Math.Min(body.Position.Value, stack.Count - 1);
                    stack.Reorder(bill, to - from);
                    changed = to != from;
                    break;
                default:
                    bool suspend = mode == "suspend";
                    changed = bill.suspended != suspend;
                    bill.suspended = suspend;
                    break;
            }
            if (changed)
            {
                AgentLog.Done((mode == "remove" ? "Removed " : mode == "move" ? "Moved " : mode == "suspend" ? "Suspended " : "Resumed ") + name + " on " + AgentLog.Name(pawn), pawn);
            }
            else
            {
                AgentLog.NoChange(char.ToUpperInvariant(name[0]) + name.Substring(1) + " was already so", pawn);
            }
            Dictionary<string, object> data = Result(pawn, changed ? "applied" : "alreadySatisfied");
            data["bill"] = mode == "remove" ? Dto.Obj(Dto.Field("id", bill.GetUniqueLoadID()), Dto.Field("label", bill.LabelCap.ToString()), Dto.Field("removed", true)) : Bill(bill, stack.IndexOf(bill));
            return new CommandResult(changed, data);
        }

        internal static CommandResult Rejected(Pawn pawn, string reason)
        {
            Dictionary<string, object> data = Result(pawn, "rejected");
            data["reason"] = reason;
            return new CommandResult(false, data);
        }

        internal static Dictionary<string, object> Result(Pawn pawn, string outcome)
        {
            return Dto.Obj(
                Dto.Field("pawn", SummaryDto.Pawn(pawn)),
                Dto.Field("outcome", outcome),
                Dto.Field("queued", Queued(pawn)),
                Dto.Field("queuedStatus", SurgeryStatus.Describe(pawn)));
        }

        // Whether the Health tab shows the Operations tab for this pawn (ITab_Pawn_Health.ShouldAllowOperations).
        internal static string OperationsRefusal(Pawn pawn)
        {
            if (pawn.Dead)
            {
                return pawn.LabelShortCap + " is dead.";
            }
            if (pawn.BillStack == null || !pawn.def.AllRecipes.Any(recipe => recipe.AvailableNow))
            {
                return "No operations exist for " + pawn.LabelShortCap + ".";
            }
            if (pawn.IsMutant && !pawn.mutant.Def.entitledToMedicalCare)
            {
                return pawn.LabelShortCap + " is not entitled to medical care.";
            }
            if (pawn.Faction == Faction.OfPlayer || pawn.IsPrisonerOfColony)
            {
                return null;
            }
            if (pawn.HostFaction == Faction.OfPlayer && !pawn.health.capacities.CapableOf(PawnCapacityDefOf.Moving))
            {
                return null;
            }
            if (pawn.RaceProps.IsFlesh && pawn.Faction != null && pawn.Faction.HostileTo(Faction.OfPlayer))
            {
                return "The game offers no operations on hostile pawns.";
            }
            if (!pawn.RaceProps.Humanlike && pawn.Downed)
            {
                return null;
            }
            return "The game offers operations only on the colony's own pawns, its prisoners, guests who cannot walk, and downed animals.";
        }

        // The Operations tab's list, in its order.
        internal static IEnumerable<SurgeryOption> Options(Pawn pawn)
        {
            foreach (RecipeDef recipe in pawn.def.AllRecipes)
            {
                if (!recipe.AvailableNow)
                {
                    continue;
                }
                AcceptanceReport report = recipe.Worker.AvailableReport(pawn, null);
                if (!report.Accepted && string.IsNullOrEmpty(report.Reason))
                {
                    continue;
                }
                List<ThingDef> missing = recipe.PotentiallyMissingIngredients(null, pawn.MapHeld).ToList();
                if (missing.Any(def => def.isTechHediff) || missing.Any(def => def.IsDrug) || (missing.Count > 0 && recipe.dontShowIfAnyIngredientMissing))
                {
                    continue;
                }
                if (recipe.targetsBodyPart)
                {
                    foreach (BodyPartRecord part in recipe.Worker.GetPartsToApplyOn(pawn, recipe))
                    {
                        if (recipe.AvailableOnNow(pawn, part))
                        {
                            yield return Option(pawn, recipe, part, report, missing);
                        }
                    }
                }
                else if (!pawn.health.hediffSet.HasHediff(recipe.addsHediff))
                {
                    yield return Option(pawn, recipe, null, report, missing);
                }
            }
        }

        internal static SurgeryOption Option(Pawn pawn, RecipeDef recipe, BodyPartRecord part, AcceptanceReport report, List<ThingDef> missing)
        {
            string label = recipe.Worker.GetLabelWhenUsedOn(pawn, part).CapitalizeFirst();
            if (part != null && !recipe.hideBodyPartNames)
            {
                label += " (" + part.Label + ")";
            }
            string reason = null;
            if (!report.Accepted)
            {
                reason = report.Reason.StripTags();
            }
            else if (missing.Count > 0)
            {
                reason = "Missing ingredients: " + string.Join(", ", missing.Select(def => def.label).ToArray()) + ".";
            }
            return new SurgeryOption { Recipe = recipe, Part = part, Label = label, Reason = reason, Missing = missing };
        }

        internal static object Describe(Pawn pawn, SurgeryOption option, Building_Bed bed, bool full, bool normal)
        {
            return Dto.Obj(
                Dto.Field("recipeDefName", option.Recipe.defName),
                Dto.Field("label", option.Label),
                Dto.Field("partIndex", option.Part == null ? (object)null : option.Part.Index),
                Dto.Field("part", option.Part == null ? null : option.Part.LabelCap),
                Dto.Field("available", option.Reason == null ? null : (object)false),
                Dto.Field("reason", option.Reason),
                Dto.Field("ingredients", option.Recipe.ingredients.Count == 0 ? null : option.Recipe.ingredients.Select(ingredient => ingredient.SummaryFor(option.Recipe)).ToArray()),
                Dto.Field("missingIngredients", option.Missing.Count == 0 ? null : option.Missing.Select(def => def.defName).ToArray()),
                Dto.Field("surgeons", option.Reason == null ? (full ? SurgeryStatus.Surgeons(pawn, option.Recipe, option.Part, null, bed) : SurgeryStatus.Compact(SurgeryStatus.Surgeons(pawn, option.Recipe, option.Part, null, bed), option.Recipe, normal)) : null),
                Dto.Field("xenogerms", option.Recipe.Worker is Recipe_ImplantXenogerm ? Xenogerms(pawn).Select(each => DescribeXenogerm(pawn, each)).ToArray() : null));
        }

        // What CreateSurgeryBill would tell the player on screen, returned instead.
        internal static List<string> Warnings(Pawn pawn, RecipeDef recipe, BodyPartRecord part)
        {
            List<string> warnings = new List<string>();
            Map map = pawn.MapHeld;
            if (!map.mapPawns.PawnsInFaction(Faction.OfPlayer).Where(each => each.IsFreeColonist || each.IsColonyMechPlayerControlled).Any(recipe.PawnSatisfiesSkillRequirements))
            {
                warnings.Add(("RecipeRequiresSkills".Translate(recipe.LabelCap).ToString() + " " + recipe.MinSkillString).StripTags().Trim());
            }
            if (!pawn.InBed() && pawn.RaceProps.IsFlesh)
            {
                bool humanlike = pawn.RaceProps.Humanlike;
                bool bed = map.listerBuildings.allBuildingsColonist.OfType<Building_Bed>().Any(each => RestUtility.CanUseBedEver(pawn, each.def) && (!humanlike || each.Medical));
                if (!bed)
                {
                    // Only a warning: RestUtility.FindBedFor falls back to the patient's own bed or another
                    // it may use, and the doctor operates on a patient in any bed.
                    warnings.Add((humanlike ? "MessageNoMedicalBeds" : "MessageNoAnimalBeds").Translate().ToString().StripTags() +
                        (humanlike ? " (The game's warning only: without a medical bed the patient lies down in its own bed, or another it may use, and the doctor operates there; a medical bed and a hospital room raise the success chance. queuedStatus.bed names the bed.)" : ""));
                }
            }
            if (pawn.Faction != null && !pawn.Faction.Hidden && !pawn.Faction.HostileTo(Faction.OfPlayer) && recipe.Worker.IsViolationOnPawn(pawn, part, Faction.OfPlayer))
            {
                warnings.Add("MessageMedicalOperationWillAngerFaction".Translate(pawn.HomeFaction).ToString().StripTags());
            }
            if (!MedicineAllowed(pawn, recipe))
            {
                warnings.Add("MessageWarningNoMedicineForRestriction".Translate(pawn.Named("PAWN"), MedicalCareUtility.GetLabel(pawn.playerSettings.medCare).Named("RESTRICTIONLABEL")).ToString().StripTags());
            }
            return warnings;
        }

        // HealthCardUtility.CanDoRecipeWithMedicineRestriction: a recipe that uses medicine needs
        // some on the map that the pawn's medical care allows.
        internal static bool MedicineAllowed(Pawn pawn, RecipeDef recipe)
        {
            if (pawn.playerSettings == null || !recipe.ingredients.Any(ingredient => ingredient.filter.AnyAllowedDef != null && ingredient.filter.AnyAllowedDef.IsMedicine))
            {
                return true;
            }
            MedicalCareCategory care = WorkGiver_DoBill.GetMedicalCareCategory(pawn);
            return pawn.MapHeld.listerThings.ThingsInGroup(ThingRequestGroup.Medicine)
                .Any(thing => recipe.ingredients.Any(ingredient => ingredient.filter.Allows(thing)) && care.AllowsMedicine(thing.def));
        }

        // The surgery bills queued on a pawn, top first, as get_pawn and list_surgeries show them.
        public static object[] Queued(Pawn pawn)
        {
            BillStack stack = pawn.BillStack;
            if (stack == null)
            {
                return null;
            }
            return stack.Bills.Select((bill, index) => Bill(bill, index)).ToArray();
        }

        internal static object Bill(Bill bill, int index)
        {
            Bill_Medical medical = bill as Bill_Medical;
            return Dto.Obj(
                Dto.Field("id", bill.GetUniqueLoadID()),
                Dto.Field("position", index),
                Dto.Field("label", bill.LabelCap.ToString()),
                Dto.Field("recipeDefName", bill.recipe == null ? null : bill.recipe.defName),
                Dto.Field("part", medical == null || medical.Part == null ? null : medical.Part.LabelCap),
                Dto.Field("suspended", bill.suspended ? (object)true : null));
        }

        internal sealed class SurgeryOption
        {
            public RecipeDef Recipe;
            public BodyPartRecord Part;
            public string Label;
            public string Reason;
            public List<ThingDef> Missing;
        }

        [DataContract]
        internal sealed class SurgeryBody
        {
            [DataMember(Name = "mapId")]
            public string MapId { get; set; }

            [DataMember(Name = "mode")]
            public string Mode { get; set; }

            [DataMember(Name = "recipeDefName")]
            public string RecipeDefName { get; set; }

            [DataMember(Name = "partIndex")]
            public int? PartIndex { get; set; }

            [DataMember(Name = "billId")]
            public string BillId { get; set; }

            [DataMember(Name = "position")]
            public int? Position { get; set; }

            [DataMember(Name = "xenogermId")]
            public string XenogermId { get; set; }

            [DataMember(Name = "confirm")]
            public bool? Confirm { get; set; }

            [DataMember(Name = "requestId")]
            public string RequestId { get; set; }
        }
    }
}
