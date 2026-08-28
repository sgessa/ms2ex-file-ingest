using System.Text;
using Maple2.File.Ingest.Etf;
using Xunit;
using Xunit.Abstractions;

namespace ms2ex_file_ingest.Tests;

public class EtfWriterTests {
    private readonly ITestOutputHelper output;

    public EtfWriterTests(ITestOutputHelper output) {
        this.output = output;
    }

    private static string FixturePath(string name) =>
        Path.Combine(AppContext.BaseDirectory, "Fixtures", $"{name}.etf");

    private static string OutDir {
        get {
            string dir = Path.Combine(AppContext.BaseDirectory, "Fixtures", "out");
            Directory.CreateDirectory(dir);
            return dir;
        }
    }

    /// <summary>
    /// C# equivalent of the small-map fixture. Note: OTP sorts keys of maps
    /// with &lt;=32 entries by term order (binaries lexicographic here).
    /// </summary>
    public static object BuildSimpleMapTerm() {
        var nested = new EtfMap();
        nested.Add(1L, new Atom("none"));
        nested.Add(300L, -5L);

        var map = new EtfMap();
        map.Add("big_id", 4_294_967_296L);
        map.Add("disabled", false);
        map.Add("enabled", true);
        map.Add("huge_id", 9_007_199_254_740_993L);
        map.Add("level", 42L);
        map.Add("name", "sword");
        map.Add("nested", nested);
        map.Add("nothing", null);
        map.Add("rate", 1.5d);
        map.Add("tags", new List<object?> { "a", "b" });

        return new EtfTuple(new Atom("ok"), map);
    }

    // ---- Byte-for-byte fixtures (no maps involved; fully deterministic) ----

    [Fact]
    public void SimpleMap_MatchesElixir() {
        // OTP sorts keys of maps with <=32 entries by term order, and
        // BuildSimpleMapTerm inserts in that same order.
        byte[] expected = File.ReadAllBytes(FixturePath("simple_map"));
        byte[] actual = EtfWriter.Encode(BuildSimpleMapTerm());
        DumpDiff(expected, actual);
        Assert.Equal(expected, actual);
    }

    [Fact]
    public void TupleAndAtom_MatchesElixir() {
        // {:spawn, :"long atom name"}
        var term = new EtfTuple(new Atom("spawn"), new Atom("long atom name"));

        byte[] expected = File.ReadAllBytes(FixturePath("tuple_and_atom"));
        byte[] actual = EtfWriter.Encode(term);
        DumpDiff(expected, actual);
        Assert.Equal(expected, actual);
    }

    [Fact]
    public void ByteString_MatchesElixir() {
        // {:data, "plain ascii"}
        var term = new EtfTuple(new Atom("data"), "plain ascii");

        byte[] expected = File.ReadAllBytes(FixturePath("byte_string"));
        byte[] actual = EtfWriter.Encode(term);
        DumpDiff(expected, actual);
        Assert.Equal(expected, actual);
    }

    [Fact]
    public void NegativeBignum_MatchesElixir() {
        // {:neg, -4294967296}
        var term = new EtfTuple(new Atom("neg"), -4_294_967_296L);

        byte[] expected = File.ReadAllBytes(FixturePath("negative_bignum"));
        byte[] actual = EtfWriter.Encode(term);
        DumpDiff(expected, actual);
        Assert.Equal(expected, actual);
    }

    [Fact]
    public void IntegerEncodings_MatchSpec() {
        // 42 -> SMALL_INTEGER_EXT; -5 -> INTEGER_EXT
        Assert.Equal(new byte[] { 131, 97, 42 }, EtfWriter.Encode(42L));
        Assert.Equal(new byte[] { 131, 98, 0xFF, 0xFF, 0xFF, 0xFB }, EtfWriter.Encode(-5L));
        Assert.Equal(new byte[] { 131, 106 }, EtfWriter.Encode(new List<object?>()));
    }

    // ---- Structural verification: emit blobs, elixir verify script decodes them ----

    [Fact]
    public void DumpSamples_ForElixirVerification() {
        var samples = new Dictionary<string, object?> {
            ["simple_map"] = BuildSimpleMapTerm(),
            ["empty_containers"] = new EtfTuple(
                new Atom("empty_list"),
                new List<object?>(),
                new Atom("empty_map"),
                new EtfMap()),
            ["large_map"] = BuildLargeMapTerm(),
            ["metadata_like"] = BuildMetadataLikeDoc(),
        };

        foreach ((string name, object? term) in samples) {
            File.WriteAllBytes(Path.Combine(OutDir, $"{name}.bin"), EtfWriter.Encode(term));
            File.WriteAllBytes(Path.Combine(OutDir, $"{name}_compressed.bin"), EtfWriter.Encode(term, compress: true));
        }
    }

    public static object BuildLargeMapTerm() {
        var inner = new EtfMap();
        for (long i = 0; i <= 299; i++) {
            inner.Add(i, i * 2);
        }

        return new EtfTuple(new Atom("m"), inner);
    }

    /// <summary>Shape resembling real metadata docs ms2ex consumes.</summary>
    private static object BuildMetadataLikeDoc() {
        var doc = new EtfMap();
        doc.Add("id", 20000001L);
        doc.Add("name", "Test Item");
        doc.Add("slot_names", new List<object?> { 1L, 5L });
        doc.Add("dismantable?", true);

        var limit = new EtfMap();
        limit.Add("level", 25L);
        limit.Add("job_limits", new List<object?> { 0L });
        limit.Add("job_recommends", new List<object?> { 0L });
        limit.Add("transfer_type", 2L);
        doc.Add("limit", limit);

        var option = new EtfMap();
        option.Add("constant_id", 1001L);
        option.Add("pick_id", null);
        option.Add("static_id", null);
        option.Add("random_id", null);
        option.Add("level_factor", 0.5d);
        doc.Add("option", option);

        var content = new List<object?> {
            new EtfMap {
                { "drop_group", 1L }, { "smart_drop_rate", 30L }, { "id", 15000001L },
                { "id2", 0L }, { "min_amount", 1L }, { "max_amount", 3L },
                { "rarity", 2L }, { "enchant_level", 0L },
            },
        };
        doc.Add("content", content);

        var statTuple = new EtfTuple(new Atom("health"), 120L);
        doc.Add("pick_options", new List<object?> { statTuple });

        return doc;
    }

    private void DumpDiff(byte[] expected, byte[] actual) {
        if (expected.SequenceEqual(actual)) {
            return;
        }

        int len = Math.Max(expected.Length, actual.Length);
        for (int i = 0; i < len; i++) {
            byte e = i < expected.Length ? expected[i] : (byte) 0;
            byte a = i < actual.Length ? actual[i] : (byte) 0;
            if (e != a) {
                output.WriteLine($"first diff at offset {i}: expected=0x{e:X2} actual=0x{a:X2}");
                break;
            }
        }

        output.WriteLine($"expected ({expected.Length}): {Convert.ToHexString(expected)}");
        output.WriteLine($"actual   ({actual.Length}): {Convert.ToHexString(actual)}");
    }
}
