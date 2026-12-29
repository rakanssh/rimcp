using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RiMCP.Bridge;
using Verse;
using Verse.AI;

namespace RiMCP.Read
{
    // What holds up a blueprint or frame, as the construction work givers check it: a thing in the
    // way (GenConstruct.FirstBlockingThing), the building to move or install held by someone (a
    // reservation, or a bed's sleeper), and, for one pawn, GenConstruct.CanConstruct's reason.
    internal static class ConstructionStatus
    {
        public static bool IsConstruction(Thing thing)
        {
            return thing is Blueprint || thing is Frame;
        }

        public static IEnumerable<Thing> At(Map map, IntVec3 cell)
        {
            return cell.InBounds(map) ? cell.GetThingList(map).Where(IsConstruction).ToList() : Enumerable.Empty<Thing>();
        }

        public static Thing Find(Map map, string id)
        {
            if (map == null || string.IsNullOrWhiteSpace(id))
            {
                return null;
            }
            return map.listerThings.ThingsInGroup(ThingRequestGroup.Blueprint).Concat(map.listerThings.ThingsInGroup(ThingRequestGroup.BuildingFrame))
                .FirstOrDefault(thing => thing.Faction == Faction.OfPlayer && Lookup.Is(thing, id));
        }

        // get_building on a blueprint or frame: what it builds and how it stands, the materials it
        // takes (IConstructible) and has had delivered, and for a cooler or vent the sides it will have.
        public static Dictionary<string, object> Detail(Thing site)
        {
            Dictionary<string, object> dto = Describe(site);
            Map map = site.Map;
            ThingDef builds = site.def.entityDefToBuild as ThingDef;
            dto["label"] = site.LabelCap.StripTags();
            dto["rotation"] = RiMCP.Command.BuildPlacement.RotationName(site.Rotation);
            IConstructible constructible = site as IConstructible;
            Frame frame = site as Frame;
            if (constructible != null && !(site is Blueprint_Install))
            {
                ThingDef stuff = constructible.EntityToBuildStuff();
                dto["stuff"] = stuff == null ? null : stuff.defName;
                dto["cost"] = constructible.TotalMaterialCost().Select(cost =>
                {
                    int needed = constructible.ThingCountNeeded(cost.thingDef);
                    return (object)Dto.Obj(
                        Dto.Field("defName", cost.thingDef.defName),
                        Dto.Field("label", cost.thingDef.label),
                        Dto.Field("total", cost.count),
                        Dto.Field("delivered", cost.count - needed),
                        Dto.Field("stillNeeded", needed));
                }).ToArray();
            }
            if (frame != null)
            {
                dto["workDone"] = (float)Math.Round(frame.workDone, 1);
                dto["workToBuild"] = (float)Math.Round(frame.WorkToBuild, 1);
                dto["percentComplete"] = (float)Math.Round(frame.PercentComplete, 3);
            }
            Dictionary<string, object> temperature = TempControl.Preview(map, builds, site.Position, site.Rotation);
            if (temperature != null)
            {
                dto["temperatureControlOnceBuilt"] = temperature;
            }
            Dictionary<string, object> power = PowerLink.Preview(map, builds, site.Position);
            if (power != null)
            {
                dto["powerOnceBuilt"] = power;
            }
            return dto;
        }

        public static Dictionary<string, object> Describe(Thing site)
        {
            Blueprint_Install install = site as Blueprint_Install;
            Thing moving = install == null ? null : install.MiniToInstallOrBuildingToReinstall;
            Thing blocking = GenConstruct.FirstBlockingThing(site, null);
            return Dto.Obj(
                Dto.Field("id", ReadUtil.ThingId(site)),
                Dto.Field("kind", site is Blueprint_Install ? (moving is MinifiedThing ? "install" : "reinstall") : site is Blueprint ? "blueprint" : "frame"),
                Dto.Field("builds", site.def.entityDefToBuild == null ? null : site.def.entityDefToBuild.defName),
                Dto.Field("position", ReadUtil.Cell(site.Position)),
                Dto.Field("thingToInstall", moving == null ? null : Dto.Obj(Dto.Field("id", ReadUtil.ThingId(moving)), Dto.Field("label", moving.LabelShortCap.StripTags()))),
                Dto.Field("blockedBy", blocking == null ? null : Dto.Obj(Dto.Field("id", ReadUtil.ThingId(blocking)), Dto.Field("label", blocking.LabelShortCap.StripTags()))),
                Dto.Field("reservedBy", moving == null ? null : HoldersDto(moving)),
                Dto.Field("unreachable", site.Spawned && !Layout.ColonyCanReach(site) ? (object)true : null),
                Dto.Field("materials", site.Spawned && Materials(site, null, site.Map).Count > 0 ? Materials(site, null, site.Map).ToArray() : null));
        }

