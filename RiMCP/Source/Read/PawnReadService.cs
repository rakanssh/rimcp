using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RiMCP.Bridge;
using Verse;

namespace RiMCP.Read
{
    internal static class PawnReadService
    {
        private static readonly string[] SupportedFilters =
        {
            "core", "colonist", "colonists", "slave", "slaves", "prisoner", "prisoners",
            "guest", "guests", "colonyAnimal", "colonyAnimals", "wildAnimal", "wildAnimals",
            "hostile", "hostiles", "animals", "wildlife", "threats", "other", "others", "designated", "all"
        };
        private static readonly HashSet<string> SupportedFilterLookup = new HashSet<string>(SupportedFilters, StringComparer.OrdinalIgnoreCase);

        public static BridgeResponse ListPawns(BridgeRequest request, RouteMatch route)
        {
            ReadContext context = ReadContext.FromMap(request);

            string filter = context.Request.Get("filter");
            if (string.IsNullOrWhiteSpace(filter))
            {
                filter = "core";
            }
            if (!SupportedFilterLookup.Contains(filter))
            {
                return BridgeResponse.Error(400, "Unknown pawn filter '" + filter + "'. Supported filters: " + string.Join(", ", SupportedFilters) + ".");
            }

            string groupBy = context.Request.Get("groupBy");
            if (!string.IsNullOrWhiteSpace(groupBy))
            {
                string lower = filter.ToLowerInvariant();
                if (groupBy != "species" || (lower != "wildanimal" && lower != "wildanimals" && lower != "wildlife"))
                {
                    return BridgeResponse.Error(400, "groupBy=species works with filter=wildAnimals only.");
                }
                return ReadEnvelope.Ok(context, Dto.Obj(
                    Dto.Field("filter", filter),
                    Dto.Field("groupBy", "species"),
                    Dto.Field("species", Wildlife.Summary(context.Map))), false, null);
            }
            IEnumerable<PawnRole> source = PawnsForFilter(context.Map, filter);
            source = source.OrderBy(p => p.Role).ThenBy(p => p.Pawn.LabelShortCap);
            Page<PawnRole> page = new Page<PawnRole>(source, context.Request);
            object[] pawns = page.Items
                .Select(role => context.Request.IdsOnly ? ReadUtil.ThingId(role.Pawn) : SerializePawn(role.Pawn, role.Role, context.Request.Detail, context.Request))
                .ToArray();

            Dictionary<string, object> data = Dto.Obj(
                Dto.Field("filter", filter),
                Dto.Field("pawns", pawns));
            if (context.Request.Wants("assignmentOptions"))
            {
                data["assignmentOptions"] = SerializeAssignmentOptions(context.Map);
            }
            string lowered = filter.ToLowerInvariant();
            if (lowered == "guest" || lowered == "guests" || lowered == "all")
            {
                object[] groups = VisitorGroups.Of(context.Map);
                data["visitorGroups"] = groups == null || groups.Length == 0 ? null : groups;
            }

            return ReadEnvelope.Ok(context, data, page.Truncated, page.NextCursor);
        }

        public static BridgeResponse GetPawn(BridgeRequest request, RouteMatch route)
        {
            ReadContext context = ReadContext.FromMap(request);
            string id = route["id"];

            Pawn pawn = FindPawnOrHeld(context.Map, id);
            if (pawn == null)
            {
                return BridgeResponse.Error(404, "Pawn not found.");
            }

            // One pawn is read at normal detail unless asked otherwise: needs, mood, health, skills
            // and traits, with the rest by include or detail=full.
            ReadDetail detail = context.Request.Get("detail") == null ? ReadDetail.Normal : context.Request.Detail;
            return ReadEnvelope.Ok(context, SerializePawn(pawn, RoleForPawn(context.Map, pawn), detail, context.Request));
        }

        // Pawns under fog, such as insects or sleeping mechanoids in an unopened ancient shrine, are
        // hidden from the player, so every pawn read, and anything said about a pawn, leaves them out.
        public static bool Visible(Map map, Pawn pawn)
        {
            return !pawn.PositionHeld.Fogged(map);
        }

        // Colony pawns on this map that are held rather than spawned: carried by another pawn (a
        // rescue), or inside a casket, transporter or other container here. The colonist bar shows
        // them, from MapPawns.FreeColonists, which counts held pawns; prisoners are added as well,
        // so a carried prisoner does not vanish either.
        public static IEnumerable<Pawn> HeldColonyPawns(Map map)
        {
            return map.mapPawns.FreeColonists.Concat(map.mapPawns.PrisonersOfColony)
                .Where(pawn => !pawn.Spawned && !pawn.Dead && pawn.MapHeld == map && Visible(map, pawn))
                .Distinct()
                .ToList();
        }

