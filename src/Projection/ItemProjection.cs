using static Maple2.File.Ingest.Projection.Doc;
using Maple2.File.Ingest.Etf;
using Maple2.Model.Enum;
using Maple2.Model.Metadata;

namespace Maple2.File.Ingest.Projection;

/// <summary>
/// Projects ItemMetadata into the `item:<id>` document consumed by
/// Ms2ex.Storage.Items and its callers.
/// </summary>
public static class ItemProjection {
    public static EtfMap Project(ItemMetadata item, IndividualItemDropTable? individualDrop, ItemBreakTable? breakTable) {
        var doc = new EtfMap();
        doc.Add(A("id"), (long) item.Id);

        // load_slots/1 pattern-matches on slot_names
        doc.Add(A("slot_names"), List(item.SlotNames, slot => (long) slot));

        var limit = new EtfMap();
        limit.Add(A("level"), (long) item.Limit.Level);
        limit.Add(A("gender"), (long) item.Limit.Gender);
        limit.Add(A("job_limits"), List(item.Limit.JobLimits, job => (long) job));
        limit.Add(A("job_recommends"), List(item.Limit.JobRecommends, job => (long) job));
        limit.Add(A("transfer_type"), (long) item.Limit.TransferType);
        limit.Add(A("trade_max_rarity"), (long) item.Limit.TradeMaxRarity);
        // whether npc shops will buy the item back
        limit.Add(A("shop_sell"), item.Limit.ShopSell);
        doc.Add(A("limit"), limit);

        // job filtering in helpers/item_box.ex
        doc.Add(A("jobs"), List(item.Limit.JobLimits, job => (long) job));

        // ms2ex inventory stacking reads a top-level stack_limit
        doc.Add(A("stack_limit"), (long) item.Property.SlotMax);

        var property = new EtfMap();
        property.Add(A("type"), (long) item.Property.Type);
        property.Add(A("subtype"), (long) item.Property.SubType);
        property.Add(A("is_skin"), item.Property.IsSkin);
        property.Add(A("is_fragment"), item.Property.IsFragment);
        property.Add(A("tag"), A(ToSnake(item.Property.Tag.ToString())));
        property.Add(A("ride"), (long) item.Property.Ride);
        property.Add(A("gear_score"), (long) item.Property.GearScore);
        // pets: the npc id the summoned pet renders as (0 for non-pets)
        property.Add(A("pet_id"), (long) item.Property.PetId);
        property.Add(A("tradable_count"), (long) item.Property.TradableCount);
        // per-rarity vendor sell prices; shop sell price formula reads these
        property.Add(A("sell_prices"), List(item.Property.SellPrices, price => price));
        property.Add(A("custom_sell_prices"), List(item.Property.CustomSellPrices, price => price));
        doc.Add(A("property"), property);

        var option = new EtfMap();
        option.Add(A("pick_id"), item.Option == null ? null : (long) item.Option.PickId);
        option.Add(A("static_id"), item.Option == null ? null : (long) item.Option.StaticId);
        option.Add(A("static_type"), item.Option == null ? null : (long) item.Option.StaticType);
        option.Add(A("random_id"), item.Option == null ? null : (long) item.Option.RandomId);
        option.Add(A("constant_id"), item.Option == null ? null : (long) item.Option.ConstantId);
        option.Add(A("level_factor"), item.Option == null ? null : (double) item.Option.LevelFactor);
        doc.Add(A("option"), option);

        doc.Add(A("function_name"), string.IsNullOrEmpty(item.Function?.Name) ? null : item.Function!.Name);
        doc.Add(A("function_param"), ParseParam(item.Function?.Parameters));
        doc.Add(A("function_parameters"), string.IsNullOrEmpty(item.Function?.Parameters) ? null : item.Function!.Parameters);
        doc.Add(A("skill_id"), item.Skill == null ? null : (long) item.Skill.Id);
        doc.Add(A("skill_level"), item.Skill == null ? null : (long) item.Skill.Level);
        doc.Add(A("skill_weapon_id"), item.Skill == null ? null : (long) item.Skill.WeaponId);
        doc.Add(A("skill_weapon_level"), item.Skill == null ? null : (long) item.Skill.WeaponLevel);
        doc.Add(A("additional_effects"), List(item.AdditionalEffects, effect => new EtfMap {
            { A("id"), (long) effect.Id },
            { A("level"), (long) effect.Level },
        }));

        if (item.Music is not null) {
            var music = new EtfMap();
            music.Add(A("play_count"), (long) item.Music.PlayCount);
            music.Add(A("mastery_value"), (long) item.Music.MasteryValue);
            music.Add(A("mastery_value_max"), (long) item.Music.MasteryValueMax);
            music.Add(A("is_custom_note"), item.Music.IsCustomNote);
            music.Add(A("note_length_max"), (long) item.Music.NoteLengthMax);
            music.Add(A("file_name"), item.Music.FileName ?? string.Empty);
            music.Add(A("play_time"), (long) item.Music.PlayTime);
            doc.Add(A("music"), music);
        }

        doc.Add(A("content"), BuildContent(item, individualDrop));

        bool dismantable = breakTable != null && breakTable.Entries.ContainsKey(item.Id);
        doc.Add(A("dismantable?"), dismantable);
        if (dismantable) {
            doc.Add(A("dismantle_rewards"), List(breakTable!.Entries[item.Id], ingredient => {
                var reward = new EtfMap();
                reward.Add(A("item_id"), (long) ingredient.ItemId);
                reward.Add(A("amount"), (long) ingredient.Amount);
                return (object?) reward;
            }));
        } else {
            doc.Add(A("dismantle_rewards"), new List<object?>());
        }

        return doc;
    }

