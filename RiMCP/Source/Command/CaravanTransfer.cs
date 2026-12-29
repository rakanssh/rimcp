using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using RimWorld;
using RiMCP.Read;
using Verse;

namespace RiMCP.Command
{
    // Choosing who and what goes, as the form-caravan and split-caravan windows' rows do: each row
    // is the game's own transferable, and its count is set through the row's own limits.
    internal static class CaravanTransfer
    {
        public static void Choose(List<TransferableOneWay> rows, string[] pawns, TransferItem[] items)
        {
            if (pawns != null)
            {
                HashSet<string> wanted = new HashSet<string>(pawns.Where(id => !string.IsNullOrWhiteSpace(id)).Select(id => id.Trim()));
                List<TransferableOneWay> pawnRows = rows.Where(row => row.AnyThing is Pawn).ToList();
                foreach (string id in wanted)
                {
                    if (!pawnRows.Any(row => row.things.Any(thing => Matches(thing, id))))
                    {
                        throw new CommandException(400, "Pawn '" + id + "' is not one this caravan can take; preview lists those it can.");
                    }
                }
                foreach (TransferableOneWay row in pawnRows)
                {
                    Set(row, row.things.Any(thing => wanted.Any(id => Matches(thing, id))) ? row.MaxCount : 0);
                }
            }
            foreach (TransferItem item in items ?? new TransferItem[0])
            {
                Set(ItemRow(rows, item), item.Count);
            }
        }

