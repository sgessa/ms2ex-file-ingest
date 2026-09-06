using static Maple2.File.Ingest.Projection.Doc;
using Maple2.File.Ingest.Etf;
using Maple2.Model.Enum;
using Maple2.Model.Metadata;

namespace Maple2.File.Ingest.Projection;

/// <summary>
/// Projects AdditionalEffectMetadata into `additional-effect:<id>_<level>`
/// documents consumed by Ms2ex.Types.Buff.
/// </summary>
public static class AdditionalEffectProjection {
    public static (string Id, EtfMap Doc) Project(AdditionalEffectMetadata effect) {
        var doc = new EtfMap();
        doc.Add(A("id"), (long) effect.Id);
        doc.Add(A("level"), (long) effect.Level);

        var property = new EtfMap();
        property.Add(A("max_count"), (long) effect.Property.MaxCount);
        property.Add(A("duration_tick"), (long) effect.Property.DurationTick);
        property.Add(A("interval_tick"), (long) effect.Property.IntervalTick);
        property.Add(A("delay_tick"), (long) effect.Property.DelayTick);
        property.Add(A("type"), (long) effect.Property.Type);
        property.Add(A("category"), (long) effect.Property.Category);
        property.Add(A("stun"), (long) effect.Property.Stun);
        property.Add(A("remove_on_logout"), effect.Property.RemoveOnLogout);
        property.Add(A("keep_on_death"), effect.Property.KeepOnDeath);
        property.Add(A("keep_condition"), A(ToSnake(effect.Property.KeepCondition.ToString())));
        property.Add(A("event_type"), A(ToSnake(effect.Property.EventType.ToString())));
        doc.Add(A("property"), property);

        // ms2ex compares reset_condition against the PersistEndTick constant
        doc.Add(A("reset_condition"), (long) effect.Property.ResetCondition);
        doc.Add(A("persist_end_tick"), (long) BuffResetCondition.PersistEndTick);

        var update = new EtfMap();

        if (effect.Update.Cancel != null) {
            var cancel = new EtfMap();
            cancel.Add(A("check_same_caster"), effect.Update.Cancel.CheckSameCaster);
            cancel.Add(A("ids"), effect.Update.Cancel.Ids.Select(id => (long) id).ToArray());
            update.Add(A("cancel"), cancel);
        } else {
            update.Add(A("cancel"), null);
        }

        update.Add(A("reset_cooldown"), effect.Update.ResetCooldown.Select(id => (long) id));
        doc.Add(A("update"), update);

        if (effect.Shield != null) {
            var shield = new EtfMap();
            shield.Add(A("hp_value"), (long) effect.Shield.HpValue);
            shield.Add(A("hp_by_target_max_hp"), (double) effect.Shield.HpByTargetMaxHp);
            doc.Add(A("shield"), shield);
        } else {
            doc.Add(A("shield"), null);
        }

        // full status values so buffs can modify player stats
        var status = new EtfMap();
        status.Add(A("values"), StatMap(effect.Status.Values, attr => ToSnake(attr.ToString())));
        status.Add(A("rates"), StatMap(effect.Status.Rates, attr => ToSnake(attr.ToString())));
        status.Add(A("special_values"), StatMap(effect.Status.SpecialValues, attr => ToSnake(attr.ToString())));
        status.Add(A("special_rates"), StatMap(effect.Status.SpecialRates, attr => ToSnake(attr.ToString())));
        doc.Add(A("status"), status);

        if (effect.Recovery != null) {
            var recovery = new EtfMap();
            recovery.Add(A("recovery_rate"), (double) effect.Recovery.RecoveryRate);
            recovery.Add(A("hp_value"), (long) effect.Recovery.HpValue);
            recovery.Add(A("hp_rate"), (double) effect.Recovery.HpRate);
            recovery.Add(A("sp_value"), (long) effect.Recovery.SpValue);
            recovery.Add(A("sp_rate"), (double) effect.Recovery.SpRate);
            recovery.Add(A("ep_value"), (long) effect.Recovery.EpValue);
            recovery.Add(A("ep_rate"), (double) effect.Recovery.EpRate);
            recovery.Add(A("disable_crit"), effect.Recovery.DisableCrit);
            doc.Add(A("recovery"), recovery);
        } else {
            doc.Add(A("recovery"), null);
        }

        doc.Add(A("dot"), DotMap(effect.Dot));
        doc.Add(A("skills"), EffectSkillsMap(effect.Skills));
        doc.Add(A("tick_skills"), EffectSkillsMap(effect.TickSkills));

        doc.Add(
            A("modify_overlap"),
            effect.ModifyOverlapCount.Select(m => new EtfMap {
                { A("id"), (long) m.Id },
                { A("offset"), (long) m.OffsetCount },
            }).ToArray()
        );

        return ($"{effect.Id}_{effect.Level}", doc);
    }

    private static List<object?> EffectSkillsMap(IEnumerable<SkillEffectMetadata>? effects) {
        var list = new List<object?>();
        foreach (SkillEffectMetadata effect in effects ?? []) {
            foreach (SkillEffectMetadata.Skill sub in effect.Skills) {
                var doc = new EtfMap();
                doc.Add(A("id"), (long) sub.Id);
                doc.Add(A("level"), (long) sub.Level);

                var splash = new EtfMap();
                splash.Add(A("interval"), (long) (effect.Splash?.Interval ?? 0));
                splash.Add(A("delay"), (long) (effect.Splash?.Delay ?? 0));
                doc.Add(A("splash"), splash);

                list.Add(doc);
            }
        }

        return list;
    }

    private static EtfMap? DotMap(AdditionalEffectMetadataDot? dot) {
        if (dot == null) {
            return null;
        }

        var doc = new EtfMap();
        if (dot.Damage != null) {
            var damage = new EtfMap();
            damage.Add(A("type"), (long) dot.Damage.Type);
            damage.Add(A("element"), (long) dot.Damage.Element);
            damage.Add(A("use_grade"), dot.Damage.UseGrade);
            damage.Add(A("rate"), (double) dot.Damage.Rate);
            damage.Add(A("hp_value"), (long) dot.Damage.HpValue);
            damage.Add(A("sp_value"), (long) dot.Damage.SpValue);
            damage.Add(A("ep_value"), (long) dot.Damage.EpValue);
            damage.Add(A("damage_by_target_max_hp"), (double) dot.Damage.DamageByTargetMaxHp);
            damage.Add(A("recover_hp_by_damage"), (double) dot.Damage.RecoverHpByDamage);
            damage.Add(A("is_const_damage"), dot.Damage.IsConstDamage);
            damage.Add(A("not_kill"), dot.Damage.NotKill);
            doc.Add(A("damage"), damage);
        } else {
            doc.Add(A("damage"), null);
        }

        if (dot.Buff != null) {
            var buff = new EtfMap();
            buff.Add(A("target"), (long) dot.Buff.Target);
            buff.Add(A("id"), (long) dot.Buff.Id);
            buff.Add(A("level"), (long) dot.Buff.Level);
            doc.Add(A("buff"), buff);
        } else {
            doc.Add(A("buff"), null);
        }

        return doc;
    }
}
