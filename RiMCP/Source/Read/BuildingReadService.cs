using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RiMCP.Bridge;
using Verse;

namespace RiMCP.Read
{
    internal static class BuildingReadService
    {
        public static BridgeResponse ListBuildings(BridgeRequest request, RouteMatch route)
        {
            ReadContext context = ReadContext.FromMap(request);

            string category = context.Request.Get("category");
            string normalizedCategory = string.IsNullOrWhiteSpace(category) ? null : category.ToLowerInvariant();
            // Ordinal and numeric sort keys avoid culture-aware string comparison across every
            // colony building, walls and conduits included, on each page.
            IEnumerable<Building> source = context.Map.listerBuildings.allBuildingsColonist
                .Where(building => MatchesCategory(building, normalizedCategory))
                .OrderBy(building => building.def.defName, StringComparer.Ordinal)
                .ThenBy(building => building.thingIDNumber);
            Page<Building> page = new Page<Building>(source, context.Request);
            bool includeContents = context.Request.Wants("contents");

            return ReadEnvelope.Ok(context, Dto.Obj(
                Dto.Field("category", category),
                Dto.Field("buildings", page.Items.Select(building => SerializeBuilding(building, context.Request.Detail, includeContents)).ToArray()),
                Dto.Field("construction", context.Request.Wants("construction") ? context.Map.listerThings.AllThings.Where(thing => ConstructionStatus.IsConstruction(thing) && thing.Faction == Faction.OfPlayer).Take(200).Select(thing => (object)ConstructionStatus.Describe(thing)).ToArray() : null)),
                page.Truncated,
                page.NextCursor);
        }

        public static BridgeResponse GetBuilding(BridgeRequest request, RouteMatch route)
        {
            ReadContext context = ReadContext.FromMap(request);
            string id = route["id"];

            Building building = FindBuilding(context.Map, id);
            if (building == null || building is Frame)
            {
                // A blueprint or frame, as list_buildings include=["construction"] lists them.
                Thing site = building as Frame ?? ConstructionStatus.Find(context.Map, id);
                if (site != null)
                {
                    return ReadEnvelope.Ok(context, ConstructionStatus.Detail(site));
                }
                return BridgeResponse.Error(404, "Building not found.");
            }

            Dictionary<string, object> dto = (Dictionary<string, object>)SerializeBuilding(building, ReadDetail.Full, true);
            Dictionary<string, object> turret = TurretStatus.Describe(building);
            if (turret != null)
            {
                dto["turret"] = turret;
                int x, z;
                string aimId = context.Request.Get("aimId");
                LocalTargetInfo aim = !string.IsNullOrWhiteSpace(aimId)
                    ? RiMCP.Command.Targets.Parse(context.Map, aimId, null, null, "aim")
                    : int.TryParse(context.Request.Get("aimX"), out x) && int.TryParse(context.Request.Get("aimZ"), out z) ? RiMCP.Command.Targets.Parse(context.Map, null, x, z, "aim") : LocalTargetInfo.Invalid;
                if (aim.IsValid)
                {
                    dto["aim"] = TurretStatus.Aim(building, aim);
                }
            }
            return ReadEnvelope.Ok(context, dto);
        }

        public static Building FindBuilding(Map map, string id)
        {
            if (map == null || string.IsNullOrWhiteSpace(id) || map.listerBuildings == null)
            {
                return null;
            }
            return map.listerBuildings.allBuildingsColonist
                .FirstOrDefault(building => building.ThingID == id || building.GetUniqueLoadID() == id);
        }

