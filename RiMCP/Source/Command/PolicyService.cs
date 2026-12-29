using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using System.Text.RegularExpressions;
using RimWorld;
using RiMCP.Bridge;
using RiMCP.Read;
using RiMCP.Util;
using Verse;

namespace RiMCP.Command
{
    // Apparel, food, drug and reading policies and the default medical care, as the Assign tab's
    // Manage policies windows (Dialog_ManagePolicies and its four kinds) and the medical defaults
    // window (Dialog_MedicalDefaults) edit them. Policies belong to the game, not a map.
    //
    // The window's buttons are: new (the database's MakeNew), duplicate (a new policy, then
    // Policy.CopyFrom), rename (Dialog_RenamePolicy's name rules), delete (the database's TryDelete,
    // which refuses a policy in use), and make default. Apparel, food and reading policies are
    // thing filters, edited as set_storage edits a stockpile, limited to what the window offers
    // (its global filter); a drug policy is a table of drugs.
    internal static class PolicyService
    {
        internal const int MaxNameLength = 28;
        internal static readonly Regex ValidName = new Regex("^[\\p{L}0-9 '\\-]*$");

        public static readonly string[] KindNames = { "apparel", "food", "drug", "reading", "medical" };

        // The groups of the medical defaults window, with the DLC each needs.
        internal static readonly string[] CareGroups =
        {
            "colonist", "prisoner", "slave", "ghoul", "tamedAnimal", "friendlyFaction", "neutralFaction", "hostileFaction", "noFaction", "wildlife", "entities"
        };


        public static BridgeResponse SetPolicy(BridgeRequest request, RouteMatch route)
        {
            PolicyBody body = CommandUtil.ReadBody<PolicyBody>(request);
            string kindName = NormalizeKind(body.Kind);
            string mode = Validate(kindName, body);
            string requestId = CommandUtil.ValidateRequestId(body.RequestId);
            RequireGame();
            RequestKey key = RequestKey.For("set_policy", requestId, null, kindName, mode, body.PolicyId, body.Label, body.AllowAll, body.DisallowAll,
                body.Allow == null ? null : string.Join(",", body.Allow), body.Disallow == null ? null : string.Join(",", body.Disallow),
                body.Drugs == null ? null : string.Join(";", body.Drugs.Select(drug => drug == null ? "" : drug.Key()).ToArray()),
                body.Medical == null ? null : string.Join(";", body.Medical.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => pair.Key + "=" + pair.Value).ToArray()));
            return CommandReceipts.Once(CommandUtil.ContextFor(null), key, () => Run(kindName, mode, body));
        }

        internal static string NormalizeKind(string kind)
        {
            string trimmed = (kind ?? "").Trim();
            string name = KindNames.FirstOrDefault(each => string.Equals(each, trimmed, StringComparison.OrdinalIgnoreCase));
            if (name == null)
            {
                throw new CommandException(400, "Field 'kind' must be one of: " + string.Join(", ", KindNames) + ".");
            }
            return name;
        }

