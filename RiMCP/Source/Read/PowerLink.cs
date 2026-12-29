using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RiMCP.Bridge;
using Verse;

namespace RiMCP.Read
{
    // Whether a building that takes power (ThingDef.ConnectToPower: a CompPowerTrader or battery
    // that does not itself transmit) would be wired to a power net where it stands. The game connects
    // it on spawn through PowerConnectionMaker.BestTransmitterForConnector: the nearest transmitter
    // (by straight-line distance) that transmits power now and allows wire connections, within
    // ConnectMaxDist (6) cells of the building's position in x and in z. A transmitter built later in
    // that reach connects it too (ConnectAllConnectorsToTransmitter).
    internal static class PowerLink
    {
        public const int ConnectMaxDist = 6;

        public static Dictionary<string, object> Preview(Map map, BuildableDef buildable, IntVec3 position)
        {
            ThingDef def = buildable as ThingDef;
            if (map == null || def == null || !def.ConnectToPower || !position.InBounds(map))
            {
                return null;
            }
            CompPower best = Best(map, position);
            if (best != null)
            {
                return Dto.Obj(
                    Dto.Field("connects", true),
                    Dto.Field("via", Transmitter(best.parent, position)),
                    Dto.Field("net", Net(best.transNet)));
            }
            Thing planned = map.listerThings.ThingsInGroup(ThingRequestGroup.Blueprint).Concat(map.listerThings.ThingsInGroup(ThingRequestGroup.BuildingFrame))
                .Where(site => site.Faction == Faction.OfPlayer && site.def.entityDefToBuild is ThingDef && ((ThingDef)site.def.entityDefToBuild).EverTransmitsPower && InReach(site.Position, position))
                .OrderBy(site => (site.Position - position).LengthHorizontalSquared)
                .FirstOrDefault();
            Building nearest = Transmitters(map).OrderBy(building => (building.Position - position).LengthHorizontalSquared).FirstOrDefault();
            return Dto.Obj(
                Dto.Field("connects", false),
                Dto.Field("reason", "no power conduit or other transmitter within " + ConnectMaxDist + " cells of " + position.x + "," + position.z + " (in x and in z)" +
                    (nearest == null ? "; the map has none." : "; the nearest is " + nearest.LabelShortCap.StripTags() + " at " + nearest.Position.x + "," + nearest.Position.z + ".")),
                Dto.Field("nearestTransmitter", nearest == null ? null : Transmitter(nearest, position)),
                Dto.Field("plannedTransmitterInReach", planned == null ? null : Dto.Obj(
                    Dto.Field("id", ReadUtil.ThingId(planned)),
                    Dto.Field("builds", planned.def.entityDefToBuild.defName),
                    Dto.Field("position", ReadUtil.Cell(planned.Position)),
                    Dto.Field("note", "it will connect once this is built"))));
        }

        // PowerConnectionMaker.BestTransmitterForConnector, without the disallowed nets.
        private static CompPower Best(Map map, IntVec3 position)
        {
            CellRect rect = CellRect.SingleCell(position).ExpandedBy(ConnectMaxDist).ClipInsideMap(map);
            CompPower best = null;
            float bestDistance = 999999f;
            foreach (IntVec3 cell in rect)
            {
                Building transmitter = cell.GetTransmitter(map);
                if (transmitter == null || transmitter.Destroyed)
                {
                    continue;
                }
                CompPower power = transmitter.PowerComp;
                if (power == null || !power.TransmitsPowerNow || transmitter.def.building != null && !transmitter.def.building.allowWireConnection)
                {
                    continue;
                }
                float distance = (transmitter.Position - position).LengthHorizontalSquared;
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = power;
                }
            }
            return best;
        }

        private static bool InReach(IntVec3 a, IntVec3 b)
        {
            return Math.Abs(a.x - b.x) <= ConnectMaxDist && Math.Abs(a.z - b.z) <= ConnectMaxDist;
        }

        private static IEnumerable<Building> Transmitters(Map map)
        {
            return map.listerBuildings.allBuildingsColonist.Where(building =>
            {
                CompPower power = building.PowerComp;
                return power != null && power.TransmitsPowerNow && (building.def.building == null || building.def.building.allowWireConnection);
            });
        }

        private static object Transmitter(Thing thing, IntVec3 from)
        {
            IntVec3 offset = thing.Position - from;
            return Dto.Obj(
                Dto.Field("id", ReadUtil.ThingId(thing)),
                Dto.Field("def", thing.def.defName),
                Dto.Field("position", ReadUtil.Cell(thing.Position)),
                Dto.Field("distance", (float)Math.Round(offset.LengthHorizontal, 1)),
                Dto.Field("cellsAway", Math.Max(Math.Abs(offset.x), Math.Abs(offset.z))));
        }

        private static object Net(PowerNet net)
        {
            if (net == null)
            {
                return null;
            }
            return Dto.Obj(
                Dto.Field("netPowerW", (float)Math.Round(net.CurrentEnergyGainRate() / CompPower.WattsToWattDaysPerTick, 1)),
                Dto.Field("storedEnergy", (float)Math.Round(net.CurrentStoredEnergy(), 1)),
                Dto.Field("hasPowerSource", net.hasPowerSource));
        }

        // A net's transmitters (conduits and the buildings that carry power) as runs of cells along
        // x, one string per run: far smaller than a building object per conduit.
        public static string[] Runs(PowerNet net)
        {
            return RunsOf(net.transmitters.Where(comp => comp.parent != null).SelectMany(comp => comp.parent.OccupiedRect().Cells));
        }

        // "x,z" for a lone cell, "x1-x2,z" for a run along x; rows by z, then x.
        public static string[] RunsOf(IEnumerable<IntVec3> cells)
        {
            List<string> runs = new List<string>();
            foreach (IGrouping<int, int> row in cells.Distinct().GroupBy(cell => cell.z, cell => cell.x).OrderBy(row => row.Key))
            {
                List<int> xs = row.OrderBy(x => x).ToList();
                int start = xs[0], previous = xs[0];
                for (int i = 1; i <= xs.Count; i++)
                {
                    if (i < xs.Count && xs[i] == previous + 1)
                    {
                        previous = xs[i];
                        continue;
                    }
                    runs.Add(start == previous ? start + "," + row.Key : start + "-" + previous + "," + row.Key);
                    if (i < xs.Count)
                    {
                        start = previous = xs[i];
                    }
                }
            }
            return runs.ToArray();
        }
    }
}
