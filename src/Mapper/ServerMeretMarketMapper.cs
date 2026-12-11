using System.Globalization;
using System.Xml.Linq;
using Maple2.File.Ingest.Etf;
using Maple2.File.IO;
using Maple2.File.IO.Crypto.Common;
using Maple2.Tools.Extensions;
using static Maple2.File.Ingest.Projection.Doc;

namespace Maple2.File.Ingest.Mapper;

/// <summary>
/// Projects the premium meret market catalog into the `server.meretmarket.xml`
/// document (catalog entries by id) consumed by Ms2ex.Storage.Tables.MeretMarket.
/// Its tab layout (`meretmarketcategory.xml`) is projected by TableProjection
/// from TableMapper's MeretMarketCategoryTable.
///
/// The catalog comes from Server.m2d table/Server/shop_merat_custom.xml; the
/// older table/Server/shop_merat.xml fills in the items the custom table does
/// not list. Legacy rows keep their `visible` attribute: hidden rows are part
/// of the document, and the market consumer filters them when it builds the
/// catalog.
/// </summary>
public sealed class ServerMeretMarketMapper {
    private const string CatalogFile = "table/server/shop_merat_custom.xml";
    private const string LegacyCatalogFile = "table/server/shop_merat.xml";

    // the client only shows the functional (40300) and lifestyle (40600)
    // premium tabs: consumables and packs go to the former, every cosmetic
    // and the rest to the latter
    private static readonly HashSet<string> FunctionalCategories =
        ["potion", "Pack", "normalconst", "specialconst", "skill", "fishing"];
    private const long FunctionalTab = 40300;
    private const long LifestyleTab = 40600;

    private static readonly int[] Periods = [1, 7, 30];

    // a legacy item sold by period gets one synthetic id per longer period:
    // LegacyPeriodIdBase + sn * 10 + days % 10 (7 -> 7, 30 -> 0). These ids are
    // not registered in takenIds: this assumes every catalog id and legacy sn
    // stays below LegacyPeriodIdBase (current data peaks around 191000).
    private const long LegacyPeriodIdBase = 1_000_000_000;

    // every job may buy a legacy entry
    private const string AllJobs = "1,10,20,30,40,50,60,70,80,90,100,110";

    private readonly M2dReader serverReader;

    public ServerMeretMarketMapper(M2dReader serverReader) {
        this.serverReader = serverReader;
    }

    /// <summary>
    /// Catalog entries keyed by stringified id. Legacy entries are kept only
    /// for items that exist (`knownItemIds`), carrying their `visible`
    /// attribute: hidden rows are part of the document.
    /// </summary>
    public EtfMap Market(IReadOnlySet<int> knownItemIds) {
        return Market(Load(serverReader, CatalogFile), Load(serverReader, LegacyCatalogFile), knownItemIds);
    }

    internal static EtfMap Market(XElement catalog, XElement legacyCatalog, IReadOnlySet<int> knownItemIds) {
        var entries = new Dictionary<long, EtfMap>();
        var takenIds = new HashSet<long>();
        var takenItems = new HashSet<long>();

        foreach (XElement parent in catalog.Elements("item")) {
            long id = Int(parent, "id");
            var bundles = new List<object?>();
            foreach (XElement child in parent.Elements("additionalQuantity")) {
                bundles.Add(Entry(parent, child, id, []));
                takenIds.Add(Int(child, "id"));
            }

            if (entries.ContainsKey(id)) {
                Console.WriteLine($"meret market: {CatalogFile} lists id {id} more than once; keeping the last".ColorYellow());
            }

            entries[id] = Entry(parent, parent, 0, bundles);
            takenIds.Add(id);
            takenItems.Add(Int(parent, "itemID"));
        }

        // visible legacy rows claim their item and id first: a hidden row
        // only fills in an item the visible catalog does not already sell
        AddLegacyRows(entries, takenIds, takenItems, legacyCatalog, knownItemIds, visible: true);
        AddLegacyRows(entries, takenIds, takenItems, legacyCatalog, knownItemIds, visible: false);

        var docs = new EtfMap();
        foreach ((long id, EtfMap entry) in entries) {
            docs.Add(id.ToString(CultureInfo.InvariantCulture), entry);
        }

        return new EtfMap {
            { A("table"), new EtfMap { { A("entries"), docs } } },
        };
    }

