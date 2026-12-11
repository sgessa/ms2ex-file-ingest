using DotRecast.Core.Numerics;
using DotRecast.Detour;
using DotRecast.Detour.Crowd;
using DotRecast.Detour.Io;
using DotRecast.Recast;
using DotRecast.Recast.Toolset;
using DotRecast.Recast.Toolset.Builder;
using Maple2.Tools;
using Maple2.Tools.DotRecast;
using System.Numerics;
using Maple2.Tools.Extensions;
using System.Diagnostics;
using System.Globalization;
using Maple2.File.Flat;
using Maple2.File.Flat.maplestory2library;
using Maple2.File.Ingest;
using Maple2.File.Ingest.Etf;
using Maple2.File.Ingest.Helpers;
using Maple2.File.Ingest.Mapper;
using Maple2.File.Ingest.Projection;
using Maple2.File.Ingest.Sink;
using Maple2.File.Ingest.Utils;
using Maple2.File.IO;
using Maple2.File.IO.Crypto.Common;
using Maple2.File.Parser;
using Maple2.File.Parser.Xml.Table;
using Maple2.File.Parser.Xml.AI;
using Maple2.File.Parser.Flat;
using Maple2.File.Parser.MapXBlock;
using Maple2.File.Parser.Xml.Table.Server;
using Maple2.File.Parser.Tools;
using Maple2.Model.Enum;
using Maple2.Model.Metadata;

const string locale = "NA";
string language = "en";

// Force Globalization to en-US because we use periods instead of commas for decimals
CultureInfo.CurrentCulture = new CultureInfo("en-US");

bool dropData = false;
bool dryRun = false;
bool probeTicks = false;
bool probeAnimation = false;
bool probeEffects = false;
bool probeSkill = false;
bool surveyAttackConditions = false;
bool probeSource = false;
bool probeMap = false;
bool probeCubeSkills = false;
bool probeTrigger = false;
bool probeAi = false;
string probeAiName = "";
bool probeScript = false;
bool probeConditions = false;
HashSet<int> probeConditionIds = [];
bool probeNpc = false;
string probeNavmeshFile = "";
string probeNavmeshQuery = "";
bool probeQuest = false;
bool runNavmesh = true;
string navmeshXblocks = "";
Dictionary<string, Maple2.Model.Metadata.MapMetadata> mapsByXBlock = new();
int probeMapId = 0;
string probeTriggerFolder = "";
bool probeTriggerAction = false;
string probeTriggerActionName = "";
bool probeMapEntities = false;
bool probeInstanceField = false;
int probeMapEntitiesId = 0;
string probeMapEntitiesFilter = "";
HashSet<int> probeEffectIds = [];
HashSet<int> probeSkillIds = [];
bool probeMagicPath = false;
HashSet<long> probeMagicPathIds = [];
HashSet<int> probeScriptIds = [];
bool probeSpawnTag = false;
int probeSpawnTagMapId = 0;
HashSet<int> probeNpcIds = [];
string probeAnimationModel = "";
HashSet<int> probeQuestIds = [];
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
        case "--probe-instance-field":
            probeInstanceField = true;
            break;
        case "--probe-ticks":
            probeTicks = true;
            break;
        case "--probe-cubeskills":
            probeCubeSkills = true;
            break;
        case "--probe-map":
            probeMap = true;
            probeMapId = i + 1 < args.Length && int.TryParse(args[i + 1], out int probeMapIdValue) ? probeMapIdValue : 0;
            break;
case "--probe-ai":
            probeAi = true;
            probeAiName = i + 1 < args.Length && !args[i + 1].StartsWith('-') ? args[++i] : "";
            break;
case "--probe-trigger":
            probeTrigger = true;
            probeTriggerFolder = i + 1 < args.Length && !args[i + 1].StartsWith('-') ? args[++i] : "";
            break;
case "--probe-trigger-action":
            probeTriggerAction = true;
            probeTriggerActionName = i + 1 < args.Length && !args[i + 1].StartsWith('-') ? args[++i] : "";
            break;
        case "--probe-cubeskills-filter":
            probeCubeSkills = true;
            probeMapEntitiesFilter = i + 1 < args.Length && !args[i + 1].StartsWith('-') ? args[++i] : "";
            break;
case "--probe-map-entities":
            probeMapEntities = true;
            probeMapEntitiesId = i + 1 < args.Length && int.TryParse(args[i + 1], out int probeMapEntitiesValue) ? probeMapEntitiesValue : 0;
            if (probeMapEntities) i++;
            probeMapEntitiesFilter = i + 1 < args.Length && !args[i + 1].StartsWith('-') ? args[++i] : "";
            break;
        case "--probe-spawntag":
            probeSpawnTag = true;
            probeSpawnTagMapId = i + 1 < args.Length && int.TryParse(args[i + 1], out int probeSpawnTagMapIdValue) ? probeSpawnTagMapIdValue : 0;
            break;
        case "--probe-npc":
            probeNpc = true;
            probeNpcIds = (i + 1 < args.Length ? args[++i] : "")
                .Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(int.Parse)
                .ToHashSet();
            break;
        case "--probe-navmesh":
            // coverage probe: --probe-navmesh <file.navmesh> <x> <y> <z> (server units)
            probeNavmeshFile = i + 1 < args.Length ? args[++i] : "";
            probeNavmeshQuery = i + 1 < args.Length ? args[++i] : "";
            break;
        case "--probe-quest":
            probeQuest = true;
            probeQuestIds = (i + 1 < args.Length ? args[++i] : "")
                .Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(int.Parse)
                .ToHashSet();
            break;
        case "--probe-script":
            probeScript = true;
            probeScriptIds = (i + 1 < args.Length ? args[++i] : "")
                .Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(int.Parse)
                .ToHashSet();
            break;
        case "--probe-conditions":
            probeConditions = true;
            probeConditionIds = (i + 1 < args.Length ? args[++i] : "")
                .Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(int.Parse)
                .ToHashSet();
            break;
        case "--navmesh":
            runNavmesh = true;
            navmeshXblocks = i + 1 < args.Length && !args[i + 1].StartsWith('-') ? args[++i] : "";
            break;
        case "--no-navmesh":
            // quick data-only re-ingest: skip the (first-run hours-long)
            // full navmesh build
            runNavmesh = false;
            break;
        case "--probe-effects":
            probeEffects = true;
            probeEffectIds = (i + 1 < args.Length ? args[++i] : "")
                .Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(int.Parse)
                .ToHashSet();
            break;
        case "--probe-animation":
            probeAnimation = true;
            probeAnimationModel = args[i + 1] ?? "";
            break;
        case "--probe-skill":
            probeSkill = true;
            probeSkillIds = (i + 1 < args.Length ? args[++i] : "")
                .Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(int.Parse)
                .ToHashSet();
            break;
        case "--probe-magicpath":
            probeMagicPath = true;
            probeMagicPathIds = (i + 1 < args.Length ? args[++i] : "")
                .Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(long.Parse)
                .ToHashSet();
            break;
        case "--survey-attack-conditions":
            surveyAttackConditions = true;
            break;
        case "--probe-source":
            probeSource = true;
            probeEffectIds = (i + 1 < args.Length ? args[++i] : "")
                .Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(int.Parse)
                .ToHashSet();
            break;
    }
}

DotEnv.Load();

language = (Environment.GetEnvironmentVariable("LANGUAGE") ?? "en").ToLowerInvariant();

string ms2Root = Environment.GetEnvironmentVariable("MS2_DATA_FOLDER")
                 ?? throw new ArgumentException("MS2_DATA_FOLDER environment variable was not set");

// MERET_MARKET_INCLUDE_HIDDEN=1 also sells the legacy shop_merat.xml rows marked visible="0"
bool includeHiddenMeret = Environment.GetEnvironmentVariable("MERET_MARKET_INCLUDE_HIDDEN")?.ToLowerInvariant() is "1" or "true";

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

