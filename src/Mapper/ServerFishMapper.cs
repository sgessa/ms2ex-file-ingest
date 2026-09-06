using Maple2.File.IO;
using Maple2.File.Parser;
using Maple2.File.Parser.Xml.Table.Server;
using Maple2.Model.Enum;
using Maple2.Model.Metadata;

namespace Maple2.File.Ingest.Mapper;

/// <summary>
/// Parses the server-side fishing tables (fish, fishing spots per map and the
/// global/individual fish boxes a spot rolls from) from Server.m2d.
/// </summary>
public class ServerFishMapper {
    private readonly ServerTableParser parser;

    public ServerFishMapper(M2dReader xmlReader) {
        parser = new ServerTableParser(xmlReader);
    }

    public FishTable Fish() {
        var fishes = new Dictionary<int, FishTable.Fish>();
        foreach ((int id, Fish fish) in parser.ParseFish()) {
            if (!Enum.TryParse(fish.habitat, out LiquidType liquidType)) {
                liquidType = LiquidType.all;
            }

            int[] smallSize = fish.smallSize.Split("-").Select(int.Parse).ToArray();
            int[] bigSize = fish.bigSize.Split("-").Select(int.Parse).ToArray();
            fishes.Add(id, new FishTable.Fish(
                Id: id,
                FluidHabitat: liquidType,
                Mastery: fish.fishMastery,
                Level: fish.lv,
                Rarity: fish.rank,
                PointCount: fish.pointCount,
                MasteryExp: fish.masteryPoint,
                Exp: fish.exp,
                FishingTime: fish.fishingTime,
                CatchProbability: fish.catchProp,
                BaitProbability: fish.baitProp,
                SmallSize: new FishTable.Range<int>(smallSize[0], smallSize[1]),
                BigSize: new FishTable.Range<int>(bigSize[0], bigSize[1]),
                BaitEffectIds: fish.bait,
                IndividualDropBoxId: fish.individualDropBoxID,
                IgnoreSpotMastery: fish.ignoreSpotMastery));
        }

        var spots = new Dictionary<int, FishTable.Spot>();
        foreach ((int mapId, FishingSpot spot) in parser.ParseFishingSpot()) {
            var liquidTypes = new List<LiquidType>();
            foreach (string liquidType in spot.liquidType) {
                if (Enum.TryParse(liquidType, out LiquidType type)) {
                    liquidTypes.Add(type);
                }
            }

            spots.Add(mapId, new FishTable.Spot(
                Id: mapId,
                MinMastery: spot.minMastery,
                MaxMastery: spot.maxMastery,
                LiquidTypes: liquidTypes,
                GlobalFishBoxId: spot.globalFishBoxID,
                IndividualFishBoxId: spot.individualFishBoxID,
                GlobalDropBoxId: spot.globalDropBoxId,
                IndividualDropBoxId: spot.individualDropBoxId,
                SpotLevel: spot.spotLevel,
                DropRank: spot.spotDropRank ? 1 : 0));
        }

        var lures = new Dictionary<int, FishTable.Lure>();
        foreach ((int id, FishLure lure) in parser.ParseFishLure()) {
            lures.Add(id, new FishTable.Lure(
                BuffId: lure.fishCode,
                BuffLevel: (short) lure.additionalEffectLevel,
                Catches: lure.catchRank.Select((rank, i) => new FishTable.Lure.Catch(Rank: rank, Probability: lure.catchProp[i])).ToArray(),
                Spawns: lure.spawnRank.Select((fishId, i) => new FishTable.Lure.Spawn(FishId: fishId, Rate: lure.spawnProp[i])).ToArray(),
                GlobalDropBoxId: lure.globalDropBoxID,
                GlobalDropRank: lure.globalDropRank,
                IndividualDropBoxId: lure.individualDropBoxID,
                IndividualDropRank: lure.individualDropRank));
        }

        return new FishTable(
            fishes,
            spots,
            lures,
            ParseFishBox(parser.ParseGlobalFishBox()),
            ParseFishBox(parser.ParseIndividualFishBox()));
    }

    private static Dictionary<int, FishTable.FishBox> ParseFishBox(IEnumerable<(int, FishBox)> boxes) {
        var results = new Dictionary<int, FishTable.FishBox>();
        foreach ((int id, FishBox box) in boxes) {
            var fishes = new Dictionary<int, int>();
            foreach (FishBox.Fish data in box.fish) {
                fishes[data.fishCode] = data.weight;
            }

            results.Add(id, new FishTable.FishBox(
                Id: id,
                Probability: box.probability,
                CubeRate: box.cubeRate,
                Fishes: fishes));
        }

        return results;
    }
}
