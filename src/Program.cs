using Maple2.Tools;
using Maple2.Tools.Extensions;
using System.Diagnostics;
using System.Globalization;
using Maple2.File.Ingest;
using Maple2.File.Ingest.Etf;
using Maple2.File.Ingest.Mapper;
using Maple2.File.Ingest.Projection;
using Maple2.File.Ingest.Sink;
using Maple2.File.IO;
using Maple2.File.Parser.Flat;
using Maple2.File.Parser.MapXBlock;
using Maple2.File.Parser.Tools;
using Maple2.Model.Metadata;

const string locale = "NA";
string language = "en";

// Force Globalization to en-US because we use periods instead of commas for decimals
CultureInfo.CurrentCulture = new CultureInfo("en-US");

bool dropData = false;
bool dryRun = false;
string? dryRunDir = null;

for (int i = 0; i < args.Length; i++) {
    switch (args[i]) {
        case "--drop-data":
            dropData = true;
            break;
        case "--dry-run":
            dryRun = true;
            dryRunDir = i + 1 < args.Length && !args[i + 1].StartsWith('-') ? args[++i] : null;
            break;
    }
}

DotEnv.Load();

language = (Environment.GetEnvironmentVariable("LANGUAGE") ?? "en").ToLowerInvariant();

string ms2Root = Environment.GetEnvironmentVariable("MS2_DATA_FOLDER")
                 ?? throw new ArgumentException("MS2_DATA_FOLDER environment variable was not set");

string xmlPath = Path.Combine(ms2Root, "Xml.m2d");
string serverPath = Path.Combine(ms2Root, "Server.m2d");

// client layout is Resource/Exported.m2d; also accept a flat copy
string exportedPath = File.Exists(Path.Combine(ms2Root, "Resource/Exported.m2d"))
    ? Path.Combine(ms2Root, "Resource/Exported.m2d")
    : Path.Combine(ms2Root, "Exported.m2d");

if (!File.Exists(xmlPath)) {
    throw new FileNotFoundException($"Could not find Xml.m2d at: {xmlPath}");
}

if (!File.Exists(serverPath)) {
    throw new FileNotFoundException($"Could not find Server.m2d at: {serverPath}\n" +
                                    "You can download this file from here: https://github.com/Zintixx/MapleStory2-XML/releases/latest");
}

bool hasExported = File.Exists(exportedPath);
if (!hasExported) {
    Console.WriteLine("NOTE: Resource/Exported.m2d not found; map entities (portals/spawns/boundings) will be skipped.".ColorYellow());
}

IMetadataSink sink;
if (dryRun) {
    string dir = dryRunDir ?? Path.Combine(Directory.GetCurrentDirectory(), "ingest-dry-run");
    sink = new FileSink(dir);
    Console.WriteLine($"Dry run: documents will be written under {dir}");
} else {
    string host = Environment.GetEnvironmentVariable("REDIS_HOST") ?? "localhost";
    int port = int.TryParse(Environment.GetEnvironmentVariable("REDIS_PORT"), out int parsedPort) ? parsedPort : 6379;
    string? password = Environment.GetEnvironmentVariable("REDIS_PASSWORD");
    sink = new RedisSink(host, port, password);
}

Console.WriteLine("Opening client archives...");

using var xmlReader = new M2dReader(xmlPath);
using var serverReader = new M2dReader(serverPath);

// Filter Xml results based on feature settings.
Filter.Load(xmlReader, locale, "Live");

// tables first: the item projection joins individual-item-drop & break tables
IndividualItemDropTable? individualDropTable = null;
ItemBreakTable? breakTable = null;

await WriteSet("table", () => {
    var mapper = new TableMapper(xmlReader, language);
    mapper.Process();

    foreach (TableMetadata metadata in mapper.Results) {
        switch (metadata.Table) {
            case IndividualItemDropTable drop:
                individualDropTable = drop;
                break;
            case ItemBreakTable breakT:
                breakTable = breakT;
                break;
        }
    }

    var docs = mapper.Results
        .Select(metadata => (Name: Name(metadata.Name), Doc: TableProjection.Project(metadata)))
        .Where(entry => entry.Doc != null)
        .Select(entry => new KeyValuePair<string, byte[]>(entry.Name, EtfWriter.Encode(entry.Doc!)))
        .ToList();

    // server-side monster drop tables; npc drop_info references these box ids
    var dropMapper = new ServerDropMapper(serverReader);
    docs.Add(new KeyValuePair<string, byte[]>(
        "globaldropitembox.xml",
        EtfWriter.Encode(DropProjection.GlobalDropItemBox(dropMapper.GlobalDropItemBox()))));
    docs.Add(new KeyValuePair<string, byte[]>(
        "individualdropitem.xml",
        EtfWriter.Encode(DropProjection.IndividualDropItem(dropMapper.IndividualDropItem()))));
    docs.Add(new KeyValuePair<string, byte[]>(
        "userstat.xml",
        EtfWriter.Encode(new ServerStatMapper(serverReader).UserStats())));

    return docs;
});