        private static TransferableOneWay ItemRow(List<TransferableOneWay> rows, TransferItem item)
        {
            if (item == null || item.Count < 0)
            {
                throw new CommandException(400, "Each item needs thingId or defName, and a count of 0 or more.");
            }
            List<TransferableOneWay> items = rows.Where(row => !(row.AnyThing is Pawn)).ToList();
            if (!string.IsNullOrWhiteSpace(item.ThingId))
            {
                string id = item.ThingId.Trim();
                TransferableOneWay row = items.FirstOrDefault(each => each.things.Any(thing => Matches(thing, id)));
                if (row == null)
                {
                    throw new CommandException(400, "Item '" + id + "' is not one this caravan can take; preview lists those it can.");
                }
                return row;
            }
            if (string.IsNullOrWhiteSpace(item.DefName))
            {
                throw new CommandException(400, "Each item needs thingId or defName.");
            }
            List<TransferableOneWay> found = items.Where(row => row.ThingDef != null && string.Equals(row.ThingDef.defName, item.DefName.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();
            if (found.Count == 0)
            {
                throw new CommandException(400, "No '" + item.DefName.Trim() + "' this caravan can take; preview lists the items.");
            }
            if (found.Count > 1)
            {
                throw new CommandException(409, "There are " + found.Count + " different rows of '" + item.DefName.Trim() + "' (quality, stuff or wear differ); choose one by thingId: " + string.Join(", ", found.Select(row => ReadUtil.ThingId(row.AnyThing)).ToArray()) + ".");
            }
            return found[0];
        }

        private static void Set(TransferableOneWay row, int count)
        {
            if (row.CountToTransfer == count)
            {
                return;
            }
            AcceptanceReport report = row.CanAdjustTo(count);
            if (!report.Accepted)
            {
                string why = string.IsNullOrEmpty(report.Reason) ? "at most " + row.MaxCount + "." : report.Reason.StripTags();
                throw new CommandException(409, "Cannot set " + row.Label.StripTags() + " to " + count + ": " + why);
            }
            row.AdjustTo(count);
        }

        private static bool Matches(Thing thing, string id)
        {
            return thing != null && (Lookup.Is(thing, id) || ReadUtil.ThingId(thing) == id);
        }

        public static object[] Rows(List<TransferableOneWay> rows, bool pawns)
        {
            return rows.Where(row => row.HasAnyThing && (row.AnyThing is Pawn) == pawns)
                .Select(row =>
                {
                    Dictionary<string, object> dto = Dto.Obj(
                        Dto.Field(pawns ? "pawnId" : "thingId", ReadUtil.ThingId(row.AnyThing)),
                        Dto.Field("label", row.Label.StripTags()));
                    if (pawns)
                    {
                        Pawn pawn = (Pawn)row.AnyThing;
                        dto["kind"] = pawn.IsColonist ? (pawn.IsSlave ? "slave" : "colonist") : pawn.IsPrisoner ? "prisoner" : pawn.RaceProps.Animal ? "animal" : pawn.RaceProps.IsMechanoid ? "mech" : "other";
                        dto["downed"] = pawn.Downed ? (object)true : null;
                        dto["chosen"] = row.CountToTransfer > 0;
                    }
                    else
                    {
                        dto["defName"] = row.ThingDef.defName;
                        dto["available"] = row.MaxCount;
                        dto["chosen"] = row.CountToTransfer;
                        dto["mass"] = Math.Round(row.AnyThing.GetStatValue(StatDefOf.Mass), 2);
                    }
                    return (object)dto;
                }).ToArray();
        }

        public static object[] Chosen(List<TransferableOneWay> rows)
        {
            return rows.Where(row => row.HasAnyThing && row.CountToTransfer > 0)
                .Select(row => (object)Dto.Obj(
                    Dto.Field("id", ReadUtil.ThingId(row.AnyThing)),
                    Dto.Field("label", row.Label.StripTags()),
                    Dto.Field("count", row.AnyThing is Pawn ? null : (object)row.CountToTransfer))).ToArray();
        }

        public static T Get<T>(object owner, string name)
        {
            Type type = owner.GetType();
            PropertyInfo property = type.GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (property != null)
            {
                return (T)property.GetValue(owner, null);
            }
            FieldInfo field = type.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (field == null)
            {
                throw new CommandException(500, "This game version's " + type.Name + " has no " + name + ".");
            }
            return (T)field.GetValue(owner);
        }

        public static void SetField(object owner, string name, object value)
        {
            FieldInfo field = owner.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (field == null)
            {
                throw new CommandException(500, "This game version's " + owner.GetType().Name + " has no " + name + ".");
            }
            field.SetValue(owner, value);
        }

        public static object Call(object owner, string name, params object[] args)
        {
            MethodInfo method = owner.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                .FirstOrDefault(each => each.Name == name && each.GetParameters().Length == args.Length);
            if (method == null)
            {
                throw new CommandException(500, "This game version's " + owner.GetType().Name + " has no " + name + ".");
            }
            try
            {
                return method.Invoke(owner, args);
            }
            catch (TargetInvocationException e)
            {
                throw e.InnerException ?? e;
            }
        }
    }

    // A refusal the game shows as a message, taken as the reason; with discard the message is taken
    // back off the screen, for a check the player did not ask for.
    internal static class GameMessages
    {
        private static readonly FieldInfo Live = typeof(Messages).GetField("liveMessages", BindingFlags.Static | BindingFlags.NonPublic);

        public static List<Message> LiveNow()
        {
            IList<Message> live = Live == null ? null : Live.GetValue(null) as IList<Message>;
            return live == null ? new List<Message>() : live.ToList();
        }

        public static T Capture<T>(Func<T> act, bool discard, out string message)
        {
            IList<Message> live = Live == null ? null : Live.GetValue(null) as IList<Message>;
            List<Message> before = live == null ? new List<Message>() : live.ToList();
            T result = act();
            message = null;
            if (live != null)
            {
                List<Message> added = live.Where(each => !before.Contains(each)).ToList();
                if (added.Count > 0)
                {
                    message = added[added.Count - 1].text.StripTags();
                }
                if (discard)
                {
                    foreach (Message each in added)
                    {
                        live.Remove(each);
                    }
                }
            }
            return result;
        }
    }

    [DataContract]
    internal sealed class TransferItem
    {
        [DataMember(Name = "thingId")]
        public string ThingId { get; set; }

        [DataMember(Name = "defName")]
        public string DefName { get; set; }

        [DataMember(Name = "count")]
        public int Count { get; set; }
    }
}
