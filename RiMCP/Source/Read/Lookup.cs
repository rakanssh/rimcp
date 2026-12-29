using System.Collections.Generic;
using System.Linq;
using Verse;

namespace RiMCP.Read
{
    // Finding a thing or pawn by the id a reply gave: its ThingID or its load id.
    // The fog rule: a thing spawned on a fogged cell is not found on a map, exactly as an unknown id,
    // so a call cannot learn what the player cannot see. A thing found through something visible
    // that holds it (a pawn's gear, a caravan, a trade list, a building's owners) is matched by id
    // alone with In.
    internal static class Lookup
    {
        public static bool Is(Thing thing, string id)
        {
            if (thing == null || string.IsNullOrWhiteSpace(id))
            {
                return false;
            }
            string wanted = id.Trim();
            return thing.ThingID == wanted || thing.GetUniqueLoadID() == wanted;
        }

        public static bool Visible(Thing thing, Map map)
        {
            return thing.Spawned && thing.Map == map && !thing.Position.Fogged(map);
        }

        // A thing spawned on the map and not under fog.
        public static Thing Thing(Map map, string id)
        {
            return map == null || string.IsNullOrWhiteSpace(id) ? null : map.listerThings.AllThings.FirstOrDefault(thing => Is(thing, id) && Visible(thing, map));
        }

        // A pawn spawned on the map and not under fog.
        public static Pawn Pawn(Map map, string id)
        {
            return map == null || string.IsNullOrWhiteSpace(id) ? null : map.mapPawns.AllPawnsSpawned.FirstOrDefault(pawn => Is(pawn, id) && Visible(pawn, map));
        }

        // One of things a caller has already narrowed to what may be named.
        public static T In<T>(IEnumerable<T> things, string id) where T : Thing
        {
            return things.FirstOrDefault(thing => Is(thing, id));
        }
    }
}