await WriteSet("item", () => {
    var mapper = new ItemMapper(xmlReader, language, false);
    mapper.Process();
    return mapper.Results.Select(entry =>
        new KeyValuePair<string, byte[]>($"{entry.Id}", EtfWriter.Encode(ItemProjection.Project(entry, individualDropTable, breakTable))));
});

await WriteSet("npc", () => {
    var mapper = new NpcMapper(xmlReader, language);
    mapper.Process();

    return mapper.Results.Select(entry =>
        new KeyValuePair<string, byte[]>($"{entry.Id}", EtfWriter.Encode(NpcProjection.Project(entry))));
});

await WriteSet("skill", () => {
    var mapper = new SkillMapper(xmlReader, language);
    mapper.Process();
    return mapper.Results.Select(entry =>
        new KeyValuePair<string, byte[]>($"{entry.Id}", EtfWriter.Encode(SkillProjection.Project(entry))));
});

await WriteSet("additional-effect", () => {
    var mapper = new AdditionalEffectMapper(xmlReader);
    mapper.Process();
    return mapper.Results.Select(effect => {
        (string id, EtfMap doc) = AdditionalEffectProjection.Project(effect);
        return new KeyValuePair<string, byte[]>(id, EtfWriter.Encode(doc));
    });
});

if (hasExported) {
    await IngestMaps();
} else {
    Console.WriteLine("Skipping map ingestion (no Exported.m2d).".ColorYellow());
}

Console.WriteLine("Done!".ColorGreen());
sink.Dispose();

// ---- helpers ----

async Task IngestMaps() {
    var mapMapper = new MapMapper(xmlReader, language);
    mapMapper.Process();

    Dictionary<string, MapMetadata> mapsByXBlock =
        mapMapper.Results.GroupBy(metadata => metadata.XBlock).ToDictionary(group => group.Key, group => group.First());

    using var exportedReader = new M2dReader(exportedPath);
    var index = new FlatTypeIndex(exportedReader);
    var parser = new XBlockParser(exportedReader, index);

    var entityMapper = new MapEntityMapper(mapsByXBlock.Keys, parser);
    entityMapper.Process();

    Dictionary<string, List<MapEntity>> entitiesByXBlock = entityMapper.Results
        .GroupBy(entity => entity.XBlock)
        .ToDictionary(group => group.Key, group => group.ToList());

    // hostile npcs indexed by their main tags, for mapspawntag-based mob spawns
    var npcsByTag = new Dictionary<string, List<int>>();
    foreach (NpcMetadata npc in NpcMapper.NpcMetadataById.Values) {
        if (npc.Basic.Friendly != 0 || npc.Id < 20000000) continue;
        foreach (string tag in npc.Basic.MainTags) {
            if (!npcsByTag.TryGetValue(tag, out List<int>? ids)) {
                ids = npcsByTag[tag] = new List<int>();
            }
            ids.Add(npc.Id);
        }
    }

    await WriteSet("map", () => mapsByXBlock.Select(pair => {
        entitiesByXBlock.TryGetValue(pair.Key, out List<MapEntity>? entities);
        return new KeyValuePair<string, byte[]>(
            $"{pair.Value.Id}",
            EtfWriter.Encode(MapProjection.Project(pair.Value, entities ?? new List<MapEntity>(), npcsByTag)));
    }));
}


static string Name(string tableName) =>
    TableProjection.NameOverrides.TryGetValue(tableName, out string? renamed) ? renamed : tableName;

async Task WriteSet(string set, Func<IEnumerable<KeyValuePair<string, byte[]>>> produce) {
    // checksum covers every document id + encoded value so unchanged source data skips the set
    uint checksum = 0;
    var entries = new List<KeyValuePair<string, byte[]>>();
    foreach ((string id, byte[] value) in produce()) {
        entries.Add(new KeyValuePair<string, byte[]>(id, value));
        checksum = Force.Crc32.Crc32CAlgorithm.Append(checksum, System.Text.Encoding.UTF8.GetBytes(id));
        checksum = Force.Crc32.Crc32CAlgorithm.Append(checksum, value);
    }

    Console.Write($"Processing {set} ({entries.Count} docs)... ");
    if (!dropData && await sink.IsUnchangedAsync(set, checksum)) {
        Console.WriteLine("unchanged, skipping".ColorGreen());
        return;
    }

    Stopwatch stopwatch = Stopwatch.StartNew();
    // --drop-data clears the set first so renamed/removed keys don't linger
    if (dropData || dryRun) {
        await sink.DropSetAsync(set);
    }

    await sink.WriteAsync(set, entries, checksum);
    Console.WriteLine($"wrote in {stopwatch.ElapsedMilliseconds}ms");
}