        // Which fields each mode takes, checked before anything runs.
        internal static string Validate(string kind, PolicyBody body)
        {
            string mode = (body.Mode ?? "").Trim().ToLowerInvariant();
            bool filterEdit = body.AllowAll == true || body.DisallowAll == true || (body.Allow != null && body.Allow.Length > 0) || (body.Disallow != null && body.Disallow.Length > 0);
            bool drugEdit = body.Drugs != null && body.Drugs.Length > 0;
            bool medicalEdit = body.Medical != null && body.Medical.Count > 0;
            bool hasId = !string.IsNullOrWhiteSpace(body.PolicyId);
            if (kind == "medical")
            {
                if (mode != "edit" || !medicalEdit || hasId || filterEdit || drugEdit || body.Label != null)
                {
                    throw new CommandException(400, "kind=medical takes mode=edit and medical only.");
                }
                foreach (KeyValuePair<string, string> pair in body.Medical)
                {
                    if (!CareGroups.Contains(pair.Key))
                    {
                        throw new CommandException(400, "Unknown medical group '" + pair.Key + "'. Expected one of: " + string.Join(", ", CareGroups) + ".");
                    }
                    ParseCare(pair.Value);
                }
                return mode;
            }
            if (medicalEdit)
            {
                throw new CommandException(400, "medical is only for kind=medical.");
            }
            if (drugEdit && kind != "drug")
            {
                throw new CommandException(400, "drugs is only for kind=drug.");
            }
            if (filterEdit && kind == "drug")
            {
                throw new CommandException(400, "A drug policy is edited with drugs, not allow or disallow.");
            }
            if (body.AllowAll == true && body.DisallowAll == true)
            {
                throw new CommandException(400, "allowAll and disallowAll cannot both be set.");
            }
            if (body.Label != null)
            {
                NameRefusal(body.Label);
            }
            if (drugEdit)
            {
                foreach (DrugEntryBody drug in body.Drugs)
                {
                    ValidateDrug(drug);
                }
            }
            bool edits = filterEdit || drugEdit;
            switch (mode)
            {
                case "create":
                    if (hasId)
                    {
                        throw new CommandException(400, "mode=create makes a new policy; give no policyId (copy duplicates one).");
                    }
                    return mode;
                case "copy":
                case "edit":
                case "rename":
                case "delete":
                case "setdefault":
                    if (!hasId)
                    {
                        throw new CommandException(400, "mode=" + body.Mode.Trim() + " needs policyId from list_policies.");
                    }
                    if (mode == "rename" && (body.Label == null || edits))
                    {
                        throw new CommandException(400, "mode=rename takes label only.");
                    }
                    if ((mode == "delete" || mode == "setdefault") && (body.Label != null || edits))
                    {
                        throw new CommandException(400, "mode=" + body.Mode.Trim() + " takes policyId only.");
                    }
                    if (mode == "edit" && !edits)
                    {
                        throw new CommandException(400, "mode=edit needs something to change: allow, disallow, allowAll, disallowAll, or drugs.");
                    }
                    return mode == "setdefault" ? "setDefault" : mode;
                default:
                    throw new CommandException(400, "Field 'mode' must be create, copy, edit, rename, delete, or setDefault.");
            }
        }

        // Dialog_RenamePolicy: 1 to 28 letters, digits, spaces, apostrophes and hyphens.
        internal static void NameRefusal(string label)
        {
            string trimmed = label.Trim();
            if (trimmed.Length == 0 || trimmed.Length > MaxNameLength || !ValidName.IsMatch(trimmed))
            {
                throw new CommandException(400, "A policy name must be 1 to " + MaxNameLength + " letters, digits, spaces, apostrophes or hyphens.");
            }
        }

        internal static void ValidateDrug(DrugEntryBody drug)
        {
            if (drug == null || string.IsNullOrWhiteSpace(drug.DrugDefName))
            {
                throw new CommandException(400, "Each drugs entry needs drugDefName.");
            }
            if (drug.DaysFrequency.HasValue && (drug.DaysFrequency.Value < 0.1f || drug.DaysFrequency.Value > 25f))
            {
                throw new CommandException(400, "daysFrequency must be from 0.1 to 25, as the window's slider allows.");
            }
            if (drug.OnlyIfMoodBelow.HasValue && (drug.OnlyIfMoodBelow.Value < 0.01f || drug.OnlyIfMoodBelow.Value > 1f))
            {
                throw new CommandException(400, "onlyIfMoodBelow must be from 0.01 to 1; 1 means no requirement.");
            }
            if (drug.OnlyIfJoyBelow.HasValue && (drug.OnlyIfJoyBelow.Value < 0.01f || drug.OnlyIfJoyBelow.Value > 1f))
            {
                throw new CommandException(400, "onlyIfJoyBelow must be from 0.01 to 1; 1 means no requirement.");
            }
            if (drug.TakeToInventory.HasValue && drug.TakeToInventory.Value < 0)
            {
                throw new CommandException(400, "takeToInventory must be 0 or more.");
            }
        }