    private static void AddLegacyRows(Dictionary<long, EtfMap> entries, HashSet<long> takenIds,
                                      HashSet<long> takenItems, XElement legacyCatalog,
                                      IReadOnlySet<int> knownItemIds, bool visible) {
        foreach (XElement node in legacyCatalog.Elements("item")) {
            long itemId = Int(node, "id");
            long sn = Int(node, "sn");
            long price = Int(node, "price");
            long salePrice = Or(Int(node, "salePrice"), price);
            List<(int Days, long Price, long SalePrice)> options = price == 0 ? PeriodOptions(node) : [];

            if ((Text(node, "visible") != "0") != visible) {
                continue;
            }

            if (price == 0 && options.Count == 0) {
                continue;
            }

            if (takenItems.Contains(itemId) || takenIds.Contains(sn)) {
                continue;
            }

            takenIds.Add(sn);
            takenItems.Add(itemId);

            if (!knownItemIds.Contains((int) itemId)) {
                continue;
            }

            long duration = 0;
            if (options.Count > 0) {
                (duration, price, salePrice) = options[0];
            }

            // an item sold by period lists its longer periods as the entry's
            // other options
            var bundles = new List<object?>();
            foreach ((int days, long optionPrice, long optionSalePrice) in options.Skip(1)) {
                long bundleId = LegacyPeriodIdBase + sn * 10 + days % 10;
                bundles.Add(LegacyEntry(node, bundleId, sn, days, optionPrice, optionSalePrice, visible, []));
            }

            entries[sn] = LegacyEntry(node, sn, 0, duration, price, salePrice, visible, bundles);
        }
    }

    // a quantity bundle (`node` != `parent`) shares its parent's item, tab,
    // currency and requirements, and falls back to its own sale window when
    // the parent sets none
    private static EtfMap Entry(XElement parent, XElement node, long parentId, List<object?> bundles) {
        long price = Int(node, "price");

        return new EtfMap {
            { A("id"), Int(node, "id") },
            { A("parent_id"), parentId },
            { A("visible"), true },
            { A("tab_id"), Int(parent, "tabID") },
            { A("banner"), Text(node, "banner") },
            { A("banner_tag"), Int(node, "bannerTag") },
            { A("item_id"), Int(parent, "itemID") },
            { A("rarity"), Int(parent, "grade") },
            { A("quantity"), Int(node, "quantity") },
            { A("bonus_quantity"), Int(node, "bonusQuantity") },
            { A("duration_days"), Int(node, "durationDay") },
            { A("sale_tag"), Int(node, "saleTag") },
            { A("currency_type"), Int(parent, "paymentType") },
            { A("price"), price },
            { A("sale_price"), Or(Int(node, "salePrice"), price) },
            { A("sale_start_time"), Or(Time(parent, "saleStartTime"), Time(node, "saleStartTime")) },
            { A("sale_end_time"), Or(Time(parent, "saleEndTime"), Time(node, "saleEndTime")) },
            { A("job_requirement"), JobFlags(Text(parent, "jobRequire")) },
            { A("restock_unavailable"), Bool(parent, "noRestock") },
            { A("require_min_level"), Int(parent, "minLevel") },
            { A("require_max_level"), Int(parent, "maxLevel") },
            { A("require_achievement_id"), Int(parent, "achieveID") },
            { A("require_achievement_rank"), Int(parent, "achieveGrade") },
            { A("pc_cafe"), Bool(parent, "pcCafe") },
            { A("giftable"), Bool(parent, "giftable") },
            { A("show_sale_time"), Bool(node, "showSaleTime") },
            { A("promo_name"), Text(node, "promoName") },
            { A("promo_start_time"), Or(Time(parent, "promoSaleStartTime"), Time(node, "promoSaleStartTime")) },
            { A("promo_end_time"), Or(Time(parent, "promoSaleEndTime"), Time(node, "promoSaleEndTime")) },
            { A("additional_quantities"), bundles },
        };
    }

