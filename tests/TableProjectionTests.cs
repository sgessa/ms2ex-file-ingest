using Maple2.File.Ingest.Etf;
using Maple2.File.Ingest.Projection;
using Maple2.Model.Common;
using Maple2.Model.Metadata;
using Xunit;

namespace ms2ex_file_ingest.Tests;

public class TableProjectionTests {
    [Fact]
    public void ProjectsTheMeretMarketTabLayoutBySection() {
        var layout = new MeretMarketCategoryTable(new Dictionary<int, IReadOnlyDictionary<int, MeretMarketCategoryTable.Tab>> {
            [110000] = new Dictionary<int, MeretMarketCategoryTable.Tab> {
                [100] = new(Categories: [], SortGender: true, SortJob: true, SubTabIds: [112, 107]),
                [112] = new(Categories: ["RH", "OH", "LH", "RHLH"], SortGender: false, SortJob: true, SubTabIds: []),
                [107] = new(Categories: ["SH", "MSH", "WSH"], SortGender: true, SortJob: false, SubTabIds: []),
            },
            [100000] = new Dictionary<int, MeretMarketCategoryTable.Tab> {
                [40300] = new(Categories: [], SortGender: false, SortJob: false, SubTabIds: []),
            },
        });

        EtfMap? doc = TableProjection.Project(new TableMetadata { Name = TableNames.MERET_MARKET_CATEGORY, Table = layout });
        Assert.NotNull(doc);

        EtfMap sections = Sub(Sub(doc, "table"), "sections");
        Assert.Equal(["100000", "110000"], sections.Select(pair => (string) pair.Key).Order());

        EtfMap tabs = Sub(sections, "110000");
        Assert.Equal(["100", "107", "112"], tabs.Select(pair => (string) pair.Key).Order());

        EtfMap parent = Sub(tabs, "100");
        Assert.Equal(true, Entry(parent, "sort_gender"));
        Assert.Equal(true, Entry(parent, "sort_job"));
        Assert.Equal([112L, 107L], ((List<object?>) Entry(parent, "sub_tab_ids")!).Cast<long>());
        Assert.Empty((List<object?>) Entry(parent, "categories")!);

        EtfMap child = Sub(tabs, "107");
        Assert.Equal(["SH", "MSH", "WSH"], ((List<object?>) Entry(child, "categories")!).Cast<string>());
        Assert.Equal(false, Entry(child, "sort_job"));
        Assert.Empty((List<object?>) Entry(child, "sub_tab_ids")!);
    }

    private static object? Entry(EtfMap map, object key) =>
        map.FirstOrDefault(pair => KeyName(pair.Key) == key.ToString()).Value;

    private static EtfMap Sub(EtfMap map, object key) =>
        (EtfMap) (Entry(map, key) ?? new EtfMap());

    private static string KeyName(object key) =>
        key is Atom atom ? atom.Name : key.ToString() ?? "";
}