        internal static CommandResult Run(string kindName, string mode, PolicyBody body)
        {
            if (kindName == "medical")
            {
                return EditMedical(body.Medical);
            }
            PolicyKind kind = Kinds().First(each => each.Name == kindName);
            Policy policy = null;
            if (mode != "create")
            {
                PolicyKind found;
                policy = Find(body.PolicyId.Trim(), out found);
                if (policy == null || found != kind)
                {
                    if (mode == "delete")
                    {
                        AgentLog.NoChange("No " + kind.Label + " " + body.PolicyId.Trim() + " to delete; it is already gone");
                        return new CommandResult(false, Dto.Obj(Dto.Field("outcome", "alreadySatisfied"), Dto.Field("deleted", true)));
                    }
                    throw new CommandException(404, "No " + kind.Label + " " + body.PolicyId.Trim() + "; list_policies lists them.");
                }
            }
            string name = policy == null ? "a new " + kind.Label : "the " + kind.Label + " '" + policy.label + "'";
            switch (mode)
            {
                case "create":
                case "copy":
                {
                    AgentLog.About((mode == "create" ? "Create " : "Duplicate ") + name);
                    Policy made = kind.MakeNew();
                    if (policy != null)
                    {
                        made.CopyFrom(policy);
                    }
                    if (body.Label != null)
                    {
                        made.RenamableLabel = body.Label.Trim();
                    }
                    List<object> entries = Edit(kind, made, body);
                    AgentLog.Done((mode == "create" ? "Created the " : "Duplicated " + name + " as the ") + kind.Label + " '" + made.label + "'");
                    return new CommandResult(true, Result("applied", kind, made, entries));
                }
                case "rename":
                {
                    AgentLog.About("Rename " + name);
                    string label = body.Label.Trim();
                    bool changed = policy.label != label;
                    policy.RenamableLabel = label;
                    Log(changed, "Renamed " + name + " to '" + label + "'", name, "was already so named");
                    return new CommandResult(changed, Result(changed ? "applied" : "alreadySatisfied", kind, policy, null));
                }
                case "delete":
                {
                    AgentLog.About("Delete " + name);
                    AcceptanceReport report = kind.TryDelete(policy);
                    if (!report.Accepted)
                    {
                        string reason = string.IsNullOrWhiteSpace(report.Reason) ? "The game refused to delete it." : report.Reason.StripTags();
                        AgentLog.Refused("Delete " + name, reason);
                        Dictionary<string, object> refused = Result("rejected", kind, policy, null);
                        refused["reason"] = reason;
                        return new CommandResult(false, refused);
                    }
                    AgentLog.Done("Deleted " + name);
                    return new CommandResult(true, Dto.Obj(Dto.Field("outcome", "applied"), Dto.Field("deleted", true), Dto.Field("policy", Summary(policy, false))));
                }
                case "setDefault":
                {
                    AgentLog.About("Make " + name + " the default");
                    bool changed = kind.Default() != policy;
                    kind.SetDefault(policy);
                    Log(changed, "Made " + name + " the default", name, "was already the default");
                    return new CommandResult(changed, Result(changed ? "applied" : "alreadySatisfied", kind, policy, null));
                }
                default:
                {
                    AgentLog.About("Change " + name);
                    string before = Json.Serialize(Details(kind, policy));
                    List<object> entries = Edit(kind, policy, body);
                    bool changed = before != Json.Serialize(Details(kind, policy));
                    Log(changed, "Changed " + name, name, "was already so");
                    return new CommandResult(changed, Result(changed ? "applied" : "alreadySatisfied", kind, policy, entries));
                }
            }
        }

