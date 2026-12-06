using Maple2.File.Ingest.Etf;
using Maple2.File.Ingest.Mapper;
using Maple2.File.Parser.Xml.Table.Server;
using Xunit;

namespace ms2ex_file_ingest.Tests;

public class ScriptConditionMapperTests {
    [Fact]
    public void ProjectsQuestRequirementsWithNegation() {
        var row = new NpcScriptCondition {
            npcID = 11003060,
            scriptID = 40,
            quest_start = ["!50001533"],
            quest_complete = ["50001533"],
        };

        EtfMap doc = ScriptConditionMapper.Project(ScriptConditionMapper.From(row));

        EtfMap questStarted = Sub(doc, "quest_started");
        Assert.Equal(false, Entry(questStarted, 50001533L));

        EtfMap questCompleted = Sub(doc, "quest_completed");
        Assert.Equal(true, Entry(questCompleted, 50001533L));
    }

    [Fact]
    public void UnsetScalarConditionsProjectAsNil() {
        // attributes the raw rows leave empty impose no constraint: they must
        // not surface as value=0/required=true noise the consumer would have
        // to guard against
        var row = new NpcScriptCondition {
            npcID = 11003060,
            scriptID = 30,
        };

        EtfMap doc = ScriptConditionMapper.Project(ScriptConditionMapper.From(row));

        Assert.Null(Entry(doc, "buff"));
        Assert.Null(Entry(doc, "meso"));
        Assert.Null(Entry(doc, "level"));
        Assert.Null(Entry(doc, "achieve_completed"));
        Assert.Null(Entry(Sub(doc, "wedding"), "hall_state"));

        Assert.Empty(Entries(doc, "job"));
        Assert.Empty(Entries(doc, "items"));
        Assert.Empty(Sub(doc, "quest_started"));
        Assert.Equal(false, Entry(doc, "death_penalty"));
        Assert.Equal(false, Entry(doc, "in_guild"));
    }

    [Fact]
    public void NegatedLevelComparesBelowTheValue() {
        var row = new NpcScriptCondition {
            npcID = 11000780,
            scriptID = 1,
            level = "!30",
            meso = "10000",
        };

        EtfMap doc = ScriptConditionMapper.Project(ScriptConditionMapper.From(row));

        EtfMap level = Sub(doc, "level");
        Assert.Equal(30L, Entry(level, "value"));
        Assert.Equal(false, Entry(level, "required"));

        EtfMap meso = Sub(doc, "meso");
        Assert.Equal(10000L, Entry(meso, "value"));
        Assert.Equal(true, Entry(meso, "required"));
    }

    [Fact]
    public void ItemsPairEachIdWithItsCount() {
        var row = new QuestScriptCondition {
            questID = 94000272,
            scriptID = 200,
            item = ["40000000", "!40012345"],
            itemCount = ["3"],
        };

        EtfMap doc = ScriptConditionMapper.Project(ScriptConditionMapper.From(row));

        List<object?> items = Entries(doc, "items");
        Assert.Equal(2, items.Count);

        EtfMap first = (EtfMap) items[0]!;
        Assert.Equal(40000000L, Entry(first, "item_id"));
        Assert.Equal(3L, Entry(first, "amount"));
        Assert.Equal(true, Entry(first, "required"));

        // a count entry without a matching count defaults to 1
        EtfMap second = (EtfMap) items[1]!;
        Assert.Equal(40012345L, Entry(second, "item_id"));
        Assert.Equal(1L, Entry(second, "amount"));
        Assert.Equal(false, Entry(second, "required"));
    }

    [Fact]
    public void FlagsAndServiceBlocksProjectFromTheRawRow() {
        var row = new NpcScriptCondition {
            npcID = 11000780,
            scriptID = 9001,
            panelty = 1,
            guild = true,
            job = [60, 70],
            maid_auth = true,
            maid_expired = "!1",
            maid_affinity_grade = 4,
            weddingState = 2,
            marriageDate = 12,
        };

        EtfMap doc = ScriptConditionMapper.Project(ScriptConditionMapper.From(row));

        Assert.Equal(true, Entry(doc, "death_penalty"));
        Assert.Equal(true, Entry(doc, "in_guild"));

        List<object?> jobs = Entries(doc, "job");
        Assert.Equal(new List<object?> { 60L, 70L }, jobs);

        EtfMap maid = Sub(doc, "maid");
        Assert.Equal(true, Entry(maid, "authority"));
        Assert.Equal(false, Entry(maid, "expired"));
        Assert.Equal(4L, Entry(maid, "closeness_rank"));

        EtfMap wedding = Sub(doc, "wedding");
        Assert.Equal(2L, Entry(wedding, "user_state"));
        Assert.Equal(12L, Entry(wedding, "marriage_days"));
        Assert.Null(Entry(wedding, "has_reservation"));
    }

    private static object? Entry(EtfMap map, object key) =>
        map.FirstOrDefault(pair => KeyName(pair.Key) == key.ToString()).Value;

    private static EtfMap Sub(EtfMap map, object key) =>
        (EtfMap) (Entry(map, key) ?? new EtfMap());

    private static List<object?> Entries(EtfMap map, string key) =>
        map.Where(pair => KeyName(pair.Key) == key)
            .Select(pair => pair.Value)
            .Cast<List<object?>>()
            .First();

    private static string KeyName(object key) =>
        key is Atom atom ? atom.Name : key.ToString() ?? "";
}
