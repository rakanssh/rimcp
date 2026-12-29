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
    // Map orders on things, through the game's own designators so their checks apply.
    internal static class DesignationCommandService
    {
        private const int MaxTargets = 300;

        private static readonly DesignationKind[] Kinds =
        {
            new DesignationKind
            {
                Name = "forbid",
                Targets = ThingRequestGroup.HaulableEver,
                Designator = () => new Designator_Forbid(),
                IsCandidate = (thing, tool) => Forbiddable(thing),
                IsSatisfied = (thing, tool) => Forbidden(thing) == true,
                Refusal = ForbidRefusal
            },
            new DesignationKind
            {
                Name = "unforbid",
                Targets = ThingRequestGroup.HaulableEver,
                Designator = () => new Designator_Unforbid(),
                IsCandidate = (thing, tool) => Forbiddable(thing),
                IsSatisfied = (thing, tool) => Forbidden(thing) == false,
                Refusal = ForbidRefusal
            },
            new DesignationKind
            {
                Name = "haul",
                Targets = ThingRequestGroup.HaulableEver,
                Designator = () => new Designator_Haul(),
                IsCandidate = (thing, tool) => thing.def.designateHaulable,
                IsSatisfied = (thing, tool) => HasDesignation(thing, DesignationDefOf.Haul),
                Refusal = thing => thing.def.designateHaulable
                    ? "Cannot be designated for hauling."
                    : "Hauled automatically once it is unforbidden and a stockpile accepts it."
            },
            // The game's three plant tools: cut clears plants, but leaves grown trees to chopWood,
            // which takes them for wood; harvest gathers crops and other harvestable plants.
            new DesignationKind
            {
                Name = "cut",
                Targets = ThingRequestGroup.Plant,
                Designator = () => new Designator_PlantsCut(),
                IsCandidate = (thing, tool) => thing.def.plant != null && !GrownTree(thing),
                IsSatisfied = (thing, tool) => HasDesignation(thing, DesignationDefOf.CutPlant),
                Refusal = thing => GrownTree(thing) ? "Grown trees are chopped for wood: use chopWood." : "This plant cannot be cut."
            },
            new DesignationKind
            {
                Name = "harvest",
                Targets = ThingRequestGroup.Plant,
                Designator = () => new Designator_PlantsHarvest(),
                IsCandidate = (thing, tool) => thing.def.plant != null && !thing.def.plant.IsTree && thing.def.plant.harvestTag == "Standard" && thing is Plant && ((Plant)thing).HarvestableNow,
                IsSatisfied = (thing, tool) => thing.def.plant != null && !thing.def.plant.IsTree && HasDesignation(thing, DesignationDefOf.HarvestPlant),
                Refusal = thing => "This plant cannot be harvested now."
            },
            new DesignationKind
            {
                Name = "chopWood",
                Targets = ThingRequestGroup.Plant,
                Designator = () => new Designator_PlantsHarvestWood(),
                IsCandidate = (thing, tool) => GrownTree(thing),
                IsSatisfied = (thing, tool) => thing.def.plant != null && thing.def.plant.IsTree && HasDesignation(thing, DesignationDefOf.HarvestPlant),
                Refusal = thing => "This tree cannot be chopped now."
            },
            // Mining is marked on the cell of the rock or ore; unexplored cells are left alone.
            new DesignationKind
            {
                Name = "mine",
                Targets = ThingRequestGroup.Everything,
                Designator = () => new Designator_Mine(),
                IsCandidate = (thing, tool) => thing.def.mineable,
                IsSatisfied = (thing, tool) => thing.Map.designationManager.DesignationAt(thing.Position, DesignationDefOf.Mine) != null
                    || thing.Map.designationManager.DesignationAt(thing.Position, DesignationDefOf.MineVein) != null,
                Refusal = thing => thing.def.mineable ? "This cannot be mined now." : "Only rock and ore can be mined."
            },
            new DesignationKind
            {
                Name = "deconstruct",
                Targets = ThingRequestGroup.BuildingArtificial,
                Designator = () => new Designator_Deconstruct(),
                IsCandidate = (thing, tool) => thing.def.category == ThingCategory.Building && !thing.def.mineable,
                IsSatisfied = (thing, tool) => HasDesignation(thing, DesignationDefOf.Deconstruct),
                Refusal = thing => "This cannot be deconstructed."
            },
            // Claiming takes a building that is not the colony's: abandoned, or an enemy's that
            // no one guards (Thing.ClaimableBy says so).
            new DesignationKind
            {
                Name = "claim",
                Targets = ThingRequestGroup.BuildingArtificial,
                Designator = () => new Designator_Claim(),
                IsCandidate = (thing, tool) => thing.def.Claimable,
                IsSatisfied = (thing, tool) => thing.Faction == Faction.OfPlayer,
                Refusal = thing => thing.def.Claimable ? "This cannot be claimed now." : "This cannot be claimed."
            },
            new DesignationKind
            {
                Name = "strip",
                Targets = ThingRequestGroup.Everything,
                Designator = () => new Designator_Strip(),
                IsCandidate = (thing, tool) => (thing is Pawn || thing is Corpse) && StrippableUtility.CanBeStrippedByColony(thing),
                IsSatisfied = (thing, tool) => HasDesignation(thing, DesignationDefOf.Strip),
                Refusal = thing => "Nothing to strip from this."
            },
            new DesignationKind
            {
                Name = "open",
                Targets = ThingRequestGroup.Everything,
                Designator = () => new Designator_Open(),
                IsCandidate = (thing, tool) => thing is IOpenable,
                IsSatisfied = (thing, tool) => HasDesignation(thing, DesignationDefOf.Open),
                Refusal = thing => thing is IOpenable ? "This cannot be opened now." : "Only things like caskets and crates can be opened."
            },
            // Uninstalling packs a colony building to carry; install_building then places it.
            new DesignationKind
            {
                Name = "uninstall",
                Targets = ThingRequestGroup.BuildingArtificial,
                Designator = () => new Designator_Uninstall(),
                IsCandidate = (thing, tool) => thing.def.Minifiable,
                IsSatisfied = (thing, tool) => HasDesignation(thing, DesignationDefOf.Uninstall),
                Refusal = thing => thing.def.Minifiable ? "This cannot be uninstalled now." : "This building cannot be uninstalled."
            },
            new DesignationKind
            {
                Name = "releaseToWild",
                Targets = ThingRequestGroup.Pawn,
                Designator = () => new Designator_ReleaseAnimalToWild(),
                IsCandidate = (thing, tool) => thing is Pawn && ((Pawn)thing).IsAnimal && thing.Faction == Faction.OfPlayer,
                IsSatisfied = (thing, tool) => HasDesignation(thing, DesignationDefOf.ReleaseAnimalToWild),
                Refusal = thing => "Only the colony's animals can be released to the wild."
            },
            // Smoothing and floor removal are marked on cells, so they take rects only.
            new DesignationKind
            {
                Name = "smoothFloor",
                CellDesignator = () => new Designator_SmoothFloors(),
                IsCellCandidate = (map, cell) => cell.GetAffordances(map).Contains(TerrainAffordanceDefOf.SmoothableStone),
                IsCellSatisfied = (map, cell) => map.designationManager.DesignationAt(cell, DesignationDefOf.SmoothFloor) != null,
                CellRefusal = "This floor cannot be smoothed."
            },
            new DesignationKind
            {
                Name = "smoothWall",
                CellDesignator = () => new Designator_SmoothWalls(),
                IsCellCandidate = (map, cell) => cell.GetEdifice(map) != null && cell.GetEdifice(map).def.IsSmoothable,
                IsCellSatisfied = (map, cell) => map.designationManager.DesignationAt(cell, DesignationDefOf.SmoothWall) != null,
                CellRefusal = "This wall cannot be smoothed."
            },
            new DesignationKind
            {
                Name = "removeFloor",
                CellDesignator = () => new Designator_RemoveFloor(),
                IsCellCandidate = (map, cell) => map.terrainGrid.CanRemoveTopLayerAt(cell),
                IsCellSatisfied = (map, cell) => map.designationManager.DesignationAt(cell, DesignationDefOf.RemoveFloor) != null,
                CellRefusal = "This floor cannot be removed."
            },
            // Painting (structure colours) and its removal, on buildings and on floors.
            new DesignationKind
            {
                Name = "paint",
                Targets = ThingRequestGroup.BuildingArtificial,
                NeedsColor = true,
                Designator = () => Painting(new Designator_PaintBuilding()),
                IsCandidate = (thing, tool) => thing.def.building != null && thing.def.building.paintable,
                IsSatisfied = (thing, tool) => (thing is Building && ((Building)thing).PaintColorDef == color && !HasDesignation(thing, DesignationDefOf.RemovePaintBuilding))
                    || PaintOrder(thing.Map.designationManager.DesignationOn(thing, DesignationDefOf.PaintBuilding)),
                Refusal = thing => "This building cannot be painted."
            },
            new DesignationKind
            {
                Name = "removePaint",
                Targets = ThingRequestGroup.BuildingArtificial,
                Designator = () => new Designator_RemovePaint(),
                IsCandidate = (thing, tool) => thing is Building && (((Building)thing).PaintColorDef != null || HasDesignation(thing, DesignationDefOf.PaintBuilding)),
                IsSatisfied = (thing, tool) => HasDesignation(thing, DesignationDefOf.RemovePaintBuilding),
                Refusal = thing => "This building is not painted."
            },
            new DesignationKind
            {
                Name = "extractTree",
                Targets = ThingRequestGroup.Plant,
                Designator = () => new Designator_ExtractTree(),
                IsCandidate = (thing, tool) => thing.def.plant != null && thing.def.plant.IsTree,
                IsSatisfied = (thing, tool) => HasDesignation(thing, DesignationDefOf.ExtractTree),
                Refusal = thing => "This tree cannot be extracted now."
            },
            new DesignationKind
            {
                Name = "extractSkull",
                Targets = ThingRequestGroup.Corpse,
                Designator = () => new Designator_ExtractSkull(),
                IsCandidate = (thing, tool) => thing is Corpse && ((Corpse)thing).InnerPawn != null && ((Corpse)thing).InnerPawn.RaceProps.Humanlike,
                IsSatisfied = (thing, tool) => HasDesignation(thing, DesignationDefOf.ExtractSkull),
                Refusal = thing => "No skull can be extracted from this."
            },
            new DesignationKind
            {
                Name = "ejectFuel",
                Targets = ThingRequestGroup.BuildingArtificial,
                Designator = () => new Designator_EjectFuel(),
                IsCandidate = (thing, tool) => thing.TryGetComp<CompRefuelable>() != null,
                IsSatisfied = (thing, tool) => HasDesignation(thing, DesignationDefOf.EjectFuel),
                Refusal = thing => "This holds no fuel to eject."
            },
            new DesignationKind
            {
                Name = "paintFloor",
                NeedsColor = true,
                CellDesignator = () => Painting(new Designator_PaintFloor()),
                IsCellCandidate = (map, cell) => map.terrainGrid.TerrainAt(cell).isPaintable,
                IsCellSatisfied = (map, cell) => (map.terrainGrid.ColorAt(cell) == color && map.designationManager.DesignationAt(cell, DesignationDefOf.RemovePaintFloor) == null)
                    || PaintOrder(map.designationManager.DesignationAt(cell, DesignationDefOf.PaintFloor)),
                CellRefusal = "This floor cannot be painted."
            },
            new DesignationKind
            {
                Name = "removeFloorPaint",
                CellDesignator = () => new Designator_RemoveFloorPaint(),
                IsCellCandidate = (map, cell) => map.terrainGrid.ColorAt(cell) != null || map.designationManager.DesignationAt(cell, DesignationDefOf.PaintFloor) != null,
                IsCellSatisfied = (map, cell) => map.designationManager.DesignationAt(cell, DesignationDefOf.RemovePaintFloor) != null,
                CellRefusal = "This floor is not painted."
            },
            new DesignationKind
            {
                Name = "removeFoundation",
                CellDesignator = () => new Designator_RemoveFoundation(),
                IsCellCandidate = (map, cell) => map.terrainGrid.CanRemoveFoundationAt(cell),
                IsCellSatisfied = (map, cell) => map.designationManager.DesignationAt(cell, DesignationDefOf.RemoveFoundation) != null,
                CellRefusal = "There is no foundation to remove here."
            },
            // Cancel removes the orders on a thing, or a blueprint or frame itself. It holds once
            // the game's cancel tool finds nothing left to cancel.
            new DesignationKind
            {
                Name = "cancel",
                Targets = ThingRequestGroup.Everything,
                Designator = () => new Designator_Cancel(),
                IsCandidate = (thing, tool) => tool.CanDesignateThing(thing).Accepted,
                IsSatisfied = (thing, tool) => !tool.CanDesignateThing(thing).Accepted,
                Refusal = thing => "Nothing to cancel."
            }
        };

        // The kind whose tool is each order designator, by type name, so no designator (and its
        // textures) need be made to ask. Smooth surface does both kinds of smoothing.
        private static readonly Dictionary<string, string> KindsByTool = new Dictionary<string, string>
        {
            { "Designator_Forbid", "forbid" },
            { "Designator_Unforbid", "unforbid" },
            { "Designator_Haul", "haul" },
            { "Designator_PlantsCut", "cut" },
            { "Designator_PlantsHarvest", "harvest" },
            { "Designator_PlantsHarvestWood", "chopWood" },
            { "Designator_Mine", "mine" },
            { "Designator_MineVein", "mine" },
            { "Designator_Deconstruct", "deconstruct" },
            { "Designator_Claim", "claim" },
            { "Designator_Strip", "strip" },
            { "Designator_Open", "open" },
            { "Designator_Uninstall", "uninstall" },
            { "Designator_ReleaseAnimalToWild", "releaseToWild" },
            { "Designator_SmoothFloors", "smoothFloor" },
            { "Designator_SmoothWalls", "smoothWall" },
            { "Designator_SmoothSurface", "smoothFloor or smoothWall" },
            { "Designator_RemoveFloor", "removeFloor" },
            { "Designator_PaintBuilding", "paint" },
            { "Designator_RemovePaint", "removePaint" },
            { "Designator_PaintFloor", "paintFloor" },
            { "Designator_RemoveFloorPaint", "removeFloorPaint" },
            { "Designator_ExtractTree", "extractTree" },
            { "Designator_ExtractSkull", "extractSkull" },
            { "Designator_EjectFuel", "ejectFuel" },
            { "Designator_RemoveFoundation", "removeFoundation" },
            { "Designator_Cancel", "cancel" }
        };

        internal static string KindFor(Designator designator)
        {
            string kind;
            return KindsByTool.TryGetValue(designator.GetType().Name, out kind) ? kind : null;
        }

        private const int MaxAllMap = 3600;

        public static BridgeResponse Designate(BridgeRequest request, RouteMatch route)
        {
            DesignateBody body = CommandUtil.ReadBody<DesignateBody>(request);
            DesignationKind kind = Kinds.FirstOrDefault(candidate => string.Equals(candidate.Name, body.Kind == null ? null : body.Kind.Trim(), StringComparison.OrdinalIgnoreCase));
            if (kind == null)
            {
                throw new CommandException(400, "Field 'kind' must be one of: " + string.Join(", ", Kinds.Select(candidate => candidate.Name).ToArray()) + ".");
            }
            bool byIds = body.ThingIds != null && body.ThingIds.Length > 0;
            bool byRects = body.Rects != null && body.Rects.Length > 0;
            if (kind.CellDesignator != null && (byIds || !string.IsNullOrWhiteSpace(body.DefName)))
            {
                throw new CommandException(400, kind.Name + " is marked on cells: give rects, without thingIds or defName.");
            }
            bool allMap = body.AllMap == true;
            if (allMap && (byIds || byRects || string.IsNullOrWhiteSpace(body.DefName)))
            {
                throw new CommandException(400, "allMap marks every explored thing of defName on the map: give defName, without thingIds or rects.");
            }
            if (!allMap && byIds == byRects)
            {
                throw new CommandException(400, "Give either thingIds or rects, or allMap with defName.");
            }

            if (!kind.NeedsColor && !string.IsNullOrWhiteSpace(body.Color))
            {
                throw new CommandException(400, "color is only for paint and paintFloor.");
            }
            color = kind.NeedsColor ? ResolveColor(body.Color) : null;
            CommandContext context = CommandUtil.ContextFor(body.MapId);
            CommandUtil.RequireCurrentMap(context);
            Map map = context.Map;
            Designator offered = kind.CellDesignator != null ? kind.CellDesignator() : kind.Designator();
            if (!offered.Visible)
            {
                throw new CommandException(409, "The game does not offer " + kind.Name + " now (it needs a DLC, research, or a precept).");
            }
            if (kind.CellDesignator != null)
            {
                return DesignateCells(context, kind, body.Rects);
            }
            Designator designator = kind.Designator();
            ThingDef defFilter = string.IsNullOrWhiteSpace(body.DefName) ? null : CommandUtil.ResolveDef<ThingDef>(body.DefName, "defName", "Thing");

            AgentLog.About(Designated(kind.Name, null, false));
            List<object> results = new List<object>();
            List<Thing> considered = new List<Thing>();
            List<Thing> designated = new List<Thing>();
            List<string> refusals = new List<string>();
            int applied = 0, satisfied = 0, rejected = 0, outside = 0, skipped = 0, cellOrders = 0, notApplicable = 0;
            string[] notApplicableReasons = null;
            Action<string, Thing> record = (id, thing) =>
            {
                string reason = thing == null ? "No such " + (kind.Targets == ThingRequestGroup.Plant ? "plant" : kind.Targets == ThingRequestGroup.HaulableEver ? "item" : "thing") + " on this map." : null;
                string outcome = thing == null ? "rejected" : Apply(designator, kind, thing, out reason);
                if (thing != null)
                {
                    considered.Add(thing);
                }
                if (outcome == "applied")
                {
                    designated.Add(thing);
                }
                else if (outcome == "rejected" && reason != null && refusals.Count < 3 && !refusals.Contains(reason))
                {
                    refusals.Add(reason);
                }
                applied += outcome == "applied" ? 1 : 0;
                satisfied += outcome == "alreadySatisfied" ? 1 : 0;
                rejected += outcome == "rejected" ? 1 : 0;
                results.Add(Dto.Obj(
                    Dto.Field("id", id),
                    Dto.Field("def", thing == null ? null : SummaryDto.Def(thing.def)),
                    Dto.Field("outcome", outcome),
                    Dto.Field("reason", reason)));
            };

            if (byIds)
            {
                List<string> ids = body.ThingIds.Where(id => !string.IsNullOrWhiteSpace(id)).Distinct().ToList();
                if (ids.Count > MaxTargets)
                {
                    throw new CommandException(400, "At most " + MaxTargets + " thingIds per call.");
                }
                Dictionary<string, Thing> byId = new Dictionary<string, Thing>();
                HashSet<string> wanted = new HashSet<string>(ids);
                foreach (Thing thing in map.listerThings.ThingsInGroup(kind.Targets).Where(thing => thing.Spawned && !thing.Position.Fogged(map)))
                {
                    if (wanted.Contains(thing.ThingID))
                    {
                        byId[thing.ThingID] = thing;
                    }
                    else if (wanted.Contains(thing.GetUniqueLoadID()))
                    {
                        byId[thing.GetUniqueLoadID()] = thing;
                    }
                }
                foreach (string id in ids)
                {
                    Thing thing;
                    byId.TryGetValue(id, out thing);
                    record(id, thing);
                }
            }
            else
            {
                // A building covering several cells is listed in each of them, hence Distinct.
                List<Thing> matched = (allMap
                        ? map.listerThings.ThingsOfDef(defFilter).Where(thing => !thing.Position.Fogged(map))
                        : CommandCells.FromRects(body.Rects, map, "rects", out outside)
                            .Where(cell => !cell.Fogged(map))
                            .SelectMany(cell => cell.GetThingList(map))
                            .Distinct())
                    .Where(thing => thing.Spawned && (defFilter == null || thing.def == defFilter))
                    .OrderBy(thing => thing.thingIDNumber)
                    .ToList();
                if (matched.Count > MaxAllMap)
                {
                    throw new CommandException(400, "There are " + matched.Count + " of them; at most " + MaxAllMap + " per call. Give rects to split them.");
                }
                List<Thing> inCells = matched.Where(thing => kind.IsCandidate(thing, designator)).ToList();
                // Things the tool passes over when dragged are not dropped silently: those of the
                // named def are rejected with the reason, and otherwise those of the kind's group
                // are counted, with the reasons.
                ThingRequest group = ThingRequest.ForGroup(kind.Targets);
                List<Thing> passedOver = matched.Where(thing => !kind.IsCandidate(thing, designator) && (defFilter != null || group.Accepts(thing))).ToList();
                if (defFilter != null)
                {
                    inCells.AddRange(passedOver);
                    inCells = inCells.OrderBy(thing => thing.thingIDNumber).ToList();
                }
                else if (passedOver.Count > 0)
                {
                    notApplicable = passedOver.Count;
                    notApplicableReasons = passedOver.Select(thing => NotCandidateReason(kind, thing)).Distinct().Take(3).ToArray();
                }
                skipped = Math.Max(0, inCells.Count - MaxTargets);
                foreach (Thing thing in inCells.Take(MaxTargets))
                {
                    if (kind.IsCandidate(thing, designator))
                    {
                        record(ReadUtil.ThingId(thing), thing);
                    }
                    else
                    {
                        string reason = NotCandidateReason(kind, thing);
                        considered.Add(thing);
                        rejected++;
                        if (refusals.Count < 3 && !refusals.Contains(reason))
                        {
                            refusals.Add(reason);
                        }
                        results.Add(Dto.Obj(
                            Dto.Field("id", ReadUtil.ThingId(thing)),
                            Dto.Field("def", SummaryDto.Def(thing.def)),
                            Dto.Field("outcome", "rejected"),
                            Dto.Field("reason", reason)));
                    }
                }
                // Orders marked on cells rather than things (mining, smoothing, floor removal) are
                // cancelled by the cancel tool on the cell.
                if (kind.Name == "cancel" && defFilter == null)
                {
                    foreach (IntVec3 cell in CommandCells.FromRects(body.Rects, map, "rects", out outside).Where(cell => !cell.Fogged(map)))
                    {
                        if (map.designationManager.AllDesignationsAt(cell).Any(each => each.def.targetType == TargetType.Cell && each.def.designateCancelable))
                        {
                            designator.DesignateSingleCell(cell);
                            cellOrders++;
                        }
                    }
                }
            }

            string what = kind.Targets == ThingRequestGroup.Plant ? "plant" : kind.Targets == ThingRequestGroup.HaulableEver ? "item" : "thing";
            AgentLog.Counted(Designated(kind.Name, AgentLog.Count(designated, what), true), Designated(kind.Name, considered.Count == 0 ? null : AgentLog.Count(considered, what), false), applied, satisfied, rejected, string.Join("; ", refusals.ToArray()), designated);
            if (cellOrders > 0)
            {
                AgentLog.Done("Cancelled the orders on " + cellOrders + (cellOrders == 1 ? " cell" : " cells"));
            }
            return CommandEnvelope.Ok(context, applied + cellOrders > 0, Dto.Obj(
                Dto.Field("kind", kind.Name),
                Dto.Field("applied", applied),
                Dto.Field("alreadySatisfied", satisfied),
                Dto.Field("rejectedCount", rejected),
                Dto.Field("results", results.ToArray()),
                Dto.Field("cellsCancelled", cellOrders > 0 ? (object)cellOrders : null),
                Dto.Field("notApplicable", notApplicable > 0 ? (object)notApplicable : null),
                Dto.Field("notApplicableReasons", notApplicableReasons),
                Dto.Field("notProcessed", skipped > 0 ? (object)skipped : null),
                Dto.Field("outsideMap", outside > 0 ? (object)outside : null)));
        }

        // A cell order on every cell of the rectangles it applies to, as dragging the tool does.
        private static BridgeResponse DesignateCells(CommandContext context, DesignationKind kind, CellRectBody[] rects)
        {
            Map map = context.Map;
            Designator designator = kind.CellDesignator();
            AgentLog.About(Designated(kind.Name, null, false));
            int outside;
            List<IntVec3> cells = CommandCells.FromRects(rects, map, "rects", out outside).Where(cell => !cell.Fogged(map)).ToList();
            List<object> results = new List<object>();
            List<string> refusals = new List<string>();
            int applied = 0, satisfied = 0, rejected = 0, notCandidates = 0;
            List<IntVec3> considered = cells.Where(cell => kind.IsCellCandidate == null || kind.IsCellCandidate(map, cell) || kind.IsCellSatisfied(map, cell)).ToList();
            notCandidates = cells.Count - considered.Count;
            int skipped = Math.Max(0, considered.Count - MaxTargets);
            foreach (IntVec3 cell in considered.Take(MaxTargets))
            {
                string reason = null;
                string outcome;
                if (kind.IsCellSatisfied(map, cell))
                {
                    outcome = "alreadySatisfied";
                }
                else
                {
                    AcceptanceReport report = designator.CanDesignateCell(cell);
                    if (report.Accepted)
                    {
                        designator.DesignateSingleCell(cell);
                        outcome = "applied";
                    }
                    else
                    {
                        reason = string.IsNullOrWhiteSpace(report.Reason) ? kind.CellRefusal : report.Reason.StripTags();
                        outcome = "rejected";
                        if (refusals.Count < 3 && !refusals.Contains(reason))
                        {
                            refusals.Add(reason);
                        }
                    }
                }
                applied += outcome == "applied" ? 1 : 0;
                satisfied += outcome == "alreadySatisfied" ? 1 : 0;
                rejected += outcome == "rejected" ? 1 : 0;
                // Every cell of a large floor would swamp the reply: only refusals are listed.
                if (outcome == "rejected")
                {
                    results.Add(Dto.Obj(Dto.Field("cell", ReadUtil.Cell(cell)), Dto.Field("outcome", outcome), Dto.Field("reason", reason)));
                }
            }
            string cellsText = considered.Count == 0 ? null : considered.Count + (considered.Count == 1 ? " cell" : " cells");
            AgentLog.Counted(Designated(kind.Name, applied + (applied == 1 ? " cell" : " cells"), true), Designated(kind.Name, cellsText, false), applied, satisfied, rejected, string.Join("; ", refusals.ToArray()));
            return CommandEnvelope.Ok(context, applied > 0, Dto.Obj(
                Dto.Field("kind", kind.Name),
                Dto.Field("applied", applied),
                Dto.Field("alreadySatisfied", satisfied),
                Dto.Field("rejectedCount", rejected),
                Dto.Field("results", results.ToArray()),
                Dto.Field("notApplicable", notCandidates > 0 ? (object)notCandidates : null),
                Dto.Field("notProcessed", skipped > 0 ? (object)skipped : null),
                Dto.Field("outsideMap", outside > 0 ? (object)outside : null)));
        }

        private static string NotCandidateReason(DesignationKind kind, Thing thing)
        {
            string reason = kind.Refusal == null ? null : kind.Refusal(thing);
            return string.IsNullOrWhiteSpace(reason) ? thing.LabelCap.ToString().StripTags() + " cannot take this order." : reason;
        }

        private static string Apply(Designator designator, DesignationKind kind, Thing thing, out string reason)
        {
            reason = null;
            if (kind.IsSatisfied(thing, designator))
            {
                return "alreadySatisfied";
            }
            AcceptanceReport report = designator.CanDesignateThing(thing);
            if (!report.Accepted)
            {
                reason = string.IsNullOrWhiteSpace(report.Reason) ? kind.Refusal(thing) : report.Reason.StripTags();
                return "rejected";
            }
            designator.DesignateThing(thing);
            return "applied";
        }

        private static bool Forbiddable(Thing thing)
        {
            return thing.def.category == ThingCategory.Item && thing.TryGetComp<CompForbiddable>() != null;
        }

        private static bool? Forbidden(Thing thing)
        {
            CompForbiddable forbiddable = thing.TryGetComp<CompForbiddable>();
            return forbiddable == null ? (bool?)null : forbiddable.Forbidden;
        }

        private static string ForbidRefusal(Thing thing)
        {
            return thing.def.category != ThingCategory.Item ? "Only items can be forbidden." : "This item cannot be forbidden.";
        }

        private static bool HasDesignation(Thing thing, DesignationDef def)
        {
            return thing.Map.designationManager.DesignationOn(thing, def) != null;
        }

        // A tree with wood to take, which the cut tool leaves alone.
        private static bool GrownTree(Thing thing)
        {
            Plant plant = thing as Plant;
            return plant != null && plant.def.plant.IsTree && plant.HarvestableNow;
        }

        // One kind of order: the designator that checks and applies it, where to look up its targets
        // by id, which things in a rectangle it applies to, when it already holds, and what to say
        // when the designator refuses without a reason. The checks get the request's designator for
        // orders, like cancel, that only the designator can judge.
        // "Forbade the steel", or what was asked, "Mark 3 trees for chopping"; things is null when
        // none were found.
        private static string Designated(string kind, string things, bool done)
        {
            switch (kind)
            {
                case "forbid": return (done ? "Forbade " : "Forbid ") + (things ?? "things");
                case "unforbid": return (done ? "Allowed " : "Allow ") + (things ?? "things");
                case "claim": return (done ? "Claimed " : "Claim ") + (things ?? "buildings");
                case "open": return (done ? "Marked " : "Mark ") + (things ?? "things") + " to be opened";
                case "releaseToWild": return (done ? "Marked " : "Mark ") + (things ?? "animals") + " for release to the wild";
                case "cancel": return things == null ? "Cancel orders" : (done ? "Cancelled" : "Cancel") + " the orders on " + things;
                default: return (done ? "Marked " : "Mark ") + (things ?? "things") + " for " + Purpose(kind);
            }
        }

        private static string Purpose(string kind)
        {
            switch (kind)
            {
                case "haul": return "hauling";
                case "cut": return "cutting";
                case "harvest": return "harvesting";
                case "chopWood": return "chopping";
                case "mine": return "mining";
                case "deconstruct": return "deconstruction";
                case "strip": return "stripping";
                case "uninstall": return "uninstalling";
                case "smoothFloor": return "floor smoothing";
                case "smoothWall": return "wall smoothing";
                case "removeFloor": return "floor removal";
                case "paint": return "painting";
                case "removePaint": return "paint removal";
                case "paintFloor": return "floor painting";
                case "removeFloorPaint": return "floor paint removal";
                case "extractTree": return "tree extraction";
                case "extractSkull": return "skull extraction";
                case "ejectFuel": return "fuel ejection";
                case "removeFoundation": return "foundation removal";
                default: return kind;
            }
        }

        // The colour of this call's paint order; calls run one at a time on the main thread.
        private static ColorDef color;

        private static Designator Painting(Designator_Paint tool)
        {
            PaintColor.SetValue(tool, color);
            return tool;
        }

        private static readonly System.Reflection.FieldInfo PaintColor = typeof(Designator_Paint).GetField("colorDef", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);

        private static bool PaintOrder(Designation designation)
        {
            return designation != null && designation.colorDef == color;
        }

        // The colours the paint tools offer (Designator_Paint.Colors).
        internal static List<ColorDef> PaintColors()
        {
            return DefDatabase<ColorDef>.AllDefs.Where(each => each.colorType == ColorType.Structure).OrderBy(each => each.displayOrder).ToList();
        }

        private static ColorDef ResolveColor(string name)
        {
            List<ColorDef> colors = PaintColors();
            ColorDef found = colors.FirstOrDefault(each => string.Equals(each.defName, (name ?? "").Trim(), StringComparison.OrdinalIgnoreCase));
            if (found == null)
            {
                throw new CommandException(400, "Painting needs color, one of: " + string.Join(", ", colors.Select(each => each.defName).ToArray()) + ".");
            }
            return found;
        }

        private sealed class DesignationKind
        {
            public string Name;
            public bool NeedsColor;
            public ThingRequestGroup Targets;
            public Func<Designator> Designator;
            public Func<Thing, Designator, bool> IsCandidate;
            public Func<Thing, Designator, bool> IsSatisfied;
            public Func<Thing, string> Refusal;
            public Func<Designator> CellDesignator;
            public Func<Map, IntVec3, bool> IsCellCandidate;
            public Func<Map, IntVec3, bool> IsCellSatisfied;
            public string CellRefusal;
        }

        [DataContract]
        private sealed class DesignateBody
        {
            [DataMember(Name = "mapId")]
            public string MapId { get; set; }

            [DataMember(Name = "kind")]
            public string Kind { get; set; }

            [DataMember(Name = "thingIds")]
            public string[] ThingIds { get; set; }

            [DataMember(Name = "rects")]
            public CellRectBody[] Rects { get; set; }

            [DataMember(Name = "allMap")]
            public bool? AllMap { get; set; }

            [DataMember(Name = "defName")]
            public string DefName { get; set; }

            [DataMember(Name = "color")]
            public string Color { get; set; }
        }
    }
}
