using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using RimWorld;
using RiMCP.Bridge;
using RiMCP.Read;
using Verse;

namespace RiMCP.Command
{
    // Plans (map.planManager), as the Plan add and remove tools make them: a cell planned in another
    // colour leaves that plan, cells join a touching plan of the same colour (plans they join are
    // merged), the rest start new plans, and plans split by removal keep their connected parts
    // (Plan.CheckContiguous). Done here rather than through Designator_Plan_Add, which selects the
    // plan it draws, changing the player's selection.
    internal static class PlanService
    {

        internal static object Describe(Map map, Plan plan, bool cells)
        {
            return Dto.Obj(
                Dto.Field("id", plan.GetUniqueLoadID()),
                Dto.Field("label", plan.RenamableLabel),
                Dto.Field("color", plan.Color == null ? null : plan.Color.defName),
                Dto.Field("hidden", plan.Hidden ? (object)true : null),
                Dto.Field("cellCount", plan.CellCount),
                Dto.Field("representativeCell", plan.CellCount == 0 ? null : ReadUtil.Cell(plan.Cells[0])),
                Dto.Field("cells", cells ? plan.Cells.Take(400).Select(ReadUtil.Cell).ToArray() : null));
        }

        public static BridgeResponse SetPlan(BridgeRequest request, RouteMatch route)
        {
            PlanBody body = CommandUtil.ReadBody<PlanBody>(request);
            string requestId = CommandUtil.ValidateRequestId(body.RequestId);
            Validate(body);
            CommandContext context = CommandUtil.ContextFor(body.MapId);
            CommandUtil.RequireCurrentMap(context);
            Map map = context.Map;
            int addOutside, removeOutside;
            List<IntVec3> addCells = CommandCells.FromRects(body.Add, map, "add", out addOutside);
            List<IntVec3> removeCells = CommandCells.FromRects(body.Remove, map, "remove", out removeOutside);
            ColorDef color = body.Add == null ? null : ResolveColor(body.Color);
            RequestKey key = RequestKey.For("set_plan", requestId, map, body.PlanId, body.Add, body.Remove, body.Color, body.Label, body.Hidden, body.Delete == true);
            return CommandReceipts.Once(context, key, () => Run(map, body, color, addCells, addOutside, removeCells, removeOutside));
        }

        internal static void Validate(PlanBody body)
        {
            bool cells = body.Add != null || body.Remove != null;
            if (!cells && body.PlanId == null)
            {
                throw new CommandException(400, "Give add (with color) or remove rectangles, or planId with label, hidden or delete.");
            }
            if (body.Add != null && string.IsNullOrWhiteSpace(body.Color))
            {
                throw new CommandException(400, "Planning cells needs color; list_plans lists the colours.");
            }
            if (body.Delete == true && (cells || body.Label != null || body.Hidden.HasValue))
            {
                throw new CommandException(400, "delete stands alone.");
            }
            if (body.PlanId != null && !cells && body.Delete != true && body.Label == null && !body.Hidden.HasValue)
            {
                throw new CommandException(400, "Give label, hidden, delete, or cells to change for the plan.");
            }
        }

        internal static ColorDef ResolveColor(string name)
        {
            List<ColorDef> colors = Designator_Plan_Add.Colors.ToList();
            ColorDef found = colors.FirstOrDefault(each => string.Equals(each.defName, (name ?? "").Trim(), StringComparison.OrdinalIgnoreCase));
            if (found == null)
            {
                throw new CommandException(400, "Unknown plan color; one of: " + string.Join(", ", colors.Select(each => each.defName).ToArray()) + ".");
            }
            return found;
        }

        internal static Plan Find(Map map, string id)
        {
            Plan plan = map.planManager.AllPlans.FirstOrDefault(each => each.GetUniqueLoadID() == id.Trim());
            if (plan == null)
            {
                throw new CommandException(404, "No plan '" + id + "' on this map; list_plans lists them.");
            }
            return plan;
        }

