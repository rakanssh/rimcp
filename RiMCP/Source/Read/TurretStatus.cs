using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using RimWorld;
using RiMCP.Bridge;
using RiMCP.Command;
using Verse;

namespace RiMCP.Read
{
    // A turret's gun and, for one a colonist must activate (the rocketswarm launcher's
    // CompInteractable), whether it is ready; and what a shot at a target would do.
    internal static class TurretStatus
    {
        private static readonly FieldInfo ForcedTarget = typeof(Building_TurretGun).GetField("forcedTarget", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo HoldFire = typeof(Building_TurretGun).GetField("holdFire", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo Cooldown = typeof(CompInteractable).GetField("cooldownTicks", BindingFlags.Instance | BindingFlags.NonPublic);

        public static Dictionary<string, object> Describe(Building building)
        {
            Building_TurretGun turret = building as Building_TurretGun;
            if (turret == null || turret.AttackVerb == null)
            {
                return null;
            }
            Verb verb = turret.AttackVerb;
            VerbProperties props = verb.verbProps;
            ThingDef projectile = verb.GetProjectile();
            LocalTargetInfo forced = ForcedTarget == null ? LocalTargetInfo.Invalid : (LocalTargetInfo)ForcedTarget.GetValue(turret);
            CompInteractable interactable = turret.GetComp<CompInteractable>();
            CompRefuelable fuel = turret.refuelableComp;
            return Dto.Obj(
                Dto.Field("gun", turret.gun == null ? null : turret.gun.def.defName),
                Dto.Field("range", (float)Math.Round(verb.EffectiveRange, 1)),
                Dto.Field("minRange", props.minRange > 0f ? (object)(float)Math.Round(props.minRange, 1) : null),
                Dto.Field("needsLineOfSight", props.requireLineOfSight),
                Dto.Field("burst", props.burstShotCount > 1 ? (object)props.burstShotCount : null),
                Dto.Field("forcedMissRadius", props.ForcedMissRadius > 0f ? (object)(float)Math.Round(props.ForcedMissRadius, 2) : null),
                Dto.Field("explosionRadius", projectile != null && projectile.projectile != null && projectile.projectile.explosionRadius > 0f ? (object)(float)Math.Round(projectile.projectile.explosionRadius, 1) : null),
                Dto.Field("active", turret.Active),
                Dto.Field("holdFire", HoldFire != null && (bool)HoldFire.GetValue(turret) ? (object)true : null),
                Dto.Field("forcedTarget", forced.IsValid ? Targets.Describe(forced) : null),
                Dto.Field("currentTarget", turret.CurrentTarget.IsValid ? Targets.Describe(turret.CurrentTarget) : null),
                Dto.Field("fuel", fuel == null ? null : Dto.Obj(
                    Dto.Field("label", fuel.Props.fuelLabel),
                    Dto.Field("now", (float)Math.Round(fuel.Fuel, 1)),
                    Dto.Field("capacity", fuel.Props.fuelCapacity),
                    Dto.Field("neededToFire", fuel.Props.minimumFueledThreshold > 0f ? (object)fuel.Props.minimumFueledThreshold : null))),
                Dto.Field("activation", interactable == null ? null : Activation(turret, interactable)));
        }

        // CompInteractable.CanInteract with no colonist, then per colonist; the operator walks to it
        // and fires at the target set (CompInteractableRocketswarmLauncher).
        private static object Activation(Building_TurretGun turret, CompInteractable interactable)
        {
            AcceptanceReport ready = interactable.CanInteract();
            int cooldown = Cooldown == null ? 0 : (int)Cooldown.GetValue(interactable);
            List<string> able = new List<string>();
            List<string> notAble = new List<string>();
            if (turret.Map != null)
            {
                foreach (Pawn pawn in turret.Map.mapPawns.FreeColonistsSpawned)
                {
                    AcceptanceReport can = interactable.CanInteract(pawn);
                    if (can.Accepted)
                    {
                        able.Add(AgentLog.Name(pawn));
                    }
                    else if (ready.Accepted)
                    {
                        notAble.Add(AgentLog.Name(pawn) + ": " + (can.Reason ?? "cannot").StripTags());
                    }
                }
            }
            return Dto.Obj(
                Dto.Field("ready", ready.Accepted),
                Dto.Field("why", ready.Accepted ? null : (ready.Reason ?? "").StripTags()),
                Dto.Field("cooldownHours", cooldown > 0 ? (object)(float)Math.Round(cooldown / 2500f, 1) : null),
                Dto.Field("operators", ready.Accepted ? able.ToArray() : null),
                Dto.Field("notOperators", notAble.Count == 0 ? null : notAble.Take(10).ToArray()),
                Dto.Field("how", "use_gizmo on this turret's activate gizmo with targetId the colonist who operates it and destinationId or destinationX/destinationZ the target; or choose_pawn_action for the colonist on the turret, with aimId or aimX/aimZ."));
        }

        // What a shot at the target would do, as the targeter and Building_TurretGun.OrderAttack judge it,
        // plus pawns near enough to the target to be hit by a miss or the blast.
        public static Dictionary<string, object> Aim(Building building, LocalTargetInfo target)
        {
            Building_TurretGun turret = building as Building_TurretGun;
            if (turret == null || turret.AttackVerb == null || !target.IsValid || turret.Map == null)
            {
                return null;
            }
            Map map = turret.Map;
            Verb verb = turret.AttackVerb;
            float distance = (target.Cell - turret.Position).LengthHorizontal;
            float min = verb.verbProps.EffectiveMinRange(target, turret);
            string refusal = distance < min ? "MessageTargetBelowMinimumRange".Translate().ToString()
                : distance > verb.EffectiveRange ? "MessageTargetBeyondMaximumRange".Translate().ToString()
                : null;
            bool hitNow = refusal == null && verb.CanHitTarget(target);
            // The targeter takes a target other than a pawn only if it can be hit now
            // (Targeter.CurrentTargetUnderMouse with mustBeHittableNowIfNotMelee); a pawn's order holds.
            if (refusal == null && !hitNow && !(target.Thing is Pawn))
            {
                refusal = verb.verbProps.requireLineOfSight ? "It cannot hit that now: no line of sight from the turret (the game takes a cell or thing only when it can be hit now)." : "It cannot hit that now.";
            }
            ThingDef projectile = verb.GetProjectile();
            float spread = verb.verbProps.ForcedMissRadius + (projectile != null && projectile.projectile != null ? projectile.projectile.explosionRadius : 0f);
            List<string> friends = new List<string>();
            List<string> foes = new List<string>();
            if (spread > 0f)
            {
                foreach (Pawn pawn in map.mapPawns.AllPawnsSpawned.Where(pawn => !pawn.Dead && pawn.Position.InHorDistOf(target.Cell, spread)))
                {
                    if (pawn.HostileTo(Faction.OfPlayer))
                    {
                        foes.Add(AgentLog.Name(pawn));
                    }
                    else if (pawn.Faction != null)
                    {
                        friends.Add(AgentLog.Name(pawn) + (pawn.Faction == Faction.OfPlayer ? "" : " (" + pawn.Faction.Name + ")"));
                    }
                }
            }
            return Dto.Obj(
                Dto.Field("target", Targets.Describe(target)),
                Dto.Field("distance", (float)Math.Round(distance, 1)),
                Dto.Field("refused", refusal),
                Dto.Field("canHitNow", refusal == null ? (object)hitNow : null),
                Dto.Field("note", refusal == null && !hitNow ? "No line of sight to this pawn now: the order holds and it fires once it can see it." : null),
                Dto.Field("hitArea", spread > 0f ? (object)(float)Math.Round(spread, 1) : null),
                Dto.Field("hostilesInArea", foes.Count == 0 ? null : foes.Take(20).ToArray()),
                Dto.Field("friendliesInArea", friends.Count == 0 ? null : friends.Take(20).ToArray()),
                Dto.Field("friendlyFire", friends.Count == 0 ? null : "RimMCP's note, not a game warning (the game gives none): " + friends.Count + " non-hostile pawns are within " + Math.Round(spread, 1) + " cells of the target, where misses and blasts land."));
        }
    }
}
