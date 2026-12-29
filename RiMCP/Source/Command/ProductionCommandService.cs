using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using RimWorld;
using RiMCP.Bridge;
using RiMCP.Read;
using Verse;

namespace RiMCP.Command
{
    internal static class ProductionCommandService
    {
        private const float MinIngredientSearchRadius = 3f;
        private const float UnlimitedIngredientSearchRadius = 100f;

        public static BridgeResponse SetBill(BridgeRequest request, RouteMatch route)
        {
            string billId = route["id"];
            SetBillBody body = CommandUtil.ReadBody<SetBillBody>(request);
            string mode = NormalizeMode(body.Mode);
            if (mode == "move" && (!body.Position.HasValue || body.Position.Value < 0))
            {
                throw new CommandException(400, "mode=move needs position, 0 or more, counted from the top.");
            }
            if (mode == "move" && HasUpdateFields(body))
            {
                throw new CommandException(400, "mode=move takes position only.");
            }
            if (mode != "move" && body.Position.HasValue)
            {
                throw new CommandException(400, "position is only for mode=move.");
            }
            if (body.IngredientAllowAll == true && body.IngredientDisallowAll == true)
            {
                throw new CommandException(400, "ingredientAllowAll and ingredientDisallowAll cannot both be set.");
            }

            CommandContext context = CommandUtil.ContextFor(body.MapId);
            CommandUtil.RequireMap(context);

            if (mode == "move")
            {
                return MoveBill(context, billId, body);
            }
            // Through a receipt, so a retried delete gets its first result back, not "Bill not found".
            if (mode == "delete")
            {
                RejectUpdateFieldsForDelete(body);
                RequestKey key = RequestKey.For("set_bill", CommandUtil.ValidateRequestId(body.RequestId), context.Map, "delete", billId);
                return CommandReceipts.Once(context, key, () => DeleteBill(context.Map, billId));
            }

            ProductionReadService.BillRecord record = FindBill(context.Map, billId);
            string billName = BillName(record);
            AgentLog.About("Change " + billName, record.Workbench);

            if (!HasUpdateFields(body))
            {
                throw new CommandException(400, "Update mode requires at least one bill field to change.");
            }

            object previousBill = ProductionReadService.SerializeBill(record, ReadDetail.Full);
            BillSnapshot previous = BillSnapshot.From(record.Bill);
            ResolvedBillSettings settings = ResolveBillSettings(record.Bill, body, context.Map);
            List<object> ingredientEntries = ApplyBillSettings(record.Bill, settings);
            BillSnapshot current = BillSnapshot.From(record.Bill);
            bool changed = !previous.Equals(current);
            if (changed)
            {
                AgentLog.Done("Changed " + billName, record.Workbench);
            }
            else
            {
                AgentLog.NoChange(char.ToUpperInvariant(billName[0]) + billName.Substring(1) + " was already so", record.Workbench);
            }

            return CommandEnvelope.Ok(context, changed, Dto.Obj(
                Dto.Field("previousBill", previousBill),
                Dto.Field("bill", ProductionReadService.SerializeBill(record, ReadDetail.Full)),
                Dto.Field("ingredientEntries", ingredientEntries.Count == 0 ? null : ingredientEntries.ToArray()),
                Dto.Field("workshop", SummaryDto.ThingWithPosition(record.Workbench))));
        }

        // The bill list's up and down arrows (BillStack.Reorder), to a place counted from the top.
        private static BridgeResponse MoveBill(CommandContext context, string billId, SetBillBody body)
        {
            ProductionReadService.BillRecord record = FindBill(context.Map, billId);
            string billName = BillName(record);
            AgentLog.About("Move " + billName, record.Workbench);
            BillStack stack = record.Giver.BillStack;
            int from = stack.IndexOf(record.Bill);
            int to = Math.Min(body.Position.Value, stack.Count - 1);
            stack.Reorder(record.Bill, to - from);
            if (to != from)
            {
                AgentLog.Done("Moved " + billName + " to place " + (to + 1) + " of " + stack.Count, record.Workbench);
            }
            else
            {
                AgentLog.NoChange(char.ToUpperInvariant(billName[0]) + billName.Substring(1) + " was already there", record.Workbench);
            }
            return CommandEnvelope.Ok(context, to != from, Dto.Obj(
                Dto.Field("previousPosition", from),
                Dto.Field("bill", ProductionReadService.SerializeBill(record, ReadDetail.Full)),
                Dto.Field("bills", stack.Bills.Select(each => (object)Dto.Obj(Dto.Field("id", each.GetUniqueLoadID()), Dto.Field("label", each.LabelCap.ToString()))).ToArray()),
                Dto.Field("workshop", SummaryDto.ThingWithPosition(record.Workbench))));
        }

