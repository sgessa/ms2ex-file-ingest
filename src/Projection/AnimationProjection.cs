using Maple2.File.Ingest.Etf;
using Maple2.Model.Metadata;

namespace Maple2.File.Ingest.Projection;

public static class AnimationProjection {
    public static EtfMap Project(AnimationMetadata metadata) {
        var doc = new EtfMap();
        doc.Add(A("model"), metadata.Model);

        var sequences = new EtfMap();
        foreach ((string name, AnimationSequenceMetadata sequence) in metadata.Sequences) {
            sequences.Add(A(name), (long) sequence.Id);
        }

        doc.Add(A("sequences"), sequences);
        return doc;
    }

    private static Atom A(string name) => new(name);
}
