using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using RiMCP.Bridge;
using UnityEngine;
using Verse;

namespace RiMCP.Read
{
    internal static class GameReadService
    {

        public static BridgeResponse GetGameContext(BridgeRequest request, RouteMatch route)
        {
            ReadContext context = ReadContext.From(request);
            object maps = Find.Maps == null
                ? new object[0]
                : Find.Maps.Select(ReadUtil.MapSummary).ToArray();

            return ReadEnvelope.Ok(context, Dto.Obj(
                Dto.Field("programState", Current.ProgramState.ToString()),
                Dto.Field("versions", RiMCP.Util.BuildInfo.Describe()),
                Dto.Field("agentReference", RiMCPMod.AgentReferencePath),
                Dto.Field("world", SerializeWorldInfo()),
                Dto.Field("time", SerializeTime(context.Tick, context.Map)),
                Dto.Field("currentMap", ReadUtil.MapSummary(context.Map)),
                Dto.Field("maps", maps),
                Dto.Field("storyteller", SerializeStoryteller()),
                Dto.Field("mods", SerializeMods(context.Request.Include.Contains("mods")))));
        }

        public static BridgeResponse GetColonyStatus(BridgeRequest request, RouteMatch route)
        {
            ReadContext context = ReadContext.FromMap(request);

            List<PawnReadService.PawnRole> pawns = PawnReadService.PawnsForFilter(context.Map, "all").ToList();
            List<Pawn> core = pawns.Where(role => PawnReadService.IsCoreRole(role.Role)).Select(role => role.Pawn).ToList();
            List<Pawn> hostiles = pawns.Where(role => role.Role == "hostile").Select(role => role.Pawn).ToList();
            // One section that fails is reported as failed; the rest of the dashboard still comes back.
            List<object> failed = new List<object>();
            List<ResourceReadService.ResourceGroup> resources = Section(failed, "resources", () => ResourceReadService.CollectResources(context.Map).ToList());
            FoodSummary food = context.Map.IsPlayerHome ? Section(failed, "food", () => FoodSummary.Of(context.Map)) : null;
            List<object> risks = Section(failed, "topRisks", () => BuildRisks(context.Map, core, hostiles, food));

            Dictionary<string, object> status = Dto.Obj(
                Dto.Field("map", ReadUtil.MapSummary(context.Map)),
                Dto.Field("time", SerializeTime(context.Tick, context.Map)),
                Dto.Field("topRisks", risks),
                Dto.Field("pawns", Section(failed, "pawns", () => CountPawns(pawns))),
                Dto.Field("resources", resources == null ? null : Section(failed, "resources", () => ResourceReadService.SummarizeResources(context.Map, resources))),
                Dto.Field("food", food == null ? null : Section(failed, "food", () => food.ToDto(context.Map))),
                Dto.Field("medical", Section(failed, "medical", () => MedicalSummary(core))),
                Dto.Field("mood", Section(failed, "mood", () => MoodSummary(core))),
                Dto.Field("threats", Section(failed, "threats", () => ThreatReadService.SummarizeThreats(context.Map))),
                Dto.Field("environment", Section(failed, "environment", () => EnvironmentReadService.SummarizeEnvironment(context.Map))),
                Dto.Field("power", Section(failed, "power", () => PowerReadService.SummarizePower(context.Map))),
                Dto.Field("currentResearch", Section(failed, "currentResearch", () => ResearchReadService.SerializeProject(ResearchReadService.CurrentProject(), ReadDetail.Summary))),
                Dto.Field("recentEvents", Section(failed, "recentEvents", () => RecentEvents(8))));
            if (failed.Count > 0)
            {
                status["failedSections"] = failed.ToArray();
            }
            return ReadEnvelope.Ok(context, status);
        }

