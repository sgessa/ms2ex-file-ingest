using static Maple2.File.Ingest.Projection.Doc;
using Maple2.File.Ingest.Etf;
using Maple2.Model.Enum;
using Maple2.Model.Metadata;

namespace Maple2.File.Ingest.Projection;

/// <summary>
/// Projects StoredSkillMetadata into the `skill:<id>` document consumed by
/// Ms2ex.Storage.Skills, SkillCast and job packets.
/// </summary>
public static class SkillProjection {
    public static EtfMap Project(StoredSkillMetadata skill) {
        var doc = new EtfMap();
        doc.Add(A("id"), (long) skill.Id);

        var property = new EtfMap();
        property.Add(A("attack_type"), (long) skill.Property.AttackType);
        property.Add(A("max_level"), (long) skill.Property.MaxLevel);
        property.Add(A("type"), (long) skill.Property.Type);
        doc.Add(A("property"), property);

        // state flags consumed by ms2ex for combat/ui decisions
        var state = new EtfMap();
        state.Add(A("in_battle"), skill.State.InBattle);
        state.Add(A("state"), (long) skill.Property.State);
        state.Add(A("cooldown_group_id"), (long) skill.State.CooldownGroupId);
        state.Add(A("recharge_max_count"), (long) skill.State.RechargeMaxCount);
        doc.Add(A("state"), state);

        // levels are keyed by STRINGS "1".."N" in ms2ex
        var levels = new EtfMap();
        foreach ((short levelId, SkillMetadataLevel level) in skill.Levels) {
            levels.Add(levelId.ToString(), ProjectLevel(level));
        }

        doc.Add(A("levels"), levels);

        return doc;
    }

