using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using RimWorld;
using Verse;

namespace RiMCP.Read
{
    // A wind turbine's clear area, as CompPowerPlantWind.RecalculateBlockages checks it: the cells
    // WindTurbineUtility.CalculateWindCells gives (what PlaceWorker_WindTurbine draws), each blocked
    // by a roof or by a thing whose def blocks wind, such as a tree or a wall. Each blocked cell cuts
    // the output (PowerReductionPercentPerObstacle).
    internal static class WindPath
    {
        private static readonly FieldInfo BlockedCells = typeof(CompPowerPlantWind).GetField("windPathBlockedCells", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static readonly FieldInfo Reduction = typeof(CompPowerPlantWind).GetField("PowerReductionPercentPerObstacle", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);

        public static bool IsWindTurbine(BuildableDef def)
        {
            ThingDef thing = def as ThingDef;
            return thing != null && thing.comps != null && thing.comps.Any(comp => comp.compClass != null && typeof(CompPowerPlantWind).IsAssignableFrom(comp.compClass));
        }

        public static Dictionary<string, object> Describe(Map map, IntVec3 center, Rot4 rotation, IntVec2 size)
        {
            List<IntVec3> cells = WindTurbineUtility.CalculateWindCells(center, rotation, size).ToList();
            List<IntVec3> inside = cells.Where(cell => cell.InBounds(map)).ToList();
            List<object> blockers = new List<object>();
            int roofed = 0;
            int blocked = 0;
            foreach (IntVec3 cell in inside)
            {
                if (map.roofGrid.Roofed(cell))
                {
                    roofed++;
                    blocked++;
                    continue;
                }
                Thing blocking = map.thingGrid.ThingsListAt(cell).FirstOrDefault(thing => thing.def.blockWind);
                if (blocking != null)
                {
                    blocked++;
                    blockers.Add(Dto.Obj(
                        Dto.Field("id", ReadUtil.ThingId(blocking)),
                        Dto.Field("def", blocking.def.defName),
                        Dto.Field("label", blocking.LabelShortCap.StripTags()),
                        Dto.Field("kind", blocking is Plant ? (blocking.def.plant != null && blocking.def.plant.IsTree ? "tree" : "plant") : blocking is Building ? "building" : "thing"),
                        Dto.Field("cell", ReadUtil.Cell(cell))));
                }
            }
            CellRect bounds = CellRect.FromCellList(cells);
            return Dto.Obj(
                Dto.Field("area", Dto.Obj(Dto.Field("x", bounds.minX), Dto.Field("z", bounds.minZ), Dto.Field("width", bounds.Width), Dto.Field("height", bounds.Height))),
                Dto.Field("cellCount", cells.Count),
                Dto.Field("blockedCells", blocked),
                Dto.Field("roofedCells", roofed > 0 ? (object)roofed : null),
                Dto.Field("blockers", blockers.Take(100).ToArray()),
                Dto.Field("reductionPerBlockedCell", Reduction == null ? null : Reduction.GetValue(null)));
        }

        // A built turbine: its path as the game last worked it out, and its output now.
        public static Dictionary<string, object> Of(Building building)
        {
            CompPowerPlantWind wind = building.TryGetComp<CompPowerPlantWind>();
            if (wind == null || !building.Spawned)
            {
                return null;
            }
            Dictionary<string, object> path = Describe(building.Map, building.Position, building.Rotation, building.def.size);
            List<IntVec3> gameBlocked = BlockedCells == null ? null : BlockedCells.GetValue(wind) as List<IntVec3>;
            if (gameBlocked != null)
            {
                path["blockedCells"] = gameBlocked.Count;
            }
            path["powerOutput"] = Math.Round(wind.PowerOutput, 1);
            return path;
        }
    }
}
