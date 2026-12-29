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
    internal static class AnimalCommandService
    {
        public static BridgeResponse SetDesignation(BridgeRequest request, RouteMatch route)
        {
            string pawnId = route["pawnId"];
            SetAnimalDesignationBody body = CommandUtil.ReadBody<SetAnimalDesignationBody>(request);
            string action = NormalizeAction(body.Action);

            CommandContext context = CommandUtil.ContextFor(body.MapId);
            CommandUtil.RequireMap(context);

            Pawn pawn = CommandUtil.ResolveSpawnedPawn(context, pawnId);
            string animalOrder = action == "none" ? "Clear the orders on " + AgentLog.Name(pawn) : "Mark " + AgentLog.Name(pawn) + " to " + action;
            AgentLog.About(animalOrder, pawn);
            CommandUtil.RequireAnimal(pawn);

            DesignationDef target = DesignationForAction(action);
            ValidateDesignationAction(context.Map, pawn, action);

            List<DesignationDef> previous = CurrentAnimalDesignations(context.Map, pawn);
            bool hadTarget = target != null && previous.Contains(target);
            bool hadOnlyTarget = target != null && hadTarget && previous.Count == 1;
            bool changed = target == null ? previous.Count > 0 : !hadOnlyTarget;

            if (changed)
            {
                RemoveAnimalDesignations(context.Map, pawn);
                if (target != null)
                {
                    context.Map.designationManager.AddDesignation(new Designation(new LocalTargetInfo(pawn), target, null));
                }
                if (target == DesignationDefOf.Slaughter)
                {
                    // Designator_Slaughter cancels a pending release to the wild.
                    context.Map.designationManager.TryRemoveDesignationOn(pawn, DesignationDefOf.ReleaseAnimalToWild);
                }
                AgentLog.Done(target == null ? "Cleared the orders on " + AgentLog.Name(pawn) : "Marked " + AgentLog.Name(pawn) + " to " + action, pawn);
            }
            else
            {
                AgentLog.NoChange(target == null ? AgentLog.Name(pawn) + " had no orders" : AgentLog.Name(pawn) + " was already marked to " + action, pawn);
            }

            return CommandEnvelope.Ok(context, changed, Dto.Obj(
                Dto.Field("pawn", CommandUtil.PawnSummary(pawn)),
                Dto.Field("previousDesignations", previous.Select(def => def.defName).ToArray()),
                Dto.Field("designation", CurrentAnimalDesignation(context.Map, pawn))));
        }

        // Mark count wild animals of a species to hunt or tame, nearest first: to the colony, a cell
        // or a pawn; or clear the marks on a species with action none.
        public static BridgeResponse SetSpeciesDesignation(BridgeRequest request, RouteMatch route)
        {
            SetSpeciesDesignationBody body = CommandUtil.ReadBody<SetSpeciesDesignationBody>(request);
            string action = NormalizeAction(body.Action);
            if (action == "slaughter")
            {
                throw new CommandException(400, "Slaughter is for colony animals: use designate_animal one at a time, or set_auto_slaughter.");
            }
            if (string.IsNullOrWhiteSpace(body.Species))
            {
                throw new CommandException(400, "Missing required field 'species' (a defName from list_pawns filter=wildAnimals groupBy=species).");
            }
            if (action != "none" && (!body.Count.HasValue || body.Count.Value < 1))
            {
                throw new CommandException(400, "Give count: how many to mark (at least 1).");
            }
            string requestId = CommandUtil.ValidateRequestId(body.RequestId);
            CommandContext context = CommandUtil.ContextFor(body.MapId);
            CommandUtil.RequireMap(context);
            Map map = context.Map;
            RequestKey key = RequestKey.For("designate_animals", requestId, map, body.Species, action, body.Count, body.Near, body.Adults);
            return CommandReceipts.Once(context, key, () => MarkSpecies(map, body, action));
        }

        private static CommandResult MarkSpecies(Map map, SetSpeciesDesignationBody body, string action)
        {
            string species = body.Species.Trim();
            List<Pawn> all = Wildlife.WildAnimals(map).Where(pawn => string.Equals(pawn.def.defName, species, StringComparison.OrdinalIgnoreCase) || string.Equals(pawn.def.label, species, StringComparison.OrdinalIgnoreCase)).ToList();
            if (all.Count == 0)
            {
                throw new CommandException(404, "No wild " + species + " seen on this map. list_pawns filter=wildAnimals groupBy=species lists the species here.");
            }
            ThingDef def = all[0].def;
            AgentLog.About(action == "none" ? "Clear the marks on wild " + def.label : "Mark " + body.Count + " " + def.label + " to " + action);
            DesignationDef target = DesignationForAction(action);
            if (target == null)
            {
                List<string> cleared = new List<string>();
                foreach (Pawn pawn in all.Where(pawn => CurrentAnimalDesignations(map, pawn).Count > 0))
                {
                    RemoveAnimalDesignations(map, pawn);
                    cleared.Add(ReadUtil.ThingId(pawn));
                }
                AgentLog.Done(cleared.Count == 0 ? "No wild " + def.label + " was marked" : "Cleared the marks on " + cleared.Count + " " + def.label);
                return new CommandResult(cleared.Count > 0, Dto.Obj(Dto.Field("species", def.defName), Dto.Field("cleared", cleared.ToArray())));
            }

            string from;
            IntVec3 near = Near(map, body.Near, out from);
            List<string> skipped = new List<string>();
            int already = all.Count(pawn => map.designationManager.DesignationOn(pawn, target) != null);
            List<Pawn> candidates = new List<Pawn>();
            foreach (Pawn pawn in all.Where(pawn => map.designationManager.DesignationOn(pawn, target) == null).OrderBy(pawn => pawn.Position.DistanceToSquared(near)))
            {
                if (body.Adults == true && !pawn.ageTracker.Adult)
                {
                    continue;
                }
                try
                {
                    ValidateDesignationAction(map, pawn, action);
                    candidates.Add(pawn);
                }
                catch (CommandException refused)
                {
                    skipped.Add(ReadUtil.ThingId(pawn) + ": " + refused.Message);
                }
            }
            List<object> marked = new List<object>();
            foreach (Pawn pawn in candidates.Take(body.Count.Value))
            {
                RemoveAnimalDesignations(map, pawn);
                map.designationManager.AddDesignation(new Designation(new LocalTargetInfo(pawn), target, null));
                marked.Add(Dto.Obj(
                    Dto.Field("id", ReadUtil.ThingId(pawn)),
                    Dto.Field("adult", pawn.ageTracker.Adult),
                    Dto.Field("position", ReadUtil.Cell(pawn.Position)),
                    Dto.Field("distance", (int)Math.Round(pawn.Position.DistanceTo(near)))));
            }
            List<string> warnings = new List<string>();
            if (marked.Count < body.Count.Value)
            {
                warnings.Add("Only " + marked.Count + " more could be marked" + (body.Adults == true ? " (adults only)" : "") + "; " + already + " were already marked to " + action + ".");
            }
            if (marked.Count > 0)
            {
                warnings.AddRange(MarkWarnings(map, candidates[0], action));
            }
            AgentLog.Done("Marked " + marked.Count + " " + def.label + " to " + action);
            return new CommandResult(marked.Count > 0, Dto.Obj(
                Dto.Field("species", def.defName),
                Dto.Field("action", action),
                Dto.Field("nearestTo", from),
                Dto.Field("marked", marked.ToArray()),
                Dto.Field("alreadyMarked", already),
                Dto.Field("skipped", skipped.Count == 0 ? null : skipped.Take(10).ToArray()),
                Dto.Field("warnings", warnings.Count == 0 ? null : warnings.ToArray())));
        }

        // The warnings the game's Hunt and Tame designators give (Designator_Hunt.ShowDesignationWarnings,
        // TameUtility.ShowDesignationWarnings).
        private static List<string> MarkWarnings(Map map, Pawn pawn, string action)
        {
            List<string> warnings = new List<string>();
            if (action == "hunt")
            {
                List<Pawn> hunters = map.mapPawns.FreeColonistsSpawned.Where(p => p.workSettings != null && p.workSettings.WorkIsActive(WorkTypeDefOf.Hunting)).ToList();
                if (hunters.Count == 0)
                {
                    warnings.Add("MessageNoHuntersAvailable".Translate().ToString().StripTags());
                }
                else if (!hunters.Any(p => !p.Downed && WorkGiver_HunterHunt.HasHuntingWeapon(p)))
                {
                    warnings.Add("MessageNoHuntersWithProperWeapon".Translate().ToString().StripTags());
                }
                if (pawn.RaceProps.manhunterOnDamageChance >= 0.015f)
                {
                    warnings.Add("MessageAnimalsGoPsychoHunted".Translate(pawn.kindDef.GetLabelPlural().CapitalizeFirst(), PawnUtility.GetManhunterOnDamageChance(pawn).ToStringPercent(), pawn.Named("ANIMAL")).CapitalizeFirst().ToString().StripTags());
                }
            }
            else if (action == "tame")
            {
                List<Pawn> handlers = map.mapPawns.FreeColonistsSpawned.Where(p => !p.WorkTypeIsDisabled(WorkTypeDefOf.Handling) && p.skills != null &&
                    p.health.capacities.CapableOf(PawnCapacityDefOf.Talking) && p.health.capacities.CapableOf(PawnCapacityDefOf.Manipulation)).ToList();
                if (handlers.Count > 0)
                {
                    Pawn best = handlers.OrderByDescending(p => p.skills.GetSkill(SkillDefOf.Animals).Level).First();
                    int level = best.skills.GetSkill(SkillDefOf.Animals).Level;
                    int need = TrainableUtility.MinimumHandlingSkill(pawn);
                    if (need > level)
                    {
                        warnings.Add("MessageNoHandlerSkilledEnough".Translate(pawn.kindDef.label, need.ToStringCached(), SkillDefOf.Animals.LabelCap, best.LabelShort, level, pawn.Named("ANIMAL"), best.Named("HANDLER")).ToString().StripTags());
                    }
                }
                float revenge = PawnUtility.GetManhunterOnTameFailChance(pawn);
                if (revenge > 0f)
                {
                    warnings.Add(pawn.def.LabelCap + " turns on its tamer " + revenge.ToStringPercent() + " of the times a tame attempt fails.");
                }
            }
            return warnings;
        }

        private static IntVec3 Near(Map map, string near, out string from)
        {
            if (string.IsNullOrWhiteSpace(near) || near.Trim().ToLowerInvariant() == "colony")
            {
                return Wildlife.ColonyCentre(map, out from);
            }
            string[] parts = near.Split(',');
            int x, z;
            if (parts.Length == 2 && int.TryParse(parts[0].Trim(), out x) && int.TryParse(parts[1].Trim(), out z))
            {
                IntVec3 cell = new IntVec3(x, 0, z);
                if (!cell.InBounds(map))
                {
                    throw new CommandException(400, "near " + near + " is off the map.");
                }
                from = "cell " + x + "," + z;
                return cell;
            }
            Pawn pawn = PawnReadService.FindPawn(map, near.Trim());
            if (pawn == null || !pawn.Spawned)
            {
                throw new CommandException(400, "near must be colony, a cell x,z, or a pawn id on this map.");
            }
            from = AgentLog.Name(pawn);
            return pawn.Position;
        }

        public static BridgeResponse SetTraining(BridgeRequest request, RouteMatch route)
        {
            string pawnId = route["pawnId"];
            SetAnimalTrainingBody body = CommandUtil.ReadBody<SetAnimalTrainingBody>(request);
            if (body.Assignments == null || body.Assignments.Length == 0)
            {
                throw new CommandException(400, "Missing required field 'assignments'.");
            }

            CommandContext context = CommandUtil.ContextFor(body.MapId);
            CommandUtil.RequireMap(context);

            Pawn pawn = CommandUtil.ResolveSpawnedPawn(context, pawnId);
            AgentLog.About("Change " + AgentLog.Name(pawn) + "'s training", pawn);
            CommandUtil.RequireColonyAnimal(pawn);
            if (pawn.training == null)
            {
                throw new CommandException(409, "Animal has no training tracker.");
            }

            List<TrainableDef> allTrainables = DefDatabase<TrainableDef>.AllDefsListForReading
                .OrderBy(def => def.listPriority)
                .ThenBy(def => def.defName)
                .ToList();
            Dictionary<string, bool> previousWanted = WantedByDefName(pawn, allTrainables);
            List<TrainingAssignment> assignments = ParseTrainingAssignments(pawn, body.Assignments);

            foreach (TrainingAssignment assignment in assignments)
            {
                pawn.training.SetWantedRecursive(assignment.Trainable, assignment.Wanted);
            }

            Dictionary<string, bool> currentWanted = WantedByDefName(pawn, allTrainables);
            object[] changedTrainables = allTrainables
                .Where(def => previousWanted[def.defName] != currentWanted[def.defName])
                .Select(def => Dto.Obj(
                    Dto.Field("trainable", CommandUtil.DefSummary(def)),
                    Dto.Field("previousWanted", previousWanted[def.defName]),
                    Dto.Field("wanted", currentWanted[def.defName])))
                .ToArray();

            List<string> trainingChanges = allTrainables
                .Where(def => previousWanted[def.defName] != currentWanted[def.defName])
                .Select(def => ReadUtil.DefLabel(def) + (currentWanted[def.defName] ? " on" : " off"))
                .ToList();
            if (trainingChanges.Count > 0)
            {
                AgentLog.Done("Set " + AgentLog.Name(pawn) + "'s training: " + string.Join(", ", trainingChanges.ToArray()), pawn);
            }
            else
            {
                AgentLog.NoChange(AgentLog.Name(pawn) + "'s training was already set", pawn);
            }
            return CommandEnvelope.Ok(context, changedTrainables.Length > 0, Dto.Obj(
                Dto.Field("pawn", CommandUtil.PawnSummary(pawn)),
                Dto.Field("previousTraining", PawnReadService.SerializeTraining(pawn, previousWanted)),
                Dto.Field("training", PawnReadService.SerializeTraining(pawn)),
                Dto.Field("changedTrainables", changedTrainables)));
        }

        private static string NormalizeAction(string action)
        {
            if (string.IsNullOrWhiteSpace(action))
            {
                throw new CommandException(400, "Missing required field 'action'.");
            }
            string normalized = action.Trim().ToLowerInvariant();
            if (normalized != "hunt" && normalized != "tame" && normalized != "slaughter" && normalized != "none")
            {
                throw new CommandException(400, "Animal designation action must be hunt, tame, slaughter, or none.");
            }
            return normalized;
        }

        private static DesignationDef DesignationForAction(string action)
        {
            switch (action)
            {
                case "hunt":
                    return DesignationDefOf.Hunt;
                case "tame":
                    return DesignationDefOf.Tame;
                case "slaughter":
                    return DesignationDefOf.Slaughter;
                default:
                    return null;
            }
        }

        // Mirrors CanDesignateThing on Designator_Hunt, Designator_Tame, and Designator_Slaughter.
        private static void ValidateDesignationAction(Map map, Pawn pawn, string action)
        {
            if (action != "none" && pawn.Position.Fogged(map))
            {
                throw new CommandException(409, "Animal is in an unexplored area.");
            }
            switch (action)
            {
                case "hunt":
                    if (pawn.IsColonyAnimal)
                    {
                        throw new CommandException(409, "Colony animals cannot be designated for hunting; use slaughter instead.");
                    }
                    if (pawn.Faction != null && pawn.Faction.def.humanlikeFaction)
                    {
                        throw new CommandException(409, "Animal belongs to another faction; hunting it would harm relations.");
                    }
                    if (pawn.IsPrisonerInPrisonCell())
                    {
                        throw new CommandException(409, "Animal is a prisoner in a prison cell.");
                    }
                    return;
                case "tame":
                    if (pawn.IsColonyAnimal)
                    {
                        throw new CommandException(409, "Colony animals are already tamed.");
                    }
                    if (!TameUtility.CanTame(pawn))
                    {
                        throw new CommandException(409, "Animal cannot be tamed.");
                    }
                    if (pawn.health.hediffSet.HasHediff(HediffDefOf.Scaria))
                    {
                        throw new CommandException(409, "Animals with scaria cannot be tamed.");
                    }
                    return;
                case "slaughter":
                    CommandUtil.RequireColonyAnimal(pawn);
                    if (pawn.InAggroMentalState)
                    {
                        throw new CommandException(409, "Animal is in an aggressive mental state.");
                    }
                    return;
                default:
                    return;
            }
        }

        private static List<DesignationDef> CurrentAnimalDesignations(Map map, Pawn pawn)
        {
            List<DesignationDef> defs = new List<DesignationDef>();
            foreach (DesignationDef def in AnimalDesignationDefs())
            {
                if (map.designationManager.DesignationOn(pawn, def) != null)
                {
                    defs.Add(def);
                }
            }
            return defs;
        }

        private static object CurrentAnimalDesignation(Map map, Pawn pawn)
        {
            List<DesignationDef> defs = CurrentAnimalDesignations(map, pawn);
            return defs.Count == 0
                ? null
                : SummaryDto.Def(defs[0]);
        }

        private static void RemoveAnimalDesignations(Map map, Pawn pawn)
        {
            foreach (DesignationDef def in AnimalDesignationDefs())
            {
                map.designationManager.TryRemoveDesignationOn(pawn, def);
            }
        }

        private static DesignationDef[] AnimalDesignationDefs()
        {
            return new[]
            {
                DesignationDefOf.Hunt,
                DesignationDefOf.Tame,
                DesignationDefOf.Slaughter
            };
        }

        private static List<TrainingAssignment> ParseTrainingAssignments(Pawn pawn, SetAnimalTrainingAssignmentBody[] bodies)
        {
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            List<TrainingAssignment> assignments = new List<TrainingAssignment>();
            for (int i = 0; i < bodies.Length; i++)
            {
                SetAnimalTrainingAssignmentBody body = bodies[i];
                if (body == null)
                {
                    throw new CommandException(400, "Training assignment at index " + i + " is null.");
                }
                if (!body.Wanted.HasValue)
                {
                    throw new CommandException(400, "Missing required field 'assignments[" + i + "].wanted'.");
                }

                TrainableDef trainable = CommandUtil.ResolveDef<TrainableDef>(body.TrainableDefName, "assignments[" + i + "].trainableDefName", "Trainable");
                if (!seen.Add(trainable.defName))
                {
                    throw new CommandException(400, "Duplicate training assignment for '" + trainable.defName + "'.");
                }
                if (body.Wanted.Value && !pawn.training.GetWanted(trainable))
                {
                    AcceptanceReport report = pawn.training.CanAssignToTrain(trainable);
                    if (!report.Accepted)
                    {
                        throw new CommandException(409, "Trainable cannot be assigned: " + report.Reason);
                    }
                }

                assignments.Add(new TrainingAssignment(trainable, body.Wanted.Value));
            }
            return assignments;
        }

        private static Dictionary<string, bool> WantedByDefName(Pawn pawn, List<TrainableDef> trainables)
        {
            Dictionary<string, bool> wanted = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            foreach (TrainableDef trainable in trainables)
            {
                wanted[trainable.defName] = pawn.training.GetWanted(trainable);
            }
            return wanted;
        }

        [DataContract]
        private sealed class SetAnimalDesignationBody
        {
            [DataMember(Name = "mapId")]
            public string MapId { get; set; }

            [DataMember(Name = "action")]
            public string Action { get; set; }
        }

        [DataContract]
        private sealed class SetSpeciesDesignationBody
        {
            [DataMember(Name = "mapId")]
            public string MapId { get; set; }

            [DataMember(Name = "species")]
            public string Species { get; set; }

            [DataMember(Name = "action")]
            public string Action { get; set; }

            [DataMember(Name = "count")]
            public int? Count { get; set; }

            [DataMember(Name = "near")]
            public string Near { get; set; }

            [DataMember(Name = "adults")]
            public bool? Adults { get; set; }

            [DataMember(Name = "requestId")]
            public string RequestId { get; set; }
        }

        [DataContract]
        private sealed class SetAnimalTrainingBody
        {
            [DataMember(Name = "mapId")]
            public string MapId { get; set; }

            [DataMember(Name = "assignments")]
            public SetAnimalTrainingAssignmentBody[] Assignments { get; set; }
        }

        [DataContract]
        private sealed class SetAnimalTrainingAssignmentBody
        {
            [DataMember(Name = "trainableDefName")]
            public string TrainableDefName { get; set; }

            [DataMember(Name = "wanted")]
            public bool? Wanted { get; set; }
        }

        private sealed class TrainingAssignment
        {
            public readonly TrainableDef Trainable;
            public readonly bool Wanted;

            public TrainingAssignment(TrainableDef trainable, bool wanted)
            {
                Trainable = trainable;
                Wanted = wanted;
            }
        }
    }
}
