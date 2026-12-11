using Maple2.File.Ingest.Mapper;
using static Maple2.File.Ingest.Projection.Doc;
using System.Numerics;
using Maple2.File.Ingest.Etf;
using Maple2.Model.Enum;
using Maple2.Model.Metadata;

namespace Maple2.File.Ingest.Projection;

/// <summary>
/// Merges MapMetadata with per-xblock MapEntity results into a single
/// `map:<id>` document, as consumed by Ms2ex.Storage.Maps.
/// </summary>
public static class MapProjection {
    public static EtfMap Project(MapMetadata map, IList<MapEntity> entities, Dictionary<string, List<int>>? npcsByTag = null, Dictionary<int, (HashSet<int> Meshes, int? GuideEvent)>? mobGates = null) {
        var doc = new EtfMap();
        doc.Add(A("id"), (long) map.Id);
        doc.Add(A("name"), map.Name ?? string.Empty);
        doc.Add(A("x_block"), map.XBlock);

        // drop groups gate on these (map type + continent conditions); the
        // revival fields drive the death/respawn flow
        var property = new EtfMap();
        property.Add(A("type"), (long) map.Property.Type);
        property.Add(A("continent"), (long) map.Property.Continent);
        property.Add(A("revival_return_id"), (long) map.Property.RevivalReturnId);
        property.Add(A("enter_return_id"), (long) map.Property.EnterReturnId);
        property.Add(A("auto_revival_type"), (long) map.Property.AutoRevivalType);
        property.Add(A("auto_revival_time"), (long) map.Property.AutoRevivalTime);
        property.Add(A("infinite_meret_revival"), map.Property.InfiniteMeretRevival);
        property.Add(A("no_revival_here"), map.Property.NoRevivalHere);
        property.Add(A("revive_full_hp"), map.Property.ReviveFullHp);
        property.Add(A("death_penalty"), map.Property.DeathPenalty);
        property.Add(A("only_dark_tomb"), map.Property.OnlyDarkTomb);
        doc.Add(A("property"), property);

        // the map's cash-call service flags; recall gates the summon flow
        // (the raw data marks prohibition, the model flips it to allowance)
        var cashCall = new EtfMap();
        cashCall.Add(A("taxi_departure"), map.CashCall.TaxiDeparture);
        cashCall.Add(A("taxi_destination"), map.CashCall.TaxiDestination);
        cashCall.Add(A("medic"), map.CashCall.Medic);
        cashCall.Add(A("market"), map.CashCall.Market);
        cashCall.Add(A("recall"), map.CashCall.Recall);
        doc.Add(A("cash_call"), cashCall);

        var boundings = new List<object?>();
        var pcSpawns = new List<object?>();
        var npcSpawns = new List<object?>();
        var mobSpawns = new List<object?>();
        var itemSpawns = new List<object?>();
        var portals = new List<object?>();
        var interactObjects = new List<object?>();
        var triggerMeshes = new List<object?>();
        var triggerCameras = new List<object?>();
        var triggerBoxes = new List<object?>();
        var triggerSounds = new List<object?>();
        var triggerSkills = new List<object?>();
        var cubeSkills = new List<object?>();
        var regionSkills = new List<object?>();
        var breakables = new List<object?>();
        var patrols = new List<object?>();
        var liftables = new List<object?>();
        var liftableTargets = new List<object?>();
        var objectWeapons = new List<object?>();
        var regionSpawns = new Dictionary<int, Ms2RegionSpawn>();
        var fluids = new List<Ms2Fluid>();
        var collisions = new List<Ms2Collision>();

        foreach (MapEntity entity in entities) {
            switch (entity.Block) {
                case Ms2Bounding bounding:
                    var bounds = new EtfMap();
                    bounds.Add(A("position1"), Vec(bounding.Position1));
                    bounds.Add(A("position2"), Vec(bounding.Position2));
                    boundings.Add(bounds);
                    break;
                case SpawnPointPC pcSpawn:
                    var pcDoc = new EtfMap();
                    pcDoc.Add(A("enable"), pcSpawn.Enable);
                    pcDoc.Add(A("visible"), pcSpawn.Visible);
                    pcDoc.Add(A("position"), Vec(pcSpawn.Position));
                    pcDoc.Add(A("rotation"), Vec(pcSpawn.Rotation));
                    pcSpawns.Add(pcDoc);
                    break;
                case SpawnPointNPC npcSpawn:
                    SplitNpcSpawn(npcSpawn, npcSpawns, mobSpawns);
                    break;
                case EventSpawnPointItem itemSpawn:
                    var itemSpawnDoc = new EtfMap();
                    itemSpawnDoc.Add(A("spawn_point_id"), (long) itemSpawn.SpawnPointId);
                    itemSpawnDoc.Add(A("position"), Vec(itemSpawn.Position));
                    itemSpawnDoc.Add(A("rotation"), Vec(itemSpawn.Rotation));
                    itemSpawnDoc.Add(A("life_time"), (double) itemSpawn.Lifetime);
                    itemSpawnDoc.Add(A("individual_drop_box_id"), (long) itemSpawn.IndividualDropBoxId);
                    itemSpawnDoc.Add(A("global_drop_box_id"), (long) itemSpawn.GlobalDropBoxId);
                    itemSpawnDoc.Add(A("global_drop_level"), (long) itemSpawn.GlobalDropLevel);
                    itemSpawnDoc.Add(A("visible"), itemSpawn.Visible);
                    itemSpawns.Add(itemSpawnDoc);
                    break;
                case Ms2RegionSpawn regionSpawn:
                    regionSpawns[regionSpawn.Id] = regionSpawn;
                    break;
                case Portal portal:
                    var portalDoc = new EtfMap();
                    portalDoc.Add(A("id"), (long) portal.Id);
                    portalDoc.Add(A("target_map_id"), (long) portal.TargetMapId);
                    portalDoc.Add(A("target_portal_id"), (long) portal.TargetPortalId);
                    portalDoc.Add(A("type"), (long) portal.Type);
                    portalDoc.Add(A("action_type"), (long) portal.ActionType);
                    portalDoc.Add(A("dimension"), VecF(portal.Dimension));
                    portalDoc.Add(A("front_offset"), portal.FrontOffset);
                    portalDoc.Add(A("random_radius"), (long) portal.RandomRadius);
                    portalDoc.Add(A("enable"), portal.Enable);
                    portalDoc.Add(A("visible"), portal.Visible);
                    portalDoc.Add(A("minimap_visible"), portal.MinimapVisible);
                    portalDoc.Add(A("position"), Vec(portal.Position));
                    portalDoc.Add(A("rotation"), Vec(portal.Rotation));
                    portals.Add(portalDoc);
                    break;
                case Ms2InteractActor interactActor:
                    interactObjects.Add(InteractDoc(entity.Guid, "gathering", interactActor));
                    break;
                case Ms2InteractDisplay interactDisplay:
                    interactObjects.Add(InteractDoc(entity.Guid, "display", interactDisplay));
                    break;
                case Ms2InteractMesh interactMesh:
                    interactObjects.Add(InteractDoc(entity.Guid, "mesh", interactMesh));
                    break;
                case Ms2SimpleUiObject simpleUiObject:
                    interactObjects.Add(InteractDoc(entity.Guid, "ui", simpleUiObject));
                    break;
                case Ms2Telescope telescope:
                    interactObjects.Add(InteractDoc(entity.Guid, "telescope", telescope));
                    break;
                case Ms2TriggerMesh mesh:
                    var meshDoc = new EtfMap();
                    meshDoc.Add(A("id"), (long) mesh.TriggerId);
                    meshDoc.Add(A("visible"), mesh.Visible);
                    meshDoc.Add(A("minimap_invisible"), mesh.MinimapInvisible);
                    meshDoc.Add(A("scale"), mesh.Scale);
                    triggerMeshes.Add(meshDoc);
                    break;
                case Ms2TriggerBox box:
                    var boxDoc = new EtfMap();
                    boxDoc.Add(A("id"), (long) box.TriggerId);
                    boxDoc.Add(A("position"), VecF(box.Position));
                    boxDoc.Add(A("dimensions"), VecF(box.Dimensions));
                    triggerBoxes.Add(boxDoc);
                    break;
                case Ms2Fluid fluid:
                    fluids.Add(fluid);
                    break;
                case Ms2Collision collision:
                    collisions.Add(collision);
                    break;
                case Ms2TriggerCamera camera:
                    var cameraDoc = new EtfMap();
                    cameraDoc.Add(A("id"), (long) camera.TriggerId);
                    cameraDoc.Add(A("visible"), camera.Visible);
                    triggerCameras.Add(cameraDoc);
                    break;
                case Ms2TriggerSound sound:
                    var soundDoc = new EtfMap();
                    soundDoc.Add(A("id"), (long) sound.TriggerId);
                    soundDoc.Add(A("visible"), sound.Visible);
                    triggerSounds.Add(soundDoc);
                    break;
                case Ms2TriggerSkill triggerSkill:
                    var skillDoc = new EtfMap();
                    skillDoc.Add(A("trigger_id"), (long) triggerSkill.TriggerId);
                    skillDoc.Add(A("skill_id"), (long) triggerSkill.SkillId);
                    skillDoc.Add(A("skill_level"), (long) triggerSkill.Level);
                    skillDoc.Add(A("count"), (long) triggerSkill.Count);
                    skillDoc.Add(A("position"), Vec(triggerSkill.Position));
                    skillDoc.Add(A("rotation"), Vec(triggerSkill.Rotation));
                    triggerSkills.Add(skillDoc);
                    break;
                case Ms2CubeSkill cubeSkill:
                    // map cubes carrying a skill (boost lanes, poison water):
                    // zone effects the server ticks against players inside
                    var cubeSkillDoc = new EtfMap();
                    cubeSkillDoc.Add(A("skill_id"), (long) cubeSkill.SkillId);
                    cubeSkillDoc.Add(A("skill_level"), (long) cubeSkill.Level);
                    cubeSkillDoc.Add(A("position"), Vec(cubeSkill.Position));
                    cubeSkillDoc.Add(A("rotation"), Vec(cubeSkill.Rotation));
                    cubeSkills.Add(cubeSkillDoc);
                    break;
                case Ms2RegionSkill regionSkill:
                    var regionSkillDoc = new EtfMap();
                    regionSkillDoc.Add(A("skill_id"), (long) regionSkill.SkillId);
                    regionSkillDoc.Add(A("skill_level"), (long) regionSkill.Level);
                    regionSkillDoc.Add(A("interval"), (long) regionSkill.Interval);
                    regionSkillDoc.Add(A("position"), Vec(regionSkill.Position));
                    regionSkillDoc.Add(A("rotation"), Vec(regionSkill.Rotation));
                    regionSkills.Add(regionSkillDoc);
                    break;
                case BreakableActor breakableActor:
                    breakables.Add(BreakableDoc(entity.Guid, breakableActor.Visible, breakableActor.Id, breakableActor.Position, breakableActor.Rotation));
                    break;
                case Breakable breakable:
                    breakables.Add(BreakableDoc(entity.Guid, breakable.Visible, breakable.Id, breakable.Position, breakable.Rotation));
                    break;
                case Liftable liftable:
                    var liftableDoc = new EtfMap();
                    liftableDoc.Add(A("uuid"), entity.Guid.ToString("N"));
                    liftableDoc.Add(A("item_id"), (long) liftable.ItemId);
                    liftableDoc.Add(A("stack_count"), (long) liftable.ItemStackCount);
                    liftableDoc.Add(A("item_lifetime"), (long) liftable.ItemLifetime);
                    liftableDoc.Add(A("regen_check_time"), (long) liftable.RegenCheckTime);
                    liftableDoc.Add(A("finish_time"), (long) liftable.FinishTime);
                    liftableDoc.Add(A("mask_quest_id"), liftable.MaskQuestId ?? string.Empty);
                    liftableDoc.Add(A("mask_quest_state"), liftable.MaskQuestState ?? string.Empty);
                    liftableDoc.Add(A("effect_quest_id"), liftable.EffectQuestId ?? string.Empty);
                    liftableDoc.Add(A("effect_quest_state"), liftable.EffectQuestState ?? string.Empty);
                    liftableDoc.Add(A("react_effect"), liftable.ReactEffect);
                    liftableDoc.Add(A("position"), Vec(liftable.Position));
                    liftableDoc.Add(A("rotation"), Vec(liftable.Rotation));
                    liftables.Add(liftableDoc);
                    break;
                case LiftableTargetBox target:
                    var targetDoc = new EtfMap();
                    targetDoc.Add(A("position"), Vec(target.Position));
                    targetDoc.Add(A("rotation"), Vec(target.Rotation));
                    targetDoc.Add(A("is_force_finish"), target.IsForceFinish);
                    targetDoc.Add(A("target"), (long) target.LiftableTarget);
                    liftableTargets.Add(targetDoc);
                    break;
                case ObjectWeapon objectWeapon:
                    var objectWeaponDoc = new EtfMap();
                    objectWeaponDoc.Add(A("item_ids"), List(objectWeapon.ItemIds, id => (long) id));
                    objectWeaponDoc.Add(A("respawn_tick"), (long) objectWeapon.RespawnTick);
                    objectWeaponDoc.Add(A("active_distance"), objectWeapon.ActiveDistance);
                    objectWeaponDoc.Add(A("position"), Vec(objectWeapon.Position));
                    objectWeaponDoc.Add(A("rotation"), Vec(objectWeapon.Rotation));
                    objectWeaponDoc.Add(A("spawn_npc_id"), (long) objectWeapon.SpawnNpcId);
                    objectWeaponDoc.Add(A("spawn_npc_count"), (long) objectWeapon.SpawnNpcCount);
                    objectWeaponDoc.Add(A("spawn_npc_rate"), objectWeapon.SpawnNpcRate);
                    objectWeaponDoc.Add(A("spawn_npc_life_tick"), (long) objectWeapon.SpawnNpcLifeTick);
                    objectWeapons.Add(objectWeaponDoc);
                    break;
                case MS2PatrolData patrol:
                    var wayPoints = new List<object?>();
                    foreach (MS2WayPoint wayPoint in patrol.WayPoints) {
                        var wayPointDoc = new EtfMap();
                        wayPointDoc.Add(A("id"), wayPoint.Id);
                        wayPointDoc.Add(A("is_visible"), wayPoint.IsVisible);
                        wayPointDoc.Add(A("position"), VecF(wayPoint.Position));
                        wayPointDoc.Add(A("rotation"), VecF(wayPoint.Rotation));
                        wayPointDoc.Add(A("approach_animation"), wayPoint.ApproachAnimation ?? string.Empty);
                        wayPointDoc.Add(A("arrive_animation"), wayPoint.ArriveAnimation ?? string.Empty);
                        wayPointDoc.Add(A("arrive_animation_time"), (long) wayPoint.ArriveAnimationTime);
                        wayPointDoc.Add(A("air_way_point"), wayPoint.AirWayPoint);
                        wayPoints.Add(wayPointDoc);
                    }

                    var patrolDoc = new EtfMap();
                    patrolDoc.Add(A("uuid"), patrol.Uuid);
                    patrolDoc.Add(A("name"), patrol.Name);
                    patrolDoc.Add(A("is_air_way_point"), patrol.IsAirWayPoint);
                    patrolDoc.Add(A("is_loop"), patrol.IsLoop);
                    patrolDoc.Add(A("speed"), (long) patrol.PatrolSpeed);
                    patrolDoc.Add(A("way_points"), wayPoints);
                    patrols.Add(patrolDoc);
                    break;
            }
        }

        // regular fields spawn mobs via the mapspawntag table joined with
        // region spawn volumes and npc main tags (dungeons use SpawnPointNPC
        // entities instead, handled by SplitNpcSpawn above). Each row names a
        // difficulty band; a mob only joins a row's pool when its difficulty
        // falls inside the band, which keeps a map's mob list matching what
        // the client advertises for the map. Several rows can join the same
        // volume, so their pools merge into one spawn doc per region id — a
        // mob's merged weight is the sum over the rows that admit it
        var regionMobSpawns = new Dictionary<int, (Ms2RegionSpawn Region, SortedDictionary<int, long> WeightById, long Population, long Cooldown, int PetSpawnRate, long PetPopulation, IReadOnlyDictionary<int, int> PetIds)>();

        foreach (MapMetadataSpawn spawn in map.Spawns) {
            if (npcsByTag == null || spawn.Population <= 0 || spawn.Tags.Length == 0) continue;
            if (!regionSpawns.TryGetValue(spawn.Id, out Ms2RegionSpawn? region)) continue;

            var weightById = new SortedDictionary<int, long>();
            foreach (string tag in spawn.Tags) {
                if (!npcsByTag.TryGetValue(tag, out List<int>? ids)) continue;
                foreach (int npcId in ids) {
                    if (weightById.ContainsKey(npcId)) continue;
                    if (!NpcMapper.NpcMetadataById.TryGetValue(npcId, out NpcMetadata? npc)) continue;
                    if (npc.Basic.Difficulty < spawn.MinDifficulty || npc.Basic.Difficulty > spawn.MaxDifficulty) continue;
                    weightById[npcId] = NpcSpawnWeight(npc);
                }
            }
            if (weightById.Count == 0) continue;

            if (regionMobSpawns.TryGetValue(spawn.Id, out var existing)) {
                foreach ((int npcId, long weight) in weightById) {
                    existing.WeightById[npcId] = existing.WeightById.GetValueOrDefault(npcId) + weight;
                }
                regionMobSpawns[spawn.Id] = (
                    existing.Region,
                    existing.WeightById,
                    existing.Population + spawn.Population,
                    existing.Cooldown,
                    Math.Max(existing.PetSpawnRate, spawn.PetSpawnRate),
                    existing.PetPopulation + spawn.PetPopulation,
                    existing.PetIds.Count > 0 ? existing.PetIds : spawn.PetIds);
            } else {
                regionMobSpawns[spawn.Id] = (region, weightById, spawn.Population, (long) spawn.Cooldown, spawn.PetSpawnRate, spawn.PetPopulation, spawn.PetIds);
            }
        }

        foreach ((int spawnId, (Ms2RegionSpawn region, SortedDictionary<int, long> weightById, long population, long cooldown, int petSpawnRate, long petPopulation, IReadOnlyDictionary<int, int> petIds)) in regionMobSpawns) {
            var mobDoc = new EtfMap();
            mobDoc.Add(A("spawn_point_id"), (long) spawnId);
            mobDoc.Add(A("npc_ids"), weightById.Keys.Select(id => (long) id).ToList());
            mobDoc.Add(A("weights"), weightById.Values.ToList());
            mobDoc.Add(A("regen_check_time"), cooldown);
            mobDoc.Add(A("population"), population);
            mobDoc.Add(A("position"), Vec(region.Position));
            mobDoc.Add(A("rotation"), Vec(region.Rotation));
            // wild pets: a spawn rolls pet_spawn_rate per cycle; the pet pool
            // mirrors npc_ids/weights (0 = that mob has no pet), capped at
            // pet_population concurrent pets
            mobDoc.Add(A("pet_spawn_rate"), (long) petSpawnRate);
            mobDoc.Add(A("pet_population"), petPopulation);
            mobDoc.Add(A("pet_ids"), weightById.Keys.Select(id => (long) petIds.GetValueOrDefault(id)).ToList());
            mobSpawns.Add(mobDoc);
        }

        var meshesById = new Dictionary<int, Ms2TriggerMesh>();
        foreach (MapEntity entity in entities) {
            if (entity.Block is Ms2TriggerMesh mesh) meshesById[mesh.TriggerId] = mesh;
        }

        doc.Add(A("boundings"), boundings);
        doc.Add(A("pc_spawns"), pcSpawns);
        doc.Add(A("npc_spawns"), npcSpawns);
        doc.Add(A("mob_spawns"), mobSpawns);
        doc.Add(A("item_spawns"), itemSpawns);
        doc.Add(A("portals"), portals);
        doc.Add(A("interact_objects"), interactObjects);
        doc.Add(A("fluid_surfaces"), FluidSurfaces(fluids, collisions));
        doc.Add(A("trigger_meshes"), triggerMeshes);
        doc.Add(A("trigger_cameras"), triggerCameras);
        doc.Add(A("trigger_boxes"), triggerBoxes);
        doc.Add(A("trigger_sounds"), triggerSounds);
        doc.Add(A("trigger_skills"), triggerSkills);
        doc.Add(A("cube_skills"), cubeSkills);
        doc.Add(A("region_skills"), regionSkills);
        doc.Add(A("breakables"), breakables);
        doc.Add(A("patrols"), patrols);
        doc.Add(A("liftables"), liftables);
        doc.Add(A("liftable_target_boxes"), liftableTargets);
        doc.Add(A("object_weapons"), objectWeapons);
        doc.Add(A("mob_gates"), MobGates(mobGates, meshesById));

        return doc;
    }