        // A dashboard section, or null with the failure noted (and logged once) when it throws.
        internal static T Section<T>(List<object> failed, string name, Func<T> read) where T : class
        {
            try
            {
                return read();
            }
            catch (Exception ex)
            {
                if (!failed.Cast<Dictionary<string, object>>().Any(each => (string)each["section"] == name))
                {
                    failed.Add(Dto.Obj(Dto.Field("section", name), Dto.Field("error", ex.GetType().Name + ": " + ex.Message)));
                }
                Log.ErrorOnce("RimMCP: get_colony_status section " + name + " failed: " + ex, ("RiMCP.status." + name + ex.GetType().Name).GetHashCode());
                return null;
            }
        }

        public static object SerializeTime(int ticks, Map map)
        {
            TickManager tickManager = Current.Game == null ? null : Find.TickManager;
            if (Current.ProgramState != ProgramState.Playing || tickManager == null || Find.World == null || Find.World.info == null)
            {
                return null;
            }

            Vector2 longLat = map == null || Find.WorldGrid == null ? Vector2.zero : Find.WorldGrid.LongLatOf(map.Tile);
            int absTicks = GenDate.TickGameToAbs(ticks);
            int day = GenDate.DayOfSeason(absTicks, longLat.x);
            return Dto.Obj(
                Dto.Field("ticksGame", ticks),
                Dto.Field("paused", tickManager.Paused),
                Dto.Field("timeSpeed", tickManager.CurTimeSpeed.ToString()),
                Dto.Field("dayOfSeason", day),
                Dto.Field("quadrum", GenDate.Quadrum(absTicks, longLat.x).ToString()),
                Dto.Field("hourOfDay", GenDate.HourOfDay(absTicks, longLat.x)),
                Dto.Field("season", GenDate.Season(absTicks, longLat).ToString()));
        }

        public static object RecentEvents(int limit)
        {
            List<object> alerts = new List<object>();
            try
            {
                List<Letter> letters = Find.LetterStack == null ? new List<Letter>() : Find.LetterStack.LettersListForReading;
                foreach (Letter letter in letters.Skip(Math.Max(0, letters.Count - limit)))
                {
                    alerts.Add(Dto.Obj(
                        Dto.Field("kind", "letter"),
                        Dto.Field("label", letter.Label.ToString()),
                        Dto.Field("text", LetterText(letter)),
                        Dto.Field("defName", letter.def == null ? null : letter.def.defName)));
                }
            }
            catch
            {
            }
            return alerts;
        }

        private static object SerializeWorldInfo()
        {
            WorldInfo worldInfo = Find.World == null ? null : Find.World.info;
            return Dto.Obj(
                Dto.Field("name", worldInfo == null ? null : worldInfo.name),
                Dto.Field("seedString", worldInfo == null ? null : worldInfo.seedString));
        }

        private static object SerializeStoryteller()
        {
            Storyteller storyteller = Find.Storyteller;
            Difficulty difficulty = storyteller == null ? null : storyteller.difficulty;
            DifficultyDef difficultyDef = storyteller == null ? null : storyteller.difficultyDef;
            return Dto.Obj(
                Dto.Field("defName", storyteller == null || storyteller.def == null ? null : storyteller.def.defName),
                Dto.Field("label", ReadUtil.DefLabel(storyteller == null ? null : storyteller.def)),
                Dto.Field("difficulty", Dto.Obj(
                    Dto.Field("defName", difficultyDef == null ? null : difficultyDef.defName),
                    Dto.Field("label", ReadUtil.DefLabel(difficultyDef)),
                    Dto.Field("threatScale", difficulty == null ? 0f : difficulty.threatScale))));
        }

        // The game and its expansions by name, and the other mods only counted unless asked for: a
        // heavily modded game's list is many kilobytes, and list_mods reads it in full.
        private static object SerializeMods(bool all)
        {
            List<ModContentPack> mods = new List<ModContentPack>();
            try
            {
                mods.AddRange(LoadedModManager.RunningModsListForReading);
            }
            catch
            {
            }
            Func<ModContentPack, object> summary = mod => Dto.Obj(Dto.Field("name", mod.Name), Dto.Field("packageId", mod.PackageId));
            List<ModContentPack> official = mods.Where(mod => mod.PackageId != null && mod.PackageId.StartsWith("ludeon.", StringComparison.OrdinalIgnoreCase)).ToList();
            return Dto.Obj(
                Dto.Field("count", mods.Count),
                Dto.Field("official", official.Select(mod => mod.Name).ToArray()),
                Dto.Field("others", mods.Count - official.Count),
                Dto.Field("loaded", all ? mods.Select(summary).ToArray() : null));
        }