        internal static void Log(bool changed, string done, string name, string already)
        {
            if (changed)
            {
                AgentLog.Done(done);
            }
            else
            {
                AgentLog.NoChange(char.ToUpperInvariant(name[0]) + name.Substring(1) + " " + already);
            }
        }

        internal static Dictionary<string, object> Result(string outcome, PolicyKind kind, Policy policy, List<object> entries)
        {
            return Dto.Obj(
                Dto.Field("outcome", outcome),
                Dto.Field("policy", Details(kind, policy)),
                Dto.Field("entries", entries == null || entries.Count == 0 ? null : entries.ToArray()));
        }

        // The filter or drug table changes in the request, entry by entry as set_storage reports them.
        internal static List<object> Edit(PolicyKind kind, Policy policy, PolicyBody body)
        {
            List<object> entries = new List<object>();
            if (kind.Name == "drug")
            {
                foreach (DrugEntryBody drug in body.Drugs ?? new DrugEntryBody[0])
                {
                    entries.Add(EditDrug((DrugPolicy)policy, drug));
                }
                return entries;
            }
            ThingFilter filter = kind.Filter(policy);
            ThingFilter limit = kind.Limit();
            if (body.AllowAll == true)
            {
                ZoneCommandService.ChangeItemsOnly(filter, each => each.SetAllowAll(limit));
            }
            if (body.DisallowAll == true)
            {
                ZoneCommandService.ChangeItemsOnly(filter, each => each.SetDisallowAll());
            }
            foreach (string name in body.Allow ?? new string[0])
            {
                ApplyEntry(kind, policy, name, true, entries);
            }
            foreach (string name in body.Disallow ?? new string[0])
            {
                ApplyEntry(kind, policy, name, false, entries);
            }
            return entries;
        }

        // A reading policy keeps two filters: books by kind, and what reading does (its effect
        // filter, whose special filters sit under the BookEffects category).
        internal static void ApplyEntry(PolicyKind kind, Policy policy, string name, bool allow, List<object> entries)
        {
            ReadingPolicy reading = policy as ReadingPolicy;
            SpecialThingFilterDef special = DefDatabase<SpecialThingFilterDef>.GetNamedSilentFail((name ?? "").Trim());
            if (reading != null && special != null && IsBookEffect(special))
            {
                ZoneCommandService.ApplyEntry(reading.effectFilter, null, name, allow, entries);
                return;
            }
            ZoneCommandService.ApplyEntry(kind.Filter(policy), kind.Limit(), name, allow, entries);
        }

        internal static bool IsBookEffect(SpecialThingFilterDef special)
        {
            for (ThingCategoryDef category = special.parentCategory; category != null; category = category.parent)
            {
                if (category == ThingCategoryDefOf.BookEffects)
                {
                    return true;
                }
            }
            return false;
        }

