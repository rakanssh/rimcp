using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using RimWorld;
using RiMCP.Read;
using Verse;
using Verse.AI;

namespace RiMCP.Watch
{
    // Reading a watch's field and testing its condition. Every read is a field lookup or one of the
    // game's own counters; nothing scans the map per watch except building counts, which use the
    // colony building list.
    internal static class WatchEval
    {
        private static readonly HashSet<string> IdleJobs = new HashSet<string> { "Wait_Wander", "GotoWander", "Wait", "Wait_MaintainPosture", "Wait_Asleep" };

        public static object Read(Watch watch, int tick)
        {
            switch (watch.SubjectKind)
            {
                case "pawn":
                    return ReadPawn(watch);
                case "thing":
                    return ReadThing(watch);
                case "building":
                    return watch.Map.listerBuildings.allBuildingsColonist.Count(building => building.def == watch.Def);
                case "resource":
                    return watch.Map.resourceCounter.GetCount(watch.Def);
                case "room":
                    {
                        Room room = watch.Cell.GetRoom(watch.Map);
                        return (float)Math.Round(room == null || room.UsesOutdoorTemperature ? watch.Map.mapTemperature.OutdoorTemp : room.Temperature, 1);
                    }
                case "research":
                    if (watch.Field.Name == "current")
                    {
                        ResearchProjectDef current = ResearchReadService.CurrentProject();
                        return current == null ? "none" : current.defName;
                    }
                    return watch.Field.Name == "finished" ? (object)watch.Project.IsFinished : (float)Math.Round(watch.Project.ProgressPercent * 100f, 1);
                case "bill":
                    return ReadBill(watch);
                case "letter":
                    return ReadLetter(watch);
                case "alert":
                    return AlertActive(watch.AlertType);
            }
            return null;
        }

        private static object ReadPawn(Watch watch)
        {
            Pawn pawn = watch.Pawn;
            switch (watch.Field.Name)
            {
                case "mood":
                    return pawn.needs == null || pawn.needs.mood == null ? (object)null : (float)Math.Round(pawn.needs.mood.CurLevelPercentage * 100f, 1);
                case "need:<def>":
                    {
                        Need need = pawn.needs == null ? null : pawn.needs.AllNeeds.FirstOrDefault(each => each.def.defName == watch.FieldArg);
                        return need == null ? (object)null : (float)Math.Round(need.CurLevelPercentage * 100f, 1);
                    }
                case "job":
                    return pawn.CurJobDef == null ? "none" : pawn.CurJobDef.defName;
                case "idle":
                    return !pawn.Dead && !pawn.Downed && (pawn.CurJobDef == null || IdleJobs.Contains(pawn.CurJobDef.defName));
                case "downed":
                    return pawn.Downed;
                case "dead":
                    return pawn.Dead;
                case "mentalState":
                    return pawn.MentalStateDef == null ? "none" : pawn.MentalStateDef.defName;
                case "breakRisk":
                    {
                        MentalBreaker breaker = pawn.mindState == null ? null : pawn.mindState.mentalBreaker;
                        return breaker == null || pawn.Dead ? "none" : breaker.BreakExtremeIsImminent ? "extreme" : breaker.BreakMajorIsImminent ? "major" : breaker.BreakMinorIsImminent ? "minor" : "none";
                    }
                case "inBed":
                    return pawn.InBed();
                case "drafted":
                    return pawn.Drafted;
                case "operationsQueued":
                    return pawn.health == null || pawn.health.surgeryBills == null ? 0 : pawn.health.surgeryBills.Count;
            }
            return null;
        }

        private static object ReadThing(Watch watch)
        {
            Thing thing = watch.Thing;
            switch (watch.Field.Name)
            {
                case "exists":
                    return !thing.Destroyed && thing.SpawnedOrAnyParentSpawned;
                case "built":
                    return watch.Map != null && watch.Cell.InBounds(watch.Map) && watch.Cell.GetThingList(watch.Map).Any(each => each.def == watch.Builds && !(each is Blueprint) && !(each is Frame));
                case "brokenDown":
                    return thing.IsBrokenDown();
                case "hitPointsPct":
                    return thing.def.useHitPoints && thing.MaxHitPoints > 0 ? (object)(float)Math.Round(thing.HitPoints * 100f / thing.MaxHitPoints, 1) : null;
            }
            return null;
        }

