using System;
using System.Globalization;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RiMCP.Bridge;
using RiMCP.Util;
using UnityEngine;
using Verse;

namespace RiMCP.Read
{
    internal enum ReadDetail
    {
        Summary,
        Normal,
        Full
    }

    internal sealed class ReadRequest
    {
        public string MapId;
        public ReadDetail Detail = ReadDetail.Summary;
        public readonly HashSet<string> Include = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public int Limit = 50;
        public int Cursor;
        public bool IdsOnly;
        public readonly Dictionary<string, string> Query = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public static ReadRequest FromUri(Uri uri)
        {
            ReadRequest request = new ReadRequest();
            foreach (KeyValuePair<string, string> pair in ParseQuery(uri.Query))
            {
                request.Query[pair.Key] = pair.Value;
            }

            request.MapId = request.Get("mapId");
            string detail = request.Get("detail");
            if (string.Equals(detail, "normal", StringComparison.OrdinalIgnoreCase))
            {
                request.Detail = ReadDetail.Normal;
            }
            else if (string.Equals(detail, "full", StringComparison.OrdinalIgnoreCase))
            {
                request.Detail = ReadDetail.Full;
            }
            else if (!string.IsNullOrEmpty(detail) && !string.Equals(detail, "summary", StringComparison.OrdinalIgnoreCase))
            {
                throw new BridgeException(400, "Field 'detail' must be summary, normal, or full.");
            }

            foreach (string include in SplitCsv(request.Get("include")))
            {
                request.Include.Add(include);
            }

            int parsed;
            string limit = request.Get("limit");
            if (!string.IsNullOrEmpty(limit))
            {
                if (!int.TryParse(limit, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed))
                {
                    throw new BridgeException(400, "Field 'limit' must be a whole number from 1 to 200.");
                }
                request.Limit = Math.Max(1, Math.Min(200, parsed));
            }
            string cursor = request.Get("cursor");
            if (!string.IsNullOrEmpty(cursor))
            {
                if (!int.TryParse(cursor, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed) || parsed < 0)
                {
                    throw new BridgeException(400, "Field 'cursor' must be nextCursor from an earlier page: a whole number, 0 or more.");
                }
                request.Cursor = parsed;
            }
            bool boolValue;
            if (bool.TryParse(request.Get("idsOnly"), out boolValue))
            {
                request.IdsOnly = boolValue;
            }
            return request;
        }

        public string Get(string name)
        {
            string value;
            return Query.TryGetValue(name, out value) ? value : null;
        }

        public int? OptionalInt(string name)
        {
            string text = Get(name);
            int value;
            if (string.IsNullOrWhiteSpace(text))
            {
                return null;
            }
            if (!int.TryParse(text, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out value))
            {
                throw new BridgeException(400, "Field '" + name + "' must be a whole number.");
            }
            return value;
        }

        public bool? OptionalBool(string name)
        {
            string text = Get(name);
            bool value;
            if (string.IsNullOrWhiteSpace(text))
            {
                return null;
            }
            if (!bool.TryParse(text, out value))
            {
                throw new BridgeException(400, "Field '" + name + "' must be true or false.");
            }
            return value;
        }

        // A list field: arrays reach the bridge as comma-separated text.
        public string[] List(string name)
        {
            return SplitCsv(Get(name)).ToArray();
        }

        public T OptionalDef<T>(string name) where T : Def
        {
            string defName = Get(name);
            return string.IsNullOrWhiteSpace(defName) ? null : NamedDef<T>(name, defName.Trim());
        }

        public List<T> DefList<T>(string name) where T : Def
        {
            return List(name).Select(defName => NamedDef<T>(name, defName)).ToList();
        }

        private static T NamedDef<T>(string field, string defName) where T : Def
        {
            T def = DefDatabase<T>.GetNamedSilentFail(defName);
            if (def == null)
            {
                throw new BridgeException(400, "Unknown " + field + " '" + defName + "'. Use a defName from search_defs.");
            }
            return def;
        }

        public bool Wants(string include)
        {
            return Detail == ReadDetail.Full || Include.Contains(include);
        }

        private static IEnumerable<KeyValuePair<string, string>> ParseQuery(string query)
        {
            if (string.IsNullOrEmpty(query))
            {
                yield break;
            }

            string text = query[0] == '?' ? query.Substring(1) : query;
            foreach (string part in text.Split('&'))
            {
                if (part.Length == 0)
                {
                    continue;
                }
                int equals = part.IndexOf('=');
                string key = equals < 0 ? part : part.Substring(0, equals);
                string value = equals < 0 ? "" : part.Substring(equals + 1);
                yield return new KeyValuePair<string, string>(Uri.UnescapeDataString(key.Replace("+", " ")), Uri.UnescapeDataString(value.Replace("+", " ")));
            }
        }

