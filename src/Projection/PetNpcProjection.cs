using Maple2.File.Ingest.Etf;
using Maple2.Model.Metadata;
using static Maple2.File.Ingest.Projection.Doc;

namespace Maple2.File.Ingest.Projection;

/// <summary>
/// Projects PetNpcMetadata into the `pet_npc:<npc id>` document: the pet
/// item id that renders as this npc, so npc spawns whose id is a pet's
/// appearance can be recognized as tameable wild pets.
/// </summary>
public static class PetNpcProjection {
    public static EtfMap Project(PetNpcMetadata petNpc) {
        var doc = new EtfMap();
        doc.Add(A("pet_id"), (long) petNpc.PetId);
        return doc;
    }
}