        public static BridgeResponse AddBillToWorkshop(BridgeRequest request, RouteMatch route)
        {
            string workshopId = route["workshopId"];
            AddBillToWorkshopBody body = CommandUtil.ReadBody<AddBillToWorkshopBody>(request);
            if (string.IsNullOrWhiteSpace(body.RecipeDefName))
            {
                throw new CommandException(400, "Missing required field 'recipeDefName'.");
            }
            string requestId = CommandUtil.ValidateRequestId(body.RequestId);

            CommandContext context = CommandUtil.ContextFor(body.MapId);
            CommandUtil.RequireMap(context);
            // Adding is not idempotent, as the same recipe can have several bills, so a retry with the
            // same requestId returns the bill it added instead of adding another.
            RequestKey key = RequestKey.For("add_bill_to_workshop", requestId, context.Map, workshopId, body.RecipeDefName,
                body.Suspended, body.RepeatModeDefName, body.RepeatCount, body.TargetCount, body.PauseWhenSatisfied, body.UnpauseWhenYouHave,
                body.IngredientSearchRadius, body.AllowedSkillMin, body.AllowedSkillMax, body.StoreModeDefName, body.StoreZoneId, body.ExtraKey());
            return CommandReceipts.Once(context, key, () => AddBill(context.Map, workshopId, body));
        }

        private static CommandResult AddBill(Map map, string workshopId, AddBillToWorkshopBody body)
        {
            ProductionReadService.WorkshopRecord workshop = ProductionReadService.FindWorkshop(map, workshopId);
            if (workshop == null)
            {
                throw new CommandException(404, "Workshop not found.");
            }
            AgentLog.About("Add a bill at " + AgentLog.Name(workshop.Workbench), workshop.Workbench);

            RecipeDef recipe = DefDatabase<RecipeDef>.GetNamedSilentFail(body.RecipeDefName);
            if (recipe == null)
            {
                throw new CommandException(404, "Recipe not found.");
            }
            if (!RecipeAvailableAtWorkshop(workshop.Workbench.def, recipe) || !recipe.AvailableOnNow(workshop.Workbench))
            {
                throw new CommandException(409, "Recipe is not available at this workshop.");
            }
            // ITab_Bills hides Add bill once the stack is full.
            if (workshop.Giver.BillStack.Count >= BillStack.MaxCount)
            {
                throw new CommandException(409, "Workshop already has the maximum of " + BillStack.MaxCount + " bills.");
            }

            Bill bill = BillUtility.MakeNewBill(recipe, null);
            ResolvedBillSettings settings = ResolveBillSettings(bill, body, map);
            workshop.Giver.BillStack.AddBill(bill);
            List<object> ingredientEntries;
            try
            {
                // A worker can only be checked once the bill is on a workbench; if the window
                // would refuse them, the bill is taken off again so nothing changes.
                ingredientEntries = ApplyBillSettings(bill, settings);
            }
            catch (CommandException)
            {
                workshop.Giver.BillStack.Delete(bill);
                throw;
            }

            ProductionReadService.BillRecord record = new ProductionReadService.BillRecord(workshop.Workbench, workshop.Giver, bill);
            AgentLog.Done("Added the bill '" + bill.LabelCap + "' at " + AgentLog.Name(workshop.Workbench), workshop.Workbench);
            return new CommandResult(true, Dto.Obj(
                Dto.Field("bill", ProductionReadService.SerializeBill(record, ReadDetail.Full)),
                Dto.Field("ingredientEntries", ingredientEntries.Count == 0 ? null : ingredientEntries.ToArray()),
                Dto.Field("workshop", SummaryDto.ThingWithPosition(workshop.Workbench))));
        }