        // What holds a pawn that is not spawned: carriedBy for another pawn's carry tracker, else
        // heldIn for the container thing; both with where the holder is.
        public static object Holder(Pawn pawn)
        {
            if (pawn == null || pawn.Spawned)
            {
                return null;
            }
            Thing holder = pawn.SpawnedParentOrMe;
            if (holder == null || holder == pawn)
            {
                return null;
            }
            Pawn_CarryTracker carry = pawn.ParentHolder as Pawn_CarryTracker;
            return Dto.Obj(
                Dto.Field(carry != null ? "carriedBy" : "heldIn", Dto.Obj(
                    Dto.Field("id", ReadUtil.ThingId(holder)),
                    Dto.Field("label", holder.LabelShortCap))),
                Dto.Field("x", holder.Position.x),
                Dto.Field("z", holder.Position.z));
        }

        public static Pawn FindPawn(Map map, string id)
        {
            if (map == null || string.IsNullOrWhiteSpace(id))
            {
                return null;
            }
            return map.mapPawns.AllPawnsSpawned.FirstOrDefault(p => (p.ThingID == id || p.GetUniqueLoadID() == id) && Visible(map, p));
        }

        // For reads: a colony pawn that is carried or in a container on the map is found too.
        public static Pawn FindPawnOrHeld(Map map, string id)
        {
            if (map == null || string.IsNullOrWhiteSpace(id))
            {
                return null;
            }
            return FindPawn(map, id) ?? HeldColonyPawns(map).FirstOrDefault(p => p.ThingID == id || p.GetUniqueLoadID() == id);
        }

        public static IEnumerable<PawnRole> PawnsForFilter(Map map, string filter)
        {
            if (map == null)
            {
                yield break;
            }

            string normalized = (filter ?? "core").ToLowerInvariant();
            foreach (Pawn pawn in map.mapPawns.AllPawnsSpawned.Concat(HeldColonyPawns(map)))
            {
                if (!Visible(map, pawn))
                {
                    continue;
                }
                string role = RoleForPawn(map, pawn);
                string roleKey = role.ToLowerInvariant();
                if (normalized == "all" ||
                    normalized == "core" && IsCoreRole(role) ||
                    normalized == roleKey ||
                    normalized == roleKey + "s" ||
                    normalized == "animals" && role == "colonyAnimal" ||
                    normalized == "wildlife" && role == "wildAnimal" ||
                    normalized == "threats" && role == "hostile" ||
                    normalized == "designated" && ReadUtil.Designations(pawn) != null)
                {
                    yield return new PawnRole(pawn, role);
                }
            }
        }

        public static string RoleForPawn(Map map, Pawn pawn)
        {
            if (pawn == null)
            {
                return "unknown";
            }
            if (!pawn.Spawned)
            {
                // A held colony pawn (HeldColonyPawns): the spawned lists do not have it.
                return pawn.IsPrisonerOfColony ? "prisoner" : pawn.IsSlaveOfColony ? "slave" : pawn.Faction == Faction.OfPlayer ? "colonist" : "other";
            }
            if (pawn.HostileTo(Faction.OfPlayer))
            {
                return "hostile";
            }
            // Before free colonists, which include slaves.
            if (map.mapPawns.SlavesOfColonySpawned.Contains(pawn))
            {
                return "slave";
            }
            if (map.mapPawns.FreeColonistsSpawned.Contains(pawn))
            {
                return "colonist";
            }
            if (map.mapPawns.PrisonersOfColonySpawned.Contains(pawn))
            {
                return "prisoner";
            }
            if (pawn.RaceProps != null && pawn.RaceProps.Animal)
            {
                return pawn.Faction == Faction.OfPlayer ? "colonyAnimal" : "wildAnimal";
            }
            if (pawn.RaceProps != null && pawn.RaceProps.Humanlike && pawn.Faction != Faction.OfPlayer)
            {
                return "guest";
            }
            return "other";
        }

        public static bool IsCoreRole(string role)
        {
            return role == "colonist" || role == "slave" || role == "prisoner";
        }

