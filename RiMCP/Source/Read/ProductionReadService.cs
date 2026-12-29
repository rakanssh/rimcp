using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RiMCP.Bridge;
using Verse;

namespace RiMCP.Read
{
    internal static class ProductionReadService
    {
        public static BridgeResponse ListProduction(BridgeRequest request, RouteMatch route)
        {
            ReadContext context = ReadContext.FromMap(request);

            IEnumerable<BillRecord> records = BillRecords(context.Map)
                .OrderBy(record => record.Workbench.def.defName)
                .ThenBy(record => record.Bill.Label);
            Page<BillRecord> page = new Page<BillRecord>(records, context.Request);
            BillInputs inputs = new BillInputs(context.Map);

            return ReadEnvelope.Ok(context, Dto.Obj(
                Dto.Field("bills", page.Items.Select(record => SerializeBill(record, context.Request.Detail, inputs)).ToArray())),
                page.Truncated,
                page.NextCursor);
        }

        public static BridgeResponse ListWorkshops(BridgeRequest request, RouteMatch route)
        {
            ReadContext context = ReadContext.FromMap(request);

            IEnumerable<WorkshopRecord> records = WorkshopRecords(context.Map)
                .OrderBy(record => record.Workbench.def.defName)
                .ThenBy(record => record.Workbench.ThingID);
            Page<WorkshopRecord> page = new Page<WorkshopRecord>(records, context.Request);
            bool includeRecipes = context.Request.Wants("recipes");
            BillInputs inputs = new BillInputs(context.Map);

            return ReadEnvelope.Ok(context, Dto.Obj(
                Dto.Field("workshops", page.Items.Select(record => SerializeWorkshop(record, context.Request.Detail, includeRecipes, inputs)).ToArray())),
                page.Truncated,
                page.NextCursor);
        }

        public static BridgeResponse GetWorkshop(BridgeRequest request, RouteMatch route)
        {
            ReadContext context = ReadContext.FromMap(request);
            string id = route["id"];

            WorkshopRecord record = WorkshopRecords(context.Map)
                .FirstOrDefault(item => item.Workbench.ThingID == id || item.Workbench.GetUniqueLoadID() == id);
            if (record == null)
            {
                return BridgeResponse.Error(404, "Workshop not found.");
            }
            return ReadEnvelope.Ok(context, SerializeWorkshop(record, ReadDetail.Full, true));
        }

        public static BridgeResponse GetBill(BridgeRequest request, RouteMatch route)
        {
            ReadContext context = ReadContext.FromMap(request);
            string id = route["id"];

            BillRecord record = FindBill(context.Map, id);
            if (record == null)
            {
                return BridgeResponse.Error(404, "Bill not found.");
            }
            return ReadEnvelope.Ok(context, SerializeBill(record, ReadDetail.Full));
        }

        public static BillRecord FindBill(Map map, string id)
        {
            if (map == null || string.IsNullOrWhiteSpace(id))
            {
                return null;
            }
            return BillRecords(map).FirstOrDefault(item => item.Bill.GetUniqueLoadID() == id);
        }

        public static WorkshopRecord FindWorkshop(Map map, string id)
        {
            if (map == null || string.IsNullOrWhiteSpace(id))
            {
                return null;
            }
            return WorkshopRecords(map)
                .FirstOrDefault(item => item.Workbench.ThingID == id || item.Workbench.GetUniqueLoadID() == id);
        }

        public static IEnumerable<BillRecord> BillRecords(Map map)
        {
            foreach (Building building in map.listerBuildings.allBuildingsColonist)
            {
                IBillGiver giver = building as IBillGiver;
                if (giver == null || giver.BillStack == null)
                {
                    continue;
                }
                foreach (Bill bill in giver.BillStack.Bills)
                {
                    yield return new BillRecord(building, giver, bill);
                }
            }
        }

        public static IEnumerable<WorkshopRecord> WorkshopRecords(Map map)
        {
            foreach (Building building in map.listerBuildings.allBuildingsColonist)
            {
                IBillGiver giver = building as IBillGiver;
                if (giver == null || giver.BillStack == null)
                {
                    continue;
                }
                yield return new WorkshopRecord(building, giver);
            }
        }

        public static object SerializeWorkshop(WorkshopRecord record, ReadDetail detail, bool includeRecipes, BillInputs inputs = null)
        {
            List<RecipeDef> recipes = AvailableRecipes(record.Workbench.def)
                .OrderBy(recipe => recipe.defName)
                .ToList();
            List<Bill> bills = record.Giver.BillStack == null
                ? new List<Bill>()
                : record.Giver.BillStack.Bills.ToList();

            Dictionary<string, object> dto = SummaryDto.ThingWithPosition(record.Workbench);
            dto["usableForBills"] = CurrentlyUsableForBills(record.Giver);
            dto["usableAfterFueling"] = UsableForBillsAfterFueling(record.Giver);
            dto["currentBillCount"] = bills.Count;
            dto["availableRecipeCount"] = recipes.Count;

