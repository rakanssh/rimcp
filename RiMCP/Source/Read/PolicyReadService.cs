using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using System.Text.RegularExpressions;
using RimWorld;
using RiMCP.Bridge;
using RiMCP.Util;
using Verse;
using RiMCP.Command;
using static RiMCP.Command.PolicyService;

namespace RiMCP.Read
{
    // The read half of PolicyService: the reply of GetPolicies.
    internal static class PolicyReadService
    {
        public static BridgeResponse GetPolicies(BridgeRequest request, RouteMatch route)
        {
            ReadContext context = ReadContext.From(request);
            RequireGame();
            string kindName = context.Request.Get("kind");
            string policyId = context.Request.Get("policyId");
            if (!string.IsNullOrWhiteSpace(policyId))
            {
                PolicyKind kind;
                Policy policy = Find(policyId.Trim(), out kind);
                if (policy == null)
                {
                    throw new BridgeException(404, "Policy not found. list_policies lists them.");
                }
                return ReadEnvelope.Ok(context, Details(kind, policy));
            }
            string normalized = string.IsNullOrWhiteSpace(kindName) ? null : NormalizeKind(kindName);
            Dictionary<string, object> data = new Dictionary<string, object>();
            // Each kind pages with the same limit and cursor.
            bool truncated = false;
            foreach (PolicyKind kind in Kinds())
            {
                if (normalized == null || normalized == kind.Name)
                {
                    Policy fallback = kind.Default();
                    Page<Policy> page = new Page<Policy>(kind.All(), context.Request);
                    truncated |= page.Truncated;
                    data[kind.Name] = page.Items.Select(policy => Summary(policy, policy == fallback)).ToArray();
                }
            }
            if (normalized == null || normalized == "medical")
            {
                data["medical"] = MedicalDefaults();
            }
            return ReadEnvelope.Ok(context, data, truncated, truncated ? (int?)(context.Request.Cursor + context.Request.Limit) : null);
        }
    }
}
