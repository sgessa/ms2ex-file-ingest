using Maple2.File.IO;
using Maple2.File.IO.Nif;
using Maple2.File.Parser;
using System.Numerics;

namespace Maple2.File.Ingest.Helpers;

// Parses the model archives' NIF documents so navmesh generation can resolve
// the PhysX collision meshes referenced by map entities. Only the parsed
// document set is kept here; the nxs metadata the upstream tool also derives
// is not needed by this ingest.
public static class NifParserHelper {
    public static Dictionary<uint, NifDocument> nifDocuments { get; private set; } = [];

    public static void ParseNif(List<PrefixedM2dReader> modelReaders) {
        Console.WriteLine("Parsing NIF files...");

        NifParser nifParser = new(modelReaders);

        Parallel.ForEach(nifParser.Parse(), (item) => {
            ParseNifDocument(item.llid, item.document);
        });

        nifDocuments = nifDocuments.OrderBy(item => item.Key).ToDictionary(item => item.Key, item => item.Value);
    }

    private static void ParseNifDocument(uint llid, NifDocument document) {
        try {
            document.Parse();
        } catch (InvalidOperationException ex) {
            if (ex.InnerException is NifVersionNotSupportedException) {
                return;
            }
            throw;
        }

        lock (nifDocuments) {
            nifDocuments[llid] = document;
        }
    }
}
