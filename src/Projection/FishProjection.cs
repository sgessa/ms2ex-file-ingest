using Maple2.File.Ingest.Etf;
using Maple2.Model.Metadata;
using static Maple2.File.Ingest.Projection.Doc;

namespace Maple2.File.Ingest.Projection;

/// <summary>
/// Projects the server fishing tables into `table:fish.xml`: the fish
/// catalogue, the fishing spot of each map and the fish boxes a spot rolls.
/// </summary>
public static class FishProjection {
    public static EtfMap Project(FishTable table) {
        var doc = new EtfMap();
        doc.Add(A("fishes"), Fishes(table));
        doc.Add(A("spots"), Spots(table));
        doc.Add(A("global_fish_boxes"), FishBoxes(table.GlobalFishBoxes));
        doc.Add(A("individual_fish_boxes"), FishBoxes(table.IndividualFishBoxes));
        return doc;
    }

    private static EtfMap Fishes(FishTable table) {
        var fishes = new EtfMap();
        foreach ((int id, FishTable.Fish fish) in table.Fishes) {
            var fishDoc = new EtfMap();
            fishDoc.Add(A("id"), (long) fish.Id);
            fishDoc.Add(A("fluid_habitat"), A(ToSnake(fish.FluidHabitat.ToString())));
            fishDoc.Add(A("mastery"), (long) fish.Mastery);
            fishDoc.Add(A("level"), (long) fish.Level);
            fishDoc.Add(A("rarity"), (long) fish.Rarity);
            fishDoc.Add(A("point_count"), (long) fish.PointCount);
            fishDoc.Add(A("mastery_exp"), (long) fish.MasteryExp);
            fishDoc.Add(A("exp"), (long) fish.Exp);
            fishDoc.Add(A("fishing_time"), (long) fish.FishingTime);
            fishDoc.Add(A("catch_probability"), (long) fish.CatchProbability);
            fishDoc.Add(A("bait_probability"), (long) fish.BaitProbability);
            fishDoc.Add(A("small_size"), Range(fish.SmallSize));
            fishDoc.Add(A("big_size"), Range(fish.BigSize));
            fishDoc.Add(A("individual_drop_box_id"), (long) fish.IndividualDropBoxId);
            fishDoc.Add(A("ignore_spot_mastery"), fish.IgnoreSpotMastery);
            fishes.Add((long) id, fishDoc);
        }

        return fishes;
    }

    // keyed by map id: a map without an entry has no fishing spot
    private static EtfMap Spots(FishTable table) {
        var spots = new EtfMap();
        foreach ((int mapId, FishTable.Spot spot) in table.Spots) {
            var spotDoc = new EtfMap();
            spotDoc.Add(A("id"), (long) spot.Id);
            spotDoc.Add(A("min_mastery"), (long) spot.MinMastery);
            spotDoc.Add(A("max_mastery"), (long) spot.MaxMastery);
            spotDoc.Add(A("liquid_types"), List(spot.LiquidTypes, liquid => (object?) A(ToSnake(liquid.ToString()))));
            spotDoc.Add(A("global_fish_box_id"), (long) spot.GlobalFishBoxId);
            spotDoc.Add(A("individual_fish_box_id"), (long) spot.IndividualFishBoxId);
            spotDoc.Add(A("global_drop_box_id"), (long) spot.GlobalDropBoxId);
            spotDoc.Add(A("individual_drop_box_id"), (long) spot.IndividualDropBoxId);
            spotDoc.Add(A("spot_level"), (long) spot.SpotLevel);
            spotDoc.Add(A("drop_rank"), (long) spot.DropRank);
            spots.Add((long) mapId, spotDoc);
        }

        return spots;
    }

    private static EtfMap FishBoxes(IReadOnlyDictionary<int, FishTable.FishBox> boxes) {
        var boxDocs = new EtfMap();
        foreach ((int id, FishTable.FishBox box) in boxes) {
            var fishes = new EtfMap();
            foreach ((int fishId, int weight) in box.Fishes) {
                fishes.Add((long) fishId, (long) weight);
            }

            var boxDoc = new EtfMap();
            boxDoc.Add(A("id"), (long) box.Id);
            boxDoc.Add(A("probability"), (long) box.Probability);
            boxDoc.Add(A("cube_rate"), (long) box.CubeRate);
            boxDoc.Add(A("fishes"), fishes);
            boxDocs.Add((long) id, boxDoc);
        }

        return boxDocs;
    }

    private static EtfMap Range(FishTable.Range<int> range) {
        var doc = new EtfMap();
        doc.Add(A("min"), (long) range.Min);
        doc.Add(A("max"), (long) range.Max);
        return doc;
    }
}