        private static ResolvedBillSettings ResolveBillSettings(Bill bill, BillSettingsBody body, Map map)
        {
            ResolvedBillSettings settings = new ResolvedBillSettings();
            if (body.Suspended.HasValue)
            {
                settings.HasSuspended = true;
                settings.Suspended = body.Suspended.Value;
            }
            if (body.IngredientSearchRadius.HasValue)
            {
                float radius = body.IngredientSearchRadius.Value;
                if (float.IsNaN(radius) || float.IsInfinity(radius) || radius < MinIngredientSearchRadius || radius > Bill.MaxIngredientSearchRadius)
                {
                    throw new CommandException(400, "Ingredient search radius must be between " + MinIngredientSearchRadius + " and " + Bill.MaxIngredientSearchRadius + "; " + UnlimitedIngredientSearchRadius + " or more means unlimited.");
                }
                // Dialog_BillConfig's slider stops at 100 and stores anything from there up as unlimited.
                if (radius >= UnlimitedIngredientSearchRadius)
                {
                    radius = Bill.MaxIngredientSearchRadius;
                }
                settings.HasIngredientSearchRadius = true;
                settings.IngredientSearchRadius = radius;
            }
            if (body.AllowedSkillMin.HasValue || body.AllowedSkillMax.HasValue)
            {
                if (!body.AllowedSkillMin.HasValue || !body.AllowedSkillMax.HasValue)
                {
                    throw new CommandException(400, "Fields 'allowedSkillMin' and 'allowedSkillMax' must be supplied together.");
                }
                int min = body.AllowedSkillMin.Value;
                int max = body.AllowedSkillMax.Value;
                if (min < 0 || min > 20 || max < 0 || max > 20 || min > max)
                {
                    throw new CommandException(400, "Allowed skill range must be within 0..20 and min must be less than or equal to max.");
                }
                settings.HasAllowedSkillRange = true;
                settings.AllowedSkillMin = min;
                settings.AllowedSkillMax = max;
            }
            if (!string.IsNullOrWhiteSpace(body.StoreModeDefName))
            {
                settings.StoreMode = ResolveStoreMode(body.StoreModeDefName);
                settings.StoreZone = ResolveStoreZone(bill, map, settings.StoreMode, body.StoreZoneId);
            }
            else if (!string.IsNullOrWhiteSpace(body.StoreZoneId))
            {
                throw new CommandException(400, "Field 'storeZoneId' requires storeModeDefName SpecificStockpile.");
            }

            if (body.IngredientAllowAll == true && body.IngredientDisallowAll == true)
            {
                throw new CommandException(400, "ingredientAllowAll and ingredientDisallowAll cannot both be set.");
            }
            settings.IngredientAllowAll = body.IngredientAllowAll == true;
            settings.IngredientDisallowAll = body.IngredientDisallowAll == true;
            settings.IngredientAllow = body.IngredientAllow ?? new string[0];
            settings.IngredientDisallow = body.IngredientDisallow ?? new string[0];
            if (!string.IsNullOrWhiteSpace(body.Worker))
            {
                settings.Worker = ResolveWorker(bill, body.Worker.Trim(), map);
            }

            if (HasProductionFields(body))
            {
                Bill_Production production = bill as Bill_Production;
                if (production == null)
                {
                    throw new CommandException(409, "Production-only fields require a production bill.");
                }
                ResolveProductionSettings(production, body, settings, map);
            }
            return settings;
        }

        private static void ResolveProductionSettings(Bill_Production bill, BillSettingsBody body, ResolvedBillSettings settings, Map map)
        {
            if (!string.IsNullOrWhiteSpace(body.RepeatModeDefName))
            {
                settings.RepeatMode = ResolveRepeatMode(body.RepeatModeDefName);
                if (settings.RepeatMode == BillRepeatModeDefOf.TargetCount && !bill.recipe.WorkerCounter.CanCountProducts(bill))
                {
                    throw new CommandException(409, "Recipe does not support target-count bills.");
                }
            }
            if (body.RepeatCount.HasValue)
            {
                settings.HasRepeatCount = true;
                settings.RepeatCount = RequirePositive(body.RepeatCount.Value, "repeatCount");
            }
            if (body.TargetCount.HasValue)
            {
                settings.HasTargetCount = true;
                settings.TargetCount = RequirePositive(body.TargetCount.Value, "targetCount");
            }
            if (body.PauseWhenSatisfied.HasValue)
            {
                settings.HasPauseWhenSatisfied = true;
                settings.PauseWhenSatisfied = body.PauseWhenSatisfied.Value;
            }
            if (HasCountingFields(body))
            {
                ResolveCounting(bill, body, settings, map);
            }
            if (body.UnpauseWhenYouHave.HasValue)
            {
                int unpause = body.UnpauseWhenYouHave.Value;
                int target = settings.HasTargetCount ? settings.TargetCount : bill.targetCount;
                if (unpause < 0 || unpause >= target)
                {
                    throw new CommandException(400, "Field 'unpauseWhenYouHave' must be from 0 to targetCount - 1 (" + (target - 1) + ").");
                }
                settings.HasUnpauseWhenYouHave = true;
                settings.UnpauseWhenYouHave = unpause;
            }
        }