        // One row of the drug policy window, with its limits: the addiction and joy boxes exist only
        // for addictive and pleasure drugs, and the carried count is capped as the window caps it.
        internal static object EditDrug(DrugPolicy policy, DrugEntryBody body)
        {
            string trimmed = body.DrugDefName.Trim();
            DrugPolicyEntry entry = null;
            for (int i = 0; i < policy.Count; i++)
            {
                if (policy[i].drug != null && policy[i].drug.defName == trimmed)
                {
                    entry = policy[i];
                }
            }
            string reason = null;
            if (entry == null)
            {
                reason = "Not a drug this policy lists; list_policies with policyId lists them.";
            }
            else if (body.ForAddiction.HasValue && !entry.drug.IsAddictiveDrug)
            {
                reason = entry.drug.LabelCap + " is not addictive, so it has no addiction setting.";
            }
            else if (body.ForJoy.HasValue && !entry.drug.IsPleasureDrug)
            {
                reason = entry.drug.LabelCap + " is not taken for joy, so it has no joy setting.";
            }
            else if (body.TakeToInventory.HasValue && body.TakeToInventory.Value > PawnUtility.GetMaxAllowedToPickUp(entry.drug))
            {
                reason = "At most " + PawnUtility.GetMaxAllowedToPickUp(entry.drug) + " " + entry.drug.label + " can be carried.";
            }
            if (reason != null)
            {
                return Dto.Obj(Dto.Field("drugDefName", trimmed), Dto.Field("outcome", "rejected"), Dto.Field("reason", reason));
            }
            string before = Json.Serialize(Drug(entry));
            if (body.ForAddiction.HasValue)
            {
                entry.allowedForAddiction = body.ForAddiction.Value;
            }
            if (body.ForJoy.HasValue)
            {
                entry.allowedForJoy = body.ForJoy.Value;
            }
            if (body.Scheduled.HasValue)
            {
                entry.allowScheduled = body.Scheduled.Value;
            }
            if (body.DaysFrequency.HasValue)
            {
                entry.daysFrequency = body.DaysFrequency.Value;
            }
            if (body.OnlyIfMoodBelow.HasValue)
            {
                entry.onlyIfMoodBelow = body.OnlyIfMoodBelow.Value;
            }
            if (body.OnlyIfJoyBelow.HasValue)
            {
                entry.onlyIfJoyBelow = body.OnlyIfJoyBelow.Value;
            }
            if (body.TakeToInventory.HasValue)
            {
                entry.takeToInventory = body.TakeToInventory.Value;
                entry.takeToInventoryTempBuffer = null;
            }
            bool changed = before != Json.Serialize(Drug(entry));
            return Dto.Obj(Dto.Field("drugDefName", trimmed), Dto.Field("outcome", changed ? "applied" : "alreadySatisfied"));
        }

        internal static CommandResult EditMedical(Dictionary<string, string> groups)
        {
            AgentLog.About("Change the default medical care");
            PlaySettings settings = Verse.Find.PlaySettings;
            List<object> entries = new List<object>();
            bool changed = false;
            foreach (KeyValuePair<string, string> pair in groups)
            {
                FieldInfo field = CareField(pair.Key);
                string reason = CareGroupRefusal(pair.Key);
                if (reason != null)
                {
                    entries.Add(Dto.Obj(Dto.Field("group", pair.Key), Dto.Field("outcome", "rejected"), Dto.Field("reason", reason)));
                    continue;
                }
                MedicalCareCategory care = ParseCare(pair.Value);
                bool differs = (MedicalCareCategory)field.GetValue(settings) != care;
                field.SetValue(settings, care);
                changed |= differs;
                entries.Add(Dto.Obj(Dto.Field("group", pair.Key), Dto.Field("care", care.ToString()), Dto.Field("outcome", differs ? "applied" : "alreadySatisfied")));
            }
            Log(changed, "Changed the default medical care", "the default medical care", "was already so");
            return new CommandResult(changed, Dto.Obj(
                Dto.Field("outcome", changed ? "applied" : entries.All(entry => (string)((Dictionary<string, object>)entry)["outcome"] == "rejected") ? "rejected" : "alreadySatisfied"),
                Dto.Field("entries", entries.ToArray()),
                Dto.Field("medical", MedicalDefaults())));
        }

        internal static string CareGroupRefusal(string group)
        {
            if (group == "slave" && !ModsConfig.IdeologyActive)
            {
                return "Slaves need the Ideology DLC.";
            }
            if ((group == "ghoul" || group == "entities") && !ModsConfig.AnomalyActive)
            {
                return "This group needs the Anomaly DLC.";
            }
            return null;
        }

        internal static FieldInfo CareField(string group)
        {
            return typeof(PlaySettings).GetField("defaultCareFor" + char.ToUpperInvariant(group[0]) + group.Substring(1) + (group == "ghoul" ? "s" : ""), BindingFlags.Public | BindingFlags.Instance);
        }