    private static EtfMap ProjectLevel(SkillMetadataLevel level) {
        var doc = new EtfMap();

        doc.Add(A("condition"), level.Condition == null ? new List<object?>() : BeginConditionToList(level.Condition));
        doc.Add(A("cooldown_time"), level.Condition?.CooldownTime ?? 0f);

        var consume = new EtfMap();
        consume.Add(A("use_item"), level.Consume?.UseItem ?? false);
        consume.Add(A("meso"), (long) (level.Consume?.Meso ?? 0));
        consume.Add(A("hp_rate"), (double) (level.Consume?.HpRate ?? 0f));
        if (level.Consume?.Stat is { Count: > 0 }) {
            consume.Add(A("stat"), StatMap(level.Consume.Stat, attr => ToSnake(attr.ToString())));
        } else {
            consume.Add(A("stat"), new EtfMap());
        }

        doc.Add(A("consume"), consume);

        var motions = new List<object?>();
        foreach (SkillMetadataMotion motion in level.Motions ?? []) {
            var attacks = new List<object?>();
            foreach (SkillMetadataAttack attack in motion.Attacks) {
                var attackDoc = new EtfMap();

                var damage = new EtfMap();
                damage.Add(A("rate"), attack.Damage == null ? 0.1d : (double) attack.Damage.Rate);
                damage.Add(A("value"), attack.Damage == null ? 0L : attack.Damage.Value);
                damage.Add(A("count"), (long) (attack.Damage?.Count ?? 0));
                damage.Add(A("is_const_damage"), attack.Damage is { IsConstDamage: true });
                damage.Add(A("damage_by_target_max_hp"), (double) (attack.Damage?.DamageByTargetMaxHp ?? 0f));
                attackDoc.Add(A("damage"), damage);

                // pet taming: the attack's taming points and trap semantics
                // (present only on the pet-taming skill lines, e.g. the
                // taming candy's thrown skill)
                if (attack.Pet != null) {
                    var petTaming = new EtfMap();
                    petTaming.Add(A("taming_group"), (long) attack.Pet.TamingGroup);
                    petTaming.Add(A("trap_level"), (long) attack.Pet.TrapLevel);
                    petTaming.Add(A("taming_point"), (long) attack.Pet.TamingPoint);
                    petTaming.Add(A("forced_taming"), attack.Pet.ForcedTaming);
                    attackDoc.Add(A("pet_taming"), petTaming);
                }

                // the animation keyframe this attack fires at
                attackDoc.Add(A("point"), attack.Point ?? "");
                attackDoc.Add(A("cube_magic_path_id"), (long) attack.CubeMagicPathId);

                // projectile flight: the magic path segments the client
                // renders, and whether the projectile homes to the target
                attackDoc.Add(A("magic_path_id"), (long) attack.MagicPathId);
                if (attack.Arrow != null) {
                    var arrow = new EtfMap();
                    arrow.Add(A("overlap"), attack.Arrow.Overlap);
                    attackDoc.Add(A("arrow"), arrow);
                }

                // hit volume for the attack. Region-buff boxes are centered on
                // the anchor point; cylinders use radius = distance. Frustums
                // narrow from width to end width over the distance
                var range = new EtfMap();
                range.Add(A("type"), (long) attack.Range.Type);
                range.Add(A("distance"), (double) attack.Range.Distance);
                range.Add(A("height"), (double) attack.Range.Height);
                range.Add(A("width"), (double) attack.Range.Width);
                range.Add(A("end_width"), (double) attack.Range.EndWidth);
                range.Add(A("rotate_z_degree"), (double) attack.Range.RotateZDegree);
                range.Add(A("range_add_x"), (double) attack.Range.RangeAdd.X);
                range.Add(A("range_add_y"), (double) attack.Range.RangeAdd.Y);
                range.Add(A("range_add_z"), (double) attack.Range.RangeAdd.Z);
                range.Add(A("range_offset_x"), (double) attack.Range.RangeOffset.X);
                range.Add(A("range_offset_y"), (double) attack.Range.RangeOffset.Y);
                range.Add(A("range_offset_z"), (double) attack.Range.RangeOffset.Z);
                range.Add(A("include_caster"), (long) attack.Range.IncludeCaster);
                range.Add(A("apply_target"), (long) attack.Range.ApplyTarget);
                attackDoc.Add(A("range"), range);

                // how many targets the attack resolves per cast
                attackDoc.Add(A("target_count"), (long) attack.TargetCount);

                // splash tick interval read via attacks[].skills[].splash.interval
                var skills = new List<object?>();
                foreach (SkillEffectMetadata effect in attack.Skills ?? []) {
                    var effectDoc = new EtfMap();
                    var firstSkill = effect.Skills.FirstOrDefault();
                    effectDoc.Add(A("id"), (long) (firstSkill?.Id ?? 0));
                    effectDoc.Add(A("level"), (long) (firstSkill?.Level ?? 0));

                    var splash = new EtfMap();
                    splash.Add(A("interval"), (long) (effect.Splash?.Interval ?? 0));
                    splash.Add(A("fire_count"), (long) effect.FireCount);
                    splash.Add(A("remove_delay"), (long) (effect.Splash?.RemoveDelay ?? 0));
                    splash.Add(A("delay"), (long) (effect.Splash?.Delay ?? 0));
                    splash.Add(A("immediate_active"), effect.Splash?.ImmediateActive ?? false);
                    splash.Add(A("use_direction"), effect.Splash?.UseDirection ?? true);
                    effectDoc.Add(A("splash"), splash);
                    effectDoc.Add(A("has_splash"), effect.Splash != null);
                    effectDoc.Add(A("overlap_count"), (long) (effect.Condition?.OverlapCount ?? 0));
                    effectDoc.Add(A("condition"), ConditionDoc(effect.Condition));

                    skills.Add(effectDoc);
                }

                attackDoc.Add(A("skills"), skills);

                // dependOnDamageCount condition skills fire only when the hit
                // deals damage (e.g. Flame Wave's burn effect 10300021)
                var skillsOnDamage = new List<object?>();
                foreach (SkillEffectMetadata effect in attack.SkillsOnDamage ?? []) {
                    var effectDoc = new EtfMap();
                    var firstSkill = effect.Skills.FirstOrDefault();
                    effectDoc.Add(A("id"), (long) (firstSkill?.Id ?? 0));
                    effectDoc.Add(A("level"), (long) (firstSkill?.Level ?? 0));

                    var splash = new EtfMap();
                    splash.Add(A("interval"), (long) (effect.Splash?.Interval ?? 0));
                    splash.Add(A("fire_count"), (long) effect.FireCount);
                    splash.Add(A("remove_delay"), (long) (effect.Splash?.RemoveDelay ?? 0));
                    splash.Add(A("delay"), (long) (effect.Splash?.Delay ?? 0));
                    splash.Add(A("immediate_active"), effect.Splash?.ImmediateActive ?? false);
                    splash.Add(A("use_direction"), effect.Splash?.UseDirection ?? true);
                    effectDoc.Add(A("splash"), splash);
                    effectDoc.Add(A("has_splash"), effect.Splash != null);
                    effectDoc.Add(A("overlap_count"), (long) (effect.Condition?.OverlapCount ?? 0));
                    effectDoc.Add(A("condition"), ConditionDoc(effect.Condition));

                    skillsOnDamage.Add(effectDoc);
                }

                attackDoc.Add(A("skills_on_damage"), skillsOnDamage);
                attacks.Add(attackDoc);
            }

            var motionDoc = new EtfMap();
            motionDoc.Add(A("motion_property"), ProjectMotionProperty(motion.MotionProperty));
            motionDoc.Add(A("attacks"), attacks);
            motions.Add(motionDoc);
        }

        doc.Add(A("motions"), motions);

        // effect groups: ms2ex iterates `for effect <- level.skills, skill <- effect.skills`
        var effectGroups = new List<object?>();
        foreach (SkillEffectMetadata effect in level.Skills ?? []) {
            var inner = new List<object?>();
            foreach (SkillEffectMetadata.Skill sub in effect.Skills) {
                var subDoc = new EtfMap();
                subDoc.Add(A("id"), (long) sub.Id);
                subDoc.Add(A("level"), (long) sub.Level);
                inner.Add(subDoc);
            }

            var group = new EtfMap();
            group.Add(A("skills"), inner);
            effectGroups.Add(group);
        }

        doc.Add(A("skills"), effectGroups);

        return doc;
    }

