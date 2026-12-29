using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using RimWorld;
using RiMCP.Bridge;
using RiMCP.Read;
using Verse;

namespace RiMCP.Command
{
    // The Animals tab's master and follow columns, the auto-slaughter window, and a pen marker's
    // animal filter, with the rules those show.
    internal static class AnimalManagementService
    {
        // ---- Master and follow ----

        public static BridgeResponse SetAnimalSettings(BridgeRequest request, RouteMatch route)
        {
            AnimalSettingsBody body = CommandUtil.ReadBody<AnimalSettingsBody>(request);
            string requestId = CommandUtil.ValidateRequestId(body.RequestId);
            if (body.Master == null && !body.FollowDrafted.HasValue && !body.FollowFieldwork.HasValue)
            {
                throw new CommandException(400, "Give master, followDrafted, or followFieldwork.");
            }
            CommandContext context = CommandUtil.ContextFor(body.MapId);
            CommandUtil.RequireMap(context);
            RequestKey key = RequestKey.For("set_animal_settings", requestId, context.Map, route["pawnId"], body.Master, body.FollowDrafted, body.FollowFieldwork);
            return CommandReceipts.Once(context, key, () =>
            {
                Pawn animal = CommandUtil.ResolveSpawnedPawn(context, route["pawnId"]);
                string asked = "Change " + AgentLog.Name(animal) + "'s master and follow settings";
                AgentLog.About(asked, animal);
                string refusal = SettingsRefusal(animal);
                if (refusal != null)
                {
                    AgentLog.Refused(asked, refusal, animal);
                    return new CommandResult(false, Dto.Obj(Dto.Field("pawn", CommandUtil.PawnSummary(animal)), Dto.Field("outcome", "rejected"), Dto.Field("reason", refusal)));
                }
                Pawn master = null;
                if (body.Master != null && !string.Equals(body.Master.Trim(), "none", StringComparison.OrdinalIgnoreCase))
                {
                    master = MasterCandidates(animal).FirstOrDefault(pawn => Lookup.Is(pawn, body.Master));
                    if (master == null)
                    {
                        throw new CommandException(409, "'" + body.Master.Trim() + "' cannot be " + animal.LabelShortCap + "'s master: the Animals tab offers " + Candidates(animal) + ".");
                    }
                }
                Pawn_PlayerSettings settings = animal.playerSettings;
                List<string> changes = new List<string>();
                if (body.Master != null && settings.Master != master)
                {
                    settings.Master = master;
                    changes.Add("master " + (master == null ? "none" : master.LabelShortCap));
                }
                if (body.FollowDrafted.HasValue && settings.followDrafted != body.FollowDrafted.Value)
                {
                    settings.followDrafted = body.FollowDrafted.Value;
                    changes.Add((body.FollowDrafted.Value ? "follows" : "does not follow") + " when drafted");
                }
                if (body.FollowFieldwork.HasValue && settings.followFieldwork != body.FollowFieldwork.Value)
                {
                    settings.followFieldwork = body.FollowFieldwork.Value;
                    changes.Add((body.FollowFieldwork.Value ? "follows" : "does not follow") + " on field work");
                }
                if (changes.Count == 0)
                {
                    AgentLog.NoChange(AgentLog.Name(animal) + "'s settings were already so", animal);
                }
                else
                {
                    AgentLog.Done(AgentLog.Name(animal) + ": " + string.Join(", ", changes.ToArray()), animal);
                }
                return new CommandResult(changes.Count > 0, Dto.Obj(
                    Dto.Field("pawn", CommandUtil.PawnSummary(animal)),
                    Dto.Field("outcome", changes.Count > 0 ? "applied" : "alreadySatisfied"),
                    Dto.Field("settings", SerializeSettings(animal))));
            });
        }

        // As the Animals tab: the master and follow columns are for colony animals that learned Obedience.
        internal static string SettingsRefusal(Pawn animal)
        {
            if (animal == null || animal.RaceProps == null || !animal.RaceProps.Animal || animal.Faction != Faction.OfPlayer || animal.playerSettings == null)
            {
                return "Only colony animals have a master or follow settings.";
            }
            if (animal.training == null || !animal.training.HasLearned(TrainableDefOf.Obedience))
            {
                return animal.LabelShortCap + " has not learned Obedience, which a master and following need.";
            }
            return null;
        }