if (probeNavmeshFile != "") {
    float[] q = probeNavmeshQuery
        .Split(',', StringSplitOptions.RemoveEmptyEntries)
        .Select(float.Parse)
        .ToArray();

    using FileStream fs = new FileStream(probeNavmeshFile, FileMode.Open, FileAccess.Read);
    using BinaryReader br = new BinaryReader(fs);
    DtNavMesh navMesh = new DtMeshSetReader().Read(br, DotRecastHelper.VERTS_PER_POLY);

    RcVec3f center = DotRecastHelper.ToNavMeshSpace(new Vector3(q[0], q[1], q[2]));
    Console.WriteLine(
        $"query (server {q[0]}, {q[1]}, {q[2]}) -> navmesh ({center.X:F2}, {center.Y:F2}, {center.Z:F2})");

    // the reference's own nearest-poly query, with the same box the
    // server's snap uses (2m across, 4m of height tolerance)
    DtNavMeshQuery query = new(navMesh);
    RcVec3f extents = new(2f, 4f, 2f);
    DtQueryDefaultFilter filter = new(
        SampleAreaModifications.SAMPLE_POLYFLAGS_ALL,
        SampleAreaModifications.SAMPLE_POLYFLAGS_DISABLED,
        [1f, 10f, 1f, 1f, 2f, 1.5f]);

    DtStatus status = query.FindNearestPoly(
        center, extents, filter, out long nearestRef, out RcVec3f nearestPt, out _);

    if (!status.Failed() && nearestRef != 0) {
        Vector3 snapped = DotRecastHelper.FromNavMeshSpace(nearestPt);
        Console.WriteLine(
            $"nearest poly: ref={nearestRef} snapped (server {snapped.X:F1}, {snapped.Y:F1}, {snapped.Z:F1})");
    } else {
        Console.WriteLine("nearest poly: none within the query box");
    }

    return;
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

if (probeInstanceField) {
    var tableParser = new ServerTableParser(serverReader);
    foreach ((int instanceId, InstanceField instanceField) in tableParser.ParseInstanceField()) {
        Console.WriteLine(
            $"instance {instanceId}: type={instanceField.instanceType} " +
            $"fields=[{string.Join(',', instanceField.fieldIDs)}] pool={instanceField.poolCount} " +
            $"max={instanceField.maxCount} open={instanceField.openType}/{instanceField.openValue} " +
            $"save={instanceField.isSaveField} npcStatFactor={instanceField.npcStatFactorID}");
    }

    return;
}

if (probeAnimation) {
    ProbeAnimation(xmlReader);
    return;
}

if (probeTicks) {
    ProbeTickSkills(xmlReader);
    return;
}

if (probeEffects) {
    ProbeEffects(xmlReader);
    return;
}

if (probeSkill) {
    ProbeSkills(xmlReader);
    return;
}

if (surveyAttackConditions) {
    SurveyAttackConditions(xmlReader);
    return;
}

if (probeMagicPath) {
    ProbeMagicPaths(xmlReader, language);
    return;
}

if (probeSource) {
    ProbeEffectSource(xmlReader);
    return;
}

if (probeMap) {
    ProbeMap(xmlReader, exportedPath);
    return;
}

if (probeTrigger) {
    ProbeTrigger(xmlReader, probeTriggerFolder);
    return;
}

if (probeTriggerAction) {
    ProbeTriggerAction(xmlReader, probeTriggerActionName);
    return;
}

if (probeAi) {
    ProbeAi(xmlReader, probeAiName);
    return;
}

if (probeCubeSkills) {
    string exportedPathCs = Path.Combine(ms2Root, "Resource/Exported.m2d");
    using var expReaderCs = new M2dReader(exportedPathCs);
    var indexCs = new FlatTypeIndex(expReaderCs);
    var parserCs = new XBlockParser(expReaderCs, indexCs);

    var mapMapperCs = new MapMapper(xmlReader, language);
    mapMapperCs.Process();

    // collect skill ids -> xblock usage, plus per-xblock details for the
    // wanted ids passed as the filter (comma list); no filter = summary only
    var usage = new SortedDictionary<int, List<string>>();
    string[] wanted = probeMapEntitiesFilter.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    foreach (MapMetadata meta in mapMapperCs.Results.DistinctBy(m => m.XBlock)) {
        var local = new List<(int SkillId, int Level, System.Numerics.Vector3 Pos)>();
        parserCs.ParseMap(meta.XBlock, entities => {
            foreach (IMapEntity entity in entities) {
                if (entity is IMS2CubeProp { skillID: > 0, skillLevel: > 0 } cube) {
                    if (!usage.TryGetValue(cube.skillID, out var blocks)) {
                        blocks = [];
                        usage[cube.skillID] = blocks;
                    }

                    if (!blocks.Contains(meta.XBlock)) blocks.Add(meta.XBlock);
                    local.Add((cube.skillID, cube.skillLevel, cube.Position));
                }
            }
        });

        if (local.Count > 0 && wanted.Length > 0) {
            foreach (var (skillId, level, pos) in local.Where(c => wanted.Contains(c.SkillId.ToString()))) {
                Console.WriteLine($"[{meta.Id} {meta.Name}] skill {skillId} lvl {level} at ({pos.X},{pos.Y},{pos.Z}) xblock={meta.XBlock}");
            }
        }
    }

    Console.WriteLine("cube-skill usage across all maps:");
    foreach ((int skillId, var blocks) in usage) {
        Console.WriteLine($"  skill {skillId}: {blocks.Count} xblock(s): {string.Join(", ", blocks.Take(10))}");
    }

    return;
}

if (probeMapEntities && probeMapEntitiesId == 52000066) {
    // debug: what does the mapper yield for this xblock?
    string exportedPathM = Path.Combine(ms2Root, "Resource/Exported.m2d");
    using var expReaderM = new M2dReader(exportedPathM);
    var indexM = new FlatTypeIndex(expReaderM);
    var parserM = new XBlockParser(expReaderM, indexM);
    var mapMapperM = new MapMapper(xmlReader, language);
    mapMapperM.Process();
    var metaM = mapMapperM.Results.First(m => m.XBlock == "52000066_qd");
    var entityMapperM = new MapEntityMapper(new[] { metaM.XBlock }, parserM);
    entityMapperM.Process();
    foreach (var g in entityMapperM.Results.GroupBy(e => e.Block.GetType().Name).OrderBy(g => g.Key)) {
        Console.WriteLine($"{g.Count(),4} {g.Key}");
        if (g.Key.Contains("Skill") || g.Key.Contains("Fluid")) {
            foreach (var e in g.Take(3)) Console.WriteLine($"      {e.Block}");
        }
    }

    return;
}

if (probeMapEntities) {
    ProbeMapEntities(xmlReader, exportedPath, probeMapEntitiesId, probeMapEntitiesFilter);
    return;
}

if (args.Length > 0 && args[0] == "--probe-archive") {
    ProbeArchive(xmlReader, args.Length > 1 ? args[1] : "");
    return;
}

if (args.Length > 0 && args[0] == "--probe-exported") {
    string exportedPath2 = System.IO.Path.Combine(ms2Root, "Resource/Exported.m2d");
    using var expReader = new M2dReader(exportedPath2);
    ProbeArchive(expReader, args.Length > 1 ? args[1] : "*");
    return;
}

if (args.Length > 0 && args[0] == "--probe-object-dump") {
    string name = args.Length > 1 ? args[1] : "";
    foreach (PackFileEntry file in xmlReader.Files.Where(file => file.Name == $"object/{name}.xml")) {
        Console.WriteLine(xmlReader.GetString(file));
    }

    return;
}

if (args.Length > 0 && args[0] == "--probe-xblock-dump") {
    string exportedPath3 = System.IO.Path.Combine(ms2Root, "Resource/Exported.m2d");
    using var expReader3 = new M2dReader(exportedPath3);
    string name = args.Length > 1 ? args[1] : "";
    foreach (PackFileEntry file in expReader3.Files.Where(file => file.Name == $"xblock/{name}.xblock")) {
        Console.WriteLine(expReader3.GetString(file));
    }

    return;
}

if (args.Length > 0 && args[0] == "--probe-archive-dump") {
    foreach (PackFileEntry file in xmlReader.Files.Where(file => file.Name == (args.Length > 1 ? args[1] : ""))) {
        Console.WriteLine(xmlReader.GetString(file));
    }

    return;
}
if (probeScript) {
    ProbeScript(xmlReader, probeScriptIds);
    return;
}

if (probeConditions) {
    ProbeConditions(serverReader, probeConditionIds);
    return;
}

if (probeSpawnTag) {
    ProbeSpawnTag(xmlReader, probeSpawnTagMapId);
    return;
}

if (probeNpc) {
    ProbeNpc(xmlReader, probeNpcIds);
    return;
}

if (probeQuest) {
    ProbeQuest(xmlReader, probeQuestIds);
    return;
}

// tables first: the item projection joins individual-item-drop & break tables
IndividualItemDropTable? individualDropTable = null;
ItemBreakTable? breakTable = null;

// parsed ahead of the table set: the meret market keeps a legacy entry only
// when its item is ingested
var itemMapper = new ItemMapper(xmlReader, language, true);
itemMapper.Process();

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
    docs.Add(new KeyValuePair<string, byte[]>(
        "server.instancefield.xml",
        EtfWriter.Encode(new ServerInstanceFieldMapper(serverReader).InstanceFields())));
    docs.Add(new KeyValuePair<string, byte[]>(
        "server.constants.xml",
        EtfWriter.Encode(new ServerConstantsMapper(serverReader).Constants())));
    docs.Add(new KeyValuePair<string, byte[]>(
        "fish.xml",
        EtfWriter.Encode(FishProjection.Project(new ServerFishMapper(serverReader).Fish()))));
    var shopMapper = new ServerShopMapper(serverReader);
    docs.Add(new KeyValuePair<string, byte[]>(
        "server.shop.xml",
        EtfWriter.Encode(shopMapper.Shop())));
    docs.Add(new KeyValuePair<string, byte[]>(
        "server.shopitem.xml",
        EtfWriter.Encode(shopMapper.ShopItems())));

    HashSet<int> itemIds = itemMapper.Results.Select(item => item.Id).ToHashSet();
    docs.Add(new KeyValuePair<string, byte[]>(
        "server.meretmarket.xml",
        EtfWriter.Encode(new ServerMeretMarketMapper(serverReader).Market(itemIds, includeHiddenMeret))));

    return docs;
});

