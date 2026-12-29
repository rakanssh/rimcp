using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using RimWorld;
using RiMCP.Bridge;
using RiMCP.Read;
using Verse;

namespace RiMCP.Command
{
    // Moves an installed building, or installs a minified one, as the Reinstall and Install buttons
    // do: an install blueprint that colonists carry out (uninstalling and hauling the building, or
    // hauling the minified item). The buttons' designator, Designator_Install, works on the player's
    // selection, so its steps are repeated here for the given thing: the same placement checks
    // (GenConstruct.CanPlaceBlueprintAt, ignoring the thing itself, and no identical building
    // already there), an earlier install blueprint for the thing cancelled as clicking the button
    // does, and the blueprint placed with GenConstruct.PlaceBlueprintForReinstall or ForInstall.
    internal static class InstallCommandService
    {
        public static BridgeResponse InstallBuilding(BridgeRequest request, RouteMatch route)
        {
            InstallBody body = CommandUtil.ReadBody<InstallBody>(request);
            string thingId = body.ThingId == null ? null : body.ThingId.Trim();
            if (string.IsNullOrEmpty(thingId))
            {
                throw new CommandException(400, "Missing required field 'thingId'.");
            }
            if (!body.X.HasValue || !body.Z.HasValue)
            {
                throw new CommandException(400, "Give x and z: where the building goes.");
            }
            Rot4? rotation = null;
            if (!string.IsNullOrWhiteSpace(body.Rotation))
            {
                rotation = BuildPlacement.ParseRotation(body.Rotation);
                if (!rotation.HasValue)
                {
                    throw new CommandException(400, "Field 'rotation' must be north, east, south, or west.");
                }
            }
            string requestId = CommandUtil.ValidateRequestId(body.RequestId);

            CommandContext context = CommandUtil.ContextFor(body.MapId);
            CommandUtil.RequireMap(context);
            Map map = context.Map;
            RequestKey key = RequestKey.For("install_building", requestId, map, thingId, body.X, body.Z, rotation.HasValue ? BuildPlacement.RotationName(rotation.Value) : "");
            return CommandReceipts.Once(context, key, () => Install(map, thingId, new IntVec3(body.X.Value, 0, body.Z.Value), rotation));
        }

