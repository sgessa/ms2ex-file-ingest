using Maple2.Tools;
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
using Maple2.File.IO;
using Maple2.File.IO.Crypto.Common;
using Maple2.File.Parser.Flat;
using Maple2.File.Parser.MapXBlock;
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
bool probeEffects = false;
bool probeSkill = false;
bool probeSource = false;
bool probeMap = false;
bool probeTrigger = false;
bool probeScript = false;
bool runNavmesh = false;
string navmeshXblocks = "";
int probeMapId = 0;
string probeTriggerFolder = "";
HashSet<int> probeEffectIds = [];
HashSet<int> probeSkillIds = [];
HashSet<int> probeScriptIds = [];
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
        case "--probe-ticks":
            probeTicks = true;
            break;
        case "--probe-map":
            probeMap = true;
            probeMapId = i + 1 < args.Length && int.TryParse(args[i + 1], out int probeMapIdValue) ? probeMapIdValue : 0;
            break;
        case "--probe-trigger":
            probeTrigger = true;
            probeTriggerFolder = i + 1 < args.Length && !args[i + 1].StartsWith('-') ? args[++i] : "";
            break;
        case "--probe-script":
            probeScript = true;
            probeScriptIds = (i + 1 < args.Length ? args[++i] : "")
                .Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(int.Parse)
                .ToHashSet();
            break;
        case "--navmesh":
            runNavmesh = true;
            navmeshXblocks = i + 1 < args.Length && !args[i + 1].StartsWith('-') ? args[++i] : "";
            break;
        case "--probe-effects":
            probeEffects = true;
            probeEffectIds = (i + 1 < args.Length ? args[++i] : "")
                .Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(int.Parse)
                .ToHashSet();
            break;
        case "--probe-skill":
            probeSkill = true;
            probeSkillIds = (i + 1 < args.Length ? args[++i] : "")
                .Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(int.Parse)
                .ToHashSet();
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

if (probeScript) {
    ProbeScript(xmlReader, probeScriptIds);
    return;
}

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
    docs.Add(new KeyValuePair<string, byte[]>(
        "server.constants.xml",
        EtfWriter.Encode(new ServerConstantsMapper(serverReader).Constants())));
    docs.Add(new KeyValuePair<string, byte[]>(
        "fish.xml",
        EtfWriter.Encode(FishProjection.Project(new ServerFishMapper(serverReader).Fish()))));

    return docs;
});

await WriteSet("item", () => {
    var mapper = new ItemMapper(xmlReader, language, true);
    mapper.Process();
    return mapper.Results.Select(entry =>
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

await WriteSet("script", () => {
    var mapper = new ScriptMapper(xmlReader, language);
    mapper.Process();
    return mapper.Results.Select(script =>
        new KeyValuePair<string, byte[]>($"{script.Id}", EtfWriter.Encode(ScriptProjection.Project(script))));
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

// Generates Recast navmeshes for the requested xblocks (default: the maps
// whose trigger flows are verified) from the client's collision geometry and
// stores them under the "navmesh" set for the game server.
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

    string[] requested = navmeshXblocks.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    HashSet<string> xblocks = requested.Length > 0
        ? requested.ToHashSet()
        : new HashSet<string> { "52000065_qd", "52000142_qd" };

    var mapper = new NavMeshMapper(parser, xblocks, sink);
    await mapper.SaveAsync();
}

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
                    Console.WriteLine($"    attack: rate={attack.Damage?.Rate} value={attack.Damage?.Value} count={attack.Damage?.Count} cubePath={attack.CubeMagicPathId} targetCount={attack.TargetCount}");
                    Console.WriteLine($"      skills=[{Effects(attack.Skills ?? [])}]");
                    Console.WriteLine($"      skillsOnDamage=[{Effects(attack.SkillsOnDamage ?? [])}]");
                }
            }
        }
        Console.WriteLine();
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

// Dumps raw talk-script XMLs (npc scripts keyed by npc id, quest scripts by
// quest id) so dialogue flows can be inspected without a full ingest.
// Dumps raw talk-script XMLs so npc/quest dialogue flows can be inspected
// without a full ingest: npc scripts live at script/npc/<id>.xml, quest
// scripts are <quest id="..."> blocks inside the grouped
// script/quest/questscript_*.xml files.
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