            if (detail != ReadDetail.Summary)
            {
                dto["currentBills"] = bills
                    .Select(bill => SerializeBill(new BillRecord(record.Workbench, record.Giver, bill), detail, inputs ?? (inputs = new BillInputs(record.Workbench.Map))))
                    .ToArray();
            }
            if (includeRecipes)
            {
                dto["availableRecipes"] = recipes
                    .Select(recipe => SerializeRecipe(recipe, detail))
                    .ToArray();
            }
            return dto;
        }

        // Bills read together pass the same inputs, so they share one scan of the map's items.
        public static object SerializeBill(BillRecord record, ReadDetail detail, BillInputs inputs = null)
        {
            Bill_Production production = record.Bill as Bill_Production;
            Dictionary<string, object> dto = SummaryDto.Bill(record.Bill);
            dto["workbench"] = SummaryDto.ThingWithPosition(record.Workbench);
            dto["repeatMode"] = production == null ? null : production.repeatMode.ToString();
            dto["repeatCount"] = production == null ? null : (object)production.repeatCount;
            dto["targetCount"] = production == null ? null : (object)production.targetCount;

            // Whether it will run now, and what stops it, worked out on every read.
            BillStatus status = BillStatus.Of(record.Bill, record.Workbench, record.Giver, inputs, detail != ReadDetail.Summary);
            dto["state"] = status.State;
            if (status.Count.HasValue)
            {
                dto["currentCount"] = status.Count.Value;
            }
            if (status.Blocking.Count > 0)
            {
                dto["blockers"] = Blockers.ToArray(status.Blocking);
            }

            if (detail != ReadDetail.Summary)
            {
                dto["ingredientsAvailable"] = status.Ingredients.Select(need => need.ToDto()).ToArray();
                BillStoreModeDef storeMode = record.Bill.GetStoreMode();
                dto["pauseWhenSatisfied"] = production == null ? null : (object)production.pauseWhenSatisfied;
                dto["unpauseWhenYouHave"] = production == null ? null : (object)production.unpauseWhenYouHave;
                dto["ingredientSearchRadius"] = record.Bill.ingredientSearchRadius;
                dto["storeMode"] = storeMode == null ? null : storeMode.defName;
                dto["allowedSkillRange"] = Dto.Obj(
                    Dto.Field("min", record.Bill.allowedSkillRange.min),
                    Dto.Field("max", record.Bill.allowedSkillRange.max));
                dto["position"] = record.Giver == null || record.Giver.BillStack == null ? null : (object)record.Giver.BillStack.IndexOf(record.Bill);
                dto["worker"] = Worker(record.Bill);
                dto["ingredientFilter"] = record.Bill.ingredientFilter == null ? null : StorageSummary.Accepts(record.Bill.ingredientFilter, record.Bill.recipe.fixedIngredientFilter, ThingCategoryDefOf.Root);
                if (production != null && production.recipe.products != null && production.recipe.products.Count > 0 && production.recipe.WorkerCounter.CanCountProducts(production))
                {
                    ISlotGroup counted = production.GetIncludeSlotGroup();
                    dto["counting"] = Dto.Obj(
                        Dto.Field("equipped", production.includeEquipped),
                        Dto.Field("tainted", production.includeTainted),
                        Dto.Field("hitPoints", Dto.Obj(Dto.Field("min", production.hpRange.min), Dto.Field("max", production.hpRange.max))),
                        Dto.Field("quality", Dto.Obj(Dto.Field("min", production.qualityRange.min.ToString()), Dto.Field("max", production.qualityRange.max.ToString()))),
                        Dto.Field("limitToAllowedStuff", production.limitToAllowedStuff),
                        Dto.Field("in", counted != null ? SlotGroupName(record.Workbench == null ? null : record.Workbench.Map, counted)
                            : BillStatus.CountsStoredOnly(production) ? "storedAndCarried" : "everywhere"),
                        Dto.Field("countNote", counted == null && BillStatus.CountsStoredOnly(production) ? "Counted as the game's resource counter does: only items in stockpiles and shelves, and those colonists carry. Items lying elsewhere do not count." : null));
                }
                dto["products"] = SerializeRecipeProducts(record.Bill.recipe);
                dto["ingredients"] = SerializeRecipeIngredients(record.Bill.recipe);
                // What the mech bill window adds (Dialog_MechBillConfig): the gestation under way.
                Bill_Mech mech = record.Bill as Bill_Mech;
                if (mech != null)
                {
                    dto["gestation"] = Dto.Obj(
                        Dto.Field("cyclesCompleted", mech.GestationCyclesCompleted),
                        Dto.Field("cycles", mech.recipe.gestationCycles),
                        Dto.Field("boundTo", mech.BoundPawn == null ? null : SummaryDto.Pawn(mech.BoundPawn)),
                        Dto.Field("bandwidthCost", mech.BandwidthCost));
                }
            }
            return dto;
        }

        // Who may do the bill, as the bill window's worker menu shows it.
        public static object Worker(Bill bill)
        {
            if (bill.PawnRestriction != null)
            {
                return SummaryDto.Pawn(bill.PawnRestriction);
            }
            return bill.SlavesOnly ? "anySlave" : bill.MechsOnly ? "anyMech" : bill.NonMechsOnly ? "anyNonMech" : "anyone";
        }