        private static object ReadBill(Watch watch)
        {
            Bill bill = watch.Bill;
            bool gone = bill.DeletedOrDereferenced || bill.billStack == null || !bill.billStack.Bills.Contains(bill);
            switch (watch.Field.Name)
            {
                case "state":
                    {
                        if (gone)
                        {
                            return "gone";
                        }
                        int? count;
                        return BillStatus.StateOf(bill, out count);
                    }
                case "repeatsLeft":
                    {
                        Bill_Production production = bill as Bill_Production;
                        return gone ? 0 : production == null ? (object)null : production.repeatCount;
                    }
                case "products":
                    {
                        Bill_Production production = bill as Bill_Production;
                        return gone || production == null ? (object)null : production.recipe.WorkerCounter.CountProducts(production);
                    }
                case "outcome":
                    {
                        if (!gone)
                        {
                            return "pending";
                        }
                        if (watch.BillOutcome == null)
                        {
                            watch.BillOutcome = SurgeryFailed(watch) ? "failed" : "done";
                        }
                        return watch.BillOutcome;
                    }
            }
            return null;
        }

        // An operation that failed leaves the game's "Surgery failed on" letter about the patient.
        private static bool SurgeryFailed(Watch watch)
        {
            Pawn patient = watch.BillHolder as Pawn;
            if (patient == null || Find.Archive == null)
            {
                return false;
            }
            string failed = "LetterLabelSurgeryFailed".CanTranslate() ? "LetterLabelSurgeryFailed".Translate(patient.Named("PATIENT")).ToString() : "Surgery failed";
            return Find.Archive.ArchivablesListForReading.OfType<Letter>()
                .Any(letter => letter.arrivalTick >= watch.CreatedTick && letter.lookTargets != null && letter.lookTargets.targets.Any(target => target.Thing == patient)
                    && (letter.Label.ToString().StartsWith(failed.Split('{')[0].Trim(), StringComparison.OrdinalIgnoreCase) || letter.Label.ToString().IndexOf("surgery", StringComparison.OrdinalIgnoreCase) >= 0 && letter.def == LetterDefOf.NegativeEvent));
        }

        // True once for each new letter that matches since the last check; the context is the letter.
        private static object ReadLetter(Watch watch)
        {
            if (Find.Archive == null)
            {
                return false;
            }
            Letter match = null;
            int newest = watch.SeenLetterTick;
            foreach (Letter letter in Find.Archive.ArchivablesListForReading.OfType<Letter>())
            {
                if (letter.arrivalTick <= watch.SeenLetterTick)
                {
                    continue;
                }
                newest = Math.Max(newest, letter.arrivalTick);
                if ((watch.LetterDef == null || letter.def == watch.LetterDef) && (string.IsNullOrEmpty(watch.SubjectText) || letter.Label.ToString().IndexOf(watch.SubjectText, StringComparison.OrdinalIgnoreCase) >= 0))
                {
                    match = letter;
                }
            }
            watch.SeenLetterTick = newest;
            watch.PulseContext = match == null ? null : Dto.Obj(
                Dto.Field("letterDef", match.def.defName),
                Dto.Field("label", match.Label.ToString().StripTags()),
                Dto.Field("text", Truncate(LetterText(match), 800)),
                Dto.Field("targets", match.lookTargets == null ? null : match.lookTargets.targets.Take(5).Select(target => target.HasThing ? (object)SummaryDto.ThingWithPosition(target.Thing) : target.Cell.IsValid ? ReadUtil.Cell(target.Cell) : null).Where(each => each != null).ToArray()));
            return match != null;
        }

        private static string LetterText(Letter letter)
        {
            ChoiceLetter choice = letter as ChoiceLetter;
            return choice == null ? null : choice.Text.ToString().StripTags();
        }

        private static string Truncate(string text, int length)
        {
            return text == null || text.Length <= length ? text : text.Substring(0, length) + "...";
        }

        public static bool AlertActive(Type type)
        {
            List<Alert> alerts = EventReadService.ActiveAlertList();
            return alerts != null && alerts.Any(alert => alert.GetType() == type);
        }

        public static bool Holds(Watch watch, object value)
        {
            if (watch.Field.Kind == ValueKind.Pulse)
            {
                return value is bool && (bool)value;
            }
            if (watch.Op == "changes")
            {
                bool first = !watch.Baseline;
                watch.Baseline = true;
                return !first && Text(value) != watch.LastValue;
            }
            if (value == null)
            {
                return false;
            }
            switch (watch.Field.Kind)
            {
                case ValueKind.Number:
                    {
                        double now = Convert.ToDouble(value, CultureInfo.InvariantCulture);
                        double want = double.Parse(watch.Value, CultureInfo.InvariantCulture);
                        switch (watch.Op)
                        {
                            case "lt": return now < want;
                            case "le": return now <= want;
                            case "gt": return now > want;
                            case "ge": return now >= want;
                            case "eq": return Math.Abs(now - want) < 0.0001;
                            case "ne": return Math.Abs(now - want) >= 0.0001;
                        }
                        return false;
                    }
                case ValueKind.Flag:
                    {
                        bool want = watch.Value == null || watch.Value.Equals("true", StringComparison.OrdinalIgnoreCase);
                        return watch.Op == "ne" ? (bool)value != want : (bool)value == want;
                    }
                default:
                    {
                        bool same = string.Equals(Text(value), watch.Value, StringComparison.OrdinalIgnoreCase);
                        return watch.Op == "ne" ? !same : same;
                    }
            }
        }

