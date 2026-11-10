namespace Maple2.Model.Metadata;

// a pet's field appearance: the npc id it renders as, keyed to the pet
// item id
public record PetNpcMetadata(
    int NpcId,
    int PetId);
