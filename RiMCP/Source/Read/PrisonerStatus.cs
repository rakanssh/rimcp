using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RiMCP.Command;
using Verse;
using Verse.AI;

namespace RiMCP.Read
{
    // A colony prisoner's recruitment as the Prisoner tab shows it, and which warden will talk to it,
    // by the checks of WorkGiver_Warden_Chat and the numbers of InteractionWorker_RecruitAttempt.
    internal static class PrisonerStatus
    {
        // InteractionWorker_RecruitAttempt's ResistanceImpactFactorCurve_Mood and _Opinion.
        private static readonly SimpleCurve MoodFactor = new SimpleCurve { new CurvePoint(0f, 0.2f), new CurvePoint(0.5f, 1f), new CurvePoint(1f, 1.5f) };
        private static readonly SimpleCurve OpinionFactor = new SimpleCurve { new CurvePoint(-100f, 0.5f), new CurvePoint(0f, 1f), new CurvePoint(100f, 1.5f) };

        // Pawn_GuestTracker.ScheduledForInteraction: at most 2 a day, 10,000 ticks apart.
        private const int Interval = 10000;

        public static object Describe(Pawn prisoner)
        {
            if (prisoner.guest == null || !prisoner.IsPrisonerOfColony)
            {
                return null;
            }
            Pawn_GuestTracker guest = prisoner.guest;
            PrisonerInteractionModeDef mode = guest.ExclusiveInteractionMode;
            bool talks = mode == PrisonerInteractionModeDefOf.AttemptRecruit || mode == PrisonerInteractionModeDefOf.ReduceResistance;
            int now = Find.TickManager.TicksGame;
            int today = prisoner.mindState.interactionsToday;
            int sinceLast = now - prisoner.mindState.lastAssignedInteractTime;
            string next = guest.ScheduledForInteraction ? "now"
                : today >= 2 ? "tomorrow (2 a day; the count resets at midnight, local time)"
                : "in " + Math.Round((Interval - sinceLast) / 2500f, 1) + " hours";
            float mood = prisoner.needs == null || prisoner.needs.mood == null ? 1f : prisoner.needs.mood.CurInstantLevelPercentage;
            float moodFactor = MoodFactor.Evaluate(mood);
            List<object> wardens = new List<object>();
            List<string> problems = new List<string>();
            if (prisoner.Map != null)
            {
                foreach (Pawn warden in prisoner.Map.mapPawns.FreeColonistsSpawned)
                {
                    int opinion = prisoner.relations == null ? 0 : prisoner.relations.OpinionOf(warden);
                    float negotiation = warden.GetStatValue(StatDefOf.NegotiationAbility);
                    float reduce = negotiation * moodFactor * OpinionFactor.Evaluate(opinion);
                    string why = warden.WorkTypeIsDisabled(WorkTypeDefOf.Warden) ? "will never do Warden work"
                        : warden.workSettings == null || !warden.workSettings.WorkIsActive(WorkTypeDefOf.Warden) ? "Warden work is off"
                        : !warden.health.capacities.CapableOf(PawnCapacityDefOf.Talking) ? "cannot talk"
                        : prisoner.IsForbidden(warden) ? "the prisoner is outside its allowed area"
                        : !warden.CanReach(prisoner, PathEndMode.OnCell, warden.NormalMaxDanger()) ? "cannot reach the prisoner"
                        : null;
                    wardens.Add(Dto.Obj(
                        Dto.Field("warden", AgentLog.Name(warden)),
                        Dto.Field("id", ReadUtil.ThingId(warden)),
                        Dto.Field("priority", warden.workSettings == null || why == "will never do Warden work" ? null : (object)warden.workSettings.GetPriority(WorkTypeDefOf.Warden)),
                        Dto.Field("resistanceReducedPerTalk", (float)Math.Round(reduce, 2)),
                        Dto.Field("talksNeeded", guest.resistance > 0f && reduce > 0f ? (object)(int)Math.Ceiling(guest.resistance / reduce) : null),
                        Dto.Field("factors", Dto.Obj(
                            Dto.Field("negotiationAbility", (float)Math.Round(negotiation, 2)),
                            Dto.Field("prisonerMood", (float)Math.Round(moodFactor, 2)),
                            Dto.Field("prisonerOpinion", opinion),
                            Dto.Field("opinionFactor", (float)Math.Round(OpinionFactor.Evaluate(opinion), 2)))),
                        Dto.Field("canTalk", why == null),
                        Dto.Field("why", why)));
                }
                if (talks)
                {
                    if (!wardens.Cast<Dictionary<string, object>>().Any(row => (bool)row["canTalk"]))
                    {
                        problems.Add("no colonist can be its warden now (see wardens)");
                    }
                    if (prisoner.InMentalState)
                    {
                        problems.Add("it is in a mental state");
                    }
                    if (!prisoner.Awake())
                    {
                        problems.Add("it is asleep: wardens talk only to an awake prisoner");
                    }
                    if (prisoner.Downed && !prisoner.InBed())
                    {
                        problems.Add("it is downed and not in a bed");
                    }
                    if (!guest.PrisonerIsSecure)
                    {
                        problems.Add("it is not secure (escaping or not in a prison)");
                    }
                    if (!guest.ScheduledForInteraction)
                    {
                        problems.Add("it was talked to too recently; next " + next);
                    }
                    if (mode == PrisonerInteractionModeDefOf.ReduceResistance && guest.resistance <= 0f)
                    {
                        problems.Add("its resistance is already 0: set the mode to recruit");
                    }
                    if (mode == PrisonerInteractionModeDefOf.AttemptRecruit && !guest.Recruitable)
                    {
                        problems.Add("it is unwaveringly loyal and can never be recruited");
                    }
                }
            }
            ResistanceInteractionData last = guest.lastResistanceInteractionData;
            return Dto.Obj(
                Dto.Field("mode", ReadUtil.Def(mode)),
                Dto.Field("resistance", (float)Math.Round(Math.Max(0f, guest.resistance), 1)),
                Dto.Field("will", guest.will >= 0f ? (object)(float)Math.Round(guest.will, 1) : null),
                Dto.Field("recruitable", guest.Recruitable),
                Dto.Field("note", talks ? (guest.resistance > 0f ? "Each talk lowers resistance by the warden's amount; at 0 the next recruit talk recruits it." : "Resistance is 0: the next recruit talk recruits it.") : null),
                Dto.Field("talksToday", today),
                Dto.Field("nextTalk", talks ? next : null),
                Dto.Field("lastRecruiter", string.IsNullOrEmpty(guest.lastRecruiterName) ? null : guest.lastRecruiterName),
                Dto.Field("lastBreak", last == null ? null : Dto.Obj(
                    Dto.Field("by", last.initiatorName),
                    Dto.Field("reduced", (float)Math.Round(last.resistanceReduction, 2)))),
                Dto.Field("prisonerMood", (float)Math.Round(mood, 2)),
                Dto.Field("wardens", talks ? wardens.ToArray() : null),
                Dto.Field("whyNotNow", problems.Count == 0 ? null : problems.ToArray()));
        }
    }
}
