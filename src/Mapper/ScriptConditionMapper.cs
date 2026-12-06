using Maple2.File.Ingest.Etf;
using Maple2.File.IO;
using Maple2.File.Parser;
using Maple2.File.Parser.Xml.Table.Server;
using static Maple2.File.Ingest.Projection.Doc;

namespace Maple2.File.Ingest.Mapper;

/// <summary>
/// Projects the npc/quest script condition tables (Server.m2d
/// table/Server/npcScriptCondition_Final.xml and QuestScriptCondition_final.xml)
/// into the per-owner `conditions` block of `script:<id>` documents: one entry
/// per script state id carrying the talk-gating conditions (job, quests, items,
/// meso, level, achievement, buff, guild, death penalty, maid and wedding
/// checks) the game server evaluates against the talking character.
/// </summary>
public sealed class ScriptConditionMapper {
    private readonly ServerTableParser parser;

    public ScriptConditionMapper(M2dReader xmlReader) {
        parser = new ServerTableParser(xmlReader);
    }

    /// <summary>Owner id (npc or quest id) -> condition doc keyed by state id.</summary>
    public IDictionary<int, EtfMap> Conditions() {
        var byOwner = new Dictionary<int, EtfMap>();

        foreach ((int npcId, IDictionary<int, NpcScriptCondition> scripts) in parser.ParseNpcScriptCondition()) {
            var docs = new EtfMap();
            foreach ((int scriptId, NpcScriptCondition condition) in scripts) {
                docs.Add(scriptId.ToString(), Project(From(condition)));
            }

            byOwner.Add(npcId, docs);
        }

        foreach ((int questId, IDictionary<int, QuestScriptCondition> scripts) in parser.ParseQuestScriptCondition()) {
            var docs = new EtfMap();
            foreach ((int scriptId, QuestScriptCondition condition) in scripts) {
                docs.Add(scriptId.ToString(), Project(From(condition)));
            }

            byOwner.Add(questId, docs);
        }

        return byOwner;
    }

    internal static EtfMap Project(Row row) {
        var questStarted = new EtfMap();
        foreach (string quest in row.QuestStart) {
            if (ParseIntPair(quest) is not (long id, bool required)) {
                continue;
            }

            questStarted.Add(id, required);
        }

        var questCompleted = new EtfMap();
        foreach (string quest in row.QuestComplete) {
            if (ParseIntPair(quest) is not (long id, bool required)) {
                continue;
            }

            questCompleted.Add(id, required);
        }

        var items = new List<object?>();
        for (int i = 0; i < row.Item.Length; i++) {
            if (ParseIntPair(row.Item[i]) is not (long itemId, bool required)) {
                continue;
            }

            int amount = int.TryParse(row.ItemCount.ElementAtOrDefault(i), out int parsed) ? parsed : 1;
            items.Add(new EtfMap {
                { A("item_id"), itemId },
                { A("amount"), (long) amount },
                { A("required"), required },
            });
        }

        return new EtfMap {
            { A("job"), List(row.Job, job => (object?) (long) job) },
            { A("quest_started"), questStarted },
            { A("quest_completed"), questCompleted },
            { A("items"), items },
            { A("buff"), IntPairMap(row.Buff) },
            { A("meso"), IntPairMap(row.Meso) },
            { A("level"), IntPairMap(row.Level) },
            { A("achieve_completed"), IntPairMap(row.AchieveComplete) },
            { A("death_penalty"), row.Penalty == 1 },
            { A("in_guild"), row.Guild },
            { A("maid"), new EtfMap {
                { A("authority"), row.MaidAuthority },
                { A("expired"), row.MaidExpired != "!1" },
                { A("ready_to_pay"), row.MaidReadyToPay != "!1" },
                { A("closeness_rank"), (long) row.MaidAffinityGrade },
                { A("closeness_time"), IntPairMap(row.MaidAffinityTime) },
                { A("mood_time"), IntPairMap(row.MaidMoodTime) },
                { A("days_before_expired"), IntPairMap(row.MaidDaysBeforeExpired) },
            } },
            { A("wedding"), new EtfMap {
                { A("user_state"), row.WeddingState < 0 ? null : (long) row.WeddingState },
                { A("has_reservation"), row.WeddingHallBooking < 0 ? null : row.WeddingHallBooking == 1 },
                { A("marriage_days"), (long) row.MarriageDate },
                { A("hall_state"), StringPairMap(row.WeddingHallState) },
                { A("cooling_off"), row.CoolingOff },
            } },
        };
    }