    // Relative spawn-roll weight of a mob inside a pool: broader tag sets
    // dominate, rarity and low difficulty nudge it. Only the ratios between
    // members of one pool matter — the consumer rolls proportional to weight
    private static long NpcSpawnWeight(NpcMetadata npc) {
        long mainWeight = npc.Basic.MainTags.Length == 0 ? 1 : (npc.Basic.MainTags.Length + 1) * 20;
        long subWeight = npc.Basic.SubTags.Length == 0 ? 1 : npc.Basic.SubTags.Length + 1;
        long rareWeight = npc.Basic.RareDegree / 100;
        long difficultyWeight = npc.Basic.Difficulty > 10 ? 1 : 12 - npc.Basic.Difficulty;
        return mainWeight + subWeight + rareWeight + difficultyWeight;
    }

    // A gate hides its meshes when the spawn point's mobs are all dead; the
    // mesh doc carries the fields the trigger-mesh update packet needs.
    private static List<object?> MobGates(Dictionary<int, (HashSet<int> Meshes, int? GuideEvent)>? gates, Dictionary<int, Ms2TriggerMesh> meshesById) {
        var docs = new List<object?>();
        if (gates == null) return docs;

        foreach ((int spawnPointId, (HashSet<int> meshIds, int? guideEvent)) in gates) {
            var meshes = new List<object?>();
            foreach (int meshId in meshIds.OrderBy(id => id)) {
                // meshes without xblock metadata have no state to update
                if (!meshesById.TryGetValue(meshId, out Ms2TriggerMesh? mesh)) continue;

                var meshDoc = new EtfMap();
                meshDoc.Add(A("id"), (long) mesh.TriggerId);
                meshDoc.Add(A("minimap_invisible"), mesh.MinimapInvisible);
                meshDoc.Add(A("scale"), mesh.Scale);
                meshes.Add(meshDoc);
            }

            if (meshes.Count == 0) continue;

            var gateDoc = new EtfMap();
            gateDoc.Add(A("spawn_point_id"), (long) spawnPointId);
            gateDoc.Add(A("meshes"), meshes);
            if (guideEvent.HasValue) {
                gateDoc.Add(A("guide_event"), (long) guideEvent.Value);
            }
            docs.Add(gateDoc);
        }

        return docs;
    }