        private static IEnumerable<Pawn> MasterCandidates(Pawn animal)
        {
            return animal.MapHeld == null ? Enumerable.Empty<Pawn>() : animal.MapHeld.mapPawns.FreeColonistsSpawned.Where(pawn => TrainableUtility.CanBeMaster(pawn, animal, true));
        }

        private static string Candidates(Pawn animal)
        {
            string[] names = MasterCandidates(animal).Select(pawn => pawn.LabelShortCap + " (" + pawn.ThingID + ")").ToArray();
            return names.Length == 0 ? "no one: masters need enough Animals skill" : string.Join(", ", names);
        }

        // For a pawn's training section.
        public static object SerializeSettings(Pawn animal)
        {
            if (animal == null || animal.RaceProps == null || !animal.RaceProps.Animal || animal.Faction != Faction.OfPlayer || animal.playerSettings == null)
            {
                return null;
            }
            Pawn master = animal.playerSettings.Master;
            string refusal = SettingsRefusal(animal);
            return Dto.Obj(
                Dto.Field("master", master == null ? null : Dto.Obj(Dto.Field("id", ReadUtil.ThingId(master)), Dto.Field("name", master.LabelShortCap))),
                Dto.Field("followDrafted", animal.playerSettings.followDrafted),
                Dto.Field("followFieldwork", animal.playerSettings.followFieldwork),
                Dto.Field("unavailable", refusal),
                Dto.Field("masterCandidates", refusal != null ? null : MasterCandidates(animal).Select(pawn => (object)Dto.Obj(Dto.Field("id", ReadUtil.ThingId(pawn)), Dto.Field("name", pawn.LabelShortCap))).ToArray()),
                Dto.Field("pen", PenOf(animal)));
        }

        private static object PenOf(Pawn animal)
        {
            if (!AnimalPenUtility.NeedsToBeManagedByRope(animal))
            {
                return null;
            }
            CompAnimalPenMarker pen = AnimalPenUtility.GetCurrentPenOf(animal, false);
            return pen == null ? "none" : ReadUtil.ThingId(pen.parent);
        }

        // ---- Auto slaughter ----

        public static BridgeResponse GetAutoSlaughter(BridgeRequest request, RouteMatch route)
        {
            ReadContext context = ReadContext.FromMap(request);
            AutoSlaughterManager manager = context.Map.autoSlaughterManager;
            Populate(manager);
            List<Pawn> marked = manager.AnimalsToSlaughter;
            List<Pawn> colony = context.Map.mapPawns.SpawnedColonyAnimals;
            string only = context.Request.Get("defName");
            IEnumerable<AutoSlaughterConfig> configs = manager.configs
                .Where(config => config.animal != null && (string.IsNullOrWhiteSpace(only) ? config.AnyLimit || colony.Any(pawn => pawn.def == config.animal) : config.animal.defName == only.Trim()))
                .OrderBy(config => config.animal.label);
            return ReadEnvelope.Ok(context, Dto.Obj(
                Dto.Field("configs", configs.Select(config => (object)Dto.Obj(
                    Dto.Field("defName", config.animal.defName),
                    Dto.Field("label", config.animal.label),
                    Dto.Field("have", colony.Count(pawn => pawn.def == config.animal)),
                    Dto.Field("maxTotal", config.maxTotal),
                    Dto.Field("maxMales", config.maxMales),
                    Dto.Field("maxMalesYoung", config.maxMalesYoung),
                    Dto.Field("maxFemales", config.maxFemales),
                    Dto.Field("maxFemalesYoung", config.maxFemalesYoung),
                    Dto.Field("allowSlaughterPregnant", config.allowSlaughterPregnant),
                    Dto.Field("allowSlaughterBonded", config.allowSlaughterBonded))).ToArray()),
                Dto.Field("toSlaughter", marked.Select(pawn => (object)SummaryDto.Pawn(pawn)).ToArray())));
        }

