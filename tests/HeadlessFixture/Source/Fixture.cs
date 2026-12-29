using System.Linq;
using RimWorld;
using Verse;

namespace RiMCPHeadlessFixture
{
    // Places what the headless smoke cases need on the quicktest map, once, when the map is made:
    // a loaded rocketswarm launcher near the colonists on a conduit, with the dev setting for unlimited power.
    public class FixtureMapComponent : MapComponent
    {
        private bool placed;

        public FixtureMapComponent(Map map) : base(map)
        {
        }

        public override void ExposeData()
        {
            Scribe_Values.Look(ref placed, "placed");
        }

        public override void FinalizeInit()
        {
            if (placed || !map.IsPlayerHome)
            {
                return;
            }
            placed = true;
            DebugSettings.unlimitedPower = true;
            PlaceGravship();
            PlacePrisoner();
            ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail("Turret_RocketswarmLauncher");
            Pawn colonist = map.mapPawns.FreeColonistsSpawned.FirstOrDefault();
            if (def == null || colonist == null)
            {
                return;
            }
            IntVec3 cell;
            if (!CellFinder.TryFindRandomCellNear(colonist.Position, map, 12, c => GenAdj.OccupiedRect(c, Rot4.North, def.size).Cells.All(o => o.InBounds(map) && o.Standable(map) && o.GetFirstBuilding(map) == null && !o.Fogged(map)), out cell))
            {
                return;
            }
            // A conduit under it makes a power net, which unlimited power then fills.
            Thing conduit = ThingMaker.MakeThing(ThingDefOf.PowerConduit);
            conduit.SetFaction(Faction.OfPlayer);
            GenSpawn.Spawn(conduit, cell, map);
            Thing launcher = ThingMaker.MakeThing(def);
            launcher.SetFaction(Faction.OfPlayer);
            GenSpawn.Spawn(launcher, cell, map, Rot4.North);
            Log.Message("RiMCP headless fixture: rocketswarm launcher " + launcher.ThingID + " at " + cell);
        }

        // A prisoner of the colony to recruit, next to the colonists.
        private void PlacePrisoner()
        {
            Pawn colonist = map.mapPawns.FreeColonistsSpawned.FirstOrDefault();
            Faction faction = Find.FactionManager.AllFactionsListForReading.FirstOrDefault(f => !f.IsPlayer && f.def.humanlikeFaction && !f.Hidden);
            if (colonist == null || faction == null)
            {
                return;
            }
            Pawn prisoner = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Villager, faction));
            IntVec3 cell = CellFinder.StandableCellNear(colonist.Position, map, 6);
            GenSpawn.Spawn(prisoner, cell, map);
            prisoner.guest.SetGuestStatus(Faction.OfPlayer, GuestStatus.Prisoner);
            prisoner.guest.SetExclusiveInteraction(PrisonerInteractionModeDefOf.AttemptRecruit);
            Log.Message("RiMCP headless fixture: prisoner " + prisoner.ThingID);
        }

        // With Odyssey: the starting gravship as the gravship scenario builds it
        // (ScenPart_PlayerPawnsArriveMethod.DoGravship), away from the colonists, with full tanks.
        private void PlaceGravship()
        {
            if (!ModsConfig.OdysseyActive)
            {
                return;
            }
            Pawn colonist = map.mapPawns.FreeColonistsSpawned.FirstOrDefault();
            if (colonist == null)
            {
                return;
            }
            Sketch sketch = RimWorld.SketchGen.SketchGen.Generate(SketchResolverDefOf.Gravship, new RimWorld.SketchGen.SketchResolveParams { sketch = new Sketch() });
            System.Collections.Generic.HashSet<IntVec3> cells = sketch.OccupiedRect.Cells.Select(c => c - sketch.OccupiedCenter).ToHashSet();
            IntVec3 spot = colonist.Position + new IntVec3(0, 0, 30);
            if (!spot.InBounds(map))
            {
                spot = colonist.Position - new IntVec3(0, 0, 30);
            }
            GravshipPlacementUtility.ClearAreaForGravship(map, spot, cells);
            System.Collections.Generic.List<Thing> spawned = new System.Collections.Generic.List<Thing>();
            sketch.Spawn(map, spot, Faction.OfPlayer, Sketch.SpawnPosType.OccupiedCenter, Sketch.SpawnMode.Normal, wipeIfCollides: true, forceTerrainAffordance: true, clearEdificeWhereFloor: true, spawned, dormant: false, buildRoofsInstantly: true);
            foreach (Thing thing in spawned)
            {
                CompRefuelable fuel = thing.TryGetComp<CompRefuelable>();
                if (fuel != null)
                {
                    fuel.Refuel(fuel.Props.fuelCapacity);
                }
            }
            Log.Message("RiMCP headless fixture: gravship of " + spawned.Count + " things at " + spot);
        }
    }
}