    private const float BLOCK_SIZE = 150f;

    /// <summary>
    /// A fluid cube is fishable when it is the surface of its column (nothing
    /// occupies the cell above) and the water is not shallow (its own cell
    /// holds no ground collider). Coordinates are block indices, which is what
    /// the fishing packets exchange.
    /// </summary>
    private static List<object?> FluidSurfaces(List<Ms2Fluid> fluids, List<Ms2Collision> collisions) {
        var cells = new Dictionary<(int X, int Y, int Z), LiquidType>();
        foreach (Ms2Fluid fluid in fluids) {
            cells[Block(fluid.Position)] = fluid.LiquidType;
        }

        var occupied = new HashSet<(int, int, int)>(cells.Keys);
        var ground = new HashSet<(int, int, int)>();

        foreach (Ms2Collision collision in collisions) {
            (int X, int Y, int Z) cell = Block(collision.Position);

            // a box that does not fit its own cell spans several cells and,
            // like the reference's unaligned entities, never counts as ground
            if (FitsCell(collision, cell)) {
                occupied.Add(cell);
                if (collision.IsGround) ground.Add(cell);
                continue;
            }

            foreach ((int, int, int) covered in CoveredCells(collision)) {
                occupied.Add(covered);
            }
        }

        var surfaces = new List<object?>();
        foreach (((int x, int y, int z) cell, LiquidType liquidType) in cells) {
            if (occupied.Contains((cell.x, cell.y, cell.z + 1))) continue; // not the surface
            if (ground.Contains(cell)) continue; // shallow

            var doc = new EtfMap();
            doc.Add(A("position"), BlockVec(cell));
            doc.Add(A("liquid_type"), A(ToSnake(liquidType.ToString())));
            surfaces.Add(doc);
        }

        return surfaces;
    }