        public static BridgeResponse SetAutoSlaughter(BridgeRequest request, RouteMatch route)
        {
            AutoSlaughterBody body = CommandUtil.ReadBody<AutoSlaughterBody>(request);
            string requestId = CommandUtil.ValidateRequestId(body.RequestId);
            ValidateSlaughter(body.Entries);
            CommandContext context = CommandUtil.ContextFor(body.MapId);
            CommandUtil.RequireMap(context);
            RequestKey key = RequestKey.For("set_auto_slaughter", requestId, context.Map, string.Join(";", body.Entries.Select(entry => entry.Key()).ToArray()));
            return CommandReceipts.Once(context, key, () =>
            {
                AutoSlaughterManager manager = context.Map.autoSlaughterManager;
                Populate(manager);
                AgentLog.About("Change auto-slaughter limits");
                List<object> results = new List<object>();
                bool any = false;
                foreach (AutoSlaughterEntry entry in body.Entries)
                {
                    AutoSlaughterConfig config = manager.configs.FirstOrDefault(each => each.animal != null && string.Equals(each.animal.defName, entry.DefName.Trim(), StringComparison.OrdinalIgnoreCase));
                    if (config == null)
                    {
                        results.Add(Dto.Obj(Dto.Field("defName", entry.DefName), Dto.Field("outcome", "rejected"), Dto.Field("reason", "Not an animal the auto-slaughter window lists; get_auto_slaughter lists them.")));
                        continue;
                    }
                    bool changed = false;
                    changed |= Set(ref config.maxTotal, entry.MaxTotal);
                    changed |= Set(ref config.maxMales, entry.MaxMales);
                    changed |= Set(ref config.maxMalesYoung, entry.MaxMalesYoung);
                    changed |= Set(ref config.maxFemales, entry.MaxFemales);
                    changed |= Set(ref config.maxFemalesYoung, entry.MaxFemalesYoung);
                    changed |= Set(ref config.allowSlaughterPregnant, entry.AllowSlaughterPregnant);
                    changed |= Set(ref config.allowSlaughterBonded, entry.AllowSlaughterBonded);
                    if (changed)
                    {
                        ResetBuffers(config);
                    }
                    any |= changed;
                    results.Add(Dto.Obj(Dto.Field("defName", config.animal.defName), Dto.Field("outcome", changed ? "applied" : "alreadySatisfied")));
                }
                if (any)
                {
                    manager.Notify_ConfigChanged();
                    AgentLog.Done("Changed auto-slaughter limits for " + string.Join(", ", body.Entries.Select(entry => entry.DefName.Trim()).ToArray()));
                }
                else
                {
                    AgentLog.NoChange("The auto-slaughter limits were already so");
                }
                return new CommandResult(any, Dto.Obj(
                    Dto.Field("entries", results.ToArray()),
                    Dto.Field("toSlaughter", manager.AnimalsToSlaughter.Select(pawn => (object)SummaryDto.Pawn(pawn)).ToArray())));
            });
        }

        internal static void ValidateSlaughter(AutoSlaughterEntry[] entries)
        {
            if (entries == null || entries.Length == 0)
            {
                throw new CommandException(400, "Missing required field 'entries'.");
            }
            foreach (AutoSlaughterEntry entry in entries)
            {
                if (entry == null || string.IsNullOrWhiteSpace(entry.DefName))
                {
                    throw new CommandException(400, "Each entry needs defName.");
                }
                foreach (int? limit in new[] { entry.MaxTotal, entry.MaxMales, entry.MaxMalesYoung, entry.MaxFemales, entry.MaxFemalesYoung })
                {
                    if (limit.HasValue && limit.Value < -1)
                    {
                        throw new CommandException(400, "Limits are 0 or more, or -1 for no limit (" + entry.DefName + ").");
                    }
                }
            }
            if (entries.Select(entry => entry.DefName.Trim().ToLowerInvariant()).Distinct().Count() != entries.Length)
            {
                throw new CommandException(400, "An animal is listed twice.");
            }
        }