        private static IEnumerable<string> SplitCsv(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                yield break;
            }
            foreach (string part in text.Split(','))
            {
                string item = part.Trim();
                if (item.Length > 0)
                {
                    yield return item;
                }
            }
        }
    }

    internal sealed class ReadEnvelope
    {
        public string SchemaVersion = "1";
        public int Tick;
        public string MapId;
        public bool Truncated;
        public int? NextCursor;
        public object Data;

        public static BridgeResponse Ok(ReadContext context, object data, bool truncated = false, int? nextCursor = null)
        {
            ReadEnvelope envelope = new ReadEnvelope
            {
                Tick = context.Tick,
                MapId = context.Map == null ? null : context.Map.uniqueID.ToString(),
                Truncated = truncated,
                NextCursor = nextCursor,
                Data = data
            };
            return BridgeResponse.Json(200, Json.Serialize(envelope.ToDto()));
        }

        private object ToDto()
        {
            Dictionary<string, object> dto = Dto.Obj(
                Dto.Field("schemaVersion", SchemaVersion),
                Dto.Field("loadId", GameContext.LoadId),
                Dto.Field("tick", Tick),
                Dto.Field("mapId", MapId),
                Dto.Field("truncated", Truncated),
                Dto.Field("nextCursor", NextCursor),
                Dto.Field("data", Data));
            return dto;
        }
    }

    internal sealed class ReadContext
    {
        public readonly ReadRequest Request;
        public readonly Map Map;
        public readonly int Tick;

        public ReadContext(ReadRequest request, Map map)
        {
            Request = request;
            Map = map;
            Tick = Current.Game == null || Find.TickManager == null ? 0 : Find.TickManager.TicksGame;
        }

        public static ReadContext From(BridgeRequest bridgeRequest)
        {
            ReadRequest request = ReadRequest.FromUri(bridgeRequest.Uri);
            return new ReadContext(request, GameContext.ResolveMap(request.MapId));
        }

        public static ReadContext FromMap(BridgeRequest bridgeRequest)
        {
            ReadContext context = From(bridgeRequest);
            if (context.Map == null)
            {
                throw new BridgeException(409, "No active map is loaded.");
            }
            return context;
        }
    }

    internal static class Dto
    {
        public struct JsonField
        {
            public string Name;
            public object Value;
        }

        public static JsonField Field(string name, object value)
        {
            return new JsonField { Name = name, Value = value };
        }

        public static Dictionary<string, object> Obj(params JsonField[] fields)
        {
            Dictionary<string, object> result = new Dictionary<string, object>();
            for (int i = 0; i < fields.Length; i++)
            {
                if (fields[i].Value != null)
                {
                    result[fields[i].Name] = fields[i].Value;
                }
            }
            return result;
        }
    }

    // List rows follow three rules:
    // 1. A row gives its id, its label, and what a caller needs to pick it or judge its state; a value
    //    at its usual setting (false, empty, the usual tool) is left out.
    // 2. Catalogs (work modes, watch fields, codex entries) and each row's detail come with
    //    detail=normal or an include, or from the tool that reads one item.
    // 3. Every list pages: limit (default 50) and cursor; truncated and nextCursor say there is more.
    internal sealed class Page<T>
    {
        public readonly List<T> Items;
        public readonly bool Truncated;
        public readonly int? NextCursor;

        public Page(IEnumerable<T> source, ReadRequest request)
        {
            Items = new List<T>();
            int seen = 0;
            foreach (T item in source)
            {
                if (seen++ < request.Cursor)
                {
                    continue;
                }
                if (Items.Count >= request.Limit)
                {
                    Truncated = true;
                    break;
                }
                Items.Add(item);
            }
            NextCursor = Truncated ? (int?)(request.Cursor + Items.Count) : null;
        }
    }

    internal static class ReadUtil
    {
        public static Map ResolveMap(ReadRequest request)
        {
            return GameContext.ResolveMap(request == null ? null : request.MapId);
        }

        public static object Cell(IntVec3 cell)
        {
            return Dto.Obj(
                Dto.Field("x", cell.x),
                Dto.Field("y", cell.y),
                Dto.Field("z", cell.z));
        }

        public static object Def(Def def)
        {
            return SummaryDto.Def(def);
        }

        public static string DefLabel(Def def)
        {
            if (def == null)
            {
                return null;
            }

            string label = def.LabelCap.ToString();
            return string.IsNullOrWhiteSpace(label) ? def.defName : label;
        }

        public static object ThingIds(Thing thing)
        {
            return SummaryDto.ThingIds(thing);
        }

        // The orders on a thing or pawn, such as Hunt, Tame, Strip or Deconstruct: what the
        // designate tools set. Null when there are none.
        public static string[] Designations(Thing thing)
        {
            if (thing == null || !thing.Spawned || thing.Map == null)
            {
                return null;
            }
            string[] names = thing.Map.designationManager.AllDesignationsOn(thing).Select(designation => designation.def.defName).Distinct().ToArray();
            return names.Length == 0 ? null : names;
        }

        public static string ThingId(Thing thing)
        {
            return thing == null ? null : (thing.ThingID ?? thing.GetUniqueLoadID());
        }

        public static string QualityLabel(Thing thing)
        {
            QualityCategory quality;
            return thing != null && QualityUtility.TryGetQuality(thing, out quality) ? quality.ToString() : null;
        }

        public static string PawnName(Pawn pawn)
        {
            if (pawn == null)
            {
                return null;
            }
            return pawn.Name == null ? pawn.LabelShortCap : pawn.Name.ToStringFull;
        }

        public static object MapSummary(Map map)
        {
            if (map == null)
            {
                return null;
            }
            return Dto.Obj(
                Dto.Field("mapId", map.uniqueID.ToString()),
                Dto.Field("label", map.Parent == null ? "Unknown" : map.Parent.LabelCap),
                Dto.Field("tile", TileId(map.Tile)),
                Dto.Field("biome", Def(map.Biome)),
                Dto.Field("size", Dto.Obj(
                    Dto.Field("x", map.Size.x),
                    Dto.Field("z", map.Size.z))));
        }

        public static string TileId(object tile)
        {
            return tile == null ? null : tile.ToString();
        }

        public static object Color(Color color)
        {
            return Dto.Obj(
                Dto.Field("r", color.r),
                Dto.Field("g", color.g),
                Dto.Field("b", color.b),
                Dto.Field("a", color.a));
        }

        public static string StableSessionId(string kind, int mapId, IntVec3 cell, string label)
        {
            return kind + ":" + mapId + ":" + cell.x + "," + cell.z + ":" + (label ?? "");
        }

    }

    internal static class SummaryDto
    {
        public static object Def(Def def)
        {
            if (def == null)
            {
                return null;
            }
            return Dto.Obj(
                Dto.Field("defName", def.defName),
                Dto.Field("label", ReadUtil.DefLabel(def)));
        }

        public static object ThingIds(Thing thing)
        {
            if (thing == null)
            {
                return null;
            }
            return Dto.Obj(
                Dto.Field("id", thing.ThingID),
                Dto.Field("loadId", thing.GetUniqueLoadID()));
        }

        public static Dictionary<string, object> Thing(Thing thing)
        {
            if (thing == null)
            {
                return null;
            }
            return Dto.Obj(
                Dto.Field("ids", ThingIds(thing)),
                Dto.Field("def", Def(thing.def)),
                Dto.Field("label", thing.LabelCap.StripTags()));
        }

        // A thing someone holds, such as a pawn's weapon or what a container stores, is where its
        // holder is, and heldBy says who that is. A thing nowhere on a map has no position.
        public static Dictionary<string, object> ThingWithPosition(Thing thing)
        {
            Dictionary<string, object> dto = Thing(thing);
            if (dto == null)
            {
                return null;
            }
            Thing spawned = ThingOwnerUtility.GetFirstSpawnedParentThing(thing);
            dto["position"] = spawned == null ? null : ReadUtil.Cell(spawned.Position);
            if (spawned != null && spawned != thing)
            {
                Pawn holder = spawned as Pawn;
                dto["heldBy"] = holder != null ? Pawn(holder) : Thing(spawned);
            }
            return dto;
        }

        public static Dictionary<string, object> Pawn(Pawn pawn)
        {
            if (pawn == null)
            {
                return null;
            }
            return Dto.Obj(
                Dto.Field("ids", ThingIds(pawn)),
                Dto.Field("name", ReadUtil.PawnName(pawn)),
                Dto.Field("label", pawn.LabelShortCap));
        }

        public static Dictionary<string, object> FactionIdentity(Faction faction)
        {
            if (faction == null)
            {
                return null;
            }
            return Dto.Obj(
                Dto.Field("name", faction.Name),
                Dto.Field("defName", faction.def == null ? null : faction.def.defName));
        }

        public static Dictionary<string, object> FactionStatus(Faction faction)
        {
            Dictionary<string, object> dto = FactionIdentity(faction);
            if (dto == null)
            {
                return null;
            }
            dto["isPlayer"] = faction == Faction.OfPlayer;
            dto["hostileToPlayer"] = faction.HostileTo(Faction.OfPlayer);
            return dto;
        }

        public static Dictionary<string, object> Bill(Bill bill)
        {
            if (bill == null)
            {
                return null;
            }
            return Dto.Obj(
                Dto.Field("id", bill.GetUniqueLoadID()),
                Dto.Field("label", bill.Label),
                Dto.Field("recipe", Def(bill.recipe)),
                Dto.Field("suspended", bill.suspended));
        }
    }
}