    private static bool FitsCell(Ms2Collision collision, (int X, int Y, int Z) cell) {
        const float epsilon = 1e-3f;
        float centerX = BLOCK_SIZE * cell.X;
        float centerY = BLOCK_SIZE * cell.Y;
        float bottomZ = BLOCK_SIZE * cell.Z;

        return collision.Min.X >= centerX - HALF_BLOCK - epsilon
            && collision.Max.X <= centerX + HALF_BLOCK + epsilon
            && collision.Min.Y >= centerY - HALF_BLOCK - epsilon
            && collision.Max.Y <= centerY + HALF_BLOCK + epsilon
            && collision.Min.Z >= bottomZ - epsilon
            && collision.Max.Z <= bottomZ + BLOCK_SIZE + epsilon;
    }

    private static IEnumerable<(int, int, int)> CoveredCells(Ms2Collision collision) {
        (int minX, int minY, int minZ) = Block(collision.Min);
        (int maxX, int maxY, int maxZ) = Block(collision.Max);

        for (int x = minX; x <= maxX; x++) {
            for (int y = minY; y <= maxY; y++) {
                for (int z = minZ; z <= maxZ; z++) {
                    yield return (x, y, z);
                }
            }
        }
    }

    private const float HALF_BLOCK = 0.5f * BLOCK_SIZE;