        // The bill window's worker menu (Dialog_BillConfig.GeneratePawnRestrictionOptions): anyone,
        // any slave (Ideology), any mech or any non-mech (Biotech), or one colonist from the game's
        // own list for the bill (BillDialogUtility), which greys out a pawn who never does the work.
        private static Action<Bill> ResolveWorker(Bill bill, string worker, Map map)
        {
            switch (worker.ToLowerInvariant())
            {
                case "anyone":
                    return each => each.SetAnyPawnRestriction();
                case "anyslave":
                    if (!ModsConfig.IdeologyActive)
                    {
                        throw new CommandException(409, "anySlave needs the Ideology DLC.");
                    }
                    return each => each.SetAnySlaveRestriction();
                case "anymech":
                    if (!ModsConfig.BiotechActive || !MechWorkUtility.AnyWorkMechCouldDo(bill.recipe))
                    {
                        throw new CommandException(409, ModsConfig.BiotechActive ? "No mechanoid can do this bill's work." : "anyMech needs the Biotech DLC.");
                    }
                    return each => each.SetAnyMechRestriction();
                case "anynonmech":
                    if (!ModsConfig.BiotechActive)
                    {
                        throw new CommandException(409, "anyNonMech needs the Biotech DLC.");
                    }
                    return each => each.SetAnyNonMechRestriction();
            }
            Pawn pawn = PawnReadService.FindPawn(map, worker);
            if (pawn == null)
            {
                throw new CommandException(404, "Worker not found: give a colonist id, or anyone, anySlave, anyMech, or anyNonMech.");
            }
            if (bill.billStack == null)
            {
                // A bill being added has no workbench yet; it is checked once added.
                return each => SetWorker(each, pawn);
            }
            CheckWorker(bill, pawn);
            return each => SetWorker(each, pawn);
        }

        private static void SetWorker(Bill bill, Pawn pawn)
        {
            CheckWorker(bill, pawn);
            bill.SetPawnRestriction(pawn);
        }

        private static void CheckWorker(Bill bill, Pawn pawn)
        {
            Widgets.DropdownMenuElement<Pawn> element = BillDialogUtility.GetPawnRestrictionOptionsForBill(bill, null).FirstOrDefault(each => each.payload == pawn);
            if (element.option == null)
            {
                throw new CommandException(409, pawn.LabelShortCap + " is not offered as a worker for this bill.");
            }
            if (element.option.Disabled)
            {
                throw new CommandException(409, "The bill window greys out " + element.option.Label.StripTags() + ".");
            }
        }

        // What a target-count bill counts (the bill window's counting options), only for bills
        // whose products the game can count.
        private static void ResolveCounting(Bill bill, BillSettingsBody body, ResolvedBillSettings settings, Map map)
        {
            Bill_Production production = bill as Bill_Production;
            if (production == null || !production.recipe.WorkerCounter.CanCountProducts(production))
            {
                throw new CommandException(409, "This bill's products cannot be counted, so it has no counting options.");
            }
            if (body.CountHitPointsMin.HasValue != body.CountHitPointsMax.HasValue)
            {
                throw new CommandException(400, "countHitPointsMin and countHitPointsMax must be given together.");
            }
            if (body.CountHitPointsMin.HasValue)
            {
                float min = body.CountHitPointsMin.Value, max = body.CountHitPointsMax.Value;
                if (min < 0f || max > 1f || min > max)
                {
                    throw new CommandException(400, "countHitPointsMin and countHitPointsMax are fractions from 0 to 1, min not above max.");
                }
                settings.HitPoints = new FloatRange(min, max);
            }
            if ((body.CountQualityMin == null) != (body.CountQualityMax == null))
            {
                throw new CommandException(400, "countQualityMin and countQualityMax must be given together.");
            }
            if (body.CountQualityMin != null)
            {
                QualityCategory min = ParseQuality(body.CountQualityMin, "countQualityMin");
                QualityCategory max = ParseQuality(body.CountQualityMax, "countQualityMax");
                if (min > max)
                {
                    throw new CommandException(400, "countQualityMin must not be above countQualityMax.");
                }
                settings.Quality = new QualityRange(min, max);
            }
            settings.CountEquipped = body.CountEquipped;
            settings.CountTainted = body.CountTainted;
            settings.LimitToAllowedStuff = body.CountLimitToAllowedStuff;
            if (body.CountZoneId != null)
            {
                settings.HasCountZone = true;
                if (!string.Equals(body.CountZoneId.Trim(), "everywhere", StringComparison.OrdinalIgnoreCase))
                {
                    Zone_Stockpile stockpile = ZoneReadService.FindStockpile(map, body.CountZoneId.Trim());
                    if (stockpile == null)
                    {
                        throw new CommandException(404, "Stockpile zone not found; give a stockpile id from list_zones, or everywhere.");
                    }
                    settings.CountZone = stockpile.GetSlotGroup();
                }
            }
        }