        private static object CountPawns(IEnumerable<PawnReadService.PawnRole> pawns)
        {
            Dictionary<string, int> counts = new Dictionary<string, int>();
            foreach (PawnReadService.PawnRole pawn in pawns)
            {
                int count;
                counts.TryGetValue(pawn.Role, out count);
                counts[pawn.Role] = count + 1;
            }
            counts["core"] = counts.Where(pair => PawnReadService.IsCoreRole(pair.Key)).Sum(pair => pair.Value);
            return counts;
        }

        private static object MedicalSummary(IEnumerable<Pawn> core)
        {
            List<Pawn> downed = core.Where(pawn => pawn.Downed).ToList();
            List<Pawn> bleeding = core.Where(pawn => pawn.health != null && pawn.health.hediffSet != null && pawn.health.hediffSet.hediffs.Any(hediff => hediff.Bleeding)).ToList();
            return Dto.Obj(
                Dto.Field("downed", downed.Count),
                Dto.Field("bleeding", bleeding.Count),
                Dto.Field("examples", downed.Concat(bleeding).Distinct().Take(5).Select(pawn => Dto.Obj(
                    Dto.Field("id", ReadUtil.ThingId(pawn)),
                    Dto.Field("name", ReadUtil.PawnName(pawn)),
                    Dto.Field("downed", pawn.Downed))).ToArray()));
        }

        private static object MoodSummary(IEnumerable<Pawn> core)
        {
            List<Pawn> moodPawns = core.Where(pawn => pawn.needs != null && pawn.needs.mood != null).ToList();
            List<Pawn> low = moodPawns.Where(pawn => pawn.needs.mood.CurLevelPercentage < 0.35f).OrderBy(pawn => pawn.needs.mood.CurLevelPercentage).ToList();
            return Dto.Obj(
                Dto.Field("average", moodPawns.Count == 0 ? 0f : moodPawns.Average(pawn => pawn.needs.mood.CurLevelPercentage)),
                Dto.Field("lowMood", low.Count),
                Dto.Field("examples", low.Take(5).Select(pawn => Dto.Obj(
                    Dto.Field("id", ReadUtil.ThingId(pawn)),
                    Dto.Field("name", ReadUtil.PawnName(pawn)),
                    Dto.Field("mood", pawn.needs.mood.CurLevelPercentage))).ToArray()));
        }