    private static EtfMap LegacyEntry(XElement node, long id, long parentId, long durationDays, long price,
                                      long salePrice, bool visible, List<object?> bundles) {
        return new EtfMap {
            { A("id"), id },
            { A("parent_id"), parentId },
            { A("visible"), visible },
            { A("tab_id"), FunctionalCategories.Contains(Text(node, "category")) ? FunctionalTab : LifestyleTab },
            { A("banner"), "" },
            { A("banner_tag"), 0L },
            { A("item_id"), Int(node, "id") },
            { A("rarity"), Int(node, "grade") },
            { A("quantity"), 1L },
            { A("bonus_quantity"), 0L },
            { A("duration_days"), durationDays },
            { A("sale_tag"), Int(node, "saleTag") },
            { A("currency_type"), 1L },
            { A("price"), price },
            { A("sale_price"), salePrice },
            { A("sale_start_time"), 0L },
            { A("sale_end_time"), 0L },
            { A("job_requirement"), JobFlags(AllJobs) },
            { A("restock_unavailable"), false },
            { A("require_min_level"), 0L },
            { A("require_max_level"), 0L },
            { A("require_achievement_id"), 0L },
            { A("require_achievement_rank"), 0L },
            { A("pc_cafe"), false },
            { A("giftable"), false },
            { A("show_sale_time"), false },
            { A("promo_name"), "" },
            { A("promo_start_time"), 0L },
            { A("promo_end_time"), 0L },
            { A("additional_quantities"), bundles },
        };
    }

    // the (days, price, sale price) options of an item sold by period,
    // shortest first
    private static List<(int Days, long Price, long SalePrice)> PeriodOptions(XElement node) {
        var options = new List<(int, long, long)>();
        foreach (int days in Periods) {
            long price = Int(node, $"price_{days}");
            if (price > 0) {
                options.Add((days, price, Or(Int(node, $"salePrice_{days}"), price)));
            }
        }

        return options;
    }

    // job codes -> job filter bits: beginner (1) and game master (999) share
    // bit 0, the classes 10..110 take bit code / 10
    internal static long JobFlags(string value) {
        long flags = 0;
        foreach (string part in value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)) {
            int code = int.Parse(part, CultureInfo.InvariantCulture);
            if (code is 1 or 999) {
                flags |= 1;
            } else if (code is >= 10 and <= 110 && code % 10 == 0) {
                flags |= 1L << (code / 10);
            } else if (code != 0) {
                throw new InvalidDataException($"unknown meret market job code {code}");
            }
        }

        return flags;
    }

    private static XElement Load(M2dReader reader, string name) {
        PackFileEntry file = reader.Files.FirstOrDefault(entry => entry.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
                             ?? throw new FileNotFoundException($"Could not find {name} in the client archives");

        return XDocument.Parse(reader.GetString(file)).Root!;
    }

    private static string Text(XElement node, string name) => node.Attribute(name)?.Value ?? "";

    private static long Int(XElement node, string name) {
        string value = Text(node, name);
        return value == "" ? 0 : long.Parse(value, CultureInfo.InvariantCulture);
    }

    private static bool Bool(XElement node, string name) => Text(node, name).ToLowerInvariant() is "1" or "true";

    // sale windows are UTC "yyyy-MM-dd-HH-mm-ss" stamps, stored as epoch seconds
    private static long Time(XElement node, string name) {
        string value = Text(node, name);
        if (value == "") {
            return 0;
        }

        DateTime time = DateTime.ParseExact(value, "yyyy-MM-dd-HH-mm-ss", CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);
        return new DateTimeOffset(time, TimeSpan.Zero).ToUnixTimeSeconds();
    }

    private static long Or(long value, long fallback) => value != 0 ? value : fallback;
}