        private static CommandResult Install(Map map, string thingId, IntVec3 cell, Rot4? asked)
        {
            Thing source = Lookup.Thing(map, thingId);
            if (source == null)
            {
                throw new CommandException(404, "No such building or minified item on this map. list_buildings gives building ids; find_things gives minified items.");
            }
            MinifiedThing minified = source as MinifiedThing;
            Building building = source as Building;
            string refusal = minified != null ? null
                : building == null ? "Only a building or a minified item can be installed."
                : CannotReinstall(building.def.Minifiable, building.Faction == Faction.OfPlayer, building.def.building != null && building.def.building.alwaysUninstallable);
            if (refusal != null)
            {
                throw new CommandException(409, source.LabelShortCap + ": " + refusal);
            }

            Thing inner = minified != null ? minified.InnerThing : source;
            ThingDef def = inner.def;
            Rot4 rotation = def.rotatable ? inner.Rotation : def.defaultPlacingRot;
            if (asked.HasValue)
            {
                if (!def.rotatable && asked.Value != rotation)
                {
                    throw new CommandException(400, def.LabelCap + " cannot be rotated; leave out rotation.");
                }
                rotation = asked.Value;
            }
            string verb = minified != null ? "Install " : "Reinstall ";
            string what = AgentLog.Name(source);
            string place = " at (" + cell.x + ", " + cell.z + ")";
            AgentLog.About(verb + what + place, source, AgentLog.Cell(map, cell));

            Blueprint_Install existing = InstallBlueprintUtility.ExistingBlueprintFor(source) as Blueprint_Install;
            string outcome;
            string reason = null;
            Thing blueprint = null;
            if (!cell.InBounds(map))
            {
                outcome = "rejected";
                reason = "Outside the map.";
            }
            else if (building != null && building.Position == cell && building.Rotation == rotation)
            {
                outcome = "alreadySatisfied";
                reason = "It is already there.";
            }
            else if (existing != null && existing.Position == cell && existing.Rotation == rotation)
            {
                outcome = "alreadySatisfied";
                blueprint = existing;
            }
            else if ((reason = CannotPlaceAt(def, inner, source, cell, rotation, map, minified != null)) != null)
            {
                outcome = "rejected";
            }
            else
            {
                if (existing != null)
                {
                    InstallBlueprintUtility.CancelBlueprintsFor(source);
                }
                GenSpawn.WipeExistingThings(cell, rotation, def.installBlueprintDef, map, DestroyMode.Deconstruct);
                blueprint = minified != null
                    ? GenConstruct.PlaceBlueprintForInstall(minified, cell, map, rotation, Faction.OfPlayer, true)
                    : GenConstruct.PlaceBlueprintForReinstall(building, cell, map, rotation, Faction.OfPlayer, true);
                outcome = blueprint != null ? "applied" : "rejected";
                reason = blueprint != null ? null : "The game did not place it.";
            }

            if (outcome == "applied")
            {
                AgentLog.Done("Placed " + (minified != null ? "an install" : "a reinstall") + " blueprint for " + what + place, blueprint, source);
            }
            else if (outcome == "alreadySatisfied")
            {
                AgentLog.NoChange(what + (blueprint != null ? " was already set to move" : " is already") + place, source);
            }
            else
            {
                AgentLog.Refused(verb + what + place, reason, source, AgentLog.Cell(map, cell));
            }

            Dictionary<string, object> data = Dto.Obj(
                Dto.Field("thing", SummaryDto.ThingWithPosition(source)),
                Dto.Field("def", def.defName),
                Dto.Field("x", cell.x),
                Dto.Field("z", cell.z),
                Dto.Field("rotation", BuildPlacement.RotationName(rotation)),
                Dto.Field("outcome", outcome),
                Dto.Field("reason", reason),
                Dto.Field("blueprint", blueprint == null ? null : SummaryDto.ThingWithPosition(blueprint)),
                Dto.Field("construction", blueprint == null ? null : ConstructionStatus.Describe(blueprint)),
                Dto.Field("occupies", outcome == "rejected" ? null : Rect(GenAdj.OccupiedRect(cell, rotation, def.Size))),
                Dto.Field("replacedBlueprint", outcome == "applied" && existing != null ? Dto.Obj(Dto.Field("x", existing.Position.x), Dto.Field("z", existing.Position.z)) : null));
            if (outcome == "applied" && ModsConfig.AnomalyActive && source is Building_HoldingPlatform && ((Building_HoldingPlatform)source).Occupied)
            {
                data["note"] = "MessageOccupiedHoldingPlatformReinstalled".Translate().ToString().StripTags();
            }
            return new CommandResult(outcome == "applied", data);
        }

        // Building.GetGizmos offers Reinstall for a minifiable building that is the player's, or
        // that is always uninstallable. A minified item always offers Install.
        internal static string CannotReinstall(bool minifiable, bool ofPlayer, bool alwaysUninstallable)
        {
            if (!minifiable)
            {
                return "it cannot be uninstalled, so it cannot be moved; only minifiable buildings can.";
            }
            if (!ofPlayer && !alwaysUninstallable)
            {
                return "it is not the colony's, so it cannot be reinstalled.";
            }
            return null;
        }

        // Designator_Install.CanDesignateCell for the given thing.
        private static string CannotPlaceAt(ThingDef def, Thing inner, Thing source, IntVec3 cell, Rot4 rotation, Map map, bool minified)
        {
            if (!minified && cell.GetThingList(map).Any(thing => thing.Position == cell && thing.Rotation == rotation && thing.def == def))
            {
                return "IdenticalThingExists".Translate().ToString().StripTags();
            }
            AcceptanceReport report = GenConstruct.CanPlaceBlueprintAt(def, cell, rotation, map, false, source, inner, null, false, false, false);
            if (report.Accepted)
            {
                return null;
            }
            return string.IsNullOrWhiteSpace(report.Reason) ? "Cannot be placed here." : report.Reason.StripTags();
        }

        private static object Rect(CellRect rect)
        {
            return Dto.Obj(
                Dto.Field("x", rect.minX),
                Dto.Field("z", rect.minZ),
                Dto.Field("width", rect.Width),
                Dto.Field("height", rect.Height));
        }

        [DataContract]
        private sealed class InstallBody
        {
            [DataMember(Name = "mapId")]
            public string MapId { get; set; }

            [DataMember(Name = "thingId")]
            public string ThingId { get; set; }

            [DataMember(Name = "x")]
            public int? X { get; set; }

            [DataMember(Name = "z")]
            public int? Z { get; set; }

            [DataMember(Name = "rotation")]
            public string Rotation { get; set; }

            [DataMember(Name = "requestId")]
            public string RequestId { get; set; }
        }
    }
}
