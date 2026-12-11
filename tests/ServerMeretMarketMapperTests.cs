using System.Xml.Linq;
using Maple2.File.Ingest.Etf;
using Maple2.File.Ingest.Mapper;
using Xunit;

namespace ms2ex_file_ingest.Tests;

public class ServerMeretMarketMapperTests {
    private static readonly XElement NoLegacy = XElement.Parse("<ms2/>");
    private static readonly HashSet<int> NoItems = [];

    [Fact]
    public void ProjectsACatalogEntryWithItsQuantityBundles() {
        XElement catalog = XElement.Parse("""
            <ms2>
              <item id="1001" tabID="40300" itemID="20300041" grade="1" paymentType="1" jobRequire="1,60"
                    quantity="1" price="100" giftable="1" saleStartTime="2020-01-02-03-04-05">
                <additionalQuantity id="1002" quantity="5" bonusQuantity="1" price="450" salePrice="400"
                                    saleEndTime="2021-01-01-00-00-00" />
              </item>
            </ms2>
            """);

        EtfMap entries = Entries(ServerMeretMarketMapper.Market(catalog, NoLegacy, NoItems));
        EtfMap entry = Sub(entries, "1001");

        Assert.Equal(1001L, Entry(entry, "id"));
        Assert.Equal(0L, Entry(entry, "parent_id"));
        Assert.Equal(40300L, Entry(entry, "tab_id"));
        Assert.Equal(20300041L, Entry(entry, "item_id"));
        Assert.Equal(100L, Entry(entry, "price"));
        // an entry without a sale price sells at its price
        Assert.Equal(100L, Entry(entry, "sale_price"));
        Assert.Equal(1577934245L, Entry(entry, "sale_start_time"));
        // beginner -> bit 0, heavy gunner (60) -> bit 6
        Assert.Equal(65L, Entry(entry, "job_requirement"));
        Assert.Equal(true, Entry(entry, "giftable"));
        Assert.Equal("", Entry(entry, "banner"));

        var bundles = (List<object?>) Entry(entry, "additional_quantities")!;
        var bundle = (EtfMap) Assert.Single(bundles)!;
        Assert.Equal(1002L, Entry(bundle, "id"));
        Assert.Equal(1001L, Entry(bundle, "parent_id"));
        // the item, tab and requirements come from the parent
        Assert.Equal(20300041L, Entry(bundle, "item_id"));
        Assert.Equal(40300L, Entry(bundle, "tab_id"));
        Assert.Equal(65L, Entry(bundle, "job_requirement"));
        Assert.Equal(5L, Entry(bundle, "quantity"));
        Assert.Equal(1L, Entry(bundle, "bonus_quantity"));
        Assert.Equal(400L, Entry(bundle, "sale_price"));
        // the parent's sale window wins; the bundle's own fills the gaps
        Assert.Equal(1577934245L, Entry(bundle, "sale_start_time"));
        Assert.Equal(1609459200L, Entry(bundle, "sale_end_time"));
        Assert.Empty((List<object?>) Entry(bundle, "additional_quantities")!);
    }

