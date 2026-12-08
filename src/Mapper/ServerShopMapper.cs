using Maple2.Database.Extensions;
using Maple2.File.Ingest.Etf;
using Maple2.File.IO;
using Maple2.File.Parser;
using Maple2.File.Parser.Xml.Table.Server;
using static Maple2.File.Ingest.Projection.Doc;

namespace Maple2.File.Ingest.Mapper;

/// <summary>
/// Projects the vendor shop tables (Server.m2d table/Server/shop_game_info.xml
/// and shop_game.xml) into the `server.shop.xml` (shop metadata per shop id)
/// and `server.shopitem.xml` (stock entries per shop id) documents consumed by
/// Ms2ex.Storage.Tables.Shop and the shop manager.
/// </summary>
public sealed class ServerShopMapper {
    private readonly ServerTableParser parser;

    public ServerShopMapper(M2dReader xmlReader) {
        parser = new ServerTableParser(xmlReader);
    }

    public EtfMap Shop() {
        var shops = new EtfMap();

        foreach ((int shopId, ShopGameInfo info) in parser.ParseShopGameInfo()) {
            var restock = new EtfMap {
                { A("reset_type"), info.resetType },
                { A("currency_type"), info.resetPaymentType },
                // shop_game_info has no separate excess currency; restock price
                // tiers escalate to the shop's currency on the game server
                { A("excess_currency_type"), info.resetPaymentType },
                { A("min_item_count"), info.resetListMin },
                { A("max_item_count"), info.resetListMax },
                { A("price"), info.resetPrice },
                { A("enable_price_multiplier"), false },
                { A("disable_instant_restock"), info.resetButtonHide },
                { A("account_wide"), info.resetByAccount },
            };

            shops.Add(shopId, new EtfMap {
                { A("id"), info.shopID },
                { A("category_id"), info.categoryID },
                { A("name"), info.iconName },
                { A("frame_type"), (long) info.uiFrameType },
                { A("display_only_usable"), info.showOnlyUsableItem },
                { A("hide_stats"), info.hideOptionInfo },
                { A("display_probability"), info.showProbInfo },
                { A("is_only_sell"), info.isOnlySell },
                { A("open_wallet"), info.isOpenTokenPocket },
                // not present in the table
                { A("display_new"), false },
                { A("disable_display_order_sort"), info.disableDisplayOrderSort },
                { A("restock_time"), ParseFixedTime(info.resetFixedTime) },
                { A("enable_reset"), info.resetEnable },
                { A("restock"), restock },
            });
        }

        return shops;
    }

    public EtfMap ShopItems() {
        var shops = new EtfMap();

        foreach ((int shopId, ShopGame shop) in parser.ParseShopGame()) {
            var items = new EtfMap();

            foreach (ShopGame.Item item in shop.item) {
                items.Add(item.sn, new EtfMap {
                    { A("id"), item.sn },
                    { A("shop_id"), shop.shopID },
                    { A("item_id"), item.id },
                    { A("rarity"), (long) item.grade },
                    { A("cost"), Cost(item) },
                    { A("sell_count"), item.sellCount },
                    { A("category"), item.category },
                    { A("requirements"), Requirements(item) },
                    { A("restricted_buy"), RestrictedBuy(item) },
                    { A("sell_unit"), item.sellUnit },
                    { A("label"), (long) item.frameType },
                    { A("icon_tag"), item.paymentIconTag },
                    { A("wear_for_preview"), item.wearForPreview },
                    { A("random_option"), item.randomOption },
                    { A("probability"), item.prob },
                    { A("is_premium_item"), item.premiumItem },
                });
            }

            shops.Add(shop.shopID, items);
        }

        return shops;
    }

    private static EtfMap Cost(ShopGame.Item item) {
        return new EtfMap {
            { A("type"), (long) item.paymentType },
            { A("item_id"), item.paymentItemID },
            { A("amount"), item.price },
            { A("sale_amount"), 0L },
        };
    }

