using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;
using Verse.AI;

namespace RiMCP.Read
{
    // Mental breaks as the game makes them: a MentalBreakDef starts a mental state (Berserk,
    // Wander_Sad, ...), or does something else through its worker: MentalBreakWorker_Catatonic adds
    // the CatatonicBreakdown hediff, and MentalBreakWorker_RunWild turns the pawn into a wild man
    // outside the colony. Mental states no break starts (SocialFighting, WanderConfused, an
    // animal's Roaming) are not breaks, and a baby's fits are MentalFitDefs, not breaks.
    internal static class MentalBreaks
    {
        private static HashSet<MentalStateDef> states;

        private static HashSet<MentalStateDef> States
        {
            get
            {
                return states ?? (states = new HashSet<MentalStateDef>(DefDatabase<MentalBreakDef>.AllDefsListForReading.Where(def => def.mentalState != null).Select(def => def.mentalState)));
            }
        }

        public static bool IsBreakState(MentalStateDef def)
        {
            return def != null && States.Contains(def);
        }

        // The break a pawn is in now: its mental state's defName when a break starts that state,
        // Catatonic, RunWild, or null.
        public static string Of(Pawn pawn)
        {
            if (pawn == null || pawn.Dead)
            {
                return null;
            }
            if (IsBreakState(pawn.MentalStateDef))
            {
                return pawn.MentalStateDef.defName;
            }
            if (pawn.health != null && pawn.health.hediffSet != null && pawn.health.hediffSet.HasHediff(HediffDefOf.CatatonicBreakdown))
            {
                return "Catatonic";
            }
            if (pawn.IsWildMan() && pawn.Faction == null)
            {
                return "RunWild";
            }
            return null;
        }
    }
}
