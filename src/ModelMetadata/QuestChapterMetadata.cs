namespace Maple2.Model.Metadata;

// a quest line: every quest sharing a chapter id, ordered by quest id
public record QuestChapterMetadata(
    int ChapterId,
    long[] QuestIds);