        public static object SerializePawn(Pawn pawn, string role, ReadDetail detail, ReadRequest request)
        {
            Dictionary<string, object> dto = SummaryDto.Pawn(pawn);
            dto["role"] = role;
            dto["def"] = ReadUtil.Def(pawn.def);
            dto["kindDef"] = pawn.kindDef == null ? null : ReadUtil.Def(pawn.kindDef);
            dto["faction"] = SummaryDto.FactionIdentity(pawn.Faction);
            dto["gender"] = pawn.gender.ToString();
            dto["ageBiologicalYears"] = pawn.ageTracker == null ? 0 : pawn.ageTracker.AgeBiologicalYears;
            dto["downed"] = pawn.Downed;
            if (pawn.Downed && !pawn.Dead)
            {
                List<string> downedBecause = PawnCapacities.DownedReasons(pawn);
                if (downedBecause.Count > 0)
                {
                    dto["downedBecause"] = downedBecause.ToArray();
                }
            }
            dto["dead"] = pawn.Dead;
            dto["drafted"] = pawn.Drafted;
            dto["position"] = ReadUtil.Cell(pawn.PositionHeld);
            object holder = Holder(pawn);
            if (holder != null)
            {
                dto["held"] = holder;
            }
            string[] designations = ReadUtil.Designations(pawn);
            if (designations != null)
            {
                dto["designations"] = designations;
            }
            dto["mentalState"] = pawn.MentalStateDef == null ? null : pawn.MentalStateDef.defName;
            dto["currentJob"] = SerializeCurrentJob(pawn);
            object[] queuedJobs = SerializeQueuedJobs(pawn);
            if (queuedJobs != null)
            {
                dto["queuedJobs"] = queuedJobs;
            }
            dto["ideoligion"] = IdeoligionReadService.SerializePawnIdeoligionSummary(pawn);

            if (detail != ReadDetail.Summary || request.Wants("needs") || request.Wants("thoughts"))
            {
                dto["needs"] = SerializeNeeds(pawn, detail);
                dto["mood"] = SerializeMood(pawn, request.Wants("thoughts") ? ReadDetail.Full : detail, detail != ReadDetail.Summary);
            }
            if (detail != ReadDetail.Summary || request.Wants("health"))
            {
                dto["health"] = SerializeHealth(pawn, detail);
                if (pawn.Spawned && EnvironmentReadService.InVacuum(pawn.Map))
                {
                    // Odyssey: how the vacuum here would treat the pawn (VacuumResistance, worn suits).
                    ((Dictionary<string, object>)dto["health"])["vacuum"] = Dto.Obj(
                        Dto.Field("here", (float)Math.Round(VacuumUtility.GetVacuum(pawn.Position, pawn.Map), 2)),
                        Dto.Field("resistance", (float)Math.Round(pawn.GetStatValue(StatDefOf.VacuumResistance), 2)),
                        Dto.Field("harmedByVacuum", pawn.HarmedByVacuum));
                }
            }
            if (detail != ReadDetail.Summary || request.Wants("skills"))
            {
                dto["skills"] = SerializeSkills(pawn);
                dto["traits"] = SerializeTraits(pawn);
            }
            // The assignments carry the schedule too, so it is sent once.
            bool assignments = detail == ReadDetail.Full || request.Wants("assignments");
            if (detail == ReadDetail.Full || request.Wants("work"))
            {
                dto["work"] = SerializePawnWork(pawn);
                if (!assignments)
                {
                    dto["schedule"] = SerializeSchedule(pawn);
                }
            }
            if (assignments)
            {
                dto["assignments"] = SerializeAssignments(pawn);
            }
            if (detail == ReadDetail.Full || request.Wants("training"))
            {
                dto["training"] = SerializeTraining(pawn);
                object animalSettings = RiMCP.Command.AnimalManagementService.SerializeSettings(pawn);
                if (animalSettings != null)
                {
                    dto["animalSettings"] = animalSettings;
                }
            }
            if (detail == ReadDetail.Full || request.Wants("gear"))
            {
                dto["gear"] = SerializeGear(pawn);
                dto["inventory"] = SerializeInventory(pawn);
            }
            if (detail == ReadDetail.Full || request.Wants("relations"))
            {
                dto["relations"] = SerializeRelations(pawn);
            }
            if (detail == ReadDetail.Full || request.Wants("royalty"))
            {
                dto["royalty"] = RiMCP.Command.RoyaltyService.Serialize(pawn);
            }
            return dto;
        }

        public static object SerializeCurrentJob(Pawn pawn)
        {
            JobDef jobDef = pawn.CurJobDef;
            if (jobDef == null)
            {
                return null;
            }
            string report = null;
            try
            {
                report = pawn.CurJob == null ? null : pawn.CurJob.GetReport(pawn);
            }
            catch
            {
            }
            return Dto.Obj(
                Dto.Field("defName", jobDef.defName),
                Dto.Field("label", ReadUtil.DefLabel(jobDef)),
                Dto.Field("report", report));
        }

