using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using RimWorld;
using RiMCP.Bridge;
using RiMCP.Read;
using Verse;
using Verse.AI;

namespace RiMCP.Command
{
    // Drops a pawn's weapon, a worn apparel item, or an inventory stack as the drop button on the
    // Gear tab (ITab_Pawn_Gear) does, with the checks that decide whether the tab shows the button
    // and whether it is greyed out. As the tab does, a weapon or apparel is dropped by a job the
    // pawn carries out (DropEquipment, RemoveApparel), and both land forbidden; an inventory stack
    // is dropped at once next to the pawn. Unlike the tab, part of an inventory stack can be dropped.
    internal static class DropGearCommandService
    {
        public const string Equipment = "equipment";
        public const string Apparel = "apparel";
        public const string Inventory = "inventory";

        public static BridgeResponse DropGear(BridgeRequest request, RouteMatch route)
        {
            DropGearBody body = CommandUtil.ReadBody<DropGearBody>(request);
            string thingId = body.ThingId == null ? null : body.ThingId.Trim();
            if (string.IsNullOrEmpty(thingId))
            {
                throw new CommandException(400, "Missing required field 'thingId'.");
            }
            if (body.Count.HasValue && body.Count.Value < 1)
            {
                throw new CommandException(400, "Field 'count' must be at least 1.");
            }
            string requestId = CommandUtil.ValidateRequestId(body.RequestId);

            CommandContext context = CommandUtil.ContextFor(body.MapId);
            CommandUtil.RequireMap(context);
            RequestKey key = RequestKey.For("drop_gear", requestId, context.Map, route["pawnId"], thingId, body.Count);
            return CommandReceipts.Once(context, key, () => Drop(context, route["pawnId"], thingId, body.Count));
        }

        private static CommandResult Drop(CommandContext context, string pawnId, string thingId, int? count)
        {
            Map map = context.Map;
            Pawn pawn = CommandUtil.ResolveSpawnedPawn(context, pawnId);
            if (pawn.Faction != Faction.OfPlayer && !pawn.IsPrisonerOfColony)
            {
                throw new CommandException(409, "Only the colony's own pawns and prisoners can be made to drop gear.");
            }
            AgentLog.About("Have " + AgentLog.Name(pawn) + " drop gear", pawn);

            string slot;
            Thing item = HeldBy(pawn, thingId, out slot);
            Dictionary<string, object> data;
            if (item == null)
            {
                // Retrying after the drop finds the item on the ground; it is reported where it lies.
                Thing lying = map.listerThings.AllThings.FirstOrDefault(thing => thing.Spawned && !thing.Position.Fogged(map) && Matches(thing, thingId));
                if (lying == null)
                {
                    throw new CommandException(404, "No such item is worn, equipped or carried by " + pawn.LabelShortCap + ". get_pawn with include=[\"gear\"] lists its gear ids.");
                }
                AgentLog.NoChange(AgentLog.Name(pawn) + " was not holding " + AgentLog.Name(lying) + "; it lies on the ground", pawn, lying);
                data = Result(pawn, lying, null, "alreadySatisfied", null);
                data["dropped"] = Dropped(lying, lying.stackCount);
                return new CommandResult(false, data);
            }

            int dropCount = item.stackCount;
            if (count.HasValue)
            {
                if (slot != Inventory && count.Value != item.stackCount)
                {
                    throw new CommandException(400, "count is only for inventory items; a weapon or apparel is dropped whole.");
                }
                if (count.Value > item.stackCount)
                {
                    throw new CommandException(400, pawn.LabelShortCap + " carries only " + item.stackCount + " of " + item.LabelNoCount + ".");
                }
                dropCount = count.Value;
            }

            string what = slot == Inventory && item.def.stackLimit > 1 ? item.def.label + " x" + dropCount : AgentLog.Name(item);
            string asked = "Have " + AgentLog.Name(pawn) + " drop " + what;
            AgentLog.About(asked, pawn, item);

            if (slot != Inventory && HasDropJob(pawn, item))
            {
                AgentLog.NoChange(AgentLog.Name(pawn) + " was already set to drop " + what, pawn, item);
                data = Result(pawn, item, slot, "alreadySatisfied", null);
                data["dropsNear"] = ReadUtil.Cell(pawn.Position);
                return new CommandResult(false, data);
            }

            string reason = Refusal(Facts(pawn, item, slot));
            if (reason == null && slot == Apparel && !pawn.health.capacities.CapableOf(PawnCapacityDefOf.Manipulation))
            {
                // RemoveApparel fails at once without manipulation, so the tab's order would do nothing.
                reason = pawn.LabelShortCap + " cannot take off apparel without the ability to manipulate.";
            }
            if (reason != null)
            {
                AgentLog.Refused(asked, reason, pawn, item);
                return new CommandResult(false, Result(pawn, item, slot, "rejected", reason));
            }

            Thing dropped = null;
            Action drop = () => dropped = Perform(pawn, item, slot, dropCount);
            // A mechanitor taking off apparel that gives bandwidth would lose mechs, so the tab asks
            // the player first; the question is answered with answer_dialog, as after order_pawn.
            List<Window> before = FollowUps.Snapshot();
            if (ModsConfig.BiotechActive && MechanitorUtility.TryConfirmBandwidthLossFromDroppingThing(pawn, item, drop))
            {
                List<Window> opened = FollowUps.OpenedSince(before);
                data = Result(pawn, item, slot, "awaitingInput", "Taking off " + item.LabelShort + " would lose control of mechs, so the game asks the player first.");
                FollowUps.Report(data, "drop_gear", asked, opened, selected: pawn);
                if (data.ContainsKey("dialogs"))
                {
                    AgentLog.WhenDone("Ordered " + AgentLog.Name(pawn) + " to drop " + what);
                }
                else
                {
                    AgentLog.Refused(asked, (string)data["reason"], pawn, item);
                }
                return new CommandResult(false, data);
            }
            drop();

            if (slot == Inventory)
            {
                if (dropped == null)
                {
                    reason = "The game found no place to drop it near " + pawn.LabelShortCap + ".";
                    AgentLog.Refused(asked, reason, pawn, item);
                    return new CommandResult(false, Result(pawn, item, slot, "rejected", reason));
                }
                AgentLog.Done(AgentLog.Name(pawn) + " dropped " + what, pawn, dropped);
                data = Result(pawn, item, slot, "applied", null);
                data["dropped"] = Dropped(dropped, dropCount);
                return new CommandResult(true, data);
            }
            if (!HasDropJob(pawn, item))
            {
                reason = "The pawn did not take the job.";
                AgentLog.Refused(asked, reason, pawn, item);
                return new CommandResult(false, Result(pawn, item, slot, "rejected", reason));
            }
            AgentLog.Done("Ordered " + AgentLog.Name(pawn) + " to drop " + what, pawn, item);
            data = Result(pawn, item, slot, "jobIssued", null);
            data["dropsNear"] = ReadUtil.Cell(pawn.Position);
            return new CommandResult(true, data);
        }

