using Maple2.File.Ingest.Etf;
using Maple2.File.Ingest.Projection;
using Maple2.Model.Enum;
using Maple2.Model.Metadata;
using Xunit;

namespace ms2ex_file_ingest.Tests;

public class MapProjectionTests {
    [Fact]
    public void ProjectsActorBreakablesAlongsideNifBreakables() {
        // actor breakables (moving platforms such as the chase carts) also
        // implement IMS2Breakable; they must reach the map document or the
        // trigger scripts' set_breakable calls have nothing to act on
        var guid = Guid.Parse("3fb282ba96d04183a993454bf494fc16");
        var entities = new List<MapEntity> {
            new("52000066_qd", guid, "MS2BreakableActor_4100_Agent") {
                Block = new BreakableActor(true, 4100, 3000, 40000, 0,
                    new System.Numerics.Vector3(5250, 4350, 4400), new System.Numerics.Vector3(0, 0, 0)),
            },
            new("52000066_qd", Guid.NewGuid(), "MS2BreakableNIF_3006") {
                Block = new Breakable(true, 3006, 3000, 40000,
                    new System.Numerics.Vector3(3750, 4800, 3150), new System.Numerics.Vector3(0, 0, 0)),
            },
        };

        EtfMap doc = MapProjection.Project(TestMap(), entities);

        List<object?> breakables = Entries(doc, "breakables");
        var ids = breakables
            .OfType<EtfMap>()
            .Select(b => Entry(b, "breakable_id"))
            .ToList();

        Assert.Contains(4100L, ids);
        Assert.Contains(3006L, ids);
        Assert.Equal(2, ids.Count);

        EtfMap cart = breakables.OfType<EtfMap>().First(b => Equals(Entry(b, "breakable_id"), 4100L));
        Assert.Equal(guid.ToString("N"), Entry(cart, "uuid"));
        Assert.Equal(true, Entry(cart, "visible"));
    }

    private static MapMetadata TestMap() {
        var property = new MapMetadataProperty(
            Continent: Continent.MapleIsland,
            Region: MapRegion.None,
            Category: 0,
            Type: MapType.Quest,
            BigCity: false,
            ExploreType: 0,
            TutorialType: 0,
            RevivalReturnId: 0,
            EnterReturnId: 0,
            AutoRevivalType: AutoReviveType.None,
            AutoRevivalTime: 0,
            InfiniteMeretRevival: false,
            NoRevivalHere: false,
            ReviveFullHp: false,
            UseTimeEvent: false,
            HomeReturnable: false,
            DeathPenalty: false,
            OnlyDarkTomb: false,
            PkMode: false,
            CanFly: false,
            CanClimb: false,
            IndoorType: 0);

        return new MapMetadata(
            Id: 52000066,
            Name: "Cave Depths",
            XBlock: "52000066_qd",
            Property: property,
            Limit: new MapMetadataLimit(0, 0, 0, 0, [], false, false, false, false, false, false, false),
            Drop: new MapMetadataDrop(0, 0, []),
            Spawns: [],
            CashCall: new MapMetadataCashCall(false, false, false, false, false),
            EntranceBuffs: []);
    }

    private static object? Entry(EtfMap map, string key) =>
        map.FirstOrDefault(pair => pair.Key is Atom atom && atom.Name == key).Value;

    private static List<object?> Entries(EtfMap map, string key) =>
        map.Where(pair => pair.Key is Atom atom && atom.Name == key)
            .Select(pair => pair.Value)
            .Cast<List<object?>>()
            .First();
}