await WriteSet("item", () => {
    return itemMapper.Results.Select(entry =>
        new KeyValuePair<string, byte[]>($"{entry.Id}", EtfWriter.Encode(ItemProjection.Project(entry, individualDropTable, breakTable))));
});

await WriteSet("animation", () => {
    var mapper = new AnimationMapper(xmlReader);
    mapper.Process();

    // anikey model names are lowercase; npc metadata model names keep their
    // original case, so the lookup key is normalized here
    return mapper.Results.Select(entry =>
        new KeyValuePair<string, byte[]>($"{entry.Model.ToLowerInvariant()}", EtfWriter.Encode(AnimationProjection.Project(entry))));
});

await WriteSet("npc", () => {
    var mapper = new NpcMapper(xmlReader, language);
    mapper.Process();

    return mapper.Results.Select(entry =>
        new KeyValuePair<string, byte[]>($"{entry.Id}", EtfWriter.Encode(NpcProjection.Project(entry))));
});

await WriteSet("pet", () => {
    var mapper = new PetMapper(xmlReader, language);
    mapper.Process();

    return mapper.Results.Select(entry =>
        new KeyValuePair<string, byte[]>($"{entry.Id}", EtfWriter.Encode(PetProjection.Project(entry))));
});

await WriteSet("pet_npc", () => {
    var mapper = new PetNpcMapper(xmlReader, language);
    mapper.Process();

    return mapper.Results.Select(entry =>
        new KeyValuePair<string, byte[]>($"{entry.NpcId}", EtfWriter.Encode(PetNpcProjection.Project(entry))));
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

await WriteSet("quest", () => {
    var mapper = new QuestMapper(xmlReader, language);
    mapper.Process();

    var docs = mapper.Results
        .Select(quest => new KeyValuePair<string, byte[]>($"{quest.Id}", EtfWriter.Encode(QuestProjection.Project(quest))))
        .ToList();

    docs.Add(new KeyValuePair<string, byte[]>("index", EtfWriter.Encode(QuestProjection.Index(mapper.Results))));
    return docs;
});

await WriteSet("quest_chapter", () => {
    var mapper = new QuestChapterMapper(xmlReader, language);
    mapper.Process();

    return mapper.Results.Select(entry =>
        new KeyValuePair<string, byte[]>($"{entry.ChapterId}", EtfWriter.Encode(QuestChapterProjection.Project(entry))));
});

await WriteSet("script", () => {
    // talk-gating conditions per script state; owners without condition rows
    // get no conditions block
    var conditionMapper = new ScriptConditionMapper(serverReader);
    var conditions = conditionMapper.Conditions();

    var mapper = new ScriptMapper(xmlReader, language);
    mapper.Process();
    return mapper.Results.Select(script =>
        new KeyValuePair<string, byte[]>($"{script.Id}", EtfWriter.Encode(ScriptProjection.Project(script, conditions))));
});

await WriteSet("achievement", () => {
    var mapper = new AchievementMapper(xmlReader);
    mapper.Process();

    var docs = mapper.Results
        .Select(achievement => new KeyValuePair<string, byte[]>($"{achievement.Id}", EtfWriter.Encode(AchievementProjection.Project(achievement))))
        .ToList();

    docs.Add(new KeyValuePair<string, byte[]>("index", EtfWriter.Encode(AchievementProjection.Index(mapper.Results))));
    return docs;
});

if (hasExported) {
    await IngestMaps();

    if (runNavmesh) {
        await GenerateNavmeshes();
    }
} else {
    Console.WriteLine("Skipping map ingestion (no Exported.m2d).".ColorYellow());
}

await WriteSet("trigger", () =>
    TriggerScriptExtractor.Extract(xmlReader)
        .Select(pair => new KeyValuePair<string, byte[]>(pair.Key, EtfWriter.Encode(pair.Value))));

Console.WriteLine("Done!".ColorGreen());
sink.Dispose();

// ---- helpers ----

// Generates Recast navmeshes for every map xblock (or only the listed ones)
// from the client's collision geometry and stores them under the "navmesh"
// set for the game server.
async Task GenerateNavmeshes() {
    // the path prefix is hashed into each nif's llid, so these must match
    // the client's own asset paths exactly (reference values)
    var modelReaders = new List<Maple2.File.IO.Nif.PrefixedM2dReader>();

    foreach ((string prefix, string archive) in new[] {
        ("/library/", "Resource/Library.m2d"),
        ("/model/map/", "Resource/Model/Map.m2d"),
        ("/model/effect/", "Resource/Model/Effect.m2d"),
        ("/model/camera/", "Resource/Model/Camera.m2d"),
        ("/model/tool/", "Resource/Model/Tool.m2d"),
        ("/model/item/", "Resource/Model/Item.m2d"),
        ("/model/npc/", "Resource/Model/Npc.m2d"),
        ("/model/path/", "Resource/Model/Path.m2d"),
        ("/model/character/", "Resource/Model/Character.m2d"),
        ("/model/textures/", "Resource/Model/Textures.m2d"),
    }) {
        string path = Path.Combine(ms2Root, archive);
        if (File.Exists(path)) {
            modelReaders.Add(new Maple2.File.IO.Nif.PrefixedM2dReader(prefix, path));
        } else {
            Console.WriteLine($"NOTE: {archive} not found; nif-based collision will be partial.".ColorYellow());
        }
    }

    NifParserHelper.ParseNif(modelReaders);

    using var exportedReader = new M2dReader(exportedPath);
    var index = new FlatTypeIndex(exportedReader);
    var parser = new XBlockParser(exportedReader, index);

    // the default set follows map.xml, exactly like the reference: only
    // xblocks a map.xml entry references get a navmesh. A targeted list
    // limits the run to those xblocks; the hash sidecars keep re-runs
    // incremental
    string[] requested = navmeshXblocks.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    HashSet<string>? xblocks = requested is [] ? mapsByXBlock.Keys.ToHashSet() : requested.ToHashSet();

    var mapper = new NavMeshMapper(parser, xblocks, sink);
    await mapper.SaveAsync();
}

async Task IngestMaps() {
    var mapMapper = new MapMapper(xmlReader, language);
    mapMapper.Process();

    mapsByXBlock =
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

    // monster gates come from the trigger scripts keyed by xblock
    var gatesByXBlock = mapsByXBlock.Keys.ToDictionary(
        xBlock => xBlock,
        xBlock => MobGateExtractor.Extract(xmlReader, xBlock));

    await WriteSet("map", () => mapsByXBlock.Select(pair => {
        entitiesByXBlock.TryGetValue(pair.Key, out List<MapEntity>? entities);
        gatesByXBlock.TryGetValue(pair.Key, out Dictionary<int, (HashSet<int> Meshes, int? GuideEvent)>? gates);
        return new KeyValuePair<string, byte[]>(
            $"{pair.Value.Id}",
            EtfWriter.Encode(MapProjection.Project(pair.Value, entities ?? new List<MapEntity>(), npcsByTag, gates)));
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

void ProbeSkills(M2dReader xmlReader) {
    var skillMapper = new SkillMapper(xmlReader, language);
    skillMapper.Process();

    string Splash(SkillEffectMetadataSplash? s) => s == null
        ? "null"
        : $"interval={s.Interval} delay={s.Delay} removeDelay={s.RemoveDelay} immediate={s.ImmediateActive}";

    string Effects(SkillEffectMetadata[] list) => string.Join(";", list.Select(e =>
        $"{string.Join("+", e.Skills.Select(k => $"{k.Id}@{k.Level}"))} splash=({Splash(e.Splash)}) fireCount={e.FireCount} overlap={e.Condition?.OverlapCount}"));

    foreach (var s in skillMapper.Results) {
        if (!probeSkillIds.Contains(s.Id)) continue;
        var jobs = string.Join(",", s.Levels.Values.First().Condition.JobCode.Select(j => (int) j));
        Console.WriteLine($"--- skill {s.Id} \"{s.Name}\" element={s.Property.Element} atk={s.Property.AttackType} type={s.Property.Type} jobs={jobs} ---");
        foreach ((short lvl, SkillMetadataLevel lv) in s.Levels.OrderBy(kv => kv.Key)) {
            Console.WriteLine($"  lvl {lvl}: levelSkills=[{Effects(lv.Skills ?? [])}]");
            foreach (var motion in lv.Motions ?? []) {
                var mp = motion.MotionProperty;
                Console.WriteLine($"    motion: seq={mp.SequenceName} speed={mp.SequenceSpeed} move={mp.MoveDistance} faceTarget={mp.FaceTarget}");
                foreach (var attack in motion.Attacks ?? []) {
                    Console.WriteLine($"    attack: rate={attack.Damage?.Rate} value={attack.Damage?.Value} count={attack.Damage?.Count} cubePath={attack.CubeMagicPathId} path={attack.MagicPathId} overlap={attack.Arrow?.Overlap} targetCount={attack.TargetCount}");
                    Console.WriteLine($"      skills=[{Effects(attack.Skills ?? [])}]");
                    Console.WriteLine($"      skillsOnDamage=[{Effects(attack.SkillsOnDamage ?? [])}]");
                }
            }
        }
        Console.WriteLine();
    }
}

// audits every attack conditionSkill entry across all skills: which
// beginCondition aspects are populated on non-splash on-hit entries —
// the ones ms2ex would have to evaluate to gate mob hit effects —
// bucketed by player (id < 40000000) vs mob (>= 40000000... mob skills
// live in the 50xxxxxx range) skills
void SurveyAttackConditions(M2dReader xmlReader) {
    var parser = new SkillParser(xmlReader, language);

    int playerAttacks = 0, mobAttacks = 0;
    int playerEntries = 0, mobEntries = 0;
    int playerSplash = 0, mobSplash = 0;
    int playerOnDamage = 0, mobOnDamage = 0;
    int playerWithBegin = 0, mobWithBegin = 0;
    var aspects = new SortedDictionary<string, int>();
    var playerTargetTypes = new SortedDictionary<int, int>();
    var mobTargetTypes = new SortedDictionary<int, int>();

    void Tally(string aspect, bool mob) {
        string key = mob ? "mob  " : "player";
        string full = $"{key} {aspect}";
        aspects[full] = aspects.GetValueOrDefault(full) + 1;
    }

    void TallySub(string kind, Maple2.File.Parser.Xml.Skill.SubConditionTarget? sub, bool mob) {
        if (sub == null) {
            return;
        }

        if (sub.hasBuffID.Length > 0) Tally($"{kind}.hasBuff", mob);
        if (sub.hasNotBuffID.Length > 0) Tally($"{kind}.hasNotBuff", mob);
        if (sub.eventCondition != 0) Tally($"{kind}.eventCondition={sub.eventCondition}", mob);
        if (sub.hasSkillID != 0) Tally($"{kind}.hasSkill", mob);
        if (sub.NpcIDs.Length > 0) Tally($"{kind}.npcIds", mob);
        if (sub.requireStates.Length > 0) Tally($"{kind}.states", mob);
        if (sub.requireSubStates.Length > 0) Tally($"{kind}.subStates", mob);
        if (sub.requireMasteryTypes.Length > 0) Tally($"{kind}.mastery", mob);
        if (sub.compareStat is { Count: > 0 }) Tally($"{kind}.stat", mob);
        if (sub.targetCheckRange > 0 || sub.targetInRangeCount > 0 || sub.targetFriendly != 0) Tally($"{kind}.inRange", mob);
        if (sub.eventSkillID.Length > 0) Tally($"{kind}.eventSkill", mob);
        if (sub.checkActivateBuff.Length > 0) Tally($"{kind}.checkActivateBuff", mob);
    }

    foreach ((int id, string _, Maple2.File.Parser.Xml.Skill.SkillData data) in parser.Parse()) {
        if (data.basic == null) continue;

        bool mob = id >= 50_000_000;
        foreach (var level in data.level) {
            foreach (var motion in level.motion ?? []) {
                foreach (var attack in motion.attack ?? []) {
                    if (mob) {
                        mobAttacks++;
                    } else {
                        playerAttacks++;
                    }

                    foreach (var ts in attack.conditionSkill ?? []) {
                        if (mob) {
                            mobEntries++;
                        } else {
                            playerEntries++;
                        }

                        if (ts.splash) {
                            if (mob) mobSplash++; else playerSplash++;
                            continue;
                        }

                        if (ts.dependOnDamageCount) {
                            if (mob) mobOnDamage++; else playerOnDamage++;
                        }

                        if (mob) {
                            mobTargetTypes[ts.skillTarget] = mobTargetTypes.GetValueOrDefault(ts.skillTarget) + 1;
                        } else {
                            playerTargetTypes[ts.skillTarget] = playerTargetTypes.GetValueOrDefault(ts.skillTarget) + 1;
                        }

                        if (ts.beginCondition == null) continue;
                        if (mob) mobWithBegin++; else playerWithBegin++;

                        var bc = ts.beginCondition;
                        bool statPopulated = bc.stat != null && bc.stat.GetType().GetFields().Any(f => Convert.ChangeType(f.GetValue(bc.stat), f.FieldType) switch {
                            long l => l != 0,
                            float f2 => f2 != 0,
                            _ => false
                        });
                        if (statPopulated) Tally("stat", mob);

                        TallySub("target", bc.skillTarget, mob);
                        TallySub("owner", bc.skillOwner, mob);
                        TallySub("caster", bc.skillCaster, mob);
                    }
                }
            }
        }
    }

    Console.WriteLine($"attacks: player={playerAttacks} mob={mobAttacks}");
    Console.WriteLine($"on-hit+on-damage entries: player={playerEntries} mob={mobEntries}");
    Console.WriteLine($"  splash entries:         player={playerSplash} mob={mobSplash}");
    Console.WriteLine($"  non-splash onDamage:    player={playerOnDamage} mob={mobOnDamage}");
    Console.WriteLine($"  non-splash with begin:  player={playerWithBegin} mob={mobWithBegin}");
    Console.WriteLine($"skillTarget types: player=[{string.Join(", ", playerTargetTypes.Select(kv => kv.Key + ":" + kv.Value))}] mob=[{string.Join(", ", mobTargetTypes.Select(kv => kv.Key + ":" + kv.Value))}]");
    Console.WriteLine("populated condition aspects:");
    foreach ((string aspect, int count) in aspects) {
        Console.WriteLine($"  {aspect}: {count}");
    }
}

void ProbeMagicPaths(M2dReader xmlReader, string lang) {
    var parser = new TableParser(xmlReader, lang);
    if (probeMagicPathIds.Count == 0) {
        var dist = new SortedDictionary<int, int>();
        var multi = 0;
        var traced = 0;
        foreach ((long _, MagicType t) in parser.ParseMagicPath()) {
            foreach (var m in t.move) {
                int look = Convert.ToInt32(m.lookAtType);
                dist[look] = dist.GetValueOrDefault(look) + 1;
                if (m.traceTargetDuration > 0 || (bool) m.traceTargetOffsetPos) traced++;
            }
            if (t.move.Count > 1) multi++;
        }
        Console.WriteLine($"segments by lookAtType: {string.Join(", ", dist.Select(kv => $"{kv.Key}={kv.Value}"))}");
        Console.WriteLine($"paths with trace config: {traced}, multi-segment paths: {multi}");
        return;
    }
    foreach ((long id, MagicType type) in parser.ParseMagicPath().OrderBy(t => t.Id)) {
        if (!probeMagicPathIds.Contains(id)) continue;
        Console.WriteLine($"--- magic path {id}: {type.move.Count} segment(s) ---");
        foreach (var m in type.move) {
            var fields = m.GetType().GetFields().OrderBy(f => f.Name).ToArray();
            foreach (var field in fields) {
                Console.WriteLine($"  {field.Name} = {field.GetValue(m)}");
            }
            Console.WriteLine();
        }
    }
}

void ProbeEffects(M2dReader xmlReader) {
    var effectMapper = new AdditionalEffectMapper(xmlReader);
    effectMapper.Process();

    string Basic(IReadOnlyDictionary<BasicAttribute, long> d) => string.Join(",", d.Select(kv => $"{kv.Key}:{kv.Value}"));
    string Rate(IReadOnlyDictionary<BasicAttribute, float> d) => string.Join(",", d.Select(kv => $"{kv.Key}:{kv.Value}"));
    string Special(IReadOnlyDictionary<SpecialAttribute, float> d) => string.Join(",", d.Select(kv => $"{kv.Key}:{kv.Value}"));
    string Effects(SkillEffectMetadata[] list) => string.Join(",", list.Select(x => string.Join("+", x.Skills.Select(k => $"{k.Id}@{k.Level}"))));

    foreach (var e in effectMapper.Results) {
        if (!probeEffectIds.Contains(e.Id)) continue;
        Console.WriteLine($"--- effect {e.Id}@{e.Level} ---");
        Console.WriteLine($"property: dur={e.Property.DurationTick} int={e.Property.IntervalTick} delay={e.Property.DelayTick} maxCount={e.Property.MaxCount} type={e.Property.Type} category={e.Property.Category} event={e.Property.EventType} group={e.Property.Group} keepCond={e.Property.KeepCondition} resetCond={e.Property.ResetCondition} dotCond={e.Property.DotCondition} ride={e.Property.RideId} immuneBreak={e.Property.ImmuneBreak} stun={e.Property.Stun} cooldown={e.Property.CooldownTime} clearDist={e.Property.ClearOnDistanceFromCaster}");
        Console.WriteLine($"condition: {e.Condition}");
        Console.WriteLine($"status values: {Basic(e.Status.Values)}");
        Console.WriteLine($"status rates: {Rate(e.Status.Rates)}");
        Console.WriteLine($"status specialValues: {Special(e.Status.SpecialValues)}");
        Console.WriteLine($"status specialRates: {Special(e.Status.SpecialRates)}");
        Console.WriteLine($"status resistances: {Rate(e.Status.Resistances)}");
        Console.WriteLine($"status compulsion: {e.Status.Compulsion} conversion: {e.Status.Conversion} immuneBreak: {e.Status.ImmuneBreak} invincible: {e.Status.Invincible} deathResHp: {e.Status.DeathResistanceHp}");
        Console.WriteLine($"update cancel: {(e.Update.Cancel?.Ids is null ? "none" : string.Join(",", e.Update.Cancel.Ids))} checkSameCaster: {e.Update.Cancel?.CheckSameCaster} duration: {string.Join(";", (e.Update.Duration ?? []).Select(d => $"{d.Id}:{d.Rate}:{d.Value}"))} resetCooldown: {string.Join(",", e.Update.ResetCooldown)}");
        Console.WriteLine($"reflect rate: {e.Reflect.Rate} effect: {e.Reflect.EffectId}@{e.Reflect.EffectLevel} count: {e.Reflect.Count}");
        Console.WriteLine($"consume: hpRate={e.Consume.HpRate} spRate={e.Consume.SpRate} invoke: {e.InvokeEffect} modifyOverlap: [{string.Join(",", e.ModifyOverlapCount.Select(m => $"{m.Id}:{m.OffsetCount}"))}]");
        Console.WriteLine($"dot: {(e.Dot?.Damage == null ? "none" : $"damage(type={e.Dot.Damage.Type} elem={e.Dot.Damage.Element} rate={e.Dot.Damage.Rate} hp={e.Dot.Damage.HpValue} const={e.Dot.Damage.IsConstDamage} notKill={e.Dot.Damage.NotKill})")}{(e.Dot?.Buff == null ? "" : $" buff(id={e.Dot.Buff.Id}@{e.Dot.Buff.Level} target={e.Dot.Buff.Target})")}");
        Console.WriteLine($"skills: {Effects(e.Skills)} tickSkills: {Effects(e.TickSkills)} recovery: {e.Recovery} shield: {e.Shield}");
        Console.WriteLine();
    }
}

void ProbeAnimation(M2dReader xmlReader) {
    var mapper = new AnimationMapper(xmlReader);
    mapper.Process();

    AnimationMetadata? animation =
        mapper.Results.FirstOrDefault(entry => entry.Model == probeAnimationModel);

    if (animation is null) {
        Console.WriteLine($"no animation for model {probeAnimationModel}");
        return;
    }

    foreach ((string name, AnimationSequenceMetadata sequence) in animation.Sequences) {
        var names = sequence.Keys.Select(key => key.Name).ToList();
        var duplicates = names.GroupBy(n => n).Where(group => group.Count() > 1)
            .Select(group => $"{group.Key} x{group.Count()}")
            .ToList();

        Console.WriteLine($"{name}: {names.Count} keys, {duplicates.Count} duplicate names");
        foreach (string duplicate in duplicates) {
            Console.WriteLine($"    {duplicate}");
        }
    }
}

void ProbeTickSkills(M2dReader xmlReader) {
    var effectMapper = new AdditionalEffectMapper(xmlReader);
    effectMapper.Process();
    var effects = effectMapper.Results.ToList();

    string Summary(AdditionalEffectMetadata? e) {
        if (e == null) return "?";
        string rec = e.Recovery == null ? "" : $"rec:{e.Recovery.HpValue}";
        string dot = e.Dot?.Damage == null ? "" : $"dot:{e.Dot.Damage.Rate}";
        string status = e.Status == null ? "" : $"status:{e.Status.Values.Count + e.Status.Rates.Count}";
        string ticks = e.TickSkills.Length == 0 ? "" : $"ticks:{e.TickSkills.Length}";
        return string.Join(" ", new[] { rec, dot, status, ticks }.Where(s => s.Length > 0));
    }

    AdditionalEffectMetadata? GetEffect(int id, int level) =>
        effects.FirstOrDefault(e => e.Id == id && e.Level == level);

    Console.WriteLine("=========== EFFECTS WITH TICK SKILLS ===========");
    foreach (var e in effects) {
        if (e.TickSkills.Length == 0) continue;
        string chain = string.Join(",", e.TickSkills.SelectMany(x => x.Skills.Select(k => $"{k.Id}@{k.Level}({Summary(GetEffect(k.Id, k.Level))})")));
        Console.WriteLine($"effect {e.Id}@{e.Level} dur={e.Property.DurationTick} int={e.Property.IntervalTick} -> {chain}");
    }

    Console.WriteLine("\n=========== SKILLS THAT APPLY THOSE EFFECTS ===========");
    var skillMapper = new SkillMapper(xmlReader, language);
    skillMapper.Process();
    var tickingIds = effects.Where(e => e.TickSkills.Length > 0).Select(e => e.Id).ToHashSet();

    foreach (var s in skillMapper.Results) {
        var applied = new List<string>();
        foreach (var lv in s.Levels.Values) {
            foreach (var effect in (lv.Skills ?? [])) {
                foreach (var sub in effect.Skills) {
                    if (tickingIds.Contains(sub.Id)) applied.Add($"{sub.Id}@{sub.Level}");
                }
            }
            foreach (var motion in lv.Motions ?? []) {
                foreach (var attack in motion.Attacks ?? []) {
                    foreach (var effect in (attack.Skills ?? []).Concat(attack.SkillsOnDamage ?? [])) {
                        foreach (var sub in effect.Skills) {
                            if (tickingIds.Contains(sub.Id)) applied.Add($"{sub.Id}@{sub.Level}");
                        }
                    }
                }
            }
        }
        if (applied.Count > 0) {
            Console.WriteLine($"skill {s.Id} \"{s.Name}\" -> {string.Join(",", applied.Distinct())}");
        }
    }
}

// Dumps the raw trigger-script XMLs under trigger/<folder>/ so map trigger
// behavior can be inspected without a full ingest.
void ProbeTrigger(M2dReader xmlReader, string folder) {
    if (string.IsNullOrEmpty(folder)) {
        Console.WriteLine("usage: --probe-trigger <folder>  (the xblock name, e.g. 52000065_qd)");
        return;
    }

    IEnumerable<PackFileEntry> files = xmlReader.Files.Where(file => file.Name.StartsWith($"trigger/{folder}/"));
    foreach (PackFileEntry file in files) {
        Console.WriteLine($"===== {file.Name} =====");
        Console.WriteLine(xmlReader.GetString(file));
    }
}

// Dumps every trigger script that invokes the given action/condition name,
// one line per call site (xblock folder, script file, raw XML snippet), so
// an action's real argument shapes can be surveyed before implementing it.
// Matches on the canonical snake_case name after translating the raw
// localized name the same way the extractor does.

// Dumps an AI decision-tree script (the ai/*.xml xblock entries) as an
// indented tree: node/condition type with its scalar attributes, so a
// behavior can be implemented against the client's actual script rather
// than guessed at.
void ProbeAi(M2dReader xmlReader, string name) {
    string serverPath = Path.Combine(ms2Root, "Server.m2d");
    using var serverReader = new M2dReader(serverPath);
    var parser = new AiParser(serverReader);

    if (string.IsNullOrEmpty(name)) {
        Console.WriteLine("all ai scripts:");
        foreach ((string aiName, _) in parser.Parse()) {
            Console.WriteLine($"  {aiName}");
        }

        return;
    }

    int hits = 0;
    foreach ((string scriptName, NpcAi data) in parser.Parse()) {
        if (!scriptName.Contains(name, StringComparison.OrdinalIgnoreCase)) {
            continue;
        }

        Console.WriteLine($"=== {scriptName} ===");
        DumpAiEntries(data.Reserved, "reserved", "  ");
        DumpAiEntries(data.Battle, "battle", "  ");
        DumpAiEntries(data.BattleEnd, "battleEnd", "  ");

        foreach (AiPresetEntry preset in data.AiPresets) {
            Console.WriteLine($"  preset {preset.name}:");
            DumpAiEntries(preset.Entries, "", "    ");
        }

        hits++;
    }
    Console.WriteLine($"{hits} script(s) matching {name}");
}

void DumpAiEntries(IEnumerable<Entry> entries, string label, string indent) {
    if (label != "") {
        Console.WriteLine($"{indent}{label}:");
    }

    foreach (Entry entry in entries) {
        DumpAiEntry(entry, label == "" ? indent : indent + "  ");
    }
}

void DumpAiEntry(Entry entry, string indent) {
    var scalars = entry.GetType()
        .GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance)
        .Where(field => field.FieldType.IsPrimitive || field.FieldType == typeof(string) ||
                        field.FieldType == typeof(System.Numerics.Vector3))
        .Select(field => $"{field.Name}={field.GetValue(entry)}");

    string kind = entry is ConditionEntry ? "cond" : "node";
    Console.WriteLine($"{indent}[{kind}] {entry.GetType().Name} name={entry.name} {string.Join(" ", scalars)}");

    IEnumerable<Entry> children = entry switch {
        NodeEntry node => node.Entries,
        ConditionEntry condition => condition.Entries,
        _ => Enumerable.Empty<Entry>()
    };

    DumpAiEntries(children, "", indent + "  ");
}

void ProbeTriggerAction(M2dReader xmlReader, string action) {
    if (string.IsNullOrEmpty(action)) {
        Console.WriteLine("usage: --probe-trigger-action <name>  (e.g. set_skill)");
        return;
    }

    int hits = 0;
    foreach (PackFileEntry file in xmlReader.Files.Where(file => file.Name.StartsWith("trigger/"))) {
        string xml = xmlReader.GetString(file);
        foreach (string line in xml.Split('\n')) {
            int nameIdx = line.IndexOf("name=\"");
            if (nameIdx < 0) continue;
            int start = nameIdx + "name=\"".Length;
            int end = line.IndexOf('"', start);
            if (end < 0) continue;
            string rawName = line[start..end];

            string translated = TriggerTranslate.ToSnakeCase(TriggerTranslate.TranslateAction(rawName));
            if (translated != action) {
                translated = TriggerTranslate.ToSnakeCase(TriggerTranslate.TranslateCondition(rawName));
            }

            if (translated == action) {
                string folder = file.Name.Split('/')[1];
                Console.WriteLine($"{folder}/{Path.GetFileNameWithoutExtension(file.Name)}: {line.Trim()}");
                hits++;
            }
        }
    }
    Console.WriteLine($"{hits} call(s) of {action}");
}

// Dumps the mapspawntag table rows for a map plus the tag->npc join the mob
// spawn projection performs: per region row its tag set, and per tag every
// hostile npc carrying it (id, level, difficulty, tags), so over-wide pools
// can be audited against the client's per-map monster list.
void ProbeSpawnTag(M2dReader xmlReader, int mapId) {
    var mapMapper = new MapMapper(xmlReader, language);
    mapMapper.Process();
    MapMetadata? meta = mapMapper.Results.FirstOrDefault(m => m.Id == mapId);
    if (meta == null) {
        Console.WriteLine($"map {mapId} not found");
        return;
    }

    var npcMapper = new NpcMapper(xmlReader, language);
    npcMapper.Process();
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

    Console.WriteLine($"map {mapId} ({meta.Name}) xblock={meta.XBlock}");
    foreach (MapMetadataSpawn spawn in meta.Spawns) {
        Console.WriteLine($"  spawn {spawn.Id} pop={spawn.Population} difficulty={spawn.MinDifficulty}..{spawn.MaxDifficulty} tags=[{string.Join(",", spawn.Tags)}]");
        var pooled = new SortedSet<int>();
        foreach (string tag in spawn.Tags) {
            if (!npcsByTag.TryGetValue(tag, out List<int>? ids)) continue;
            foreach (int npcId in ids) {
                pooled.Add(npcId);
                NpcMetadata npc = NpcMapper.NpcMetadataById[npcId];
                Console.WriteLine($"    tag '{tag}' -> npc {npcId} lvl={npc.Basic.Level} difficulty={npc.Basic.Difficulty} rare={npc.Basic.RareDegree} mainTags=[{string.Join(",", npc.Basic.MainTags)}] subTags=[{string.Join(",", npc.Basic.SubTags)}]");
            }
        }
        var inRange = pooled.Where(id => {
            NpcMetadata npc = NpcMapper.NpcMetadataById[id];
            return npc.Basic.Difficulty >= spawn.MinDifficulty && npc.Basic.Difficulty <= spawn.MaxDifficulty;
        }).ToList();
        Console.WriteLine($"    pool={pooled.Count} in-difficulty={inRange.Count}: {string.Join(",", inRange)}");
    }
}

// Dumps raw talk-script XMLs so npc/quest dialogue flows can be inspected
// without a full ingest: npc scripts live at script/npc/<id>.xml, quest
// scripts are <quest id="..."> blocks inside the grouped
// script/quest/questscript_*.xml files.
// Dumps an npc's model name and the animation sequences its model
// exposes, so emotion-loop lookups can be verified against source data.
void ProbeNpc(M2dReader xmlReader, HashSet<int> ids) {
    if (ids.Count == 0) {
        Console.WriteLine("usage: --probe-npc <id,id>");
        return;
    }

    var npcMapper = new NpcMapper(xmlReader, language);
    npcMapper.Process();

    var animationMapper = new AnimationMapper(xmlReader);
    animationMapper.Process();
    Dictionary<string, AnimationMetadata> animationsByModel =
        animationMapper.Results.ToDictionary(data => data.Model, data => data, StringComparer.OrdinalIgnoreCase);

    foreach (int id in ids) {
        if (!NpcMapper.NpcMetadataById.TryGetValue(id, out NpcMetadata? npc)) {
            Console.WriteLine($"npc {id} not found");
            continue;
        }

        Console.WriteLine($"npc {id} model={npc.Model.Name}");
        if (!animationsByModel.TryGetValue(npc.Model.Name, out AnimationMetadata? animation)) {
            Console.WriteLine($"  no animation table for model {npc.Model.Name}");
            continue;
        }

        Console.WriteLine($"  {animation.Sequences.Count} sequences; emotion/lie/down entries:");
        foreach ((string name, AnimationSequenceMetadata sequence) in animation.Sequences) {
            if (name.Contains("Emotion", StringComparison.OrdinalIgnoreCase)
                || name.Contains("lie", StringComparison.OrdinalIgnoreCase)
                || name.Contains("Down", StringComparison.OrdinalIgnoreCase)) {
                Console.WriteLine($"    {name} (id={sequence.Id})");
            }
        }
    }
}

// Dumps a quest's parsed metadata straight from QuestMapper, bypassing our
// own projection layer, to audit fields like SummonPortal/Dispatch against
// the raw client data.
void ProbeQuest(M2dReader xmlReader, HashSet<int> ids) {
    if (ids.Count == 0) {
        Console.WriteLine("usage: --probe-quest <id,id>");
        return;
    }

    var mapper = new QuestMapper(xmlReader, language);
    mapper.Process();

    Dictionary<int, QuestMetadata> byId = mapper.Results.ToDictionary(q => q.Id);
    foreach (int id in ids) {
        if (!byId.TryGetValue(id, out QuestMetadata? quest)) {
            Console.WriteLine($"quest {id} not found");
            continue;
        }

        Console.WriteLine($"===== quest {id} \"{quest.Name}\" =====");
        Console.WriteLine($"  StartNpc={quest.Basic.StartNpc} CompleteNpc={quest.Basic.CompleteNpc}");
        Console.WriteLine($"  SummonPortal={quest.SummonPortal}");
        Console.WriteLine($"  Dispatch={quest.Dispatch}");
        Console.WriteLine($"  GoToNpc={quest.GoToNpc}");
        Console.WriteLine($"  RemoteAccept={quest.RemoteAccept}");
        Console.WriteLine($"  RemoteComplete={quest.RemoteComplete}");
    }
}

// Dumps the projected script-condition rows for the given npc/quest ids: the
// `conditions` block that rides along in `script:<id>` documents.
void ProbeConditions(M2dReader serverReader, HashSet<int> ids) {
    if (ids.Count == 0) {
        Console.WriteLine("usage: --probe-conditions <id,id>  (npc ids or quest ids)");
        return;
    }

    var conditions = new ScriptConditionMapper(serverReader).Conditions();

    foreach (int id in ids) {
        if (!conditions.TryGetValue(id, out EtfMap? states)) {
            Console.WriteLine($"===== no condition rows for {id} =====");
            continue;
        }

        Console.WriteLine($"===== conditions {id} =====");
        foreach (KeyValuePair<object, object?> state in states) {
            Console.WriteLine($"  state {state.Key}:");
            FormatDoc(state.Value!, 2);
        }
    }
}

// renders a projected ETF doc as indented `key: value` lines for probes
void FormatDoc(object? value, int indent) {
    string pad = new string(' ', indent * 2);

    switch (value) {
        case EtfMap map:
            foreach (KeyValuePair<object, object?> pair in map) {
                if (pair.Value is EtfMap or List<object?>) {
                    Console.WriteLine($"{pad}{KeyString(pair.Key)}:");
                    FormatDoc(pair.Value, indent + 1);
                } else {
                    Console.WriteLine($"{pad}{KeyString(pair.Key)}: {ValueString(pair.Value)}");
                }
            }

            break;
        case List<object?> list:
            foreach (object? entry in list) {
                if (entry is EtfMap or List<object?>) {
                    FormatDoc(entry, indent);
                    Console.WriteLine(pad + "-");
                } else {
                    Console.WriteLine($"{pad}- {ValueString(entry)}");
                }
            }

            break;
        default:
            Console.WriteLine($"{pad}{ValueString(value)}");
            break;
    }
}

string KeyString(object key) => key is Atom atom ? atom.Name : key.ToString() ?? "";

string ValueString(object? value) => value switch {
    Atom atom => atom.Name,
    null => "nil",
    _ => value.ToString() ?? "",
};

void ProbeScript(M2dReader xmlReader, HashSet<int> ids) {
    if (ids.Count == 0) {
        Console.WriteLine("usage: --probe-script <id,id>  (npc ids or quest ids)");
        return;
    }

    foreach (int id in ids) {
        PackFileEntry? npcFile = xmlReader.Files.FirstOrDefault(entry =>
            entry.Name.Equals($"script/npc/{id}.xml", StringComparison.OrdinalIgnoreCase));
        if (npcFile != null) {
            Console.WriteLine($"===== {npcFile.Name} =====");
            Console.WriteLine(xmlReader.GetString(npcFile));
            continue;
        }

        bool found = false;
        foreach (PackFileEntry file in xmlReader.Files.Where(entry => entry.Name.StartsWith("script/quest/", StringComparison.OrdinalIgnoreCase))) {
            string xml = xmlReader.GetString(file);
            string marker = $"<quest id=\"{id}\">";
            int idx = xml.IndexOf(marker, StringComparison.Ordinal);
            if (idx < 0) continue;

            found = true;
            int end = xml.IndexOf("</quest>", idx, StringComparison.Ordinal);
            Console.WriteLine($"===== {file.Name} (quest {id}) =====");
            Console.WriteLine(xml.Substring(idx, end + 8 - idx));
            break;
        }

        if (!found) {
            Console.WriteLine($"===== no script entry for {id} =====");
        }
    }
}

// Dumps every raw SpawnPointNPC entity of a map's xblock so the NpcList
// filtering done by MapEntityMapper can be audited against source data.
void ProbeMap(M2dReader xmlReader, string exportedPath) {
    var mapMapper = new MapMapper(xmlReader, language);
    mapMapper.Process();
    MapMetadata? meta = mapMapper.Results.FirstOrDefault(m => m.Id == probeMapId);
    if (meta == null) {
        Console.WriteLine($"map {probeMapId} not found");
        return;
    }
    Console.WriteLine($"map {probeMapId} -> xblock {meta.XBlock}");

    var npcMapper = new NpcMapper(xmlReader, language);
    npcMapper.Process();
    Console.WriteLine($"npc metadata loaded: {NpcMapper.NpcMetadataById.Count}");

    using var exportedReader = new M2dReader(exportedPath);
    var index = new FlatTypeIndex(exportedReader);
    var parser = new XBlockParser(exportedReader, index);
    var entityMapper = new MapEntityMapper(new[] { meta.XBlock }, parser);
    entityMapper.Process();
    foreach (MapEntity e1 in entityMapper.Results) {
        if (e1.Block is Liftable lf) {
            Console.WriteLine($"Liftable uuid={e1.Guid.ToString("N")} item={lf.ItemId} count={lf.ItemStackCount} lifetime={lf.ItemLifetime} finish={lf.FinishTime} regen={lf.RegenCheckTime} pos={lf.Position}");
        }

        if (e1.Block is Ms2TriggerSkill skill) {
            Console.WriteLine($"TriggerSkill triggerId={skill.TriggerId} skillId={skill.SkillId} level={skill.Level} visible={skill.Visible} count={skill.Count} pos={skill.Position} rot={skill.Rotation}");
        }    }

    parser.ParseMap(meta.XBlock, entities => {
        foreach (IMapEntity entity in entities) {

            if (entity is not ISpawnPointNPC sp) continue;
            Console.WriteLine(
                $"SpawnPointNPC entity={entity.EntityId} spid={sp.SpawnPointID} npcCount={sp.NpcCount}"
                + $" regen={sp.RegenCheckTime} onFieldCreate={sp.IsSpawnOnFieldCreate} team={sp.TeamID}"
                + $" pos={sp.Position} rot={sp.Rotation}");
            foreach ((string npcKey, string countValue) in sp.NpcList) {
                bool idParsed = int.TryParse(npcKey, out int npcId);
                bool known = idParsed && NpcMapper.NpcMetadataById.ContainsKey(npcId);
                bool countParsed = int.TryParse(countValue, out int count);
                int effectiveCount = !countParsed ? 1 : (npcId == count ? 1 : count);
                string verdict = !idParsed ? "DROP:key-not-int"
                    : !known ? "DROP:no-npc-metadata"
                    : $"keep count={effectiveCount}" + (countParsed && npcId == count ? " (count==id forced to 1)" : "");
                Console.WriteLine($"    npc={npcKey} count={countValue} metaKnown={known} -> {verdict}");
            }
        }
    });
}

// Lists archive entries whose path starts with the given prefix (e.g.
// "trigger/02000083"), so the xblock/trigger layout of a map folder can be
// inspected without extracting the archives.
void ProbeArchive(M2dReader xmlReader, string prefix) {
    if (prefix == "*") {
        foreach (var group in xmlReader.Files
                     .Select(file => file.Name.Split('/')[0])
                     .Distinct()
                     .OrderBy(name => name)) {
            Console.WriteLine(group);
        }

        return;
    }

    if (prefix.EndsWith("/")) {
        // list the child name right below this folder level, grouped
        foreach (var group in xmlReader.Files
                     .Where(file => file.Name.StartsWith(prefix))
                     .Select(file => file.Name[prefix.Length..].Split('/')[0])
                     .Distinct()
                     .OrderBy(name => name)) {
            Console.WriteLine(group);
        }

        return;
    }

    foreach (PackFileEntry file in xmlReader.Files.Where(file => file.Name.StartsWith(prefix))) {
        Console.WriteLine(file.Name);
    }
}

// Dumps the distinct entity types (and ids) inside a map's xblock so an
// unrecognized gameplay object can be identified against the flat types
void ProbeMapEntities(M2dReader xmlReader, string exportedPath, int mapId, string filter) {
    var mapMapper = new MapMapper(xmlReader, language);
    mapMapper.Process();
    MapMetadata? meta = mapMapper.Results.FirstOrDefault(m => m.Id == mapId);
    if (meta == null) {
        Console.WriteLine($"map {mapId} not found");
        return;
    }

    Console.WriteLine($"map {mapId} -> xblock {meta.XBlock}");

    using var exportedReader = new M2dReader(exportedPath);
    var index = new FlatTypeIndex(exportedReader);
    var parser = new XBlockParser(exportedReader, index);

    var types = new SortedDictionary<string, int>();
    var details = new List<(string Name, string Detail)>();
    parser.ParseMap(meta.XBlock, entities => {
        foreach (IMapEntity entity in entities) {
            string name = entity.GetType().Name;
            types[name] = types.GetValueOrDefault(name) + 1;

            bool matches = !string.IsNullOrEmpty(filter) && name.Contains(filter, StringComparison.OrdinalIgnoreCase);
            if (!matches) {
                var modelProp = entity.GetType().GetProperty("ModelName");
                var modelName = modelProp?.GetValue(entity) as string ?? "";
                matches = modelName.Contains(filter, StringComparison.OrdinalIgnoreCase);
            }

            if (matches) {
                string detail = entity.EntityName;
                const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance;
                foreach (var member in entity.GetType().GetProperties(flags).Cast<System.Reflection.MemberInfo>()
                             .Concat(entity.GetType().GetFields(flags).Cast<System.Reflection.MemberInfo>())) {
                    if (member.Name is "Position" or "Rotation" or "EntityId" or "EntityName" or "Entries") continue;
                    object? value = (member as System.Reflection.PropertyInfo)?.GetValue(entity) ?? (member as System.Reflection.FieldInfo)?.GetValue(entity);
                    if (value != null && !string.Equals(value.ToString(), string.Empty) && value.ToString() != "0") detail += $" {member.Name}={value}";
                }

                System.Reflection.PropertyInfo? pos = entity.GetType().GetProperty("Position", flags);
                object? position = pos?.GetValue(entity) ?? entity.GetType().GetField("Position", flags)?.GetValue(entity);
                if (position != null) detail = $"pos={position} {detail}";

                details.Add((name, detail));
            }
        }
    });

    foreach ((string name, int count) in types) {
        if (string.IsNullOrEmpty(filter) || name.Contains(filter, StringComparison.OrdinalIgnoreCase)) {
            Console.WriteLine($"{count,4} {name}");
        }
    }

    foreach ((string name, string detail) in details) {
        Console.WriteLine($"  [{name}] {detail}");
    }
}

void ProbeEffectSource(M2dReader xmlReader) {
    // reverse lookup: for each probe effect id, list every skill and every
    // effect that references it (attack skills, level skills, skills,
    // tick_skills, dot.buff, modify_overlap)
    var skillMapper = new SkillMapper(xmlReader, language);
    skillMapper.Process();
    var effectMapper = new AdditionalEffectMapper(xmlReader);
    effectMapper.Process();
    var effects = effectMapper.Results.ToList();

    string EffectName(int id, int level) {
        var e = effects.FirstOrDefault(x => x.Id == id && x.Level == level);
        if (e == null) return "?";
        return $"dur={e.Property.DurationTick} int={e.Property.IntervalTick} max={e.Property.MaxCount} dot={(e.Dot?.Damage == null ? "none" : $"rate={e.Dot.Damage.Rate}")} skills={string.Join("+", (e.Skills ?? []).SelectMany(x => x.Skills).Select(k => $"{k.Id}@{k.Level}"))}";
    }

    foreach (int target in probeEffectIds) {
        Console.WriteLine($"===== reverse lookup for effect {target} =====");

        foreach (var s in skillMapper.Results) {
            var refs = new List<string>();
            foreach (var lv in s.Levels.Values) {
                foreach (var effect in (lv.Skills ?? [])) {
                    foreach (var sub in effect.Skills) {
                        if (sub.Id == target) refs.Add($"levelSkills {sub.Id}@{sub.Level}");
                    }
                }
                foreach (var motion in lv.Motions ?? []) {
                    foreach (var attack in motion.Attacks ?? []) {
                        foreach (var effect in (attack.Skills ?? []).Concat(attack.SkillsOnDamage ?? [])) {
                            foreach (var sub in effect.Skills) {
                                if (sub.Id == target) refs.Add($"attackSkills {sub.Id}@{sub.Level} splash={effect.Splash != null} onDmg={(attack.SkillsOnDamage ?? []).Contains(effect)}");
                            }
                        }
                    }
                }
            }
            if (refs.Count > 0) {
                var jobs = string.Join(",", s.Levels.Values.First().Condition.JobCode.Select(j => (int) j));
                Console.WriteLine($"  skill {s.Id} \"{s.Name}\" elem={s.Property.Element} jobs={jobs}: {string.Join(" | ", refs.Distinct())}");
            }
        }

        foreach (var e in effects) {
            var refs = new List<string>();
            foreach (var effect in (e.Skills ?? []).Concat(e.TickSkills ?? [])) {
                foreach (var sub in effect.Skills) {
                    if (sub.Id == target) refs.Add($"skills {sub.Id}@{sub.Level}");
                }
            }
            if (e.Dot?.Buff is { } dot && dot.Id == target) refs.Add($"dot.buff {dot.Id}@{dot.Level}");
            foreach (var m in e.ModifyOverlapCount) {
                if (m.Id == target) refs.Add($"modify_overlap -> {m.Id}:{m.OffsetCount}");
            }
            if (refs.Count > 0) {
                Console.WriteLine($"  effect {e.Id}@{e.Level}: {string.Join(" | ", refs)}");
            }
        }
        Console.WriteLine($"  >>> effect {target} itself: {EffectName(target, 1)}");
        Console.WriteLine();
    }
}