        private static QualityCategory ParseQuality(string value, string field)
        {
            string name = Enum.GetNames(typeof(QualityCategory)).FirstOrDefault(each => string.Equals(each, value.Trim(), StringComparison.OrdinalIgnoreCase));
            if (name == null)
            {
                throw new CommandException(400, "Field '" + field + "' must be one of: " + string.Join(", ", Enum.GetNames(typeof(QualityCategory))) + ".");
            }
            return (QualityCategory)Enum.Parse(typeof(QualityCategory), name);
        }

        private static List<object> ApplyBillSettings(Bill bill, ResolvedBillSettings settings)
        {
            List<object> entries = new List<object>();
            if (settings.HasSuspended)
            {
                bill.suspended = settings.Suspended;
            }
            if (settings.HasIngredientSearchRadius)
            {
                bill.ingredientSearchRadius = settings.IngredientSearchRadius;
            }
            if (settings.HasAllowedSkillRange)
            {
                bill.allowedSkillRange = new IntRange(settings.AllowedSkillMin, settings.AllowedSkillMax);
            }
            if (settings.StoreMode != null)
            {
                bill.SetStoreMode(settings.StoreMode, settings.StoreZone);
            }

            // The ingredient filter, as set_storage edits a stockpile, within what the recipe can use.
            ThingFilter limit = bill.recipe.fixedIngredientFilter;
            if (settings.IngredientAllowAll)
            {
                ZoneCommandService.ChangeItemsOnly(bill.ingredientFilter, filter => filter.SetAllowAll(limit));
            }
            if (settings.IngredientDisallowAll)
            {
                ZoneCommandService.ChangeItemsOnly(bill.ingredientFilter, filter => filter.SetDisallowAll());
            }
            foreach (string name in settings.IngredientAllow)
            {
                ZoneCommandService.ApplyEntry(bill.ingredientFilter, limit, name, true, entries);
            }
            foreach (string name in settings.IngredientDisallow)
            {
                ZoneCommandService.ApplyEntry(bill.ingredientFilter, limit, name, false, entries);
            }
            if (settings.Worker != null)
            {
                settings.Worker(bill);
            }

            Bill_Production production = bill as Bill_Production;
            if (production != null)
            {
                ApplyProductionSettings(production, settings);
            }
            return entries;
        }

        private static void ApplyProductionSettings(Bill_Production bill, ResolvedBillSettings settings)
        {
            if (settings.RepeatMode != null)
            {
                bill.repeatMode = settings.RepeatMode;
            }
            if (settings.HasRepeatCount)
            {
                bill.repeatCount = settings.RepeatCount;
            }
            if (settings.HasTargetCount)
            {
                int previousTarget = bill.targetCount;
                bill.targetCount = settings.TargetCount;
                if (!settings.HasUnpauseWhenYouHave)
                {
                    // Dialog_BillConfig moves the unpause threshold along with the target.
                    bill.unpauseWhenYouHave = Math.Max(0, Math.Min(bill.unpauseWhenYouHave + (bill.targetCount - previousTarget), bill.targetCount - 1));
                }
            }
            if (settings.HasPauseWhenSatisfied)
            {
                bill.pauseWhenSatisfied = settings.PauseWhenSatisfied;
            }
            if (settings.HasUnpauseWhenYouHave)
            {
                bill.unpauseWhenYouHave = settings.UnpauseWhenYouHave;
            }
            if (settings.HitPoints.HasValue)
            {
                bill.hpRange = settings.HitPoints.Value;
            }
            if (settings.Quality.HasValue)
            {
                bill.qualityRange = settings.Quality.Value;
            }
            if (settings.CountEquipped.HasValue)
            {
                bill.includeEquipped = settings.CountEquipped.Value;
            }
            if (settings.CountTainted.HasValue)
            {
                bill.includeTainted = settings.CountTainted.Value;
            }
            if (settings.LimitToAllowedStuff.HasValue)
            {
                bill.limitToAllowedStuff = settings.LimitToAllowedStuff.Value;
            }
            if (settings.HasCountZone)
            {
                bill.SetIncludeGroup(settings.CountZone);
            }
        }