    // motion timing/movement consumed by ms2ex: state-skill resource drain
    // ticks at sequence_speed; move_distance feeds future motion work
    private static EtfMap ProjectMotionProperty(SkillMetadataMotionProperty motionProperty) {
        var doc = new EtfMap();
        doc.Add(A("sequence_name"), motionProperty.SequenceName ?? "");
        doc.Add(A("sequence_speed"), (double) motionProperty.SequenceSpeed);
        doc.Add(A("move_distance"), (double) motionProperty.MoveDistance);
        doc.Add(A("face_target"), motionProperty.FaceTarget);
        return doc;
    }

    private static List<object?> BeginConditionToList(BeginCondition condition) =>
        new(); // conditions are consumed as opaque lists by ms2ex (nil-tolerant)

    // the on-hit gate ms2ex evaluates: buff-presence requirements on the
    // owner/caster/target — the only aspects populated on attack
    // conditionSkill entries (the survey probe --survey-attack-conditions
    // audits the data). EventConditionType.Activate is 0, matching the
    // default applied event
    private static EtfMap ConditionDoc(SkillEffectMetadataCondition? condition) {
        var doc = new EtfMap();
        doc.Add(A("skill_target"), (long) (condition?.Target ?? 0));
        doc.Add(A("skill_owner"), (long) (condition?.Owner ?? 0));
        doc.Add(A("owner"), ConditionTargetDoc(condition?.Condition?.Owner));
        doc.Add(A("caster"), ConditionTargetDoc(condition?.Condition?.Caster));
        doc.Add(A("target"), ConditionTargetDoc(condition?.Condition?.Target));
        return doc;
    }

    private static EtfMap ConditionTargetDoc(BeginConditionTarget? target) {
        var doc = new EtfMap();
        doc.Add(A("event_type"), (long) (target?.Event.Type ?? 0));

        var buffs = new List<object?>();
        foreach (BeginConditionTarget.HasBuff buff in target?.Buff ?? []) {
            var entry = new EtfMap();
            entry.Add(A("id"), (long) buff.Id);
            entry.Add(A("level"), (long) buff.Level);
            entry.Add(A("owned"), buff.Owned);
            entry.Add(A("count"), (long) buff.Count);
            entry.Add(A("compare"), (long) buff.Compare);
            buffs.Add(entry);
        }

        doc.Add(A("has_buff"), buffs);
        doc.Add(A("has_not_buff"), (target?.HasNotBuffIds ?? []).Select(id => (object?) (long) id).ToList());
        return doc;
    }
}
