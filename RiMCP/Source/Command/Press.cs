using System;
using System.Collections.Generic;
using System.Linq;
using RiMCP.Bridge;
using Verse;

namespace RiMCP.Command
{
    // Every agent press runs through Execute: a right-click option, a button, a letter's option, or a
    // dialog answer.
    internal static class Press
    {
        public static void Check(ActionOrigin origin)
        {
            if (origin.IsMod && !BridgeRuntime.ModActionsAllowed)
            {
                throw new CommandException(403, "Mods' menu options and buttons are off in RimMCP settings (Safety). This one is from " + origin.Mod + ".");
            }
            if (Targets.Active())
            {
                throw new CommandException(409, "The player is choosing a target in game; try again when they finish.");
            }
        }

        // settle runs once the press has run, even when it failed.
        public static void Execute(Dictionary<string, object> data, ActionOrigin origin, string tool, string subject, Thing selected, Map map, LocalTargetInfo aim, Action press, Action settle = null, Interaction continuing = null)
        {
            Check(origin);
            List<Window> before = FollowUps.Snapshot();
            List<Message> shown = GameMessages.LiveNow();
            try
            {
                // Targeting callbacks may read the selection, so it stays the agent's until targeting ends.
                Selection.With(selected, () =>
                {
                    try
                    {
                        press();
                    }
                    catch
                    {
                        if (Targets.Active())
                        {
                            Targets.Cancel();
                        }
                        throw;
                    }
                    Dictionary<string, object> targeting = Targets.Resolve(aim, map);
                    if (targeting != null)
                    {
                        data["targeting"] = targeting;
                        if (!origin.IsMod && !origin.Targets)
                        {
                            data["unforeseen"] = true;
                            Log.Warning("RimMCP: '" + subject + "' (" + origin.Type + ") started targeting, which its classification did not foresee.");
                        }
                    }
                });
            }
            finally
            {
                if (settle != null)
                {
                    settle();
                }
            }
            // What the game said on screen while pressing, such as "Cannot arrest: no reachable
            // unreserved bed", which it may not keep in the History tab.
            object[] said = GameMessages.LiveNow().Where(message => !shown.Contains(message)).Select(message => (object)RiMCP.Read.EventReadService.LiveMessage(message)).ToArray();
            if (said.Length > 0)
            {
                data["gameMessages"] = said;
            }
            FollowUps.Report(data, tool, subject, FollowUps.OpenedSince(before), continuing, selected, origin);
        }

        // The press's log entry, partly done when targeting it started was cancelled.
        public static void Report(Dictionary<string, object> data, string line, params object[] targets)
        {
            object value;
            Dictionary<string, object> targeting = data.TryGetValue("targeting", out value) ? value as Dictionary<string, object> : null;
            if (targeting != null && (targeting["targeting"] as string) == "cancelled")
            {
                AgentLog.Partly(line + "; its targeting was cancelled", targeting["reason"] as string, targets);
            }
            else
            {
                AgentLog.Done(line, targets);
            }
        }
    }
}
