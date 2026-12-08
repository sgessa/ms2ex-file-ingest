using Maple2.File.IO;
using Maple2.File.Parser;
using Maple2.File.Parser.Xml.Table;
using Maple2.Model.Metadata;

namespace Maple2.File.Ingest.Mapper;

public class PetNpcMapper : TypeMapper<PetNpcMetadata> {
    private readonly TableParser tableParser;

    public PetNpcMapper(M2dReader xmlReader, string language) {
        tableParser = new TableParser(xmlReader, language);
    }

    // npc id -> pet item id: lets servers recognize any npc spawn whose id
    // is a pet's appearance as a tameable wild pet
    protected override IEnumerable<PetNpcMetadata> Map() {
        foreach ((int code, PetProperty property) in tableParser.ParsePetProperty()) {
            if (property.npcID > 0) {
                yield return new PetNpcMetadata(property.npcID, code);
            }
        }
    }
}