        private static bool Set<T>(ref T field, T? value) where T : struct
        {
            if (!value.HasValue || EqualityComparer<T>.Default.Equals(field, value.Value))
            {
                return false;
            }
            field = value.Value;
            return true;
        }

        // The window's text fields keep their own text; cleared, they show the new limits.
        private static void ResetBuffers(AutoSlaughterConfig config)
        {
            foreach (FieldInfo field in typeof(AutoSlaughterConfig).GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Where(each => each.Name.StartsWith("ui", StringComparison.Ordinal) && each.FieldType == typeof(string)))
            {
                field.SetValue(config, null);
            }
        }

        // The window adds animals the colony has gained since; reading first does the same.
        private static void Populate(AutoSlaughterManager manager)
        {
            MethodInfo populate = typeof(AutoSlaughterManager).GetMethod("TryPopulateMissingAnimals", BindingFlags.Instance | BindingFlags.NonPublic);
            if (populate != null)
            {
                populate.Invoke(manager, null);
            }
        }

        // ---- Pens ----

        public static object SerializePen(Building building)
        {
            CompAnimalPenMarker pen = building.TryGetComp<CompAnimalPenMarker>();
            if (pen == null)
            {
                return null;
            }
            ThingFilter fixedFilter = AnimalPenUtility.GetFixedAnimalFilter();
            List<ThingDef> all = fixedFilter.AllowedThingDefs.ToList();
            List<string> allowed = all.Where(def => pen.AnimalFilter.Allows(def)).Select(def => def.defName).OrderBy(name => name).ToList();
            return Dto.Obj(
                Dto.Field("label", pen.label),
                Dto.Field("enclosed", pen.PenState != null && pen.PenState.Enclosed),
                Dto.Field("allows", allowed.Count == all.Count ? (object)"all" : allowed.Count == 0 ? (object)"none" : allowed.ToArray()));
        }

        public static BridgeResponse SetPen(BridgeRequest request, RouteMatch route)
        {
            PenBody body = CommandUtil.ReadBody<PenBody>(request);
            string requestId = CommandUtil.ValidateRequestId(body.RequestId);
            if (body.AllowAll == true && body.DisallowAll == true)
            {
                throw new CommandException(400, "Give allowAll or disallowAll, not both.");
            }
            CommandContext context = CommandUtil.ContextFor(body.MapId);
            CommandUtil.RequireMap(context);
            RequestKey key = RequestKey.For("set_pen", requestId, context.Map, route["buildingId"], body.AllowAll, body.DisallowAll,
                body.Allow == null ? null : string.Join(",", body.Allow), body.Disallow == null ? null : string.Join(",", body.Disallow), body.Label);
            return CommandReceipts.Once(context, key, () =>
            {
                Building building = BuildingReadService.FindBuilding(context.Map, route["buildingId"]);
                CompAnimalPenMarker pen = building == null ? null : building.TryGetComp<CompAnimalPenMarker>();
                if (pen == null)
                {
                    throw new CommandException(404, "No pen marker '" + route["buildingId"] + "'; list_buildings with category=AnimalPenMarker lists them.");
                }
                AgentLog.About("Change which animals " + pen.label + " takes", building);
                ThingFilter fixedFilter = AnimalPenUtility.GetFixedAnimalFilter();
                ThingFilter filter = pen.AnimalFilter;
                HashSet<ThingDef> before = new HashSet<ThingDef>(filter.AllowedThingDefs);
                List<object> entries = new List<object>();
                if (body.AllowAll == true)
                {
                    filter.SetAllowAll(fixedFilter);
                }
                if (body.DisallowAll == true)
                {
                    filter.SetDisallowAll();
                }
                foreach (string name in body.Allow ?? new string[0])
                {
                    entries.Add(Entry(filter, fixedFilter, name, true));
                }
                foreach (string name in body.Disallow ?? new string[0])
                {
                    entries.Add(Entry(filter, fixedFilter, name, false));
                }
                bool renamed = false;
                if (!string.IsNullOrWhiteSpace(body.Label) && body.Label.Trim() != pen.label)
                {
                    pen.RenamableLabel = body.Label.Trim();
                    renamed = true;
                }
                bool changed = renamed || !before.SetEquals(filter.AllowedThingDefs);
                if (changed)
                {
                    AgentLog.Done("Changed which animals " + pen.label + " takes", building);
                }
                else
                {
                    AgentLog.NoChange(pen.label + " already took those animals", building);
                }
                return new CommandResult(changed, Dto.Obj(
                    Dto.Field("pen", SerializePen(building)),
                    Dto.Field("entries", entries.ToArray()),
                    Dto.Field("outcome", changed ? "applied" : "alreadySatisfied")));
            });
        }