        // Orders waiting behind the current job, such as shift-click orders, in the order they run.
        public static object[] SerializeQueuedJobs(Pawn pawn)
        {
            if (pawn.jobs == null || pawn.jobs.jobQueue == null || pawn.jobs.jobQueue.Count == 0)
            {
                return null;
            }
            return pawn.jobs.jobQueue
                .Select(queued => (object)Dto.Obj(
                    Dto.Field("defName", queued.job.def.defName),
                    Dto.Field("label", ReadUtil.DefLabel(queued.job.def)),
                    Dto.Field("target", queued.job.targetA.Thing == null ? null : Dto.Obj(
                        Dto.Field("id", ReadUtil.ThingId(queued.job.targetA.Thing)),
                        Dto.Field("label", queued.job.targetA.Thing.LabelShortCap)))))
                .ToArray();
        }

        public static object SerializeNeeds(Pawn pawn, ReadDetail detail)
        {
            if (pawn.needs == null)
            {
                return null;
            }
            List<object> needs = new List<object>();
            foreach (Need need in pawn.needs.AllNeeds.OrderBy(n => n.def.defName))
            {
                Dictionary<string, object> entry = Dto.Obj(
                    Dto.Field("defName", need.def.defName),
                    Dto.Field("label", need.LabelCap),
                    Dto.Field("level", need.CurLevelPercentage),
                    Dto.Field("seeking", need.CurLevelPercentage < 0.35f));
                if (detail != ReadDetail.Summary)
                {
                    NeedsTab.AddNeed(entry, need);
                }
                needs.Add(entry);
            }
            return needs;
        }

        public static object SerializeMood(Pawn pawn, ReadDetail detail, bool tips = false)
        {
            if (pawn.needs == null || pawn.needs.mood == null)
            {
                return null;
            }

            Dictionary<string, object> mood = Dto.Obj(
                Dto.Field("level", pawn.needs.mood.CurLevelPercentage),
                Dto.Field("instantLevel", pawn.needs.mood.CurInstantLevelPercentage));

            if (detail == ReadDetail.Full)
            {
                Need_Mood need = pawn.needs.mood;
                mood["breakdown"] = MoodBreakdown(pawn, need);
                mood["thoughts"] = need.thoughts == null ? new object[0] : MoodThoughts(pawn, need, tips);
                Verse.AI.MentalBreaker breaker = pawn.mindState == null ? null : pawn.mindState.mentalBreaker;
                mood["breakThresholds"] = breaker == null ? null : Dto.Obj(
                    Dto.Field("minor", breaker.BreakThresholdMinor),
                    Dto.Field("major", breaker.BreakThresholdMajor),
                    Dto.Field("extreme", breaker.BreakThresholdExtreme));
            }
            return mood;
        }

        // As Need_Mood.CurInstantLevel: the base (or a hediff's override), the difficulty's offset
        // for colonists and prisoners, and the thoughts' total, in mood points (100 = full).
        private static object MoodBreakdown(Pawn pawn, Need_Mood need)
        {
            float? overrideBase = pawn.health == null ? null : pawn.health.hediffSet.OverrideMoodBase;
            float baseLevel = overrideBase ?? need.def.baseLevel;
            float difficulty = (pawn.IsColonist || pawn.IsPrisonerOfColony) && Find.Storyteller != null ? Find.Storyteller.difficulty.colonistMoodOffset : 0f;
            float thoughts = need.thoughts == null ? 0f : need.thoughts.TotalMoodOffset();
            return Dto.Obj(
                Dto.Field("base", (float)Math.Round(baseLevel * 100f, 1)),
                Dto.Field("baseOverridden", overrideBase.HasValue ? (object)true : null),
                Dto.Field("difficultyOffset", difficulty == 0f ? null : (object)(float)Math.Round(difficulty, 1)),
                Dto.Field("thoughtsTotal", (float)Math.Round(thoughts, 1)),
                Dto.Field("target", (float)Math.Round(Math.Max(0f, Math.Min(100f, baseLevel * 100f + difficulty + thoughts)), 1)));
        }