        // A stockpile by its list_zones id; other storage by its label.
        private static string SlotGroupName(Map map, ISlotGroup group)
        {
            SlotGroup slotGroup = group as SlotGroup;
            Zone zone = slotGroup == null ? null : slotGroup.parent as Zone;
            return zone != null && map != null ? ZoneReadService.ZoneId(map, zone) : group.GroupingLabel;
        }

        // Everything about a bill's configuration that its snapshot does not compare field by field.
        public static string BillConfigKey(Bill bill)
        {
            Bill_Production production = bill as Bill_Production;
            List<string> parts = new List<string>();
            parts.Add(bill.ingredientFilter == null ? "" : string.Join(",", bill.ingredientFilter.AllowedThingDefs.Select(def => def.defName).OrderBy(name => name, System.StringComparer.Ordinal).ToArray()));
            parts.Add(bill.ingredientFilter == null ? "" : string.Join(",", DefDatabase<SpecialThingFilterDef>.AllDefsListForReading.Where(bill.ingredientFilter.Allows).Select(def => def.defName).ToArray()));
            parts.Add(bill.PawnRestriction == null ? "" : bill.PawnRestriction.ThingID);
            parts.Add(bill.SlavesOnly + "," + bill.MechsOnly + "," + bill.NonMechsOnly);
            if (production != null)
            {
                ISlotGroup counted = production.GetIncludeSlotGroup();
                parts.Add(production.includeEquipped + "," + production.includeTainted + "," + production.hpRange + "," + production.qualityRange + "," + production.limitToAllowedStuff + "," + (counted == null ? "" : counted.GroupingLabel));
            }
            return string.Join("|", parts.ToArray());
        }

        public static IEnumerable<RecipeDef> AvailableRecipes(ThingDef workbenchDef)
        {
            IEnumerable<RecipeDef> recipes = null;
            try
            {
                recipes = workbenchDef == null ? null : workbenchDef.AllRecipes;
            }
            catch
            {
            }
            if (recipes == null)
            {
                yield break;
            }

            foreach (RecipeDef recipe in recipes)
            {
                if (recipe == null)
                {
                    continue;
                }
                bool available = false;
                try
                {
                    available = recipe.AvailableNow;
                }
                catch
                {
                }
                if (available)
                {
                    yield return recipe;
                }
            }
        }

        private static object SerializeRecipe(RecipeDef recipe, ReadDetail detail)
        {
            Dictionary<string, object> dto = Dto.Obj(
                Dto.Field("defName", recipe.defName),
                Dto.Field("label", ReadUtil.DefLabel(recipe)),
                Dto.Field("workAmount", recipe.WorkAmountTotal(null)),
                Dto.Field("workSkill", recipe.workSkill == null ? null : recipe.workSkill.defName),
                Dto.Field("workSpeedStat", recipe.workSpeedStat == null ? null : recipe.workSpeedStat.defName),
                Dto.Field("products", SerializeRecipeProducts(recipe)));

            if (detail != ReadDetail.Summary)
            {
                dto["ingredients"] = SerializeRecipeIngredients(recipe);
            }
            return dto;
        }

        private static object SerializeRecipeProducts(RecipeDef recipe)
        {
            return recipe == null || recipe.products == null
                ? new object[0]
                : recipe.products.Select(product => Dto.Obj(
                    Dto.Field("defName", product.thingDef == null ? null : product.thingDef.defName),
                    Dto.Field("label", ReadUtil.DefLabel(product.thingDef)),
                    Dto.Field("count", product.count))).ToArray();
        }

        private static object SerializeRecipeIngredients(RecipeDef recipe)
        {
            return recipe == null || recipe.ingredients == null
                ? new object[0]
                : recipe.ingredients.Select(ingredient => Dto.Obj(
                    Dto.Field("count", IngredientCountValue(ingredient)),
                    Dto.Field("filterSummary", ingredient.filter == null ? null : ingredient.filter.Summary))).ToArray();
        }

        private static object CurrentlyUsableForBills(IBillGiver giver)
        {
            try
            {
                return giver.CurrentlyUsableForBills();
            }
            catch
            {
                return null;
            }
        }

        private static object UsableForBillsAfterFueling(IBillGiver giver)
        {
            try
            {
                return giver.UsableForBillsAfterFueling();
            }
            catch
            {
                return null;
            }
        }

        private static object IngredientCountValue(IngredientCount ingredient)
        {
            return ingredient.GetBaseCount();
        }

        internal sealed class WorkshopRecord
        {
            public readonly Building Workbench;
            public readonly IBillGiver Giver;

            public WorkshopRecord(Building workbench, IBillGiver giver)
            {
                Workbench = workbench;
                Giver = giver;
            }
        }

        internal sealed class BillRecord
        {
            public readonly Building Workbench;
            public readonly IBillGiver Giver;
            public readonly Bill Bill;

            public BillRecord(Building workbench, IBillGiver giver, Bill bill)
            {
                Workbench = workbench;
                Giver = giver;
                Bill = bill;
            }
        }
    }
}