    [Fact]
    public void LegacyEntriesFillInItemsTheCatalogLacks() {
        XElement catalog = XElement.Parse("""
            <ms2>
              <item id="1001" tabID="40300" itemID="20300041" price="100" />
            </ms2>
            """);
        XElement legacy = XElement.Parse("""
            <ms2>
              <item sn="2001" id="20300041" category="potion" price="10" />
              <item sn="1001" id="50100001" category="potion" price="10" />
              <item sn="2002" id="50100002" category="potion" grade="2" price="10" salePrice="8" />
              <item sn="2003" id="11400001" category="hat" price="0" price_7="70" price_30="250" salePrice_30="200" />
              <item sn="2004" id="50100004" category="potion" price="0" />
              <item sn="2005" id="50100005" category="potion" price="10" />
            </ms2>
            """);
        HashSet<int> items = [50100001, 50100002, 11400001, 50100004];

        EtfMap entries = Entries(ServerMeretMarketMapper.Market(catalog, legacy, items));

        // already sold by the catalog (same item / same id), unpriced, or not an ingested item
        Assert.Equal(["1001", "2002", "2003"], entries.Select(pair => (string) pair.Key).Order());

        EtfMap consumable = Sub(entries, "2002");
        Assert.Equal(40300L, Entry(consumable, "tab_id"));
        Assert.Equal(50100002L, Entry(consumable, "item_id"));
        Assert.Equal(2L, Entry(consumable, "rarity"));
        Assert.Equal(10L, Entry(consumable, "price"));
        Assert.Equal(8L, Entry(consumable, "sale_price"));
        Assert.Equal(1L, Entry(consumable, "currency_type"));
        // every job
        Assert.Equal(4095L, Entry(consumable, "job_requirement"));

        // sold by period: the shortest is the entry, the longer ones its options
        EtfMap cosmetic = Sub(entries, "2003");
        Assert.Equal(40600L, Entry(cosmetic, "tab_id"));
        Assert.Equal(7L, Entry(cosmetic, "duration_days"));
        Assert.Equal(70L, Entry(cosmetic, "price"));
        Assert.Equal(70L, Entry(cosmetic, "sale_price"));

        var options = (List<object?>) Entry(cosmetic, "additional_quantities")!;
        var month = (EtfMap) Assert.Single(options)!;
        Assert.Equal(1000020030L, Entry(month, "id"));
        Assert.Equal(2003L, Entry(month, "parent_id"));
        Assert.Equal(30L, Entry(month, "duration_days"));
        Assert.Equal(250L, Entry(month, "price"));
        Assert.Equal(200L, Entry(month, "sale_price"));
    }

    [Fact]
    public void KeepsHiddenLegacyRowsWithTheirVisibility() {
        XElement legacy = XElement.Parse("""
            <ms2>
              <item sn="2001" id="50100001" category="potion" price="10" visible="0" />
              <item sn="2002" id="50100002" category="potion" price="10" visible="1" />
              <item sn="2003" id="50100003" category="potion" price="10" />
            </ms2>
            """);
        HashSet<int> items = [50100001, 50100002, 50100003];

        EtfMap entries = Entries(ServerMeretMarketMapper.Market(NoLegacy, legacy, items));
        Assert.Equal(["2001", "2002", "2003"], entries.Select(pair => (string) pair.Key).Order());

        // hidden rows are part of the document: the market consumer filters
        // them when it builds the catalog
        Assert.Equal(false, Entry(Sub(entries, "2001"), "visible"));
        Assert.Equal(true, Entry(Sub(entries, "2002"), "visible"));
        // a row without the attribute is visible
        Assert.Equal(true, Entry(Sub(entries, "2003"), "visible"));
    }

    [Fact]
    public void HiddenRowDoesNotShadowTheVisibleRowOfTheSameItem() {
        XElement legacy = XElement.Parse("""
            <ms2>
              <item sn="2001" id="50100001" category="potion" price="10" visible="0" />
              <item sn="2002" id="50100001" category="potion" price="12" />
            </ms2>
            """);
        HashSet<int> items = [50100001];

        EtfMap entries = Entries(ServerMeretMarketMapper.Market(NoLegacy, legacy, items));

        // visible rows claim their item first, so the hidden duplicate is skipped
        var sold = entries.Select(pair => (string) pair.Key).Order().ToList();
        Assert.Equal(["2002"], sold);
        Assert.Equal(true, Entry(Sub(entries, "2002"), "visible"));
    }

    [Fact]
    public void RejectsAnUnknownJobCode() {
        Assert.Throws<InvalidDataException>(() => ServerMeretMarketMapper.JobFlags("10,15"));
    }

    private static EtfMap Entries(EtfMap doc) => Sub(Sub(doc, "table"), "entries");

    private static object? Entry(EtfMap map, object key) =>
        map.FirstOrDefault(pair => KeyName(pair.Key) == key.ToString()).Value;

    private static EtfMap Sub(EtfMap map, object key) =>
        (EtfMap) (Entry(map, key) ?? new EtfMap());

    private static string KeyName(object key) =>
        key is Atom atom ? atom.Name : key.ToString() ?? "";
}