    private static (int, int, int) Block(Vector3 position) => (
        (int) MathF.Round(position.X / BLOCK_SIZE),
        (int) MathF.Round(position.Y / BLOCK_SIZE),
        (int) MathF.Round(position.Z / BLOCK_SIZE));

    private static EtfMap BlockVec((int X, int Y, int Z) cell) {
        var map = new EtfMap();
        map.Add(A("x"), (long) cell.X);
        map.Add(A("y"), (long) cell.Y);
        map.Add(A("z"), (long) cell.Z);
        return map;
    }

    // cube breakables (Breakable) and scene-actor breakables (BreakableActor
    // — moving platforms such as the chase carts) share the document shape:
    // the trigger scripts address both by their trigger breakable id
    private static EtfMap BreakableDoc(Guid guid, bool visible, int id, Vector3 position, Vector3 rotation) {
        var doc = new EtfMap();
        doc.Add(A("breakable_id"), (long) id);
        doc.Add(A("uuid"), guid.ToString("N"));
        doc.Add(A("visible"), visible);
        doc.Add(A("position"), Vec(position));
        doc.Add(A("rotation"), Vec(rotation));
        return doc;
    }

    private static EtfMap InteractDoc(Guid guid, string type, InteractObject interact) {        var doc = new EtfMap();
        doc.Add(A("uuid"), guid.ToString("N"));
        doc.Add(A("id"), (long) interact.InteractId);
        doc.Add(A("type"), A(type));
        doc.Add(A("position"), Vec(interact.Position));
        doc.Add(A("rotation"), Vec(interact.Rotation));
        return doc;
    }

