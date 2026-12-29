using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RiMCP.Bridge;
using Verse;

namespace RiMCP.Read
{
    internal static class ZoneReadService
    {
        public static BridgeResponse ListZones(BridgeRequest request, RouteMatch route)
        {
            ReadContext context = ReadContext.FromMap(request);

            IEnumerable<ZoneRecord> source = ZoneRecords(context.Map)
                .OrderBy(record => record.Kind)
                .ThenBy(record => record.Label);
            Page<ZoneRecord> page = new Page<ZoneRecord>(source, context.Request);
            return ReadEnvelope.Ok(context, Dto.Obj(
                Dto.Field("zones", page.Items.Select(record => SerializeZone(record, context.Request.Detail)).ToArray())),
                page.Truncated,
                page.NextCursor);
        }

        public static BridgeResponse GetZone(BridgeRequest request, RouteMatch route)
        {
            ReadContext context = ReadContext.FromMap(request);
            string id = route["id"];

            ZoneRecord record = ZoneRecords(context.Map).FirstOrDefault(zone => zone.Id == id);
            if (record == null)
            {
                return BridgeResponse.Error(404, "Zone not found.");
            }
            Dictionary<string, object> dto = (Dictionary<string, object>)SerializeZone(record, context.Request.Wants("cells") ? ReadDetail.Full : ReadDetail.Normal);
            Zone_Stockpile stockpile = record.Zone as Zone_Stockpile;
            if (stockpile != null)
            {
                ((Dictionary<string, object>)dto["stockpile"])["contents"] = Contents(stockpile);
            }
            return ReadEnvelope.Ok(context, dto);
        }

        public static Zone_Stockpile FindStockpile(Map map, string id)
        {
            if (map == null || map.zoneManager == null || string.IsNullOrWhiteSpace(id))
            {
                return null;
            }

            foreach (Zone zone in map.zoneManager.AllZones)
            {
                Zone_Stockpile stockpile = zone as Zone_Stockpile;
                if (stockpile != null && ZoneId(map, zone) == id)
                {
                    return stockpile;
                }
            }
            return null;
        }

        private static IEnumerable<ZoneRecord> ZoneRecords(Map map)
        {
            foreach (Zone zone in map.zoneManager.AllZones)
            {
                yield return ZoneRecord.ForZone(map, zone);
            }

            foreach (Area area in map.areaManager.AllAreas)
            {
                ZoneRecord record = ZoneRecord.ForArea(map, area);
                if (record != null)
                {
                    yield return record;
                }
            }
        }

        private static object SerializeZone(ZoneRecord record, ReadDetail detail)
        {
            Dictionary<string, object> dto = Dto.Obj(
                Dto.Field("id", record.Id),
                Dto.Field("kind", record.Kind),
                Dto.Field("label", record.Label),
                Dto.Field("cellCount", record.CellCount),
                Dto.Field("representativeCell", record.RepresentativeCell.HasValue ? ReadUtil.Cell(record.RepresentativeCell.Value) : null));

            if (record.Zone is Zone_Stockpile)
            {
                Zone_Stockpile stockpile = (Zone_Stockpile)record.Zone;
                dto["stockpile"] = Dto.Obj(
                    Dto.Field("priority", stockpile.settings == null ? null : stockpile.settings.Priority.ToString()),
                    Dto.Field("accepts", StorageSummary.Accepts(stockpile)));
            }
            if (record.Zone is Zone_Growing)
            {
                dto["growing"] = GrowingSummary.Of((Zone_Growing)record.Zone);
            }
            if (record.Zone is Zone_Fishing)
            {
                dto["fishing"] = Fishing((Zone_Fishing)record.Zone);
            }
            if (record.Area != null)
            {
                dto["area"] = Dto.Obj(
                    Dto.Field("assignable", record.Area.AssignableAsAllowed()),
                    Dto.Field("color", ReadUtil.Color(record.Area.Color)));
            }

            if (detail == ReadDetail.Full)
            {
                dto["cells"] = record.Cells.Take(200).Select(ReadUtil.Cell).ToArray();
                dto["cellsTruncated"] = record.CellCount > 200;
            }
            return dto;
        }

