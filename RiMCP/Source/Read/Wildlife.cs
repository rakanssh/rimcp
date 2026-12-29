using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RiMCP.Bridge;
using RiMCP.Command;
using Verse;

namespace RiMCP.Read
{
    // The wild animals on a map by species: how many, where their groups are, and what a hunter or
    // tamer should know before marking one.
    internal static class Wildlife
    {
        // Animals within this many cells of one another count as one group.
        public const float GroupLink = 12f;

        // TameChanceFactorCurve_Wildness in InteractionWorker_RecruitAttempt.
        private static readonly SimpleCurve TameWildnessFactor = new SimpleCurve
        {
            new CurvePoint(1f, 0f),
            new CurvePoint(0.5f, 1f),
            new CurvePoint(0f, 2f)
        };

        public static IEnumerable<Pawn> WildAnimals(Map map)
        {
            return map.mapPawns.AllPawnsSpawned
                .Where(pawn => pawn.IsAnimal && pawn.Faction == null && !pawn.Dead && !pawn.Position.Fogged(map))
                .ToList();
        }

        // Where distances are measured from: the home area's centre, else the colonists', else
        // the map's.
        public static IntVec3 ColonyCentre(Map map, out string from)
        {
            List<IntVec3> home = map.areaManager.Home == null ? new List<IntVec3>() : map.areaManager.Home.ActiveCells.ToList();
            if (home.Count > 0)
            {
                from = "home area centre";
                return Mean(home);
            }
            List<IntVec3> colonists = map.mapPawns.FreeColonistsSpawned.Select(pawn => pawn.Position).ToList();
            if (colonists.Count > 0)
            {
                from = "colonists' centre";
                return Mean(colonists);
            }
            from = "map centre";
            return map.Center;
        }

        private static IntVec3 Mean(List<IntVec3> cells)
        {
            return new IntVec3((int)Math.Round(cells.Average(cell => cell.x)), 0, (int)Math.Round(cells.Average(cell => cell.z)));
        }

        // Groups by single linkage: an animal within GroupLink of any member joins it.
        public static List<List<Pawn>> Groups(List<Pawn> animals)
        {
            List<List<Pawn>> groups = new List<List<Pawn>>();
            HashSet<Pawn> left = new HashSet<Pawn>(animals);
            while (left.Count > 0)
            {
                Pawn seed = left.First();
                left.Remove(seed);
                List<Pawn> group = new List<Pawn> { seed };
                for (int i = 0; i < group.Count; i++)
                {
                    List<Pawn> near = left.Where(other => other.Position.InHorDistOf(group[i].Position, GroupLink)).ToList();
                    foreach (Pawn other in near)
                    {
                        left.Remove(other);
                        group.Add(other);
                    }
                }
                groups.Add(group);
            }
            return groups;
        }

        public static object[] Summary(Map map)
        {
            string from;
            IntVec3 centre = ColonyCentre(map, out from);
            List<Pawn> hunters = map.mapPawns.FreeColonistsSpawned.Where(pawn => pawn.workSettings != null && pawn.workSettings.WorkIsActive(WorkTypeDefOf.Hunting)).ToList();
            bool armed = hunters.Any(pawn => !pawn.Downed && WorkGiver_HunterHunt.HasHuntingWeapon(pawn));
            List<Pawn> handlers = map.mapPawns.FreeColonistsSpawned.Where(pawn => !pawn.WorkTypeIsDisabled(WorkTypeDefOf.Handling) && pawn.skills != null &&
                pawn.health.capacities.CapableOf(PawnCapacityDefOf.Talking) && pawn.health.capacities.CapableOf(PawnCapacityDefOf.Manipulation)).ToList();
            return WildAnimals(map)
                .GroupBy(pawn => pawn.def)
                .OrderBy(species => species.Min(pawn => pawn.Position.DistanceToSquared(centre)))
                .Select(species => Species(map, species.Key, species.ToList(), centre, from, hunters.Count > 0, armed, handlers))
                .ToArray();
        }