        private static bool MatchesCategory(Building building, string normalized)
        {
            if (normalized == null)
            {
                return true;
            }
            if (normalized == "production")
            {
                return building is IBillGiver;
            }
            if (normalized == "power")
            {
                return building.TryGetComp<CompPowerTrader>() != null ||
                       building.TryGetComp<CompPowerBattery>() != null ||
                       building.TryGetComp<CompRefuelable>() != null;
            }
            if (normalized == "bed")
            {
                return building is Building_Bed;
            }
            if (normalized == "storage")
            {
                return building is ISlotGroupParent;
            }
            return building.def.defName.IndexOf(normalized, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static object SerializeBuilding(Building building, ReadDetail detail, bool includeContents)
        {
            Dictionary<string, object> dto = SummaryDto.ThingWithPosition(building);
            dto["hitPoints"] = building.HitPoints;
            dto["maxHitPoints"] = building.MaxHitPoints;
            dto["rotation"] = RiMCP.Command.BuildPlacement.RotationName(building.Rotation);
            Dictionary<string, object> temperature = TempControl.Describe(building, detail);
            if (temperature != null)
            {
                dto["temperatureControl"] = temperature;
            }
            dto["faction"] = building.Faction == null ? null : building.Faction.Name;
            dto["stuff"] = building.Stuff == null ? null : ReadUtil.Def(building.Stuff);
            string[] designations = ReadUtil.Designations(building);
            if (designations != null)
            {
                dto["designations"] = designations;
            }
            object owners = SerializeOwners(building);
            if (owners != null)
            {
                dto["owners"] = owners;
            }
            object pen = RiMCP.Command.AnimalManagementService.SerializePen(building);
            if (pen != null)
            {
                dto["pen"] = pen;
            }
            Building_Bed bed = building as Building_Bed;
            if (bed != null)
            {
                dto["bed"] = Dto.Obj(
                    Dto.Field("for", bed.ForOwnerType.ToString()),
                    Dto.Field("medical", bed.Medical));
                dto["room"] = SerializeRoom(bed);
            }

            if (detail == ReadDetail.Summary && building.IsBrokenDown())
            {
                dto["brokenDown"] = true;
            }
            if (detail != ReadDetail.Summary)
            {
                CompPowerTrader power = building.TryGetComp<CompPowerTrader>();
                CompPowerBattery battery = building.TryGetComp<CompPowerBattery>();
                CompRefuelable fuel = building.TryGetComp<CompRefuelable>();
                dto["size"] = Dto.Obj(Dto.Field("x", building.def.size.x), Dto.Field("z", building.def.size.z));
                dto["passability"] = building.def.passability.ToString();
                dto["power"] = power == null ? null : Dto.Obj(
                    Dto.Field("powerOn", power.PowerOn),
                    Dto.Field("powerOutput", power.PowerOutput),
                    Dto.Field("offBecause", PowerCause.OffCause(building)));
                if (building.TryGetComp<CompBreakdownable>() != null)
                {
                    dto["brokenDown"] = building.IsBrokenDown();
                }
                object repair = PowerCause.Repair(building);
                if (repair != null)
                {
                    dto["repair"] = repair;
                }
                dto["battery"] = battery == null ? null : Dto.Obj(
                    Dto.Field("storedEnergy", battery.StoredEnergy));
                dto["fuel"] = fuel == null ? null : Dto.Obj(
                    Dto.Field("fuel", fuel.Fuel),
                    Dto.Field("targetFuelLevel", fuel.TargetFuelLevel));
                dto["billGiver"] = building is IBillGiver;
                object windPath = WindPath.Of(building);
                if (windPath != null)
                {
                    dto["windPath"] = windPath;
                }
            }
            if (detail == ReadDetail.Full)
            {
                // The inspect pane's lines, where the game states problems such as a blocked wind path.
                string inspect = building.GetInspectString();
                dto["inspect"] = string.IsNullOrWhiteSpace(inspect) ? null : inspect.Split('\n').Select(line => line.StripTags().Trim()).Where(line => line.Length > 0).ToArray();
            }
            if (includeContents)
            {
                dto["contents"] = SerializeContents(building);
            }
            return dto;
        }

        // Who the building is assigned to, as its Assign owner button shows: beds, thrones,
        // meditation spots and anything else with CompAssignableToPawn.
        public static object SerializeOwners(Building building)
        {
            CompAssignableToPawn assignable = building.TryGetComp<CompAssignableToPawn>();
            if (assignable == null || !assignable.PlayerCanSeeAssignments)
            {
                return null;
            }
            return Dto.Obj(
                Dto.Field("pawns", assignable.AssignedPawnsForReading.Where(pawn => pawn != null).Select(pawn => (object)Dto.Obj(
                    Dto.Field("id", ReadUtil.ThingId(pawn)),
                    Dto.Field("name", pawn.LabelShortCap))).ToArray()),
                Dto.Field("slots", assignable.TotalSlots));
        }

        // The room a bed stands in, as its inspect pane gives it: role and impressiveness.
        public static object SerializeRoom(Thing thing)
        {
            Room room = thing.Spawned ? thing.GetRoom() : null;
            if (room == null || room.PsychologicallyOutdoors)
            {
                return room == null ? null : Dto.Obj(Dto.Field("role", "outdoors"));
            }
            return Dto.Obj(
                Dto.Field("role", room.Role == null ? null : room.Role.defName),
                Dto.Field("label", room.Role == null ? null : room.Role.label),
                Dto.Field("impressiveness", Math.Round(room.GetStat(RoomStatDefOf.Impressiveness), 1)),
                Dto.Field("cells", room.CellCount),
                Dto.Field("reachable", Layout.ColonyCanReach(thing) ? null : (object)false));
        }

        private static object SerializeContents(Building building)
        {
            ISlotGroupParent storage = building as ISlotGroupParent;
            if (storage == null)
            {
                return Dto.Obj(
                    Dto.Field("supported", false),
                    Dto.Field("items", new object[0]));
            }

            SlotGroup slotGroup = storage.GetSlotGroup();
            object[] items = slotGroup == null
                ? new object[0]
                : slotGroup.HeldThings
                    .Where(thing => thing != null)
                    .OrderBy(thing => thing.def == null ? "" : thing.def.defName, StringComparer.Ordinal)
                    .ThenBy(thing => thing.thingIDNumber)
                    .Select(SerializeContainedItem)
                    .ToArray();

            return Dto.Obj(
                Dto.Field("supported", true),
                Dto.Field("items", items));
        }

        private static object SerializeContainedItem(Thing thing)
        {
            Dictionary<string, object> dto = SummaryDto.ThingWithPosition(thing);
            dto["stackCount"] = thing.stackCount;
            dto["hitPoints"] = thing.HitPoints;
            dto["forbidden"] = thing.IsForbidden(Faction.OfPlayer);
            dto["quality"] = ReadUtil.QualityLabel(thing);
            return dto;
        }
    }
}