        private static BillRepeatModeDef ResolveRepeatMode(string defName)
        {
            BillRepeatModeDef def = DefDatabase<BillRepeatModeDef>.GetNamedSilentFail(defName);
            if (def == null)
            {
                throw new CommandException(404, "Bill repeat mode not found.");
            }
            return def;
        }

        private static BillStoreModeDef ResolveStoreMode(string defName)
        {
            BillStoreModeDef def = DefDatabase<BillStoreModeDef>.GetNamedSilentFail(defName);
            if (def == null)
            {
                throw new CommandException(404, "Bill store mode not found.");
            }
            return def;
        }

        private static ISlotGroup ResolveStoreZone(Bill bill, Map map, BillStoreModeDef storeMode, string storeZoneId)
        {
            if (storeMode == BillStoreModeDefOf.SpecificStockpile)
            {
                if (string.IsNullOrWhiteSpace(storeZoneId))
                {
                    throw new CommandException(400, "Field 'storeZoneId' is required when storeModeDefName is SpecificStockpile.");
                }

                Zone_Stockpile stockpile = ZoneReadService.FindStockpile(map, storeZoneId);
                if (stockpile == null)
                {
                    throw new CommandException(404, "Stockpile zone not found.");
                }
                ISlotGroupParent parent = stockpile as ISlotGroupParent;
                ISlotGroup slotGroup = parent == null ? null : parent.GetSlotGroup();
                if (slotGroup == null)
                {
                    throw new CommandException(409, "Stockpile zone has no slot group.");
                }
                // Dialog_BillConfig lists these stockpiles as incompatible and disables them.
                Bill_Production production = bill as Bill_Production;
                if (production != null && !production.recipe.WorkerCounter.CanPossiblyStore(production, slotGroup))
                {
                    throw new CommandException(409, "Stockpile zone does not accept this bill's products.");
                }
                return slotGroup;
            }

            if (!string.IsNullOrWhiteSpace(storeZoneId))
            {
                throw new CommandException(400, "Field 'storeZoneId' can only be used with storeModeDefName SpecificStockpile.");
            }
            return null;
        }

        private static int RequirePositive(int value, string fieldName)
        {
            if (value <= 0)
            {
                throw new CommandException(400, "Field '" + fieldName + "' must be positive.");
            }
            return value;
        }

        private static bool RecipeAvailableAtWorkshop(ThingDef workbenchDef, RecipeDef recipe)
        {
            foreach (RecipeDef available in ProductionReadService.AvailableRecipes(workbenchDef))
            {
                if (available == recipe)
                {
                    return true;
                }
            }
            return false;
        }

        private static ProductionReadService.BillRecord FindBill(Map map, string billId)
        {
            ProductionReadService.BillRecord record = ProductionReadService.FindBill(map, billId);
            if (record == null)
            {
                throw new CommandException(404, "Bill not found.");
            }
            return record;
        }

        private static string BillName(ProductionReadService.BillRecord record)
        {
            return "the bill '" + record.Bill.LabelCap + "' at " + AgentLog.Name(record.Workbench);
        }

        private static CommandResult DeleteBill(Map map, string billId)
        {
            ProductionReadService.BillRecord record = FindBill(map, billId);
            string billName = BillName(record);
            AgentLog.About("Delete " + billName, record.Workbench);
            object deletedBill = ProductionReadService.SerializeBill(record, ReadDetail.Full);
            record.Giver.BillStack.Delete(record.Bill);
            AgentLog.Done("Deleted " + billName, record.Workbench);
            return new CommandResult(true, Dto.Obj(
                Dto.Field("deleted", true),
                Dto.Field("bill", deletedBill),
                Dto.Field("workshop", SummaryDto.ThingWithPosition(record.Workbench))));
        }

        private static string NormalizeMode(string mode)
        {
            if (string.IsNullOrWhiteSpace(mode))
            {
                throw new CommandException(400, "Missing required field 'mode'.");
            }
            string normalized = mode.Trim().ToLowerInvariant();
            if (normalized != "update" && normalized != "delete" && normalized != "move")
            {
                throw new CommandException(400, "Mode must be update, delete, or move.");
            }
            return normalized;
        }