    /// <summary>
    /// Box contents joined from the individual-item-drop table. The join key
    /// comes from the item's function parameters (mirrors Maple2's
    /// ItemBoxManager): OpenItemBox -> param[3], OpenItemBoxWithKey -> param[5],
    /// SelectItemBox -> param[1].
    /// </summary>
    private static List<object?> BuildContent(ItemMetadata item, IndividualItemDropTable? individualDrop) {
        var content = new List<object?>();
        if (individualDrop == null || item.Function == null) {
            return content;
        }

        int? dropId = item.Function.Name switch {
            "OpenItemBox" => ParseParamAt(item.Function.Parameters, 3),
            "OpenItemBoxWithKey" => ParseParamAt(item.Function.Parameters, 5),
            "SelectItemBox" => ParseParamAt(item.Function.Parameters, 1),
            _ => null,
        };

        if (dropId == null || !individualDrop.Entries.TryGetValue(dropId.Value, out Dictionary<byte, IList<IndividualItemDropTable.Entry>>? groups)) {
            return content;
        }

        foreach ((byte group, IList<IndividualItemDropTable.Entry> entries) in groups) {
            foreach (IndividualItemDropTable.Entry entry in entries) {
                var box = new EtfMap();
                box.Add(A("drop_group"), (long) group);
                box.Add(A("smart_drop_rate"), (long) entry.SmartDropRate);
                box.Add(A("id"), entry.ItemIds.Length > 0 ? (long) entry.ItemIds[0] : 0L);
                box.Add(A("id2"), entry.ItemIds.Length > 1 ? (long) entry.ItemIds[1] : 0L);
                box.Add(A("min_amount"), (long) entry.MinCount);
                box.Add(A("max_amount"), (long) entry.MaxCount);
                box.Add(A("rarity"), entry.Rarity.HasValue ? (long) entry.Rarity.Value : 0L);
                box.Add(A("enchant_level"), (long) entry.EnchantLevel);
                content.Add(box);
            }
        }

        return content;
    }

    private static long? ParseParam(string? parameters) =>
        long.TryParse(parameters, out long value) ? value : null;

    private static int? ParseParamAt(string? parameters, int index) {
        if (string.IsNullOrEmpty(parameters)) {
            return null;
        }

        string[] parts = parameters!.Split(',');
        return index < parts.Length && int.TryParse(parts[index], out int value) ? value : null;
    }
}