        // The Needs tab's mood list (PawnNeedsUIUtility.GetThoughtGroupsInDisplayOrder): each group
        // of thoughts shown there, with its summed offset (ThoughtHandler.MoodOffsetOfGroup), how
        // many are stacked, and for memories when the newest ends and who it is about. Opinion-only
        // memories, which the tab does not list, are left out.
        private static object[] MoodThoughts(Pawn pawn, Need_Mood need, bool tips)
        {
            List<Thought> groups = new List<Thought>();
            PawnNeedsUIUtility.GetThoughtGroupsInDisplayOrder(need, groups);
            List<object> result = new List<object>();
            List<Thought> stack = new List<Thought>();
            foreach (Thought group in groups)
            {
                stack.Clear();
                need.thoughts.GetMoodThoughts(group, stack);
                List<Thought_Memory> memories = stack.OfType<Thought_Memory>().ToList();
                int? endsIn = memories.Count == 0 || memories.Any(each => each.permanent) || memories.Any(each => each.DurationTicks <= 0) ? (int?)null : memories.Max(each => each.DurationTicks - each.age);
                Pawn other = memories.Select(each => each.otherPawn).FirstOrDefault(each => each != null);
                Dictionary<string, object> entry = Dto.Obj(
                    Dto.Field("defName", group.def == null ? null : group.def.defName),
                    Dto.Field("label", group.LabelCap.ToString().StripTags()),
                    Dto.Field("moodOffset", (float)Math.Round(need.thoughts.MoodOffsetOfGroup(group), 2)),
                    Dto.Field("count", stack.Count > 1 ? (object)stack.Count : null),
                    Dto.Field("kind", group is Thought_Memory ? "memory" : "situational"),
                    Dto.Field("endsInTicks", endsIn.HasValue ? (object)Math.Max(0, endsIn.Value) : null),
                    Dto.Field("about", other == null ? null : other.LabelShortCap),
                    Dto.Field("precept", group.sourcePrecept == null ? null : group.sourcePrecept.LabelCap.ToString()));
                if (tips)
                {
                    NeedsTab.AddThought(entry, pawn, stack);
                }
                result.Add(entry);
            }
            return result.ToArray();
        }

        public static object SerializeHealth(Pawn pawn, ReadDetail detail)
        {
            List<object> hediffs = new List<object>();
            if (pawn.health != null && pawn.health.hediffSet != null)
            {
                foreach (Hediff hediff in pawn.health.hediffSet.hediffs.OrderByDescending(h => h.Severity))
                {
                    hediffs.Add(Dto.Obj(
                        Dto.Field("defName", hediff.def == null ? null : hediff.def.defName),
                        Dto.Field("label", hediff.LabelCap),
                        Dto.Field("severity", hediff.Severity),
                        Dto.Field("part", hediff.Part == null ? null : hediff.Part.LabelCap)));
                }
            }

            Dictionary<string, object> health = Dto.Obj(
                Dto.Field("dead", pawn.Dead),
                Dto.Field("downed", pawn.Downed),
                Dto.Field("pain", pawn.health == null || pawn.health.hediffSet == null ? 0f : pawn.health.hediffSet.PainTotal),
                Dto.Field("summaryHealthPercent", pawn.health == null || pawn.health.summaryHealth == null ? 0f : pawn.health.summaryHealth.SummaryHealthPercent),
                Dto.Field("hediffs", hediffs));
            object[] operations = RiMCP.Command.SurgeryService.Queued(pawn);
            if (operations != null && operations.Length > 0)
            {
                health["operations"] = operations;
            }

            if (pawn.health != null && pawn.health.capacities != null && !pawn.Dead)
            {
                // Every capacity at full detail; otherwise those lowered, each with what lowers it.
                object[] capacities = PawnCapacities.Describe(pawn, detail == ReadDetail.Full);
                if (capacities != null && capacities.Length > 0)
                {
                    health["capacities"] = capacities;
                }
                List<string> downed = PawnCapacities.DownedReasons(pawn);
                if (downed.Count > 0 || pawn.Downed)
                {
                    health["downedBecause"] = downed.Count == 0 ? new[] { "not by its health now: downed by something else (such as a psychic or mech effect), or it is recovering" } : downed.ToArray();
                    health["downThresholds"] = PawnCapacities.Thresholds(pawn);
                }
                else if (detail == ReadDetail.Full)
                {
                    health["downThresholds"] = PawnCapacities.Thresholds(pawn);
                }
            }
            return health;
        }

        public static object SerializeSkills(Pawn pawn)
        {
            if (pawn.skills == null)
            {
                return new object[0];
            }
            return pawn.skills.skills
                .OrderBy(skill => skill.def.defName)
                .Select(skill => Dto.Obj(
                    Dto.Field("defName", skill.def.defName),
                    Dto.Field("label", ReadUtil.DefLabel(skill.def)),
                    Dto.Field("level", skill.Level),
                    Dto.Field("passion", skill.passion.ToString())))
                .ToArray();
        }

        public static object SerializeTraits(Pawn pawn)
        {
            if (pawn.story == null || pawn.story.traits == null)
            {
                return new object[0];
            }
            return pawn.story.traits.allTraits
                .Select(trait => Dto.Obj(
                    Dto.Field("defName", trait.def == null ? null : trait.def.defName),
                    Dto.Field("label", trait.LabelCap)))
                .ToArray();
        }

        public static object SerializePawnWork(Pawn pawn)
        {
            // Visitors, raiders, and wild people have an uninitialized tracker. Reading
            // priorities from it logs an error and initializes it, which mutates the save.
            if (pawn.workSettings == null || !pawn.workSettings.EverWork)
            {
                return null;
            }