        // ITab_Pawn_Gear.InterfaceDrop: apparel and the weapon by an ordered job, inventory at once
        // next to the pawn. Returns what lies on the ground for an inventory drop: the dropped stack,
        // or the stack it merged into.
        private static Thing Perform(Pawn pawn, Thing item, string slot, int count)
        {
            if (slot == Apparel)
            {
                pawn.jobs.TryTakeOrderedJob(JobMaker.MakeJob(JobDefOf.RemoveApparel, item), JobTag.Misc);
                return null;
            }
            if (slot == Equipment)
            {
                pawn.jobs.TryTakeOrderedJob(JobMaker.MakeJob(JobDefOf.DropEquipment, item), JobTag.Misc);
                return null;
            }
            Thing dropped;
            if (!pawn.inventory.innerContainer.TryDrop(item, pawn.Position, pawn.Map, ThingPlaceMode.Near, count, out dropped))
            {
                return null;
            }
            return dropped;
        }

        private static Thing HeldBy(Pawn pawn, string thingId, out string slot)
        {
            slot = Equipment;
            Thing found = pawn.equipment == null ? null : pawn.equipment.AllEquipmentListForReading.FirstOrDefault(thing => Matches(thing, thingId));
            if (found == null && pawn.apparel != null)
            {
                slot = Apparel;
                found = pawn.apparel.WornApparel.FirstOrDefault(thing => Matches(thing, thingId));
            }
            if (found == null && pawn.inventory != null)
            {
                slot = Inventory;
                found = pawn.inventory.innerContainer.FirstOrDefault(thing => Matches(thing, thingId));
            }
            return found;
        }

        private static bool Matches(Thing thing, string id)
        {
            return Lookup.Is(thing, id);
        }

        private static bool HasDropJob(Pawn pawn, Thing item)
        {
            Func<Job, bool> matches = job => job != null && (job.def == JobDefOf.DropEquipment || job.def == JobDefOf.RemoveApparel) && job.targetA.Thing == item;
            return matches(pawn.CurJob) || (pawn.jobs != null && pawn.jobs.jobQueue != null && pawn.jobs.jobQueue.Any(queued => matches(queued.job)));
        }

        // What the Gear tab checks, read from the game, for Refusal.
        internal static GearDropFacts Facts(Pawn pawn, Thing item, string slot)
        {
            Apparel apparel = item as Apparel;
            bool inventory = slot == Inventory;
            return new GearDropFacts
            {
                Pawn = pawn.LabelShortCap,
                Item = item.LabelShort,
                Inventory = inventory,
                Downed = pawn.Downed,
                MentalState = pawn.InMentalState ? (pawn.MentalStateDef == null ? "a mental state" : pawn.MentalStateDef.label) : null,
                Carried = pawn.CarriedBy != null,
                OfPlayer = pawn.Faction == Faction.OfPlayer,
                PrisonerOfColony = pawn.IsPrisonerOfColony,
                FreeColonistSpawned = pawn.Spawned && pawn.Map.mapPawns.AnyFreeColonistSpawned,
                PrisonBreakingOrLeaving = pawn.IsPrisonerOfColony && (PrisonBreakUtility.IsPrisonBreaking(pawn) || (pawn.CurJob != null && pawn.CurJob.exitMapOnArrival)),
                ColonistPlayerControlled = pawn.IsColonistPlayerControlled,
                AwayFromHome = pawn.Spawned && !pawn.Map.IsPlayerHome,
                LodgerBlocked = QuestUtility.IsQuestLodger(pawn) && (inventory || !EquipmentUtility.QuestLodgerCanUnequip(item, pawn)),
                DestroyGearOnDrop = !inventory && pawn.kindDef != null && pawn.kindDef.destroyGearOnDrop,
                Locked = apparel != null && pawn.apparel != null && pawn.apparel.IsLocked(apparel),
                DestroyedOnDrop = inventory && item.def.destroyOnDrop
            };
        }

