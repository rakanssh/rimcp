using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RiMCP.Command;
using Verse;
using Verse.AI;

namespace RiMCP.Read
{
    // Why a building that takes power or fuel is not running, in the game's own terms, and what a
    // broken-down one needs to be repaired.
    internal static class PowerCause
    {
        // The first cause that holds, in the order the game turns a building off:
        // CompBreakdownable (a "Breakdown" signal sets PowerOn false, and the power net never turns a
        // broken-down part back on), CompRefuelable, CompFlickable and CompSchedule
        // (FlickUtility.WantsToBeOn), no PowerNet, and PowerNet.CanPowerNow. Null when it runs.
        public static string OffCause(Building building)
        {
            if (building.IsBrokenDown())
            {
                return "broken down: needs 1 component and a colonist with Construction work to repair it";
            }
            CompRefuelable fuel = building.TryGetComp<CompRefuelable>();
            if (fuel != null && !fuel.HasFuel)
            {
                return "out of fuel";
            }
            CompPowerTrader power = building.TryGetComp<CompPowerTrader>();
            if (power == null || power.PowerOn)
            {
                return null;
            }
            CompFlickable flick = building.TryGetComp<CompFlickable>();
            if (flick != null && !flick.SwitchIsOn)
            {
                return "switched off";
            }
            CompSchedule schedule = building.TryGetComp<CompSchedule>();
            if (schedule != null && !schedule.Allowed)
            {
                return "off by its schedule";
            }
            if (!FlickUtility.WantsToBeOn(building))
            {
                return "off: it does not want power now";
            }
            if (power.PowerNet == null)
            {
                return "not connected to a power grid";
            }
            return power.PowerNet.CanPowerNow(power)
                ? "waiting for its grid to switch it on"
                : "no power: its grid's generation and stored energy fall short";
        }

        // For a broken-down building: what its repair needs, as WorkGiver_FixBrokenDownBuilding
        // checks it (repairable, the colony's, in the home area, not marked to deconstruct, not
        // burning, a reachable unforbidden component), and who would do it: colonists with
        // Construction work on who can reach both. Null when it is not broken down.
        public static Dictionary<string, object> Repair(Building building)
        {
            if (!building.IsBrokenDown() || !building.Spawned)
            {
                return null;
            }
            Map map = building.Map;
            List<string> blockers = new List<string>();
            if (!building.def.building.repairable)
            {
                blockers.Add("the game does not repair this building");
            }
            if (building.Faction != Faction.OfPlayer)
            {
                blockers.Add("not the colony's");
            }
            if (!map.areaManager.Home[building.Position])
            {
                blockers.Add("not in the home area");
            }
            if (map.designationManager.DesignationOn(building, DesignationDefOf.Deconstruct) != null)
            {
                blockers.Add("marked to deconstruct");
            }
            if (building.IsBurning())
            {
                blockers.Add("on fire");
            }
            // Only components the player can see and the colony may use.
            List<Thing> components = map.listerThings.ThingsOfDef(ThingDefOf.ComponentIndustrial)
                .Where(thing => Lookup.Visible(thing, map) && !thing.IsForbidden(Faction.OfPlayer)).ToList();
            if (components.Count == 0)
            {
                blockers.Add("no unforbidden component on the map");
            }
            List<object> repairers = new List<object>();
            List<string> whyNot = new List<string>();
            foreach (Pawn pawn in map.mapPawns.FreeColonistsSpawned)
            {
                string why = WhyNotRepairer(pawn, building, components);
                if (why == null)
                {
                    repairers.Add(AgentLog.Name(pawn));
                }
                else
                {
                    whyNot.Add(AgentLog.Name(pawn) + ": " + why);
                }
            }
            if (repairers.Count == 0 && blockers.Count == 0)
            {
                blockers.Add("no colonist will repair it");
            }
            return Dto.Obj(
                Dto.Field("needs", "1 component and a repair job (Construction work)"),
                Dto.Field("componentsAvailable", components.Sum(thing => thing.stackCount)),
                Dto.Field("repairers", repairers.Count == 0 ? null : repairers.ToArray()),
                Dto.Field("blockers", blockers.Count == 0 ? null : blockers.ToArray()),
                Dto.Field("whyNotColonists", repairers.Count == 0 && whyNot.Count > 0 ? whyNot.ToArray() : null));
        }

        // A short reason a repair is not happening, for a risk line: the first blocker, or null.
        public static string RepairBlocker(Building building)
        {
            Dictionary<string, object> repair = Repair(building);
            if (repair == null)
            {
                return null;
            }
            string[] blockers = repair.ContainsKey("blockers") ? (string[])repair["blockers"] : null;
            return blockers == null ? null : blockers[0];
        }

        private static string WhyNotRepairer(Pawn pawn, Building building, List<Thing> components)
        {
            if (pawn.WorkTypeIsDisabled(WorkTypeDefOf.Construction))
            {
                return "will never do construction";
            }
            if (pawn.workSettings == null || !pawn.workSettings.WorkIsActive(WorkTypeDefOf.Construction))
            {
                return "Construction work is off";
            }
            if (!pawn.CanReach(building, PathEndMode.Touch, Danger.Deadly))
            {
                return "cannot reach it";
            }
            if (components.Count > 0 && !components.Any(thing => !thing.IsForbidden(pawn) && pawn.CanReach(thing, PathEndMode.InteractionCell, pawn.NormalMaxDanger())))
            {
                return "cannot reach a component";
            }
            return null;
        }
    }
}