            List<object> work = new List<object>();
            // The Work tab's columns, left to right.
            foreach (WorkTypeDef workType in WorkReadService.Columns())
            {
                bool disabled = false;
                bool active = false;
                int priority = 0;
                try
                {
                    disabled = pawn.WorkTypeIsDisabled(workType);
                    if (!disabled)
                    {
                        active = pawn.workSettings.WorkIsActive(workType);
                        priority = pawn.workSettings.GetPriority(workType);
                    }
                }
                catch
                {
                }
                work.Add(Dto.Obj(
                    Dto.Field("defName", workType.defName),
                    Dto.Field("label", ReadUtil.DefLabel(workType)),
                    Dto.Field("naturalPriority", workType.naturalPriority),
                    Dto.Field("disabled", disabled),
                    Dto.Field("active", active),
                    Dto.Field("priority", priority)));
            }
            return work;
        }

        public static object SerializeSchedule(Pawn pawn)
        {
            Pawn_TimetableTracker timetable = pawn.timetable;
            if (timetable == null)
            {
                return null;
            }
            List<object> hours = new List<object>();
            for (int hour = 0; hour < 24; hour++)
            {
                TimeAssignmentDef assignment = timetable.GetAssignment(hour);
                hours.Add(Dto.Obj(
                    Dto.Field("hour", hour),
                    Dto.Field("assignment", assignment == null ? null : assignment.defName)));
            }
            Area area = pawn.playerSettings == null ? null : pawn.playerSettings.AreaRestrictionInPawnCurrentMap;
            return Dto.Obj(
                Dto.Field("hours", hours),
                Dto.Field("allowedArea", SerializeAllowedArea(area, pawn.Map)));
        }

        public static object SerializeAssignments(Pawn pawn)
        {
            Pawn_PlayerSettings settings = pawn.playerSettings;
            return Dto.Obj(
                Dto.Field("schedule", SerializeSchedule(pawn)),
                Dto.Field("policies", Dto.Obj(
                    Dto.Field("apparel", pawn.outfits == null ? null : SerializePolicy(pawn.outfits.CurrentApparelPolicy)),
                    Dto.Field("food", pawn.foodRestriction == null ? null : SerializePolicy(pawn.foodRestriction.CurrentFoodPolicy)),
                    Dto.Field("drug", pawn.drugs == null ? null : SerializePolicy(pawn.drugs.CurrentPolicy)),
                    Dto.Field("reading", pawn.reading == null ? null : SerializePolicy(pawn.reading.CurrentPolicy)))),
                Dto.Field("medicalCare", settings == null ? null : Dto.Obj(
                    Dto.Field("value", settings.medCare.ToString()),
                    Dto.Field("label", MedicalCareUtility.GetLabel(settings.medCare)))),
                Dto.Field("selfTend", settings == null ? (object)null : settings.selfTend),
                Dto.Field("hostilityResponse", settings == null || !settings.UsesConfigurableHostilityResponse ? null : settings.hostilityResponse.ToString()),
                Dto.Field("allowedArea", settings == null ? null : SerializeAllowedArea(settings.AreaRestrictionInPawnCurrentMap, pawn.Map)),
                Dto.Field("carryMedicine", SerializeCarryMedicine(pawn)),
                Dto.Field("prisonerInteraction", pawn.guest == null ? null : ReadUtil.Def(pawn.guest.ExclusiveInteractionMode)),
                Dto.Field("prisonerCheckboxes", pawn.guest == null || !pawn.IsPrisonerOfColony ? null : DefDatabase<PrisonerInteractionModeDef>.AllDefsListForReading.Where(def => def.isNonExclusiveInteraction && pawn.guest.IsInteractionEnabled(def)).Select(def => (object)def.defName).ToArray()),
                Dto.Field("recruitment", PrisonerStatus.Describe(pawn)),
                Dto.Field("slaveInteraction", pawn.guest == null || !pawn.IsSlaveOfColony ? null : ReadUtil.Def(pawn.guest.slaveInteractionMode)),
                Dto.Field("owns", SerializeOwned(pawn)));
        }

        // Beds, thrones, meditation spots and other buildings assigned to the pawn on its map,
        // with a bed's room.
        public static object[] SerializeOwned(Pawn pawn)
        {
            Map map = pawn.MapHeld;
            if (map == null)
            {
                return new object[0];
            }
            return map.listerBuildings.allBuildingsColonist
                .Where(building => { CompAssignableToPawn comp = building.TryGetComp<CompAssignableToPawn>(); return comp != null && comp.AssignedPawnsForReading.Contains(pawn); })
                .Select(building =>
                {
                    Dictionary<string, object> dto = Dto.Obj(
                        Dto.Field("id", ReadUtil.ThingId(building)),
                        Dto.Field("def", building.def.defName),
                        Dto.Field("label", building.LabelCap),
                        Dto.Field("x", building.Position.x),
                        Dto.Field("z", building.Position.z));
                    if (building is Building_Bed)
                    {
                        dto["room"] = BuildingReadService.SerializeRoom(building);
                    }
                    return (object)dto;
                }).ToArray();
        }

