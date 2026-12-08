using Maple2.File.IO;
using Maple2.File.Parser;
using Maple2.File.Parser.Xml.Quest;
using Maple2.Model.Metadata;

namespace Maple2.File.Ingest.Mapper;

public class QuestChapterMapper : TypeMapper<QuestChapterMetadata> {
    private readonly QuestParser parser;

    public QuestChapterMapper(M2dReader xmlReader, string language) {
        parser = new QuestParser(xmlReader, language);
    }

    // one document per quest line (same chapter id) listing the member
    // quest ids, so servers gate on a line's overall completion
    protected override IEnumerable<QuestChapterMetadata> Map() {
        var byChapter = new Dictionary<int, List<long>>();

        foreach ((int id, string name, QuestData data) in parser.Parse()) {
            int chapterId = data.basic.chapterID;

            if (chapterId > 0) {
                if (!byChapter.TryGetValue(chapterId, out var questIds)) {
                    questIds = new List<long>();
                    byChapter[chapterId] = questIds;
                }

                questIds.Add(id);
            }
        }

        foreach ((int chapterId, var questIds) in byChapter) {
            yield return new QuestChapterMetadata(chapterId, questIds.OrderBy(id => id).ToArray());
        }
    }
}