        private static object Species(Map map, ThingDef def, List<Pawn> animals, IntVec3 centre, string from, bool anyHunter, bool armed, List<Pawn> handlers)
        {
            Pawn sample = animals.FirstOrDefault(pawn => pawn.ageTracker.Adult) ?? animals[0];
            RaceProperties race = def.race;
            object[] groups = Groups(animals)
                .OrderBy(group => group.Min(pawn => pawn.Position.DistanceToSquared(centre)))
                .Select(group => Group(group, centre))
                .ToArray();
            int hunt = animals.Count(pawn => map.designationManager.DesignationOn(pawn, DesignationDefOf.Hunt) != null);
            int tame = animals.Count(pawn => map.designationManager.DesignationOn(pawn, DesignationDefOf.Tame) != null);
            float manhunter = PawnUtility.GetManhunterOnDamageChance(def);
            List<string> huntNotes = new List<string>();
            if (!anyHunter)
            {
                huntNotes.Add("MessageNoHuntersAvailable".Translate().ToString());
            }
            else if (!armed)
            {
                huntNotes.Add("MessageNoHuntersWithProperWeapon".Translate().ToString());
            }
            // Designator_Hunt warns when the race's own chance is at least 1.5%.
            if (race.manhunterOnDamageChance >= 0.015f)
            {
                huntNotes.Add(def.LabelCap + " has a " + manhunter.ToStringPercent() + " chance to turn on its attacker each time it is harmed (the game's warning; closer shots and a hunter's stealth change it per shot).");
            }
            if (race.predator)
            {
                huntNotes.Add("a predator: it hunts prey up to body size " + race.maxPreyBodySize.ToString("0.##") + ", colonists and pets included when hungry.");
            }
            if (race.herdAnimal)
            {
                huntNotes.Add("a herd animal: when one is harmed, packmates within 24 cells may flee (10% each time).");
            }
            return Dto.Obj(
                Dto.Field("defName", def.defName),
                Dto.Field("label", def.label),
                Dto.Field("count", animals.Count),
                Dto.Field("adults", animals.Count(pawn => pawn.ageTracker.Adult)),
                Dto.Field("young", animals.Count(pawn => !pawn.ageTracker.Adult)),
                Dto.Field("nearestCells", (int)Math.Round(Math.Sqrt(animals.Min(pawn => pawn.Position.DistanceToSquared(centre))))),
                Dto.Field("distanceFrom", from),
                Dto.Field("groups", groups),
                Dto.Field("markedHunt", hunt > 0 ? (object)hunt : null),
                Dto.Field("markedTame", tame > 0 ? (object)tame : null),
                Dto.Field("perAnimal", Dto.Obj(
                    Dto.Field("from", sample.ageTracker.Adult ? "an adult" : "a young one (no adult here)"),
                    Dto.Field("meat", Yield(sample, StatDefOf.MeatAmount, race.meatDef)),
                    Dto.Field("leather", Yield(sample, StatDefOf.LeatherAmount, race.leatherDef)),
                    Dto.Field("bodySize", (float)Math.Round(sample.BodySize, 2)),
                    Dto.Field("combatPower", sample.kindDef.combatPower))),
                Dto.Field("manhunterOnHarm", (float)Math.Round(manhunter, 3)),
                Dto.Field("predator", race.predator ? (object)true : null),
                Dto.Field("herdAnimal", race.herdAnimal ? (object)true : null),
                Dto.Field("huntNotes", huntNotes.Count == 0 ? null : huntNotes.ToArray()),
                Dto.Field("taming", Taming(sample, handlers)));
        }

        private static object Yield(Pawn sample, StatDef stat, ThingDef product)
        {
            if (product == null)
            {
                return null;
            }
            float amount = sample.GetStatValue(stat);
            return amount <= 0f ? null : (object)((int)Math.Round(amount) + " " + product.label);
        }

        private static object Group(List<Pawn> group, IntVec3 centre)
        {
            IntVec3 mid = Mean(group.Select(pawn => pawn.Position).ToList());
            Pawn nearest = group.OrderBy(pawn => pawn.Position.DistanceToSquared(centre)).First();
            return Dto.Obj(
                Dto.Field("count", group.Count),
                Dto.Field("centre", ReadUtil.Cell(mid)),
                Dto.Field("spread", (int)Math.Ceiling(group.Max(pawn => Math.Sqrt(pawn.Position.DistanceToSquared(mid))))),
                Dto.Field("distance", (int)Math.Round(mid.DistanceTo(centre))),
                Dto.Field("nearestId", ReadUtil.ThingId(nearest)));
        }

        // As InteractionWorker_RecruitAttempt rolls it for a tame attempt, for the handler with the
        // best chance; TameUtility warns when no handler has the minimum Animals skill.
        private static object Taming(Pawn sample, List<Pawn> handlers)
        {
            if (!TameUtility.CanTame(sample))
            {
                return Dto.Obj(Dto.Field("canTame", false));
            }
            float wildness = sample.GetStatValue(StatDefOf.Wildness);
            int minSkill = TrainableUtility.MinimumHandlingSkill(sample);
            Pawn best = handlers.OrderByDescending(pawn => pawn.GetStatValue(StatDefOf.TameAnimalChance)).FirstOrDefault();
            Pawn skilled = handlers.OrderByDescending(pawn => pawn.skills.GetSkill(SkillDefOf.Animals).Level).FirstOrDefault();
            return Dto.Obj(
                Dto.Field("canTame", true),
                Dto.Field("wildness", (float)Math.Round(wildness, 2)),
                Dto.Field("minimumAnimalsSkill", minSkill),
                Dto.Field("bestHandler", best == null ? null : AgentLog.Name(best)),
                Dto.Field("chancePerAttempt", best == null ? null : (object)(float)Math.Round(Math.Min(1f, best.GetStatValue(StatDefOf.TameAnimalChance) * TameWildnessFactor.Evaluate(wildness)), 3)),
                Dto.Field("noHandlerSkilledEnough", skilled != null && skilled.skills.GetSkill(SkillDefOf.Animals).Level < minSkill ? (object)(AgentLog.Name(skilled) + " has Animals " + skilled.skills.GetSkill(SkillDefOf.Animals).Level + ", " + minSkill + " needed") : null),
                Dto.Field("manhunterOnTameFail", (float)Math.Round(PawnUtility.GetManhunterOnTameFailChance(sample.def), 3)));
        }
    }
}