    private static EtfMap Requirements(ShopGame.Item item) {
        (long achievementId, long achievementRank) = ParseAchievement(item.requireAchieve);
        (long championshipRank, long championshipJoinCount) = ParseChampionship(item.requireChampionshipInfo);
        (long guildNpcType, long guildNpcLevel) = ParseGuildNpc(item.requireGuildNpc);

        return new EtfMap {
            { A("guild_trophy"), item.requireGuildTrophy },
            { A("achievement"), new EtfMap {
                { A("id"), achievementId },
                { A("rank"), achievementRank },
            } },
            { A("championship"), new EtfMap {
                { A("rank"), championshipRank },
                { A("join_count"), championshipJoinCount },
            } },
            { A("guild_npc"), new EtfMap {
                { A("type"), guildNpcType },
                { A("level"), guildNpcLevel },
            } },
            { A("quest_alliance"), new EtfMap {
                { A("type"), Alliance(item.requireAlliance) },
                { A("grade"), (long) item.requireAllianceGrade },
            } },
        };
    }

    private static EtfMap? RestrictedBuy(ShopGame.Item item) {
        if (string.IsNullOrEmpty(item.startDate) || string.IsNullOrEmpty(item.endDate)) {
            return null;
        }

        var timeRanges = new List<object?>();
        foreach (string partTime in item.partTime) {
            (TimeSpan start, TimeSpan end) = ParsePartTime(partTime);
            // seconds of day (12:20 AM -> 1200)
            timeRanges.Add(new EtfMap {
                { A("start"), (long) start.TotalSeconds },
                { A("end"), (long) end.TotalSeconds },
            });
        }

        var days = new List<object?>();
        foreach (DayOfWeek day in item.dayOfWeek) {
            days.Add((long) day);
        }

        return new EtfMap {
            { A("start_time"), ParseTime(item.startDate, "yyyy-MM-dd-HH-mm") },
            { A("end_time"), ParseTime(item.endDate, "yyyy-MM-dd-HH-mm-ss") },
            { A("time_ranges"), timeRanges },
            { A("days"), days },
        };
    }

    private static (long, long) ParseAchievement(string requireAchieve) {
        if (string.IsNullOrEmpty(requireAchieve)) {
            return (0, 0);
        }

        string[] parts = requireAchieve.Split(",");
        if (parts.Length != 2) {
            return (0, 0);
        }

        long id = long.TryParse(parts[0], out long parsedId) ? parsedId : 0;
        long rank = long.TryParse(parts[1], out long parsedRank) ? parsedRank : 1;
        return (id, rank);
    }

    private static (long, long) ParseChampionship(int[] info) {
        if (info.Length != 2) {
            return (0, 0);
        }

        return (info[0], info[1]);
    }

    private static (long, long) ParseGuildNpc(string[] requireGuildNpc) {
        if (requireGuildNpc.Length != 2) {
            return (0, 0);
        }

        long type = requireGuildNpc[0] switch {
            "goods" => 2,
            "equip" => 1,
            "gemstone" => 3,
            "itemMerge" => 4,
            "music" => 5,
            "quest" => 6,
            _ => 0,
        };

        long level = short.TryParse(requireGuildNpc[1], out short parsed) ? parsed : 0;
        return (type, level);
    }

    private static long Alliance(string requireAlliance) {
        // ReputationType values
        return requireAlliance switch {
            "MapleUnion" => 5,
            "TriaRoyalGuard" => 4,
            "DarkWind" => 3,
            "GreenHood" => 1,
            "LumiKnight" => 2,
            "MapleUnion_KritiasExped" => 7,
            "GreenHood_KritiasExped" => 8,
            "Lumiknight_KritiasExped" => 6,
            "Georg" => 9,
            _ => 0,
        };
    }

    private static (TimeSpan, TimeSpan) ParsePartTime(string partTimeString) {
        string[] parts = partTimeString.Split("-");
        if (parts.Length != 2) {
            return (TimeSpan.Zero, TimeSpan.Zero);
        }

        return (TimeSpan.Parse(parts[0]), TimeSpan.Parse(parts[1]));
    }

    private static long ParseFixedTime(string value) {
        return string.IsNullOrEmpty(value)
            ? 0
            : DateTime.ParseExact(value, "yyyy-MM-dd-HH-mm-ss", null).ToEpochSeconds();
    }

    private static long ParseTime(string value, string format) {
        return string.IsNullOrEmpty(value)
            ? 0
            : DateTime.ParseExact(value, format, null).ToEpochSeconds();
    }
}
