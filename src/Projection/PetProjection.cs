using Maple2.File.Ingest.Etf;
using Maple2.Model.Metadata;
using static Maple2.File.Ingest.Projection.Doc;

namespace Maple2.File.Ingest.Projection;

/// <summary>
/// Projects PetMetadata into the `pet:<item id>` document: the per-pet row
/// (npc appearance, bag slots, taming ai presets, skill/effects, movement
/// distances, animation timings) consumed by Ms2ex.Storage.Pets.
/// </summary>
public static class PetProjection {
    public static EtfMap Project(PetMetadata pet) {
        var doc = new EtfMap();
        doc.Add(A("id"), (long) pet.Id);
        doc.Add(A("name"), pet.Name ?? string.Empty);
        doc.Add(A("type"), (long) pet.Type);
        doc.Add(A("npc_id"), (long) pet.NpcId);
        // only type 0 pets carry an item bag; slot count comes from the pet
        // xml (falling back to the property row via the mapper defaults)
        doc.Add(A("item_slots"), (long) pet.ItemSlots);
        doc.Add(A("enable_extraction"), pet.EnableExtraction);
        doc.Add(A("option_level"), (long) pet.OptionLevel);
        doc.Add(A("option_factor"), (double) pet.OptionFactor);
        doc.Add(A("ai_presets"), List(pet.AiPresets, preset => (object?) preset));
        doc.Add(A("skill"), pet.Skill == null ? null : new EtfMap {
            { A("id"), (long) pet.Skill.Id },
            { A("level"), (long) pet.Skill.Level },
        });
        doc.Add(A("effects"), List(pet.Effect, effect => new EtfMap {
            { A("id"), (long) effect.Id },
            { A("level"), (long) effect.Level },
        }));
        doc.Add(A("distances"), new EtfMap {
            { A("warp"), (double) pet.Distance.Warp },
            { A("trace"), (double) pet.Distance.Trace },
            { A("battle_trace"), (double) pet.Distance.BattleTrace },
        });
        doc.Add(A("times"), new EtfMap {
            { A("idle"), (long) pet.Time.Idle },
            { A("bore"), (long) pet.Time.Bore },
            { A("summon_cast"), (long) pet.Time.Summon },
            { A("tired"), (long) pet.Time.Tired },
            { A("skill"), (long) pet.Time.Skill },
        });
        return doc;
    }
}