    private static void SplitNpcSpawn(SpawnPointNPC spawn, List<object?> npcSpawns, List<object?> mobSpawns) {
        // event spawn points are script-summoned one-shots (trigger
        // spawn_monster); they must never join the regen cycle machinery
        bool isEvent = spawn is EventSpawnPointNPC;

        // friendly == 0 -> mob; friendly > 0 -> interactable npc
        List<SpawnPointNPCListEntry> npcs = new();
        List<int> mobs = new();

        foreach (SpawnPointNPCListEntry entry in spawn.NpcList) {
            if (NpcMapper.NpcMetadataById.TryGetValue(entry.NpcId, out NpcMetadata? metadata)) {
                if (metadata.Basic.Friendly > 0) {
                    npcs.Add(entry);
                } else {
                    for (int i = 0; i < entry.Count; i++) {
                        mobs.Add(entry.NpcId);
                    }
                }
            } else {
                // unknown npc: keep it as a mob so fields still populate
                for (int i = 0; i < entry.Count; i++) {
                    mobs.Add(entry.NpcId);
                }
            }
        }

        if (npcs.Count > 0) {
            var npcDoc = new EtfMap();
            npcDoc.Add(A("npc_list"), List(npcs, entry => {
                var pair = new EtfMap();
                pair.Add(A("npc_id"), (long) entry.NpcId);
                pair.Add(A("count"), (long) entry.Count);
                return (object?) pair;
            }));
            npcDoc.Add(A("regen_check_time"), (long) spawn.RegenCheckTime);
            npcDoc.Add(A("population"), (long) npcs.Sum(e => e.Count));
            npcDoc.Add(A("position"), Vec(spawn.Position));
            npcDoc.Add(A("rotation"), Vec(spawn.Rotation));
            // trigger scripts reference spawn points by id and control
            // whether story npcs appear at field create
            npcDoc.Add(A("spawn_point_id"), (long) spawn.SpawnPointId);
            npcDoc.Add(A("on_field_create"), spawn.SpawnOnFieldCreate);
            npcDoc.Add(A("is_event"), isEvent);
            // gates random spawn-position jitter for this spawn point;
            // zero (the flatbuffer default) means the npc always spawns
            // exactly here
            npcDoc.Add(A("spawn_radius"), (double) spawn.SpawnRadius);
            npcSpawns.Add(npcDoc);
        }

        if (mobs.Count > 0) {
            var mobDoc = new EtfMap();
            mobDoc.Add(A("npc_ids"), List(mobs, id => (long) id));
            mobDoc.Add(A("regen_check_time"), (long) spawn.RegenCheckTime);
            mobDoc.Add(A("population"), (long) mobs.Count);
            mobDoc.Add(A("position"), Vec(spawn.Position));
            mobDoc.Add(A("rotation"), Vec(spawn.Rotation));
            // trigger scripts reference spawn points by this id (mob gates)
            mobDoc.Add(A("spawn_point_id"), (long) spawn.SpawnPointId);
            mobDoc.Add(A("on_field_create"), spawn.SpawnOnFieldCreate);
            mobDoc.Add(A("is_event"), isEvent);
            mobDoc.Add(A("spawn_radius"), (double) spawn.SpawnRadius);
            mobSpawns.Add(mobDoc);
        }
    }
}
