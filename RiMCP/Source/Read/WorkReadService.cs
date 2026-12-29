using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RiMCP.Bridge;
using Verse;

namespace RiMCP.Read
{
    internal static class WorkReadService
    {
        public static BridgeResponse ListWork(BridgeRequest request, RouteMatch route)
        {
            ReadContext context = ReadContext.FromMap(request);

            var pawns = PawnReadService.PawnsForFilter(context.Map, "core")
                .OrderBy(role => role.Pawn.LabelShortCap);
            Page<PawnReadService.PawnRole> page = new Page<PawnReadService.PawnRole>(pawns, context.Request);

            return ReadEnvelope.Ok(context, Dto.Obj(
                Dto.Field("manualPriorities", Find.PlaySettings == null ? false : Find.PlaySettings.useWorkPriorities),
                Dto.Field("workTypes", Columns()
                    .Select(def => Dto.Obj(
                        Dto.Field("defName", def.defName),
                        Dto.Field("label", ReadUtil.DefLabel(def)),
                        Dto.Field("naturalPriority", def.naturalPriority)))
                    .ToArray()),
                Dto.Field("pawns", page.Items.Select(role => SerializeWorkPawn(role.Pawn, role.Role, context.Request)).ToArray())),
                page.Truncated,
                page.NextCursor);
        }

        private static object SerializeWorkPawn(Pawn pawn, string role, ReadRequest request)
        {
            return Dto.Obj(
                Dto.Field("id", ReadUtil.ThingId(pawn)),
                Dto.Field("name", ReadUtil.PawnName(pawn)),
                Dto.Field("role", role),
                Dto.Field("drafted", pawn.Drafted),
                Dto.Field("downed", pawn.Downed),
                Dto.Field("currentJob", PawnReadService.SerializeCurrentJob(pawn)),
                Dto.Field("priorities", request.Detail == ReadDetail.Summary ? Row(pawn) : null),
                Dto.Field("workOrder", WorkOrder(pawn)),
                Dto.Field("urgentFirst", UrgentFirst(pawn)),
                Dto.Field("work", request.Detail == ReadDetail.Summary ? null : PawnReadService.SerializePawnWork(pawn)),
                Dto.Field("schedule", request.Wants("schedule") ? PawnReadService.SerializeSchedule(pawn) : null));
        }

        // The Work tab's columns, left to right: WorkTypeDefsUtility.WorkTypeDefsInPriorityOrder,
        // highest naturalPriority first, which is also the order a pawn takes equal priorities in.
        public static IEnumerable<WorkTypeDef> Columns()
        {
            return WorkTypeDefsUtility.WorkTypeDefsInPriorityOrder;
        }

        // The work types a pawn looks for work in, in the order it does: Pawn_WorkSettings.
        // CacheWorkGiversInOrder sorts by priority number (1 first), then by naturalPriority, highest
        // first (the Work tab's left to right). Off and incapable work is left out.
        public static string[] WorkOrder(Pawn pawn)
        {
            if (pawn.workSettings == null || !pawn.workSettings.EverWork)
            {
                return null;
            }
            return Active(pawn)
                .OrderBy(def => pawn.workSettings.GetPriority(def))
                .ThenByDescending(def => def.naturalPriority)
                .Select(def => def.defName)
                .ToArray();
        }

        // Emergency work givers (WorkGiverDef.emergency, such as fighting fires or tending a patient
        // in danger) are looked at before all other work, but only in work types whose priority
        // number is at least as good as the pawn's best for any work type with ordinary (not
        // emergency) work givers (Pawn_WorkSettings.CacheWorkGiversInOrder); in the rest they wait
        // their turn like other work.
        public static object[] UrgentFirst(Pawn pawn)
        {
            if (pawn.workSettings == null || !pawn.workSettings.EverWork)
            {
                return null;
            }
            List<WorkTypeDef> withEmergency = Active(pawn).Where(def => def.workGiversByPriority.Any(giver => giver.emergency)).ToList();
            if (withEmergency.Count == 0)
            {
                return new object[0];
            }
            return Urgent(Active(pawn).ToList(), def => pawn.workSettings.GetPriority(def))
                .Select(def => (object)Dto.Obj(
                    Dto.Field("workType", def.defName),
                    Dto.Field("workGivers", def.workGiversByPriority.Where(giver => giver.emergency).Select(giver => giver.defName).ToArray())))
                .ToArray();
        }

        // The work types whose emergency givers come first, in the game's order (priority, then
        // natural priority): the best priority is taken over work types with an ordinary giver.
        internal static List<WorkTypeDef> Urgent(List<WorkTypeDef> active, Func<WorkTypeDef, int> priority)
        {
            List<WorkTypeDef> on = active.Where(def => priority(def) > 0).ToList();
            int best = on.Where(def => def.workGiversByPriority.Any(giver => !giver.emergency)).Select(priority).DefaultIfEmpty(999).Min();
            return on.Where(def => def.workGiversByPriority.Any(giver => giver.emergency) && priority(def) <= best)
                .OrderBy(priority).ThenByDescending(def => def.naturalPriority).ToList();
        }

        private static IEnumerable<WorkTypeDef> Active(Pawn pawn)
        {
            return DefDatabase<WorkTypeDef>.AllDefsListForReading.Where(def =>
            {
                try
                {
                    return !pawn.WorkTypeIsDisabled(def) && pawn.workSettings.GetPriority(def) > 0;
                }
                catch
                {
                    return false;
                }
            });
        }

        // One pawn's row of the Work tab, aligned with workTypes: 1 to 4, 0 off, null where the pawn
        // cannot do the work.
        private static object Row(Pawn pawn)
        {
            if (pawn.workSettings == null || !pawn.workSettings.EverWork)
            {
                return null;
            }
            return Columns().Select(def =>
            {
                try
                {
                    return pawn.WorkTypeIsDisabled(def) ? null : (object)pawn.workSettings.GetPriority(def);
                }
                catch
                {
                    return null;
                }
            }).ToArray();
        }
    }
}
