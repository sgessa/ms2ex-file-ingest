using static Maple2.File.Ingest.Projection.Doc;
using Maple2.File.Ingest.Etf;
using Maple2.Model.Metadata;

namespace Maple2.File.Ingest.Projection;

/// <summary>
/// Projects NpcMetadata into the `npc:<id>` document consumed by
/// Ms2ex.Storage.Npcs and field managers.
/// </summary>
public static class NpcProjection {
    public static EtfMap Project(NpcMetadata npc) {
        var doc = new EtfMap();
        doc.Add(A("id"), (long) npc.Id);

        // AI script path from the client's ai XML set (consumed by the game
        // server's AI decision trees)
        doc.Add(A("ai_path"), npc.AiPath ?? "");

        var basic = new EtfMap();
        basic.Add(A("friendly"), (long) npc.Basic.Friendly);
        basic.Add(A("class"), (long) npc.Basic.Class);
        basic.Add(A("level"), (long) npc.Basic.Level);
        basic.Add(A("kind"), (long) npc.Basic.Kind);
        basic.Add(A("custom_exp"), (long) npc.Basic.CustomExp);
        // vendor shop id; 0 when the npc has no shop
        basic.Add(A("shop_id"), (long) npc.Basic.ShopId);
        doc.Add(A("basic"), basic);

        // aggro sight ranges (client units): sight bands for target
        // acquisition, last_sight for keeping an existing target
        var distance = new EtfMap();
        distance.Add(A("avoid"), (double) npc.Distance.Avoid);
        distance.Add(A("sight"), (double) npc.Distance.Sight);
        distance.Add(A("sight_height_up"), (double) npc.Distance.SightHeightUp);
        distance.Add(A("sight_height_down"), (double) npc.Distance.SightHeightDown);
        distance.Add(A("last_sight_radius"), (double) npc.Distance.LastSightRadius);
        distance.Add(A("last_sight_height_up"), (double) npc.Distance.LastSightHeightUp);
        distance.Add(A("last_sight_height_down"), (double) npc.Distance.LastSightHeightDown);
        doc.Add(A("distance"), distance);

        if (npc.DropInfo != null) {
            var dropInfo = new EtfMap();
            dropInfo.Add(A("drop_distance_base"), (double) npc.DropInfo.DropDistanceBase);
            dropInfo.Add(A("drop_distance_random"), (long) npc.DropInfo.DropDistanceRandom);
            dropInfo.Add(A("global_drop_box_ids"), List(npc.DropInfo.GlobalDropBoxIds, id => (long) id));
            dropInfo.Add(A("dead_global_drop_box_ids"), List(npc.DropInfo.DeadGlobalDropBoxIds, id => (long) id));
            dropInfo.Add(A("individual_drop_box_ids"), List(npc.DropInfo.IndividualDropBoxIds, id => (long) id));
            dropInfo.Add(A("global_hit_drop_box_ids"), List(npc.DropInfo.GlobalHitDropBoxIds, id => (long) id));
            dropInfo.Add(A("individual_hit_drop_box_ids"), List(npc.DropInfo.IndividualHitDropBoxIds, id => (long) id));
            doc.Add(A("drop_info"), dropInfo);
        }

        // only present when the source data flags the corpse as hittable
        if (npc.Corpse != null) {
            var corpse = new EtfMap();
            corpse.Add(A("hit_able"), npc.Corpse.HitAble);
            doc.Add(A("corpse"), corpse);
        }

        var model = new EtfMap();
        model.Add(A("name"), npc.Model.Name);
        // model animation playback factor: the game server scales sequence
        // playback by it and reports the rate to the client so the walk
        // cycle stays synced with the ground speed
        model.Add(A("ani_speed"), (double) npc.Model.AniSpeed);
        doc.Add(A("model"), model);

        // body capsule used for box detection against moving npcs
        var capsule = new EtfMap();
        capsule.Add(A("radius"), (double) npc.Property.Capsule.Radius);
        capsule.Add(A("height"), (double) npc.Property.Capsule.Height);
        doc.Add(A("capsule"), capsule);

        // patrol movement speeds (units/second) per approach animation, the
        // idle wander radius around the spawn point, and the weighted idle
        // routine list (Idle_*/Bore_*/Walk_*/Run_* entries with probabilities)
        var action = new EtfMap();
        action.Add(A("rotate_speed"), (double) npc.Action.RotateSpeed);
        action.Add(A("walk_speed"), (double) npc.Action.WalkSpeed);
        action.Add(A("run_speed"), (double) npc.Action.RunSpeed);
        action.Add(A("move_area"), (long) npc.Action.MoveArea);
        action.Add(A("actions"), List(npc.Action.Actions, routine => {
            var entry = new EtfMap();
            entry.Add(A("name"), routine.Name);
            entry.Add(A("probability"), (long) routine.Probability);
            return (object?) entry;
        }));
        doc.Add(A("action"), action);

        var stat = new EtfMap();
        stat.Add(A("stats"), StatMap(npc.Stat.Stats, attr => ToSnake(attr.ToString())));
        doc.Add(A("stat"), stat);

        // boss skill entries (FieldAddNpc boss block)
        doc.Add(A("skill"), List(npc.Skill.Entries, entry => {
            var skill = new EtfMap();
            skill.Add(A("id"), (long) entry.Id);
            skill.Add(A("level"), (long) entry.Level);
            return (object?) skill;
        }));

        var dead = new EtfMap();
        // truncated to integer seconds; ms2ex writes it directly into a packet
        dead.Add(A("time"), (long) npc.Dead.Time);
        doc.Add(A("dead"), dead);

        return doc;
    }
}