        // Who holds the building being moved: its reservation, or those asleep in it.
        private static List<KeyValuePair<Pawn, string>> Holders(Thing moving, Pawn asking)
        {
            List<KeyValuePair<Pawn, string>> holders = new List<KeyValuePair<Pawn, string>>();
            Map map = moving.MapHeld;
            if (map != null && moving.Spawned)
            {
                Pawn reserver = map.reservationManager.FirstRespectedReserver(moving, asking ?? map.mapPawns.FreeColonistsSpawned.FirstOrDefault());
                if (reserver != null)
                {
                    holders.Add(new KeyValuePair<Pawn, string>(reserver, "reserved"));
                }
            }
            Building_Bed bed = moving as Building_Bed;
            if (bed != null && bed.Spawned)
            {
                foreach (Pawn sleeper in bed.CurOccupants.Where(each => holders.All(held => held.Key != each)))
                {
                    holders.Add(new KeyValuePair<Pawn, string>(sleeper, "inBed"));
                }
            }
            return holders;
        }

        private static object[] HoldersDto(Thing moving)
        {
            List<KeyValuePair<Pawn, string>> holders = Holders(moving, null);
            return holders.Count == 0 ? null : holders.Select(held => (object)Dto.Obj(Dto.Field("pawn", SummaryDto.Pawn(held.Key)), Dto.Field("why", held.Value))).ToArray();
        }

        // Why a pawn's menu offers no construction here, for each blueprint or frame at the cell.
        // What the site still needs (IConstructible.ThingCountNeeded) against the map's stock:
        // short, or there but forbidden or out of the pawn's reach.
        public static List<string> Materials(Thing site, Pawn pawn, Map map)
        {
            List<string> lines = new List<string>();
            IConstructible constructible = site as IConstructible;
            if (constructible == null || site is Blueprint_Install)
            {
                return lines;
            }
            foreach (ThingDefCountClass cost in constructible.TotalMaterialCost())
            {
                int needed = constructible.ThingCountNeeded(cost.thingDef);
                if (needed <= 0)
                {
                    continue;
                }
                List<Thing> stock = map.listerThings.ThingsOfDef(cost.thingDef).Where(thing => thing.Spawned && !thing.Position.Fogged(map)).ToList();
                int total = stock.Sum(thing => thing.stackCount);
                int forbidden = stock.Where(thing => thing.IsForbidden(Faction.OfPlayer)).Sum(thing => thing.stackCount);
                int unreachable = pawn == null ? 0 : stock.Where(thing => !thing.IsForbidden(Faction.OfPlayer) && !pawn.CanReach(thing, Verse.AI.PathEndMode.ClosestTouch, Danger.Deadly)).Sum(thing => thing.stackCount);
                int usable = total - forbidden - unreachable;
                string name = cost.thingDef.label;
                if (total < needed)
                {
                    lines.Add("missing " + (needed - total) + " " + name + " (" + total + " of " + needed + " available).");
                }
                else if (usable < needed)
                {
                    lines.Add("needs " + needed + " " + name + ": " + total + " on the map, but " + (forbidden > 0 ? forbidden + " forbidden" : "") + (forbidden > 0 && unreachable > 0 ? " and " : "") + (unreachable > 0 ? unreachable + " out of reach" : "") + ".");
                }
            }
            return lines;
        }

        public static string[] WhyNot(Pawn pawn, Map map, IntVec3 cell)
        {
            List<string> reasons = new List<string>();
            foreach (Thing site in At(map, cell))
            {
                string label = site.LabelShortCap.StripTags();
                if (pawn.WorkTypeIsDisabled(WorkTypeDefOf.Construction))
                {
                    reasons.Add(pawn.LabelShortCap + " cannot do Construction.");
                    break;
                }
                Blueprint_Install install = site as Blueprint_Install;
                Thing moving = install == null ? null : install.MiniToInstallOrBuildingToReinstall;
                if (moving != null)
                {
                    foreach (KeyValuePair<Pawn, string> held in Holders(moving, pawn))
                    {
                        reasons.Add(label + ": " + moving.LabelShortCap.StripTags() + " is " + (held.Value == "inBed" ? "in use by " : "reserved by ") + held.Key.LabelShortCap + ".");
                    }
                }
                Thing blocking = GenConstruct.FirstBlockingThing(site, pawn);
                if (blocking != null)
                {
                    reasons.Add(label + ": blocked by " + blocking.LabelShortCap.StripTags() + (IsConstruction(blocking) ? ", which must be finished first." : "."));
                }
                reasons.AddRange(Materials(site, pawn, map).Select(line => label + ": " + line));
                JobFailReason.Clear();
                if (!GenConstruct.CanConstruct(site, pawn, true, true, null) && JobFailReason.HaveReason)
                {
                    reasons.Add(label + ": " + JobFailReason.Reason.StripTags());
                }
                JobFailReason.Clear();
            }
            return reasons.Distinct().ToArray();
        }
    }
}