        private static object Entry(ThingFilter filter, ThingFilter fixedFilter, string name, bool allow)
        {
            ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail((name ?? "").Trim());
            if (def == null || !fixedFilter.Allows(def))
            {
                return Dto.Obj(Dto.Field("name", name), Dto.Field("outcome", "rejected"), Dto.Field("reason", "Not an animal a pen takes; pens are for animals led by rope, such as Cow or Alpaca."));
            }
            if (filter.Allows(def) == allow)
            {
                return Dto.Obj(Dto.Field("name", def.defName), Dto.Field("outcome", "alreadySatisfied"));
            }
            filter.SetAllow(def, allow);
            return Dto.Obj(Dto.Field("name", def.defName), Dto.Field("outcome", "applied"));
        }

        [DataContract]
        internal sealed class AnimalSettingsBody
        {
            [DataMember(Name = "mapId")] public string MapId { get; set; }
            [DataMember(Name = "master")] public string Master { get; set; }
            [DataMember(Name = "followDrafted")] public bool? FollowDrafted { get; set; }
            [DataMember(Name = "followFieldwork")] public bool? FollowFieldwork { get; set; }
            [DataMember(Name = "requestId")] public string RequestId { get; set; }
        }

        [DataContract]
        internal sealed class AutoSlaughterBody
        {
            [DataMember(Name = "mapId")] public string MapId { get; set; }
            [DataMember(Name = "entries")] public AutoSlaughterEntry[] Entries { get; set; }
            [DataMember(Name = "requestId")] public string RequestId { get; set; }
        }

        [DataContract]
        internal sealed class AutoSlaughterEntry
        {
            [DataMember(Name = "defName")] public string DefName { get; set; }
            [DataMember(Name = "maxTotal")] public int? MaxTotal { get; set; }
            [DataMember(Name = "maxMales")] public int? MaxMales { get; set; }
            [DataMember(Name = "maxMalesYoung")] public int? MaxMalesYoung { get; set; }
            [DataMember(Name = "maxFemales")] public int? MaxFemales { get; set; }
            [DataMember(Name = "maxFemalesYoung")] public int? MaxFemalesYoung { get; set; }
            [DataMember(Name = "allowSlaughterPregnant")] public bool? AllowSlaughterPregnant { get; set; }
            [DataMember(Name = "allowSlaughterBonded")] public bool? AllowSlaughterBonded { get; set; }

            public string Key()
            {
                return string.Join(",", new object[] { DefName, MaxTotal, MaxMales, MaxMalesYoung, MaxFemales, MaxFemalesYoung, AllowSlaughterPregnant, AllowSlaughterBonded }.Select(value => value == null ? "" : value.ToString()).ToArray());
            }
        }

        [DataContract]
        internal sealed class PenBody
        {
            [DataMember(Name = "mapId")] public string MapId { get; set; }
            [DataMember(Name = "allowAll")] public bool? AllowAll { get; set; }
            [DataMember(Name = "disallowAll")] public bool? DisallowAll { get; set; }
            [DataMember(Name = "allow")] public string[] Allow { get; set; }
            [DataMember(Name = "disallow")] public string[] Disallow { get; set; }
            [DataMember(Name = "label")] public string Label { get; set; }
            [DataMember(Name = "requestId")] public string RequestId { get; set; }
        }
    }
}
