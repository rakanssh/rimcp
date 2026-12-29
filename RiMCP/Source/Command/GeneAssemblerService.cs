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
    // A gene assembler's Recombine window (Biotech), without the window: Dialog_CreateXenogerm is
    // made for the assembler but never opened, its genepacks chosen and its name set as the window's
    // rows and text field do, and its own checks and Accept run. Accept starts the assembly, or asks
    // first when one is already under way.
    internal static class GeneAssemblerService
    {
        private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static readonly FieldInfo Selected = typeof(Dialog_CreateXenogerm).GetField("selectedGenepacks", Instance);
        private static readonly FieldInfo Library = typeof(Dialog_CreateXenogerm).GetField("libraryGenepacks", Instance);
        private static readonly FieldInfo Unpowered = typeof(Dialog_CreateXenogerm).GetField("unpoweredGenepacks", Instance);
        private static readonly FieldInfo Name = typeof(GeneCreationDialogBase).GetField("xenotypeName", Instance);
        private static readonly FieldInfo Icon = typeof(GeneCreationDialogBase).GetField("iconDef", Instance);
        private static readonly FieldInfo Complexity = typeof(GeneCreationDialogBase).GetField("gcx", Instance);
        private static readonly FieldInfo Metabolism = typeof(GeneCreationDialogBase).GetField("met", Instance);
        private static readonly FieldInfo Archites = typeof(GeneCreationDialogBase).GetField("arc", Instance);
        private static readonly FieldInfo MaxComplexity = typeof(GeneCreationDialogBase).GetField("maxGCX", Instance);
        private static readonly MethodInfo GenesChanged = typeof(GeneCreationDialogBase).GetMethod("OnGenesChanged", Instance);
        private static readonly MethodInfo WithinLimits = typeof(GeneCreationDialogBase).GetMethod("WithinAcceptableBiostatLimits", Instance);
        private static readonly MethodInfo CanAccept = typeof(Dialog_CreateXenogerm).GetMethod("CanAccept", Instance);
        private static readonly MethodInfo Accept = typeof(Dialog_CreateXenogerm).GetMethod("Accept", Instance);
        private static readonly MethodInfo EnoughArchites = typeof(Dialog_CreateXenogerm).GetMethod("ColonyHasEnoughArchites", Instance);

        public static BridgeResponse CreateXenogerm(BridgeRequest request, RouteMatch route)
        {
            XenogermBody body = CommandUtil.ReadBody<XenogermBody>(request);
            string requestId = CommandUtil.ValidateRequestId(body.RequestId);
            if (!ModsConfig.BiotechActive)
            {
                throw new CommandException(409, "Gene assemblers need the Biotech DLC.");
            }
            RequireMembers();
            CommandContext context = CommandUtil.ContextFor(body.MapId);
            CommandUtil.RequireMap(context);
            bool preview = body.Preview == true || body.Genepacks == null || body.Genepacks.Length == 0;
            RequestKey key = RequestKey.For("create_xenogerm", requestId, context.Map, route["buildingId"], body.Genepacks == null ? null : string.Join(",", body.Genepacks), body.Name, body.Icon, preview, body.Confirm == true);
            return CommandReceipts.Once(context, key, () => Run(context, route["buildingId"], body, preview));
        }

        private static void RequireMembers()
        {
            if (new object[] { Selected, Library, Unpowered, Name, Icon, Complexity, Metabolism, Archites, MaxComplexity, GenesChanged, WithinLimits, CanAccept, Accept, EnoughArchites }.Any(member => member == null))
            {
                throw new CommandException(500, "This RimWorld version's xenogerm window is not the one RimMCP knows; create xenogerms in game.");
            }
        }

        private static CommandResult Run(CommandContext context, string buildingId, XenogermBody body, bool preview)
        {
            Building_GeneAssembler assembler = BuildingReadService.FindBuilding(context.Map, buildingId) as Building_GeneAssembler;
            if (assembler == null)
            {
                throw new CommandException(404, "No gene assembler '" + buildingId + "'; list_buildings lists them.");
            }
            string asked = "Create a xenogerm at " + assembler.LabelShort;
            if (!preview)
            {
                AgentLog.About(asked, assembler);
            }
            string unusable = Unusable(assembler);
            Dialog_CreateXenogerm dialog = new Dialog_CreateXenogerm(assembler);
            Icon.SetValue(dialog, ResolveIcon(body.Icon));
            List<Genepack> library = (List<Genepack>)Library.GetValue(dialog);
            List<Genepack> unpowered = (List<Genepack>)Unpowered.GetValue(dialog);
            List<Genepack> chosen = (List<Genepack>)Selected.GetValue(dialog);
            List<string> refused = new List<string>();
            foreach (string id in (body.Genepacks ?? new string[0]).Where(each => !string.IsNullOrWhiteSpace(each)).Select(each => each.Trim()).Distinct())
            {
                Genepack pack = library.FirstOrDefault(each => Matches(each, id));
                if (pack == null)
                {
                    refused.Add(unpowered.Any(each => Matches(each, id))
                        ? id + ": its gene bank is unpowered, so the window greys it out."
                        : id + ": not in a gene bank connected to this assembler.");
                    continue;
                }
                chosen.Add(pack);
            }
            Name.SetValue(dialog, body.Name ?? "");
            GenesChanged.Invoke(dialog, null);
            string reason = refused.Count > 0 ? string.Join(" ", refused.ToArray()) : unusable ?? Refusal(dialog, assembler, chosen);
            Dictionary<string, object> data = Describe(dialog, assembler, library, unpowered, chosen);
            if (preview)
            {
                data["outcome"] = reason == null && chosen.Count > 0 && !string.IsNullOrWhiteSpace(body.Name) ? "wouldCreate" : "preview";
                data["reason"] = chosen.Count == 0 ? unusable : reason;
                return new CommandResult(false, data);
            }
            if (reason == null && !(bool)CanAccept.Invoke(dialog, null))
            {
                reason = "The xenogerm window refuses this.";
            }
            if (reason != null)
            {
                AgentLog.Refused(asked, reason, assembler);
                data["outcome"] = "rejected";
                data["reason"] = reason;
                return new CommandResult(false, data);
            }
            string name = ((string)Name.GetValue(dialog)).Trim();
            List<Window> before = FollowUps.Snapshot();
            Accept.Invoke(dialog, null);
            List<Window> opened = FollowUps.OpenedSince(before);
            Dialog_MessageBox box = opened.OfType<Dialog_MessageBox>().FirstOrDefault();
            if (box != null)
            {
                if (body.Confirm != true)
                {
                    data["outcome"] = "awaitingInput";
                    data["reason"] = "Another xenogerm is being assembled; the game asks before replacing it. Answer with answer_dialog, or give confirm=true.";
                    FollowUps.Report(data, "create_xenogerm", asked, opened, selected: assembler);
                    AgentLog.WhenDone("Started assembling " + name);
                    return new CommandResult(false, data);
                }
                Action start = box.buttonAAction;
                box.Close(true);
                if (start != null)
                {
                    start();
                }
            }
            bool started = assembler.Working && assembler.xenotypeName == name;
            if (started)
            {
                AgentLog.Done("Started assembling " + name + " at " + assembler.LabelShort, assembler);
            }
            else
            {
                AgentLog.Refused(asked, "The assembler did not start.", assembler);
            }
            data["outcome"] = started ? "applied" : "rejected";
            data["reason"] = started ? null : "The assembler did not start.";
            data["working"] = assembler.Working;
            return new CommandResult(started, data);
        }

        // The Recombine button's own refusals.
        private static string Unusable(Building_GeneAssembler assembler)
        {
            List<ResearchProjectDef> unfinished = (assembler.def.researchPrerequisites ?? new List<ResearchProjectDef>()).Where(project => !project.IsFinished).ToList();
            if (unfinished.Count > 0)
            {
                return "MissingRequiredResearch".Translate() + ": " + string.Join(", ", unfinished.Select(project => project.LabelCap.ToString()).ToArray());
            }
            if (!assembler.PowerOn)
            {
                return "CannotUseNoPower".Translate().ToString();
            }
            return null;
        }

        // The window's checks (GeneCreationDialogBase.CanAccept and Dialog_CreateXenogerm.CanAccept)
        // with their reasons, which in game only flash as messages.
        private static string Refusal(Dialog_CreateXenogerm dialog, Building_GeneAssembler assembler, List<Genepack> chosen)
        {
            if (chosen.Count == 0)
            {
                return "MessageNoSelectedGenepacks".Translate().ToString();
            }
            string name = (string)Name.GetValue(dialog);
            if (string.IsNullOrWhiteSpace(name))
            {
                return "XenotypeNameCannotBeEmpty".Translate() + " (name)";
            }
            FieldInfo maxLength = typeof(GeneCreationDialogBase).GetField("MaxNameLength", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            int longest = maxLength == null ? 40 : Convert.ToInt32(maxLength.IsLiteral ? maxLength.GetRawConstantValue() : maxLength.GetValue(null));
            if (name.Trim().Length > longest)
            {
                return "The name can be at most " + longest + " characters.";
            }
            if (!(bool)WithinLimits.Invoke(dialog, new object[] { false }))
            {
                return "The resulting metabolism is outside " + GeneTuning.BiostatRange.TrueMin + " to " + GeneTuning.BiostatRange.TrueMax + ".";
            }
            List<GeneDef> genes = chosen.SelectMany(pack => pack.GeneSet.GenesListForReading).ToList();
            GeneDef missing = genes.FirstOrDefault(gene => gene.prerequisite != null && !genes.Contains(gene.prerequisite));
            if (missing != null)
            {
                return "MessageGeneMissingPrerequisite".Translate(missing.label).CapitalizeFirst() + ": " + missing.prerequisite.LabelCap;
            }
            int arc = (int)Archites.GetValue(dialog);
            if (arc > 0 && !ResearchProjectDefOf.Archogenetics.IsFinished)
            {
                return "AssemblingRequiresResearch".Translate(ResearchProjectDefOf.Archogenetics).ToString();
            }
            int gcx = (int)Complexity.GetValue(dialog), max = (int)MaxComplexity.GetValue(dialog);
            if (gcx > max)
            {
                return "ComplexityTooHighToCreateXenogerm".Translate(gcx.Named("AMOUNT"), max.Named("MAX")).ToString();
            }
            if (!(bool)EnoughArchites.Invoke(dialog, null))
            {
                return "NotEnoughArchites".Translate().ToString();
            }
            return null;
        }

        private static XenotypeIconDef ResolveIcon(string icon)
        {
            if (string.IsNullOrWhiteSpace(icon))
            {
                return XenotypeIconDefOf.Basic;
            }
            XenotypeIconDef def = DefDatabase<XenotypeIconDef>.GetNamedSilentFail(icon.Trim());
            if (def == null)
            {
                throw new CommandException(400, "Unknown icon '" + icon + "'. Icons: " + string.Join(", ", DefDatabase<XenotypeIconDef>.AllDefsListForReading.Select(each => each.defName).ToArray()) + ".");
            }
            return def;
        }

        private static bool Matches(Genepack pack, string id)
        {
            return string.Equals(pack.ThingID, id, StringComparison.OrdinalIgnoreCase) || string.Equals(pack.GetUniqueLoadID(), id, StringComparison.OrdinalIgnoreCase);
        }

        private static Dictionary<string, object> Describe(Dialog_CreateXenogerm dialog, Building_GeneAssembler assembler, List<Genepack> library, List<Genepack> unpowered, List<Genepack> chosen)
        {
            Func<Genepack, bool, object> pack = (each, powered) => Dto.Obj(
                Dto.Field("id", each.ThingID),
                Dto.Field("label", each.LabelNoCount),
                Dto.Field("genes", each.GeneSet == null ? null : each.GeneSet.GenesListForReading.Select(gene => (object)gene.defName).ToArray()),
                Dto.Field("complexity", each.GeneSet == null ? 0 : each.GeneSet.ComplexityTotal),
                Dto.Field("metabolism", each.GeneSet == null ? 0 : each.GeneSet.MetabolismTotal),
                Dto.Field("archites", each.GeneSet == null || each.GeneSet.ArchitesTotal == 0 ? null : (object)each.GeneSet.ArchitesTotal),
                Dto.Field("unpowered", powered ? null : (object)true),
                Dto.Field("chosen", chosen.Contains(each) ? (object)true : null));
            return Dto.Obj(
                Dto.Field("assembler", Dto.Obj(
                    Dto.Field("id", ReadUtil.ThingId(assembler)),
                    Dto.Field("working", assembler.Working),
                    Dto.Field("assembling", assembler.Working ? assembler.xenotypeName : null),
                    Dto.Field("progress", assembler.Working ? (object)Math.Round(assembler.ProgressPercent, 2) : null),
                    Dto.Field("architeCapsulesAvailable", assembler.ArchitesCount))),
                Dto.Field("complexity", (int)Complexity.GetValue(dialog)),
                Dto.Field("maxComplexity", (int)MaxComplexity.GetValue(dialog)),
                Dto.Field("metabolism", (int)Metabolism.GetValue(dialog)),
                Dto.Field("archites", (int)Archites.GetValue(dialog)),
                Dto.Field("genepacks", library.Select(each => pack(each, true)).Concat(unpowered.Select(each => pack(each, false))).ToArray()));
        }

        [DataContract]
        internal sealed class XenogermBody
        {
            [DataMember(Name = "mapId")] public string MapId { get; set; }
            [DataMember(Name = "genepacks")] public string[] Genepacks { get; set; }
            [DataMember(Name = "name")] public string Name { get; set; }
            [DataMember(Name = "icon")] public string Icon { get; set; }
            [DataMember(Name = "preview")] public bool? Preview { get; set; }
            [DataMember(Name = "confirm")] public bool? Confirm { get; set; }
            [DataMember(Name = "requestId")] public string RequestId { get; set; }
        }
    }
}