        internal static MedicalCareCategory ParseCare(string value)
        {
            string name = Enum.GetNames(typeof(MedicalCareCategory)).FirstOrDefault(each => string.Equals(each, (value ?? "").Trim(), StringComparison.OrdinalIgnoreCase));
            if (name == null)
            {
                throw new CommandException(400, "Medical care must be one of: " + string.Join(", ", Enum.GetNames(typeof(MedicalCareCategory))) + ".");
            }
            return (MedicalCareCategory)Enum.Parse(typeof(MedicalCareCategory), name);
        }

        internal static object MedicalDefaults()
        {
            PlaySettings settings = Verse.Find.PlaySettings;
            Dictionary<string, object> data = new Dictionary<string, object>();
            foreach (string group in CareGroups.Where(group => CareGroupRefusal(group) == null))
            {
                data[group] = ((MedicalCareCategory)CareField(group).GetValue(settings)).ToString();
            }
            return data;
        }

        internal static object Summary(Policy policy, bool isDefault)
        {
            return Dto.Obj(
                Dto.Field("id", policy.GetUniqueLoadID()),
                Dto.Field("label", policy.label),
                Dto.Field("default", isDefault ? (object)true : null));
        }

        internal static object Details(PolicyKind kind, Policy policy)
        {
            Dictionary<string, object> data = (Dictionary<string, object>)Summary(policy, kind.Default() == policy);
            data["kind"] = kind.Name;
            DrugPolicy drugs = policy as DrugPolicy;
            ReadingPolicy reading = policy as ReadingPolicy;
            if (drugs != null)
            {
                List<object> rows = new List<object>();
                for (int i = 0; i < drugs.Count; i++)
                {
                    rows.Add(Drug(drugs[i]));
                }
                data["drugs"] = rows.ToArray();
            }
            else
            {
                data["accepts"] = StorageSummary.Accepts(kind.Filter(policy), kind.Limit(), kind.Root);
            }
            if (reading != null)
            {
                data["effects"] = DefDatabase<SpecialThingFilterDef>.AllDefsListForReading.Where(IsBookEffect)
                    .Select(def => Dto.Obj(Dto.Field("defName", def.defName), Dto.Field("label", def.LabelCap.ToString()), Dto.Field("allowed", reading.effectFilter.Allows(def))))
                    .ToArray();
            }
            return data;
        }

        internal static object Drug(DrugPolicyEntry entry)
        {
            return Dto.Obj(
                Dto.Field("drugDefName", entry.drug == null ? null : entry.drug.defName),
                Dto.Field("label", entry.drug == null ? null : entry.drug.LabelCap.ToString()),
                Dto.Field("forAddiction", entry.drug != null && entry.drug.IsAddictiveDrug ? (object)entry.allowedForAddiction : null),
                Dto.Field("forJoy", entry.drug != null && entry.drug.IsPleasureDrug ? (object)entry.allowedForJoy : null),
                Dto.Field("scheduled", entry.allowScheduled),
                Dto.Field("daysFrequency", entry.allowScheduled ? (object)Math.Round(entry.daysFrequency, 2) : null),
                Dto.Field("onlyIfMoodBelow", entry.allowScheduled ? (object)Math.Round(entry.onlyIfMoodBelow, 2) : null),
                Dto.Field("onlyIfJoyBelow", entry.allowScheduled ? (object)Math.Round(entry.onlyIfJoyBelow, 2) : null),
                Dto.Field("takeToInventory", entry.takeToInventory));
        }

        internal static Policy Find(string id, out PolicyKind kind)
        {
            foreach (PolicyKind each in Kinds())
            {
                Policy policy = each.All().FirstOrDefault(candidate => string.Equals(candidate.GetUniqueLoadID(), id, StringComparison.OrdinalIgnoreCase));
                if (policy != null)
                {
                    kind = each;
                    return policy;
                }
            }
            kind = null;
            return null;
        }