        private static bool HasUpdateFields(BillSettingsBody body)
        {
            return body.Suspended.HasValue ||
                   !string.IsNullOrWhiteSpace(body.RepeatModeDefName) ||
                   body.RepeatCount.HasValue ||
                   body.TargetCount.HasValue ||
                   body.PauseWhenSatisfied.HasValue ||
                   body.UnpauseWhenYouHave.HasValue ||
                   body.IngredientSearchRadius.HasValue ||
                   body.AllowedSkillMin.HasValue ||
                   body.AllowedSkillMax.HasValue ||
                   !string.IsNullOrWhiteSpace(body.StoreModeDefName) ||
                   !string.IsNullOrWhiteSpace(body.StoreZoneId) ||
                   body.IngredientAllowAll.HasValue ||
                   body.IngredientDisallowAll.HasValue ||
                   (body.IngredientAllow != null && body.IngredientAllow.Length > 0) ||
                   (body.IngredientDisallow != null && body.IngredientDisallow.Length > 0) ||
                   !string.IsNullOrWhiteSpace(body.Worker) ||
                   HasCountingFields(body);
        }

        private static bool HasCountingFields(BillSettingsBody body)
        {
            return body.CountEquipped.HasValue ||
                   body.CountTainted.HasValue ||
                   body.CountHitPointsMin.HasValue ||
                   body.CountHitPointsMax.HasValue ||
                   body.CountQualityMin != null ||
                   body.CountQualityMax != null ||
                   body.CountLimitToAllowedStuff.HasValue ||
                   body.CountZoneId != null;
        }

        private static bool HasProductionFields(BillSettingsBody body)
        {
            return !string.IsNullOrWhiteSpace(body.RepeatModeDefName) ||
                   body.RepeatCount.HasValue ||
                   body.TargetCount.HasValue ||
                   body.PauseWhenSatisfied.HasValue ||
                   body.UnpauseWhenYouHave.HasValue ||
                   HasCountingFields(body);
        }

        private static void RejectUpdateFieldsForDelete(BillSettingsBody body)
        {
            if (HasUpdateFields(body))
            {
                throw new CommandException(400, "Delete mode cannot include update fields.");
            }
        }

        private sealed class BillSnapshot
        {
            private bool suspended;
            private float ingredientSearchRadius;
            private int allowedSkillMin;
            private int allowedSkillMax;
            private string storeMode;
            private ISlotGroup storeZone;
            private string repeatMode;
            private int repeatCount;
            private int targetCount;
            private bool pauseWhenSatisfied;
            private int unpauseWhenYouHave;
            private string extra;

            public static BillSnapshot From(Bill bill)
            {
                Bill_Production production = bill as Bill_Production;
                BillStoreModeDef storeMode = bill.GetStoreMode();
                return new BillSnapshot
                {
                    suspended = bill.suspended,
                    ingredientSearchRadius = bill.ingredientSearchRadius,
                    allowedSkillMin = bill.allowedSkillRange.min,
                    allowedSkillMax = bill.allowedSkillRange.max,
                    storeMode = storeMode == null ? null : storeMode.defName,
                    storeZone = bill.GetSlotGroup(),
                    repeatMode = production == null || production.repeatMode == null ? null : production.repeatMode.defName,
                    repeatCount = production == null ? 0 : production.repeatCount,
                    targetCount = production == null ? 0 : production.targetCount,
                    pauseWhenSatisfied = production != null && production.pauseWhenSatisfied,
                    unpauseWhenYouHave = production == null ? 0 : production.unpauseWhenYouHave,
                    extra = ProductionReadService.BillConfigKey(bill)
                };
            }

            public bool Equals(BillSnapshot other)
            {
                return other != null &&
                       suspended == other.suspended &&
                       ingredientSearchRadius == other.ingredientSearchRadius &&
                       allowedSkillMin == other.allowedSkillMin &&
                       allowedSkillMax == other.allowedSkillMax &&
                       storeMode == other.storeMode &&
                       storeZone == other.storeZone &&
                       repeatMode == other.repeatMode &&
                       repeatCount == other.repeatCount &&
                       targetCount == other.targetCount &&
                       pauseWhenSatisfied == other.pauseWhenSatisfied &&
                       unpauseWhenYouHave == other.unpauseWhenYouHave &&
                       extra == other.extra;
            }
        }