        private static List<object> BuildRisks(Map map, List<Pawn> core, List<Pawn> hostiles, FoodSummary food)
        {
            List<object> risks = new List<object>();
            List<Pawn> downed = core.Where(pawn => pawn.Downed).ToList();
            if (downed.Count > 0)
            {
                risks.Add(Risk("medical", "downedCorePawns", "Downed core pawns need attention: " + Names(downed) + ".", downed.Count, "list_pawns?filter=core&include=health",
                    PawnCulprits(downed, pawn => pawn.InBed() ? "downed, in bed" : pawn.ParentHolder is Pawn_CarryTracker ? "downed, being carried by " + ((Pawn_CarryTracker)pawn.ParentHolder).pawn.LabelShortCap : "downed, not in bed")));
            }
            List<Pawn> lowMood = core.Where(pawn => pawn.needs != null && pawn.needs.mood != null && pawn.needs.mood.CurLevelPercentage < 0.35f).ToList();
            if (lowMood.Count > 0)
            {
                risks.Add(Risk("mood", "lowMood", "Core pawns are below mental break comfort range: " + Names(lowMood) + ".", lowMood.Count, "list_pawns?filter=core&include=needs",
                    PawnCulprits(lowMood, pawn => "mood " + Math.Round(pawn.needs.mood.CurLevelPercentage * 100f) + "%" + (pawn.mindState != null && pawn.mindState.mentalBreaker != null && pawn.mindState.mentalBreaker.BreakExtremeIsImminent ? ", extreme break imminent" : pawn.mindState != null && pawn.mindState.mentalBreaker != null && pawn.mindState.mentalBreaker.BreakMajorIsImminent ? ", major break imminent" : ""))));
            }
            if (hostiles.Count > 0)
            {
                risks.Add(Risk("threat", "hostilesPresent", "Hostile pawns are spawned on the map.", hostiles.Count, "list_threats",
                    PawnCulprits(hostiles, pawn => pawn.Faction == null ? "hostile" : pawn.Faction.Name)));
            }
            List<Pawn> hungry = core.Where(pawn => pawn.needs != null && pawn.needs.food != null && pawn.needs.food.CurCategory >= HungerCategory.UrgentlyHungry).ToList();
            if (hungry.Count > 0)
            {
                risks.Add(Risk("resources", "hungryPawns", "Core pawns are urgently hungry or starving: " + Names(hungry) + ".", hungry.Count, "list_pawns?filter=core&include=needs",
                    PawnCulprits(hungry, pawn => pawn.needs.food.CurCategory.ToString())));
            }
            // Only whether each bill is blocked: one shared scan, and counting stops at enough.
            BillInputs inputs = map == null ? null : new BillInputs(map);
            // A Forever bill with nothing to work on (a butcher bill with no corpses) is idle, its
            // normal resting state, not blocked.
            List<object> blocked = new List<object>();
            int idleBills = 0;
            if (map != null)
            {
                foreach (ProductionReadService.BillRecord record in ProductionReadService.BillRecords(map))
                {
                    BillStatus status = BillStatus.Of(record.Bill, record.Workbench, record.Giver, inputs, false);
                    if (status.Blocking.Count == 0)
                    {
                        continue;
                    }
                    Bill_Production production = record.Bill as Bill_Production;
                    bool forever = production != null && production.repeatMode == BillRepeatModeDefOf.Forever;
                    if (forever && status.Blocking.All(blocker => (string)((Dictionary<string, object>)blocker)["kind"] == "missingIngredients"))
                    {
                        idleBills++;
                        continue;
                    }
                    blocked.Add(Dto.Obj(
                        Dto.Field("workbench", record.Workbench == null ? null : SummaryDto.Thing(record.Workbench)),
                        Dto.Field("billId", record.Bill.GetUniqueLoadID()),
                        Dto.Field("bill", record.Bill.LabelCap.ToString()),
                        Dto.Field("blockers", status.Blocking.Select(blocker => ((Dictionary<string, object>)blocker)["message"]).ToArray())));
                }
            }
            if (blocked.Count > 0)
            {
                Dictionary<string, object> first = (Dictionary<string, object>)blocked[0];
                risks.Add(Risk("production", "blockedBills", "Bills cannot be done: " + first["bill"] + " (" + string.Join(" ", ((object[])first["blockers"]).Cast<string>().ToArray()) + ")" + (blocked.Count > 1 ? " and " + (blocked.Count - 1) + " more" : "") + ". Forever bills with nothing to work on are idle, not counted (" + idleBills + ").", blocked.Count, "list_production", blocked.Take(5).ToArray()));
            }
            WorkSafetyRisks(risks, core);
            if (map != null && FoodSummary.IsLow(map))
            {
                // The alert counts stored food only; food lying outside storage is named with where it
                // lies and whether the storage that takes it has room, so the cause reads in one place.
                FoodSummary lowFood = food ?? FoodSummary.Of(map);
                List<object> outside = lowFood.OutsideNutrition > 0f ? lowFood.OutsideCulprits(map, 5) : new List<object>();
                string more = outside.Count == 0 ? "" : " Another " + Math.Round(lowFood.OutsideNutrition, 1) + " nutrition lies outside storage; each culprit says whether to haul it (haul) or make room (noRoom, noStorage).";
                risks.Add(Risk("resources", "lowFood", "Stored human-edible nutrition is below the game's Low food threshold of 4 per colonist." + more, (int)ResourceReadService.StoredHumanNutrition(map), "list_resources", outside.Count == 0 ? null : outside.ToArray()));
            }
            if (map != null && map.IsPlayerHome)
            {
                // Stored food rotting where it lies: a storeroom above 0 °C, often a freezer whose cooler fails.
                Dictionary<Room, List<Building>> cooled = TempControl.CooledRooms(map);
                foreach (KeyValuePair<Room, List<Thing>> pair in TempControl.RottingInStorage(map)
                    .Select(each => new KeyValuePair<Room, List<Thing>>(each.Key, each.Value.Where(TempControl.RotsSoon).ToList()))
                    .Where(each => each.Value.Count > 0)
                    .OrderByDescending(each => each.Value.Sum(thing => thing.stackCount)).Take(3))
                {
                    bool outdoors = pair.Key.UsesOutdoorTemperature;
                    List<Building> coolers;
                    cooled.TryGetValue(pair.Key, out coolers);
                    string broken = coolers == null ? null : string.Join("; ", coolers.SelectMany(cooler => TempControl.ProblemsIn(TempControl.Describe(cooler, ReadDetail.Summary))).Distinct().ToArray());
                    string where = outdoors ? "outdoor storage" : pair.Key.GetRoomRoleLabel() + " " + EnvironmentReadService.RoomId(map, pair.Key);
                    object[] rotting = TempControl.Rotting(pair.Value, 5);
                    Dictionary<string, object> soonest = (Dictionary<string, object>)rotting[0];
                    string what = pair.Value.All(thing => thing.def.IsNutritionGivingIngestible) ? "Food" : "Perishables";
                    string label = what + " rotting in storage: " + where + " at " + Math.Round(outdoors ? map.mapTemperature.OutdoorTemp : pair.Key.Temperature, 1) + " °C"
                        + (coolers != null ? " though " + coolers.Count + " cooler(s) target it" + (string.IsNullOrEmpty(broken) ? "" : " (" + broken + ")") : "")
                        + "; soonest " + soonest["items"] + " " + soonest["label"] + " in " + soonest["daysUntilRot"] + " days. Counts items in stacks that rot within " + TempControl.SoonDays + " days here.";
                    risks.Add(Risk("resources", coolers != null ? "freezerNotCold" : "storageWarm", label, pair.Value.Sum(thing => thing.stackCount), "get_environment", rotting));
                }
            }
            if (map != null)
            {
                // Broken-down colony buildings: each is off until a colonist with Construction work brings a component.
                List<Building> broken = map.listerBuildings.allBuildingsColonist.Where(building => building.IsBrokenDown()).ToList();
                if (broken.Count > 0)
                {
                    string[] blockers = broken.Select(PowerCause.RepairBlocker).Where(blocker => blocker != null).Distinct().ToArray();
                    risks.Add(Risk("power", "brokenDown", "Broken down, off until repaired with 1 component each by a colonist with Construction work: "
                        + string.Join(", ", broken.Take(5).Select(building => building.LabelCap.ToString()).ToArray()) + (broken.Count > 5 ? " and " + (broken.Count - 5) + " more" : "") + "."
                        + (blockers.Length == 0 ? "" : " Not happening: " + string.Join("; ", blockers) + "."),
                        broken.Count, "get_building", broken.Take(5).Select(building => (object)SummaryDto.ThingWithPosition(building)).ToArray()));
                }
            }
            if (food != null && food.Wasting)
            {
                risks.Add(Risk("resources", "foodRotting", "More stored food will rot within a day than the colonists eat in a day; cook it, or keep it cold.", (int)food.RotsWithinDay, "list_resources"));
            }
            return risks;
        }