        public static object SerializeAssignmentOptions(Map map)
        {
            InventoryStockGroupDef medicineGroup = InventoryStockGroupDefOf.Medicine;
            return Dto.Obj(
                Dto.Field("assignmentKinds", new[]
                {
                    "schedule", "policy", "medicalCare", "selfTend", "hostilityResponse", "allowedArea", "carryMedicine", "prisonerInteraction", "slaveInteraction"
                }),
                Dto.Field("timeAssignments", DefDatabase<TimeAssignmentDef>.AllDefsListForReading
                    .OrderBy(def => def.defName)
                    .Select(def => ReadUtil.Def(def))
                    .ToArray()),
                Dto.Field("policies", Dto.Obj(
                    Dto.Field("apparel", Current.Game == null || Current.Game.outfitDatabase == null ? new object[0] : Current.Game.outfitDatabase.AllOutfits.Select(SerializePolicy).ToArray()),
                    Dto.Field("food", Current.Game == null || Current.Game.foodRestrictionDatabase == null ? new object[0] : Current.Game.foodRestrictionDatabase.AllFoodRestrictions.Select(SerializePolicy).ToArray()),
                    Dto.Field("drug", Current.Game == null || Current.Game.drugPolicyDatabase == null ? new object[0] : Current.Game.drugPolicyDatabase.AllPolicies.Select(SerializePolicy).ToArray()),
                    Dto.Field("reading", Current.Game == null || Current.Game.readingPolicyDatabase == null ? new object[0] : Current.Game.readingPolicyDatabase.AllReadingPolicies.Select(SerializePolicy).ToArray()))),
                Dto.Field("medicalCare", Enum.GetValues(typeof(MedicalCareCategory))
                    .Cast<MedicalCareCategory>()
                    .Select(value => Dto.Obj(
                        Dto.Field("value", value.ToString()),
                        Dto.Field("label", MedicalCareUtility.GetLabel(value))))
                    .ToArray()),
                Dto.Field("hostilityResponse", Enum.GetNames(typeof(HostilityResponseMode))),
                Dto.Field("allowedAreas", map == null ? new object[0] : map.areaManager.AllAreas
                    .Where(area => area.AssignableAsAllowed())
                    .OrderBy(area => area.Label)
                    .Select(area => SerializeAllowedArea(area, map))
                    .ToArray()),
                Dto.Field("medicineCarry", Dto.Obj(
                    Dto.Field("minCount", 0),
                    Dto.Field("maxCount", 3),
                    Dto.Field("medicineOptions", medicineGroup == null || medicineGroup.thingDefs == null ? new object[0] : medicineGroup.thingDefs
                        .OrderBy(def => def.defName)
                        .Select(def => ReadUtil.Def(def))
                        .ToArray()))),
                Dto.Field("prisonerInteractionModes", DefDatabase<PrisonerInteractionModeDef>.AllDefsListForReading
                    .Where(def => !def.isNonExclusiveInteraction)
                    .OrderBy(def => def.defName)
                    .Select(def => ReadUtil.Def(def))
                    .ToArray()),
                Dto.Field("prisonerCheckboxModes", DefDatabase<PrisonerInteractionModeDef>.AllDefsListForReading
                    .Where(def => def.isNonExclusiveInteraction)
                    .OrderBy(def => def.defName)
                    .Select(def => ReadUtil.Def(def))
                    .ToArray()),
                Dto.Field("slaveInteractionModes", !ModsConfig.IdeologyActive ? null : DefDatabase<SlaveInteractionModeDef>.AllDefsListForReading
                    .OrderBy(def => def.defName)
                    .Select(def => ReadUtil.Def(def))
                    .ToArray()));
        }

        public static object SerializePolicy(Policy policy)
        {
            return policy == null
                ? null
                : Dto.Obj(
                    Dto.Field("id", policy.GetUniqueLoadID()),
                    Dto.Field("numericId", policy.id.ToString()),
                    Dto.Field("label", policy.label),
                    Dto.Field("renamableLabel", policy.RenamableLabel));
        }

        public static object SerializeAllowedArea(Area area, Map map)
        {
            return area == null
                ? null
                : Dto.Obj(
                    Dto.Field("id", AllowedAreaId(area, map)),
                    Dto.Field("numericId", area.ID.ToString()),
                    Dto.Field("label", area.Label));
        }

        public static string AllowedAreaId(Area area, Map map)
        {
            return area == null ? null : "area:" + (map == null ? "" : map.uniqueID.ToString()) + ":" + area.ID;
        }