        internal static CommandResult Run(Map map, PlanBody body, ColorDef color, List<IntVec3> addCells, int addOutside, List<IntVec3> removeCells, int removeOutside)
        {
            Plan named = body.PlanId == null ? null : Find(map, body.PlanId);
            AgentLog.About(named != null ? "Change plan '" + named.RenamableLabel + "'" : "Change plans", AgentLog.Cells(map, addCells.Concat(removeCells)));
            Dictionary<string, object> data = new Dictionary<string, object>();
            if (body.Delete == true)
            {
                string label = named.RenamableLabel;
                named.Delete(false);
                AgentLog.Done("Deleted plan '" + label + "'");
                data["deleted"] = body.PlanId;
                return new CommandResult(true, data);
            }
            HashSet<Plan> touched = new HashSet<Plan>();
            CellOutcomes added = new CellOutcomes { Outside = addOutside };
            CellOutcomes removed = new CellOutcomes { Outside = removeOutside };
            if (body.Add != null)
            {
                Designator_Plan_Add tool = new Designator_Plan_Add();
                List<IntVec3> pending = new List<IntVec3>();
                foreach (IntVec3 cell in addCells)
                {
                    Plan existing = map.planManager.PlanAt(cell);
                    if (existing != null && existing.Color == color)
                    {
                        added.AlreadySatisfied++;
                        continue;
                    }
                    AcceptanceReport report = tool.CanDesignateCell(cell);
                    if (!report.Accepted)
                    {
                        added.Reject(cell, string.IsNullOrWhiteSpace(report.Reason) ? "Cannot plan here." : report.Reason.StripTags());
                        continue;
                    }
                    if (existing != null)
                    {
                        existing.RemoveCell(cell);
                        touched.Add(existing);
                    }
                    pending.Add(cell);
                }
                Grow(map, color, pending, added, named, touched);
            }
            if (body.Remove != null)
            {
                foreach (IntVec3 cell in removeCells)
                {
                    Plan existing = map.planManager.PlanAt(cell);
                    if (existing == null || named != null && existing != named)
                    {
                        removed.AlreadySatisfied++;
                        continue;
                    }
                    existing.RemoveCell(cell);
                    touched.Add(existing);
                    removed.Applied++;
                }
            }
            foreach (Plan plan in touched.Where(plan => plan.CellCount > 0 && map.planManager.AllPlans.Contains(plan)))
            {
                plan.CheckContiguous();
            }
            bool changed = added.Applied > 0 || removed.Applied > 0;
            if (named != null && map.planManager.AllPlans.Contains(named))
            {
                if (body.Label != null && !string.IsNullOrWhiteSpace(body.Label) && named.RenamableLabel != body.Label.Trim())
                {
                    named.RenamableLabel = body.Label.Trim();
                    changed = true;
                }
                if (body.Hidden.HasValue && named.Hidden != body.Hidden.Value)
                {
                    named.Hidden = body.Hidden.Value;
                    changed = true;
                }
                data["plan"] = Describe(map, named, false);
            }
            data["added"] = body.Add == null ? null : added.ToDto();
            data["removed"] = body.Remove == null ? null : removed.ToDto();
            data["plans"] = map.planManager.AllPlans.Select(plan => Describe(map, plan, false)).ToArray();
            if (changed)
            {
                AgentLog.Done("Planned " + added.Applied + " cells" + (color == null ? "" : " in " + color.LabelCap) + ", unplanned " + removed.Applied + (added.RejectedCount > 0 ? "; " + added.RejectedCount + " refused: " + added.Reasons : ""));
            }
            else
            {
                AgentLog.NoChange("Plans already so" + (added.RejectedCount > 0 ? "; " + added.RejectedCount + " refused: " + added.Reasons : ""));
            }
            return new CommandResult(changed, data);
        }

        // Each cell joins a touching plan of its colour (named first), merging the plans it touches;
        // cells touching none start a new plan.
        internal static void Grow(Map map, ColorDef color, List<IntVec3> pending, CellOutcomes added, Plan named, HashSet<Plan> touched)
        {
            while (pending.Count > 0)
            {
                bool grew = true;
                while (grew)
                {
                    grew = false;
                    for (int i = pending.Count - 1; i >= 0; i--)
                    {
                        IntVec3 cell = pending[i];
                        List<Plan> neighbours = GenAdj.CardinalDirections.Select(direction => cell + direction)
                            .Where(next => next.InBounds(map)).Select(next => map.planManager.PlanAt(next))
                            .Where(plan => plan != null && plan.Color == color).Distinct().ToList();
                        if (neighbours.Count == 0)
                        {
                            continue;
                        }
                        Plan into = neighbours.Contains(named) ? named : neighbours[0];
                        foreach (Plan other in neighbours.Where(plan => plan != into))
                        {
                            into.MergeIn(other);
                        }
                        into.AddCell(cell);
                        touched.Add(into);
                        pending.RemoveAt(i);
                        added.Applied++;
                        grew = true;
                    }
                }
                if (pending.Count > 0)
                {
                    Plan fresh = new Plan(color, map.planManager);
                    fresh.AddCell(pending[pending.Count - 1]);
                    pending.RemoveAt(pending.Count - 1);
                    added.Applied++;
                    touched.Add(fresh);
                }
            }
        }

        [DataContract]
        internal sealed class PlanBody
        {
            [DataMember(Name = "mapId")] public string MapId { get; set; }
            [DataMember(Name = "planId")] public string PlanId { get; set; }
            [DataMember(Name = "add")] public CellRectBody[] Add { get; set; }
            [DataMember(Name = "remove")] public CellRectBody[] Remove { get; set; }
            [DataMember(Name = "color")] public string Color { get; set; }
            [DataMember(Name = "label")] public string Label { get; set; }
            [DataMember(Name = "hidden")] public bool? Hidden { get; set; }
            [DataMember(Name = "delete")] public bool? Delete { get; set; }
            [DataMember(Name = "requestId")] public string RequestId { get; set; }
        }
    }
}
