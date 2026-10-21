namespace Maple2.Model.Metadata;

// petexp.xml: exp required per level, keyed by pet rarity
// (1 = normal .. 6 = artifact)
public record PetExpTable(
    IReadOnlyDictionary<short, IReadOnlyDictionary<int, long>> Exp) : Table;
