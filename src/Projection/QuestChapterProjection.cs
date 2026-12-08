using Maple2.File.Ingest.Etf;
using Maple2.Model.Metadata;
using static Maple2.File.Ingest.Projection.Doc;

namespace Maple2.File.Ingest.Projection;

/// <summary>
/// Projects QuestChapterMetadata into the `quest_chapter:<chapter id>`
/// document: the quest ids of a quest line.
/// </summary>
public static class QuestChapterProjection {
    public static EtfMap Project(QuestChapterMetadata chapter) {
        var doc = new EtfMap();
        doc.Add(A("quest_ids"), chapter.QuestIds.Select(id => (long) id).ToList());
        return doc;
    }
}
