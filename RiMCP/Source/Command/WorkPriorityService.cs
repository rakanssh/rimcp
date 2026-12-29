using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using RimWorld;
using RiMCP.Bridge;
using RiMCP.Read;
using Verse;

namespace RiMCP.Command
{
    // Several pawns' work priorities in one call, as the Work tab sets them: every change is checked
    // first, and if any is refused, none is applied.
    internal static class WorkPriorityService
    {
        public const int MaxChanges = 200;

        public static BridgeResponse SetWorkPriorities(BridgeRequest request, RouteMatch route)
        {
            Body body = CommandUtil.ReadBody<Body>(request);
            string requestId = CommandUtil.ValidateRequestId(body.RequestId);
            if (body.Changes == null || body.Changes.Length == 0)
            {
                throw new CommandException(400, "Give changes: each with pawnIds, workTypes and priority.");
            }
            CommandContext context = CommandUtil.ContextFor(body.MapId);
            CommandUtil.RequireMap(context);
            RequestKey key = RequestKey.For("set_work_priorities", requestId, context.Map,
                string.Join(";", body.Changes.Select(change => string.Join(",", change.PawnIds ?? new string[0]) + "|" + string.Join(",", change.WorkTypes ?? new string[0]) + "|" + change.Priority).ToArray()));
            return CommandReceipts.Once(context, key, () => Apply(context, body));
        }

        private static CommandResult Apply(CommandContext context, Body body)
        {
            // Later entries win for the same pawn and work type, as clicking again would.
            Dictionary<KeyValuePair<Pawn, WorkTypeDef>, int> wanted = new Dictionary<KeyValuePair<Pawn, WorkTypeDef>, int>();
            List<KeyValuePair<Pawn, WorkTypeDef>> order = new List<KeyValuePair<Pawn, WorkTypeDef>>();
            List<string> refused = new List<string>();
            for (int i = 0; i < body.Changes.Length; i++)
            {
                Change change = body.Changes[i];
                string at = "changes[" + i + "]: ";
                if (!change.Priority.HasValue || change.Priority.Value < 0 || change.Priority.Value > 4)
                {
                    refused.Add(at + "priority must be 0 (off) to 4.");
                    continue;
                }
                if (change.PawnIds == null || change.PawnIds.Length == 0 || change.WorkTypes == null || change.WorkTypes.Length == 0)
                {
                    refused.Add(at + "give pawnIds and workTypes.");
                    continue;
                }
                List<Pawn> pawns = new List<Pawn>();
                foreach (string pawnId in change.PawnIds.Distinct())
                {
                    try
                    {
                        Pawn pawn = CommandUtil.ResolvePlayerControlledPawn(context, pawnId);
                        if (pawn.workSettings == null || !pawn.workSettings.EverWork)
                        {
                            refused.Add(at + AgentLog.Name(pawn) + " does not do work.");
                            continue;
                        }
                        pawns.Add(pawn);
                    }
                    catch (CommandException ex)
                    {
                        refused.Add(at + pawnId + ": " + ex.Message);
                    }
                }
                List<WorkTypeDef> workTypes = new List<WorkTypeDef>();
                foreach (string defName in change.WorkTypes.Distinct())
                {
                    WorkTypeDef workType = DefDatabase<WorkTypeDef>.GetNamedSilentFail(defName);
                    if (workType == null)
                    {
                        refused.Add(at + "no work type " + defName + "; list_work lists them.");
                        continue;
                    }
                    workTypes.Add(workType);
                }
                foreach (Pawn pawn in pawns)
                {
                    foreach (WorkTypeDef workType in workTypes)
                    {
                        if (change.Priority.Value != 0 && pawn.WorkTypeIsDisabled(workType))
                        {
                            refused.Add(at + AgentLog.Name(pawn) + " cannot do " + ReadUtil.DefLabel(workType) + ".");
                            continue;
                        }
                        KeyValuePair<Pawn, WorkTypeDef> pair = new KeyValuePair<Pawn, WorkTypeDef>(pawn, workType);
                        if (!wanted.ContainsKey(pair))
                        {
                            order.Add(pair);
                        }
                        wanted[pair] = change.Priority.Value;
                    }
                }
            }
            if (order.Count > MaxChanges)
            {
                refused.Add("at most " + MaxChanges + " pawn and work type pairs a call; this asks for " + order.Count + ".");
            }
            AgentLog.About("Set work priorities (" + order.Count + ")");
            if (refused.Count > 0)
            {
                string reason = "Nothing changed: " + string.Join(" ", refused.Take(10).ToArray()) + (refused.Count > 10 ? " (and " + (refused.Count - 10) + " more)" : "");
                throw new CommandException(409, reason);
            }

            // Mirrors set_pawn_work_priority: a priority other than 0 or 3 on a humanlike needs
            // manual priorities, as the Work tab's checkbox switches them on.
            bool manualPrioritiesChanged = false;
            if (Find.PlaySettings != null && !Find.PlaySettings.useWorkPriorities && order.Any(pair => pair.Key.RaceProps.Humanlike && wanted[pair] != 0 && wanted[pair] != 3))
            {
                PawnCommandService.EnableManualPriorities();
                manualPrioritiesChanged = true;
            }
            List<object> results = new List<object>();
            int changed = 0;
            foreach (KeyValuePair<Pawn, WorkTypeDef> pair in order)
            {
                int previous = pair.Key.WorkTypeIsDisabled(pair.Value) ? 0 : pair.Key.workSettings.GetPriority(pair.Value);
                int priority = wanted[pair];
                if (previous != priority)
                {
                    pair.Key.workSettings.SetPriority(pair.Value, priority);
                    changed++;
                }
                results.Add(Dto.Obj(
                    Dto.Field("pawnId", ReadUtil.ThingId(pair.Key)),
                    Dto.Field("name", ReadUtil.PawnName(pair.Key)),
                    Dto.Field("workType", pair.Value.defName),
                    Dto.Field("previousPriority", previous),
                    Dto.Field("priority", pair.Key.workSettings.GetPriority(pair.Value))));
            }
            if (changed > 0 || manualPrioritiesChanged)
            {
                AgentLog.Done("Set " + AgentLog.Count(changed, "work priority") + (manualPrioritiesChanged ? " (the colony now uses manual priorities)" : ""));
            }
            else
            {
                AgentLog.NoChange("Work priorities were already so");
            }
            return new CommandResult(changed > 0 || manualPrioritiesChanged, Dto.Obj(
                Dto.Field("changed", changed),
                Dto.Field("manualPrioritiesChanged", manualPrioritiesChanged),
                Dto.Field("results", results.ToArray())));
        }

        [DataContract]
        private sealed class Body
        {
            [DataMember(Name = "mapId")] public string MapId { get; set; }
            [DataMember(Name = "requestId")] public string RequestId { get; set; }
            [DataMember(Name = "changes")] public Change[] Changes { get; set; }
        }

        [DataContract]
        private sealed class Change
        {
            [DataMember(Name = "pawnIds")] public string[] PawnIds { get; set; }
            [DataMember(Name = "workTypes")] public string[] WorkTypes { get; set; }
            [DataMember(Name = "priority")] public int? Priority { get; set; }
        }
    }
}