        // Why the Gear tab offers no drop button for this item, or greys it out; null when it can be
        // dropped. ITab_Pawn_Gear.CanControl decides whether the pawn's gear can be touched at all,
        // CanControlColonist whether its weapon and apparel can (a prisoner's only away from home),
        // and DrawThingRow greys out locked apparel, a quest lodger's gear and gear destroyed on drop.
        internal static string Refusal(GearDropFacts facts)
        {
            if (facts.Downed)
            {
                return facts.Pawn + " is downed, and a downed pawn cannot drop anything; the Gear tab offers no drop. Another colonist may be able to strip " + facts.Pawn + " instead: see list_pawn_actions with " + facts.Pawn + " as the target.";
            }
            if (facts.MentalState != null)
            {
                return facts.Pawn + " is in a mental state (" + facts.MentalState + ") and cannot be controlled until it ends.";
            }
            if (facts.Carried)
            {
                return facts.Pawn + " is being carried and cannot drop anything.";
            }
            if (!facts.OfPlayer && !facts.PrisonerOfColony)
            {
                return facts.Pawn + " is not the colony's, so its gear cannot be dropped.";
            }
            if (facts.PrisonerOfColony && !facts.FreeColonistSpawned)
            {
                return "A prisoner's gear can only be dropped while a free colonist is on the map.";
            }
            if (facts.PrisonBreakingOrLeaving)
            {
                return facts.Pawn + " is breaking out or leaving, so its gear cannot be dropped.";
            }
            if (!facts.Inventory && !facts.ColonistPlayerControlled && !facts.AwayFromHome)
            {
                return "Only " + facts.Pawn + "'s inventory can be dropped here: the Gear tab drops the weapon and apparel only of colonists the player controls, or away from the colony's home map.";
            }
            if (facts.Locked)
            {
                return facts.Item + " is locked on " + facts.Pawn + ", so it cannot be dropped; the player can unlock it on the Gear tab.";
            }
            if (facts.LodgerBlocked)
            {
                return facts.Pawn + " is a quest lodger, and the quest does not allow dropping " + facts.Item + ".";
            }
            if (facts.DestroyGearOnDrop)
            {
                return facts.Pawn + "'s gear is destroyed when dropped, so the Gear tab does not drop it.";
            }
            if (facts.DestroyedOnDrop)
            {
                return facts.Item + " is destroyed when dropped, so the Gear tab does not drop it.";
            }
            return null;
        }

        private static Dictionary<string, object> Result(Pawn pawn, Thing item, string slot, string outcome, string reason)
        {
            return Dto.Obj(
                Dto.Field("pawn", CommandUtil.PawnSummary(pawn)),
                Dto.Field("item", SummaryDto.ThingWithPosition(item)),
                Dto.Field("slot", slot),
                Dto.Field("outcome", outcome),
                Dto.Field("reason", reason),
                Dto.Field("currentJob", PawnReadService.SerializeCurrentJob(pawn)),
                Dto.Field("queuedJobs", PawnReadService.SerializeQueuedJobs(pawn)));
        }

        private static Dictionary<string, object> Dropped(Thing thing, int count)
        {
            Dictionary<string, object> dto = SummaryDto.ThingWithPosition(thing);
            dto["count"] = count;
            dto["forbidden"] = thing.IsForbidden(Faction.OfPlayer);
            return dto;
        }

        [DataContract]
        private sealed class DropGearBody
        {
            [DataMember(Name = "mapId")]
            public string MapId { get; set; }

            [DataMember(Name = "thingId")]
            public string ThingId { get; set; }

            [DataMember(Name = "count")]
            public int? Count { get; set; }

            [DataMember(Name = "requestId")]
            public string RequestId { get; set; }
        }
    }

    internal sealed class GearDropFacts
    {
        public string Pawn;
        public string Item;
        public bool Inventory;
        public bool Downed;
        public string MentalState;
        public bool Carried;
        public bool OfPlayer;
        public bool PrisonerOfColony;
        public bool FreeColonistSpawned;
        public bool PrisonBreakingOrLeaving;
        public bool ColonistPlayerControlled;
        public bool AwayFromHome;
        public bool LodgerBlocked;
        public bool DestroyGearOnDrop;
        public bool Locked;
        public bool DestroyedOnDrop;
    }
}