        // Patient and Firefighter work that is off, or set below a pawn's ordinary work under manual
        // priorities, silently stops it lying down for treatment or an operation (Patient work) and
        // fighting fires: emergency work givers jump the queue only in work types at the pawn's best
        // priority among those that have one (Pawn_WorkSettings.CacheWorkGiversInOrder). And no one
        // with Doctor work on means no one tends or operates.
        private static void WorkSafetyRisks(List<object> risks, List<Pawn> core)
        {
            bool manual = Find.PlaySettings != null && Find.PlaySettings.useWorkPriorities;
            List<object> culprits = new List<object>();
            int count = 0;
            foreach (Pawn pawn in core.Where(each => each.IsFreeColonist && each.workSettings != null && each.workSettings.EverWork))
            {
                List<string> issues = new List<string>();
                int best = DefDatabase<WorkTypeDef>.AllDefsListForReading
                    .Where(def => !pawn.WorkTypeIsDisabled(def) && pawn.workSettings.GetPriority(def) > 0)
                    .Select(def => pawn.workSettings.GetPriority(def)).DefaultIfEmpty(0).Min();
                foreach (string name in new[] { "Patient", "Firefighter" })
                {
                    WorkTypeDef work = DefDatabase<WorkTypeDef>.GetNamedSilentFail(name);
                    if (work == null || pawn.WorkTypeIsDisabled(work))
                    {
                        continue;
                    }
                    int priority = pawn.workSettings.GetPriority(work);
                    if (priority == 0)
                    {
                        issues.Add(name + " off");
                    }
                    else if (manual && priority > best)
                    {
                        issues.Add(name + " at " + priority + ", below its priority " + best + " work");
                    }
                }
                if (issues.Count > 0)
                {
                    count++;
                    if (culprits.Count < 5)
                    {
                        culprits.Add(Dto.Obj(Dto.Field("id", ReadUtil.ThingId(pawn)), Dto.Field("name", pawn.LabelShortCap), Dto.Field("reason", string.Join("; ", issues.ToArray()))));
                    }
                }
            }
            if (count > 0)
            {
                risks.Add(Risk("work", "patientOrFirefighterLow", "Colonists with Patient or Firefighter work off or below their other work: they will not lie down for treatment or a queued operation, or fight fires first. Set them to 1 with set_work_priorities.", count, "list_work", culprits.ToArray()));
            }
            WorkTypeDef doctor = DefDatabase<WorkTypeDef>.GetNamedSilentFail("Doctor");
            List<Pawn> colonists = core.Where(each => each.IsFreeColonist).ToList();
            if (doctor != null && colonists.Count > 1 && !colonists.Any(each => each.workSettings != null && each.workSettings.EverWork && !each.WorkTypeIsDisabled(doctor) && each.workSettings.WorkIsActive(doctor)))
            {
                risks.Add(Risk("work", "noDoctor", "No colonist has Doctor work on: no one will tend wounds or carry out operations.", colonists.Count, "list_work"));
            }
        }