    // the npc and quest condition rows carry the same attributes
    internal static Row From(NpcScriptCondition c) => new(
        MaidAuthority: c.maid_auth,
        MaidExpired: c.maid_expired,
        MaidReadyToPay: c.maid_ready_to_pay,
        MaidDaysBeforeExpired: c.maid_day_before_expired,
        MaidMoodTime: c.maid_mood_time,
        MaidAffinityTime: c.maid_affinity_time,
        MaidAffinityGrade: c.maid_affinity_grade,
        Job: c.job,
        Level: c.level,
        QuestStart: c.quest_start,
        QuestComplete: c.quest_complete,
        Item: c.item,
        ItemCount: c.itemCount,
        WeddingState: c.weddingState,
        WeddingHallBooking: c.weddingHallBooking,
        MarriageDate: c.marriageDate,
        WeddingHallState: c.weddingHallState,
        CoolingOff: c.coolingOff,
        Buff: c.buff,
        AchieveComplete: c.achieve_complete,
        Meso: c.meso,
        Guild: c.guild,
        Penalty: c.panelty
    );

    internal static Row From(QuestScriptCondition c) => new(
        MaidAuthority: c.maid_auth,
        MaidExpired: c.maid_expired,
        MaidReadyToPay: c.maid_ready_to_pay,
        MaidDaysBeforeExpired: c.maid_day_before_expired,
        MaidMoodTime: c.maid_mood_time,
        MaidAffinityTime: c.maid_affinity_time,
        MaidAffinityGrade: c.maid_affinity_grade,
        Job: c.job,
        Level: c.level,
        QuestStart: c.quest_start,
        QuestComplete: c.quest_complete,
        Item: c.item,
        ItemCount: c.itemCount,
        WeddingState: c.weddingState,
        WeddingHallBooking: c.weddingHallBooking,
        MarriageDate: c.marriageDate,
        WeddingHallState: c.weddingHallState,
        CoolingOff: c.coolingOff,
        Buff: c.buff,
        AchieveComplete: c.achieve_complete,
        Meso: c.meso,
        Guild: c.guild,
        Penalty: c.panelty
    );

    internal sealed record Row(
        bool MaidAuthority,
        string MaidExpired,
        string MaidReadyToPay,
        string MaidDaysBeforeExpired,
        string MaidMoodTime,
        string MaidAffinityTime,
        int MaidAffinityGrade,
        short[] Job,
        string Level,
        string[] QuestStart,
        string[] QuestComplete,
        string[] Item,
        string[] ItemCount,
        int WeddingState,
        int WeddingHallBooking,
        int MarriageDate,
        string WeddingHallState,
        string CoolingOff,
        string Buff,
        string AchieveComplete,
        string Meso,
        bool Guild,
        int Penalty);

    // condition values are "[!]id": the "!" prefix negates the requirement
    // ("quest 94000111 must NOT be started", "below level 30", ...), a plain
    // value asserts it ("quest 94000111 must be started", "level 30+"). An
    // absent or unparsable value carries no constraint -> nil, so consumers
    // skip the field instead of guarding against the {value: 0} noise the
    // raw rows carry for unset attributes.
    private static (long, bool)? ParseIntPair(string input) {
        if (string.IsNullOrWhiteSpace(input)) {
            return null;
        }

        bool required = !input.StartsWith('!');

        if (!required) {
            input = input.TrimStart('!');
        }

        if (!long.TryParse(input, out long key)) {
            return null;
        }

        return (key, required);
    }

    private static (string, bool)? ParseStringPair(string input) {
        if (string.IsNullOrEmpty(input)) {
            return null;
        }

        bool required = !input.StartsWith('!');
        return (required ? input : input[1..], required);
    }

    private static EtfMap? IntPairMap(string input) {
        if (ParseIntPair(input) is not (long value, bool required)) {
            return null;
        }

        return new EtfMap {
            { A("value"), value },
            { A("required"), required },
        };
    }

    private static EtfMap? StringPairMap(string input) {
        if (ParseStringPair(input) is not (string value, bool required)) {
            return null;
        }

        return new EtfMap {
            { A("value"), value },
            { A("required"), required },
        };
    }
}