        public static object SerializeCarryMedicine(Pawn pawn)
        {
            if (pawn == null || pawn.inventoryStock == null || InventoryStockGroupDefOf.Medicine == null)
            {
                return null;
            }

            // Not GetCurrentEntryFor, which adds the default entry to the pawn for its save.
            InventoryStockGroupDef group = InventoryStockGroupDefOf.Medicine;
            InventoryStockEntry entry;
            bool set = pawn.inventoryStock.stockEntries.TryGetValue(group, out entry);
            return Dto.Obj(
                Dto.Field("count", set ? entry.count : group.min),
                Dto.Field("thing", ReadUtil.Def(set ? entry.thingDef : group.DefaultThingDef)));
        }

        public static object SerializeTraining(Pawn pawn)
        {
            return SerializeTraining(pawn, null);
        }

        public static object SerializeTraining(Pawn pawn, Dictionary<string, bool> wantedOverride)
        {
            if (pawn == null || pawn.training == null || !pawn.IsAnimal)
            {
                return null;
            }

            return DefDatabase<TrainableDef>.AllDefsListForReading
                .OrderBy(def => def.listPriority)
                .ThenBy(def => def.defName)
                .Select(def => SerializeTrainable(pawn, def, wantedOverride))
                .ToArray();
        }

        private static object SerializeTrainable(Pawn pawn, TrainableDef trainable, Dictionary<string, bool> wantedOverride)
        {
            bool wanted;
            if (wantedOverride == null || !wantedOverride.TryGetValue(trainable.defName, out wanted))
            {
                wanted = pawn.training.GetWanted(trainable);
            }

            bool canBeTrained = false;
            bool assignable = false;
            string rejectionReason = null;
            try
            {
                canBeTrained = pawn.training.CanBeTrained(trainable);
                AcceptanceReport report = pawn.training.CanAssignToTrain(trainable);
                assignable = report.Accepted;
                rejectionReason = report.Accepted ? null : report.Reason;
            }
            catch
            {
            }

            return Dto.Obj(
                Dto.Field("defName", trainable.defName),
                Dto.Field("label", ReadUtil.DefLabel(trainable)),
                Dto.Field("wanted", wanted),
                Dto.Field("learned", pawn.training.HasLearned(trainable)),
                Dto.Field("canBeTrained", canBeTrained),
                Dto.Field("assignable", assignable),
                Dto.Field("rejectionReason", rejectionReason));
        }

        public static object SerializeGear(Pawn pawn)
        {
            List<object> equipment = new List<object>();
            if (pawn.equipment != null)
            {
                foreach (ThingWithComps thing in pawn.equipment.AllEquipmentListForReading)
                {
                    equipment.Add(ThingSummary(thing));
                }
            }
            List<object> apparel = new List<object>();
            if (pawn.apparel != null)
            {
                foreach (Apparel thing in pawn.apparel.WornApparel)
                {
                    apparel.Add(ThingSummary(thing));
                }
            }
            return Dto.Obj(
                Dto.Field("equipment", equipment),
                Dto.Field("apparel", apparel));
        }

        public static object SerializeInventory(Pawn pawn)
        {
            if (pawn.inventory == null || pawn.inventory.innerContainer == null)
            {
                return new object[0];
            }
            return pawn.inventory.innerContainer
                .Select(ThingSummary)
                .ToArray();
        }

        public static object SerializeRelations(Pawn pawn)
        {
            if (pawn.relations == null)
            {
                return new object[0];
            }
            List<object> relations = new List<object>();
            foreach (DirectPawnRelation relation in pawn.relations.DirectRelations)
            {
                relations.Add(Dto.Obj(
                    Dto.Field("defName", relation.def == null ? null : relation.def.defName),
                    Dto.Field("label", ReadUtil.DefLabel(relation.def)),
                    Dto.Field("otherPawnId", relation.otherPawn == null ? null : ReadUtil.ThingId(relation.otherPawn)),
                    Dto.Field("otherPawn", relation.otherPawn == null ? null : ReadUtil.PawnName(relation.otherPawn))));
            }
            return relations;
        }

        private static object ThingSummary(Thing thing)
        {
            if (thing == null)
            {
                return null;
            }
            Dictionary<string, object> dto = SummaryDto.Thing(thing);
            dto["stackCount"] = thing.stackCount;
            dto["hitPoints"] = thing.HitPoints;
            dto["quality"] = ReadUtil.QualityLabel(thing);
            return dto;
        }

        internal sealed class PawnRole
        {
            public readonly Pawn Pawn;
            public readonly string Role;

            public PawnRole(Pawn pawn, string role)
            {
                Pawn = pawn;
                Role = role;
            }
        }
    }
}