        private sealed class ResolvedBillSettings
        {
            public bool HasSuspended;
            public bool Suspended;
            public bool HasIngredientSearchRadius;
            public float IngredientSearchRadius;
            public bool HasAllowedSkillRange;
            public int AllowedSkillMin;
            public int AllowedSkillMax;
            public BillStoreModeDef StoreMode;
            public ISlotGroup StoreZone;
            public BillRepeatModeDef RepeatMode;
            public bool HasRepeatCount;
            public int RepeatCount;
            public bool HasTargetCount;
            public int TargetCount;
            public bool HasPauseWhenSatisfied;
            public bool PauseWhenSatisfied;
            public bool HasUnpauseWhenYouHave;
            public int UnpauseWhenYouHave;
            public bool IngredientAllowAll;
            public bool IngredientDisallowAll;
            public string[] IngredientAllow = new string[0];
            public string[] IngredientDisallow = new string[0];
            public Action<Bill> Worker;
            public FloatRange? HitPoints;
            public QualityRange? Quality;
            public bool? CountEquipped;
            public bool? CountTainted;
            public bool? LimitToAllowedStuff;
            public bool HasCountZone;
            public ISlotGroup CountZone;
        }

        [DataContract]
        private class BillSettingsBody
        {
            [DataMember(Name = "mapId")]
            public string MapId { get; set; }

            [DataMember(Name = "suspended")]
            public bool? Suspended { get; set; }

            [DataMember(Name = "repeatModeDefName")]
            public string RepeatModeDefName { get; set; }

            [DataMember(Name = "repeatCount")]
            public int? RepeatCount { get; set; }

            [DataMember(Name = "targetCount")]
            public int? TargetCount { get; set; }

            [DataMember(Name = "pauseWhenSatisfied")]
            public bool? PauseWhenSatisfied { get; set; }

            [DataMember(Name = "unpauseWhenYouHave")]
            public int? UnpauseWhenYouHave { get; set; }

            [DataMember(Name = "ingredientSearchRadius")]
            public float? IngredientSearchRadius { get; set; }

            [DataMember(Name = "allowedSkillMin")]
            public int? AllowedSkillMin { get; set; }

            [DataMember(Name = "allowedSkillMax")]
            public int? AllowedSkillMax { get; set; }

            [DataMember(Name = "storeModeDefName")]
            public string StoreModeDefName { get; set; }

            [DataMember(Name = "storeZoneId")]
            public string StoreZoneId { get; set; }

            [DataMember(Name = "ingredientAllowAll")]
            public bool? IngredientAllowAll { get; set; }

            [DataMember(Name = "ingredientDisallowAll")]
            public bool? IngredientDisallowAll { get; set; }

            [DataMember(Name = "ingredientAllow")]
            public string[] IngredientAllow { get; set; }

            [DataMember(Name = "ingredientDisallow")]
            public string[] IngredientDisallow { get; set; }

            [DataMember(Name = "worker")]
            public string Worker { get; set; }

            [DataMember(Name = "countEquipped")]
            public bool? CountEquipped { get; set; }

            [DataMember(Name = "countTainted")]
            public bool? CountTainted { get; set; }

            [DataMember(Name = "countHitPointsMin")]
            public float? CountHitPointsMin { get; set; }

            [DataMember(Name = "countHitPointsMax")]
            public float? CountHitPointsMax { get; set; }

            [DataMember(Name = "countQualityMin")]
            public string CountQualityMin { get; set; }

            [DataMember(Name = "countQualityMax")]
            public string CountQualityMax { get; set; }

            [DataMember(Name = "countLimitToAllowedStuff")]
            public bool? CountLimitToAllowedStuff { get; set; }

            [DataMember(Name = "countZoneId")]
            public string CountZoneId { get; set; }

            public string ExtraKey()
            {
                return string.Join("|", new object[]
                {
                    IngredientAllowAll, IngredientDisallowAll,
                    IngredientAllow == null ? null : string.Join(",", IngredientAllow),
                    IngredientDisallow == null ? null : string.Join(",", IngredientDisallow),
                    Worker, CountEquipped, CountTainted, CountHitPointsMin, CountHitPointsMax,
                    CountQualityMin, CountQualityMax, CountLimitToAllowedStuff, CountZoneId
                }.Select(each => each == null ? "" : each.ToString()).ToArray());
            }
        }

        [DataContract]
        private sealed class SetBillBody : BillSettingsBody
        {
            [DataMember(Name = "mode")]
            public string Mode { get; set; }

            [DataMember(Name = "position")]
            public int? Position { get; set; }

            [DataMember(Name = "requestId")]
            public string RequestId { get; set; }
        }

        [DataContract]
        private sealed class AddBillToWorkshopBody : BillSettingsBody
        {
            [DataMember(Name = "recipeDefName")]
            public string RecipeDefName { get; set; }

            [DataMember(Name = "requestId")]
            public string RequestId { get; set; }
        }
    }
}
