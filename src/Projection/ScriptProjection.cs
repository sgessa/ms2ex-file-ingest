using static Maple2.File.Ingest.Projection.Doc;
using Maple2.File.Ingest.Etf;
using Maple2.Model.Enum;
using Maple2.Model.Metadata;

namespace Maple2.File.Ingest.Projection;

/// <summary>
/// Projects ScriptMetadata into the `script:<id>` documents consumed by
/// ms2ex NPC talk flows: npc scripts keyed by npc id, quest scripts keyed by
/// quest id. The script condition tables (npc/quest script talk gating) ride
/// along as the doc's `conditions` block when the owner has condition rows.
/// </summary>
public static class ScriptProjection {
    public static EtfMap Project(ScriptMetadata script) => Project(script, conditions: null);

    public static EtfMap Project(ScriptMetadata script, IDictionary<int, EtfMap>? conditions) {
        var doc = new EtfMap();
        doc.Add(A("id"), (long) script.Id);
        doc.Add(A("type"), A(ToSnake(script.Type.ToString())));

        var states = new EtfMap();
        foreach ((int stateId, ScriptState state) in script.States.OrderBy(pair => pair.Key)) {
            states.Add(stateId.ToString(), ProjectState(state));
        }

        doc.Add(A("states"), states);

        if (conditions != null && conditions.TryGetValue(script.Id, out EtfMap? conditionDocs)) {
            doc.Add(A("conditions"), conditionDocs);
        }

        return doc;
    }

    private static EtfMap ProjectState(ScriptState state) {
        var doc = new EtfMap();
        doc.Add(A("id"), (long) state.Id);
        doc.Add(A("type"), A(ToSnake(state.Type.ToString())));
        doc.Add(A("pick"), state.Pick);
        doc.Add(A("job_condition"), (long) (state.JobCondition ?? JobCode.None));
        doc.Add(A("contents"), List(state.Contents, ProjectContent));
        return doc;
    }

    private static EtfMap ProjectContent(CinematicContent content) {
        var doc = new EtfMap();
        doc.Add(A("text"), content.Text);
        doc.Add(A("button_type"), (long) content.ButtonType);
        doc.Add(A("function_id"), (long) content.FunctionId);
        doc.Add(A("distractors"), List(content.Distractors, ProjectDistractor));
        doc.Add(A("events"), List(content.Events, ProjectEvent));
        return doc;
    }

    private static EtfMap ProjectDistractor(CinematicDistractor distractor) {
        var doc = new EtfMap();
        doc.Add(A("goto"), List(distractor.Goto, id => (object?) (long) id));
        doc.Add(A("goto_fail"), List(distractor.GotoFail, id => (object?) (long) id));
        return doc;
    }

    private static EtfMap ProjectEvent(CinematicEventScript @event) {
        var doc = new EtfMap();
        doc.Add(A("id"), (long) @event.Id);
        doc.Add(A("contents"), List(@event.Contents, ProjectEventContent));
        return doc;
    }

    private static EtfMap ProjectEventContent(ScriptContent content) {
        var doc = new EtfMap();
        doc.Add(A("text"), content.Text);
        doc.Add(A("voice_id"), content.VoiceId);
        doc.Add(A("illust"), content.Illustration);
        return doc;
    }
}