        // What a stockpile holds, by def: items, stacks, forbidden stacks, and for what rots, the days
        // until the soonest stack rots where it lies.
        private static object Contents(Zone_Stockpile stockpile)
        {
            List<Thing> held = stockpile.AllContainedThings.Where(thing => thing.def.EverStorable(false) && thing.def.category == ThingCategory.Item).ToList();
            return Dto.Obj(
                Dto.Field("stacks", held.Count),
                Dto.Field("items", held.Sum(thing => thing.stackCount)),
                Dto.Field("freeCells", stockpile.Cells.Count(cell => !cell.GetThingList(stockpile.Map).Any(thing => thing.def.EverStorable(false) && thing.def.category == ThingCategory.Item))),
                Dto.Field("byDef", held.GroupBy(thing => thing.def)
                    .OrderByDescending(group => group.Sum(thing => thing.stackCount))
                    .Take(50)
                    .Select(group =>
                    {
                        List<CompRottable> rots = group.Select(thing => thing.TryGetComp<CompRottable>()).Where(rot => rot != null && rot.Active).ToList();
                        return (object)Dto.Obj(
                            Dto.Field("defName", group.Key.defName),
                            Dto.Field("label", group.Key.label),
                            Dto.Field("items", group.Sum(thing => thing.stackCount)),
                            Dto.Field("stacks", group.Count()),
                            Dto.Field("forbiddenStacks", group.Count(thing => thing.IsForbidden(Faction.OfPlayer)) is int forbidden && forbidden > 0 ? (object)forbidden : null),
                            Dto.Field("daysUntilRot", rots.Count == 0 ? null : (object)(float)Math.Round(rots.Min(rot => rot.TicksUntilRotAtCurrentTemp) / (float)GenDate.TicksPerDay, 1)));
                    }).ToArray()));
        }

        // The Fishing tab's settings and state.
        internal static object Fishing(Zone_Fishing zone)
        {
            return Dto.Obj(
                Dto.Field("allowed", zone.Allowed),
                Dto.Field("mode", zone.repeatMode.ToString()),
                Dto.Field("repeatCount", zone.repeatCount),
                Dto.Field("targetCount", zone.targetCount),
                Dto.Field("pauseWhenSatisfied", zone.pauseWhenSatisfied),
                Dto.Field("unpauseAt", zone.unpauseAtCount),
                Dto.Field("targetPopulation", zone.targetPopulationPct),
                Dto.Field("fishOwned", zone.OwnedFishCount),
                Dto.Field("fishable", zone.HasAnyFishableCells),
                Dto.Field("frozen", zone.AllFishableCellsFrozen),
                Dto.Field("paused", zone.PausedDueToResourceCount),
                Dto.Field("fishingNow", zone.ShouldFishNow));
        }

        public static string ZoneId(Map map, Zone zone)
        {
            return "zone:" + map.uniqueID + ":" + zone.ID;
        }

        public static Zone FindZone(Map map, string id)
        {
            if (map == null || string.IsNullOrWhiteSpace(id))
            {
                return null;
            }
            return map.zoneManager.AllZones.FirstOrDefault(zone => ZoneId(map, zone) == id);
        }

        private sealed class ZoneRecord
        {
            public string Id;
            public string Kind;
            public string Label;
            public int CellCount;
            public IntVec3? RepresentativeCell;
            public IEnumerable<IntVec3> Cells;
            public Zone Zone;
            public Area Area;

            public static ZoneRecord ForZone(Map map, Zone zone)
            {
                IntVec3 representative = zone.Cells.Count == 0 ? IntVec3.Invalid : zone.Cells[0];
                string kind = zone is Zone_Stockpile ? "stockpile" : zone is Zone_Growing ? "growing" : zone is Zone_Fishing ? "fishing" : "zone";
                return new ZoneRecord
                {
                    Id = ZoneId(map, zone),
                    Kind = kind,
                    Label = zone.label,
                    CellCount = zone.Cells.Count,
                    RepresentativeCell = representative.IsValid ? (IntVec3?)representative : null,
                    Cells = zone.Cells,
                    Zone = zone
                };
            }

            public static ZoneRecord ForArea(Map map, Area area)
            {
                if (area == null)
                {
                    return null;
                }
                IntVec3 representative = IntVec3.Invalid;
                foreach (IntVec3 cell in area.ActiveCells)
                {
                    representative = cell;
                    break;
                }
                return new ZoneRecord
                {
                    Id = "area:" + map.uniqueID + ":" + area.ID,
                    Kind = "area",
                    Label = area.Label,
                    CellCount = area.TrueCount,
                    RepresentativeCell = representative.IsValid ? (IntVec3?)representative : null,
                    Cells = area.ActiveCells,
                    Area = area
                };
            }
        }
    }
}