        public static string Text(object value)
        {
            if (value == null)
            {
                return null;
            }
            if (value is bool)
            {
                return (bool)value ? "true" : "false";
            }
            if (value is float || value is double || value is int)
            {
                return Convert.ToDouble(value, CultureInfo.InvariantCulture).ToString("0.###", CultureInfo.InvariantCulture);
            }
            return value.ToString();
        }

        // Enough to act on without another read.
        public static object Context(Watch watch)
        {
            switch (watch.SubjectKind)
            {
                case "pawn":
                    {
                        Pawn pawn = watch.Pawn;
                        return Dto.Obj(
                            Dto.Field("pawn", SummaryDto.ThingWithPosition(pawn)),
                            Dto.Field("job", pawn.CurJob == null ? null : pawn.CurJob.GetReport(pawn).CapitalizeFirst()),
                            Dto.Field("moodPct", pawn.needs == null || pawn.needs.mood == null ? null : (object)(float)Math.Round(pawn.needs.mood.CurLevelPercentage * 100f, 1)),
                            Dto.Field("mentalState", pawn.MentalStateDef == null ? null : pawn.MentalStateDef.defName),
                            Dto.Field("mentalStateLabel", pawn.MentalStateDef == null ? null : pawn.MentalStateDef.label),
                            Dto.Field("downed", pawn.Downed ? (object)true : null),
                            Dto.Field("dead", pawn.Dead ? (object)true : null),
                            Dto.Field("operationsQueued", pawn.health == null || pawn.health.surgeryBills == null || pawn.health.surgeryBills.Count == 0 ? null : pawn.health.surgeryBills.Bills.Select(bill => (object)bill.LabelCap.ToString()).ToArray()),
                            Dto.Field("whyOperationNotDone", pawn.health != null && pawn.health.surgeryBills != null && pawn.health.surgeryBills.Count > 0 && pawn.Spawned ? RiMCP.Read.SurgeryStatus.WhyNotNow(pawn) : null));
                    }
                case "thing":
                    {
                        Thing standing = watch.Field.Name == "built" && watch.Map != null ? watch.Cell.GetThingList(watch.Map).FirstOrDefault(each => each.def == watch.Builds && !(each is Blueprint) && !(each is Frame)) : null;
                        return Dto.Obj(
                            Dto.Field("thing", watch.Thing.Destroyed ? (object)Dto.Obj(Dto.Field("id", watch.SubjectId), Dto.Field("destroyed", true)) : SummaryDto.ThingWithPosition(watch.Thing)),
                            Dto.Field("built", standing == null ? null : SummaryDto.ThingWithPosition(standing)));
                    }
                case "resource":
                    return Dto.Obj(Dto.Field("def", SummaryDto.Def(watch.Def)), Dto.Field("stored", watch.Map.resourceCounter.GetCount(watch.Def)));
                case "building":
                    return Dto.Obj(Dto.Field("def", SummaryDto.Def(watch.Def)), Dto.Field("buildings", watch.Map.listerBuildings.allBuildingsColonist.Where(building => building.def == watch.Def).Take(5).Select(building => (object)SummaryDto.ThingWithPosition(building)).ToArray()));
                case "room":
                    {
                        Room room = watch.Cell.GetRoom(watch.Map);
                        return Dto.Obj(
                            Dto.Field("cell", ReadUtil.Cell(watch.Cell)),
                            Dto.Field("roomId", room == null || room.UsesOutdoorTemperature ? null : EnvironmentReadService.RoomId(watch.Map, room)),
                            Dto.Field("role", room == null || room.UsesOutdoorTemperature ? "outdoors" : room.GetRoomRoleLabel()),
                            Dto.Field("outdoorC", (float)Math.Round(watch.Map.mapTemperature.OutdoorTemp, 1)));
                    }
                case "research":
                    {
                        ResearchProjectDef project = watch.Project ?? ResearchReadService.CurrentProject();
                        ResearchProjectDef current = ResearchReadService.CurrentProject();
                        return Dto.Obj(
                            Dto.Field("project", project == null ? null : SummaryDto.Def(project)),
                            Dto.Field("current", current == null ? "none (pick one with set_research_project)" : (object)SummaryDto.Def(current)));
                    }
                case "bill":
                    return Dto.Obj(
                        Dto.Field("bill", watch.Bill.LabelCap.ToString()),
                        Dto.Field("on", watch.BillHolder == null ? null : SummaryDto.ThingWithPosition(watch.BillHolder)));
                case "letter":
                    return watch.PulseContext;
                case "alert":
                    return EventReadService.AlertSummary(watch.AlertType);
            }
            return null;
        }
    }
}