        internal static void RequireGame()
        {
            if (Current.ProgramState != ProgramState.Playing || Current.Game == null)
            {
                throw new CommandException(409, "No game is loaded.");
            }
        }

        // The windows' global filters: what each kind of policy can allow at all.
        internal static ThingFilter GlobalFilter(Type dialog, string property)
        {
            PropertyInfo info = dialog.GetProperty(property, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            return info == null ? null : (ThingFilter)info.GetValue(null);
        }

        internal static IEnumerable<PolicyKind> Kinds()
        {
            Game game = Current.Game;
            yield return new PolicyKind
            {
                Name = "apparel", Label = "apparel policy", Root = ThingCategoryDefOf.Apparel,
                All = () => game.outfitDatabase.AllOutfits.Cast<Policy>(),
                MakeNew = () => game.outfitDatabase.MakeNewOutfit(),
                TryDelete = policy => game.outfitDatabase.TryDelete((ApparelPolicy)policy),
                Default = () => game.outfitDatabase.DefaultOutfit(),
                SetDefault = policy => game.outfitDatabase.SetDefault((ApparelPolicy)policy),
                Filter = policy => ((ApparelPolicy)policy).filter,
                Limit = () => GlobalFilter(typeof(Dialog_ManageApparelPolicies), "ApparelGlobalFilter")
            };
            yield return new PolicyKind
            {
                Name = "food", Label = "food policy", Root = ThingCategoryDefOf.Root,
                All = () => game.foodRestrictionDatabase.AllFoodRestrictions.Cast<Policy>(),
                MakeNew = () => game.foodRestrictionDatabase.MakeNewFoodRestriction(),
                TryDelete = policy => game.foodRestrictionDatabase.TryDelete((FoodPolicy)policy),
                Default = () => game.foodRestrictionDatabase.DefaultFoodRestriction(),
                SetDefault = policy => game.foodRestrictionDatabase.SetDefault((FoodPolicy)policy),
                Filter = policy => ((FoodPolicy)policy).filter,
                Limit = () => Dialog_ManageFoodPolicies.FoodGlobalFilter
            };
            yield return new PolicyKind
            {
                Name = "drug", Label = "drug policy",
                All = () => game.drugPolicyDatabase.AllPolicies.Cast<Policy>(),
                MakeNew = () => game.drugPolicyDatabase.MakeNewDrugPolicy(),
                TryDelete = policy => game.drugPolicyDatabase.TryDelete((DrugPolicy)policy),
                Default = () => game.drugPolicyDatabase.DefaultDrugPolicy(),
                SetDefault = policy => game.drugPolicyDatabase.SetDefault((DrugPolicy)policy)
            };
            yield return new PolicyKind
            {
                Name = "reading", Label = "reading policy", Root = ThingCategoryDefOf.Root,
                All = () => game.readingPolicyDatabase.AllReadingPolicies.Cast<Policy>(),
                MakeNew = () => game.readingPolicyDatabase.MakeNewReadingPolicy(),
                TryDelete = policy => game.readingPolicyDatabase.TryDelete((ReadingPolicy)policy),
                Default = () => game.readingPolicyDatabase.DefaultReadingPolicy(),
                SetDefault = policy => game.readingPolicyDatabase.SetDefault((ReadingPolicy)policy),
                Filter = policy => ((ReadingPolicy)policy).defFilter,
                Limit = () => GlobalFilter(typeof(Dialog_ManageReadingPolicies), "PolicyGlobalFilter")
            };
        }

        internal sealed class PolicyKind
        {
            public string Name;
            public string Label;
            public ThingCategoryDef Root;
            public Func<IEnumerable<Policy>> All;
            public Func<Policy> MakeNew;
            public Func<Policy, AcceptanceReport> TryDelete;
            public Func<Policy> Default;
            public Action<Policy> SetDefault;
            public Func<Policy, ThingFilter> Filter;
            public Func<ThingFilter> Limit;
        }

        [DataContract]
        internal sealed class DrugEntryBody
        {
            [DataMember(Name = "drugDefName")]
            public string DrugDefName { get; set; }

            [DataMember(Name = "forAddiction")]
            public bool? ForAddiction { get; set; }

            [DataMember(Name = "forJoy")]
            public bool? ForJoy { get; set; }

            [DataMember(Name = "scheduled")]
            public bool? Scheduled { get; set; }

            [DataMember(Name = "daysFrequency")]
            public float? DaysFrequency { get; set; }

            [DataMember(Name = "onlyIfMoodBelow")]
            public float? OnlyIfMoodBelow { get; set; }

            [DataMember(Name = "onlyIfJoyBelow")]
            public float? OnlyIfJoyBelow { get; set; }

            [DataMember(Name = "takeToInventory")]
            public int? TakeToInventory { get; set; }

            public string Key()
            {
                return DrugDefName + "," + ForAddiction + "," + ForJoy + "," + Scheduled + "," + DaysFrequency + "," + OnlyIfMoodBelow + "," + OnlyIfJoyBelow + "," + TakeToInventory;
            }
        }

        [DataContract]
        internal sealed class MedicalBody
        {
            [DataMember(Name = "colonist")] public string Colonist { get; set; }
            [DataMember(Name = "prisoner")] public string Prisoner { get; set; }
            [DataMember(Name = "slave")] public string Slave { get; set; }
            [DataMember(Name = "ghoul")] public string Ghoul { get; set; }
            [DataMember(Name = "tamedAnimal")] public string TamedAnimal { get; set; }
            [DataMember(Name = "friendlyFaction")] public string FriendlyFaction { get; set; }
            [DataMember(Name = "neutralFaction")] public string NeutralFaction { get; set; }
            [DataMember(Name = "hostileFaction")] public string HostileFaction { get; set; }
            [DataMember(Name = "noFaction")] public string NoFaction { get; set; }
            [DataMember(Name = "wildlife")] public string Wildlife { get; set; }
            [DataMember(Name = "entities")] public string Entities { get; set; }

            public Dictionary<string, string> Given()
            {
                Dictionary<string, string> given = new Dictionary<string, string>();
                Action<string, string> add = (name, value) =>
                {
                    if (value != null)
                    {
                        given[name] = value;
                    }
                };
                add("colonist", Colonist);
                add("prisoner", Prisoner);
                add("slave", Slave);
                add("ghoul", Ghoul);
                add("tamedAnimal", TamedAnimal);
                add("friendlyFaction", FriendlyFaction);
                add("neutralFaction", NeutralFaction);
                add("hostileFaction", HostileFaction);
                add("noFaction", NoFaction);
                add("wildlife", Wildlife);
                add("entities", Entities);
                return given;
            }
        }

        [DataContract]
        internal sealed class PolicyBody
        {
            [DataMember(Name = "kind")]
            public string Kind { get; set; }

            [DataMember(Name = "mode")]
            public string Mode { get; set; }

            [DataMember(Name = "policyId")]
            public string PolicyId { get; set; }

            [DataMember(Name = "label")]
            public string Label { get; set; }

            [DataMember(Name = "allowAll")]
            public bool? AllowAll { get; set; }

            [DataMember(Name = "disallowAll")]
            public bool? DisallowAll { get; set; }

            [DataMember(Name = "allow")]
            public string[] Allow { get; set; }

            [DataMember(Name = "disallow")]
            public string[] Disallow { get; set; }

            [DataMember(Name = "drugs")]
            public DrugEntryBody[] Drugs { get; set; }

            [DataMember(Name = "medical")]
            public MedicalBody MedicalGroups { get; set; }

            // The groups given, by name.
            public Dictionary<string, string> Medical
            {
                get { return MedicalGroups == null ? null : MedicalGroups.Given(); }
            }

            [DataMember(Name = "requestId")]
            public string RequestId { get; set; }
        }
    }
}