        private static string Names(List<Pawn> pawns)
        {
            return string.Join(", ", pawns.Take(5).Select(pawn => pawn.LabelShortCap).ToArray()) + (pawns.Count > 5 ? " and " + (pawns.Count - 5) + " more" : "");
        }

        private static object[] PawnCulprits(List<Pawn> pawns, Func<Pawn, string> reason)
        {
            return pawns.Take(5).Select(pawn => (object)Dto.Obj(
                Dto.Field("id", ReadUtil.ThingId(pawn)),
                Dto.Field("name", pawn.LabelShortCap),
                Dto.Field("reason", reason(pawn)))).ToArray();
        }

        // culprits: the first few things the risk is about, with ids and the reason, so the caller
        // can act without another read.
        private static object Risk(string category, string code, string label, int count, string nextRead, object[] culprits = null)
        {
            return Dto.Obj(
                Dto.Field("category", category),
                Dto.Field("code", code),
                Dto.Field("label", label),
                Dto.Field("count", count),
                Dto.Field("culprits", culprits),
                Dto.Field("nextRead", nextRead));
        }

        private static string LetterText(Letter letter)
        {
            StandardLetter standard = letter as StandardLetter;
            if (standard != null)
            {
                return standard.Text.ToString();
            }
            ChoiceLetter choice = letter as ChoiceLetter;
            if (choice != null)
            {
                return choice.Text.ToString();
            }
            return null;
        }
    }
}
