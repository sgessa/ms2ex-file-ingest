using Maple2.File.Ingest.Etf;
using Maple2.File.IO;
using Maple2.File.Parser;
using Maple2.File.Parser.Xml.Table.Server;
using Maple2.Model.Enum;
using static Maple2.File.Ingest.Projection.Doc;

namespace Maple2.File.Ingest.Mapper;

/// <summary>Projects level/job base stats from Server.m2d into one ETF table.</summary>
public sealed class ServerStatMapper {
    private readonly ServerTableParser parser;

    public ServerStatMapper(M2dReader xmlReader) {
        parser = new ServerTableParser(xmlReader);
    }

    public EtfMap UserStats() {
        var jobs = new EtfMap();
        AddJob(jobs, JobCode.Newbie, parser.ParseUserStat1());
        AddJob(jobs, JobCode.Knight, parser.ParseUserStat10());
        AddJob(jobs, JobCode.Berserker, parser.ParseUserStat20());
        AddJob(jobs, JobCode.Wizard, parser.ParseUserStat30());
        AddJob(jobs, JobCode.Priest, parser.ParseUserStat40());
        AddJob(jobs, JobCode.Archer, parser.ParseUserStat50());
        AddJob(jobs, JobCode.HeavyGunner, parser.ParseUserStat60());
        AddJob(jobs, JobCode.Thief, parser.ParseUserStat70());
        AddJob(jobs, JobCode.Assassin, parser.ParseUserStat80());
        AddJob(jobs, JobCode.RuneBlader, parser.ParseUserStat90());
        AddJob(jobs, JobCode.Striker, parser.ParseUserStat100());
        AddJob(jobs, JobCode.SoulBinder, parser.ParseUserStat110());
        AddJob(jobs, JobCode.GameMaster, parser.ParseUserStat999());

        var table = new EtfMap();
        table.Add(A("jobs"), jobs);
        return table;
    }

    private static void AddJob(
        EtfMap jobs,
        JobCode job,
        IEnumerable<(short Level, UserStat UserStat)> entries) {
        var levels = new EtfMap();
        foreach ((short level, UserStat stats) in entries) {
            levels.Add(level.ToString(), Stats(stats));
        }

        jobs.Add((long) job, levels);
    }

    private static EtfMap Stats(UserStat stats) {
        var result = new EtfMap();
        result.Add(A("strength"), (long) stats.str);
        result.Add(A("dexterity"), (long) stats.dex);
        result.Add(A("intelligence"), (long) stats.@int);
        result.Add(A("luck"), (long) stats.luk);
        result.Add(A("health"), (long) stats.hp);
        result.Add(A("hp_regen"), (long) stats.hp_rgp);
        result.Add(A("hp_regen_interval"), (long) stats.hp_inv);
        result.Add(A("spirit"), (long) stats.sp);
        result.Add(A("sp_regen"), (long) stats.sp_rgp);
        result.Add(A("sp_regen_interval"), (long) stats.sp_inv);
        result.Add(A("stamina"), (long) stats.ep);
        result.Add(A("stamina_regen"), (long) stats.ep_rgp);
        result.Add(A("stamina_regen_interval"), (long) stats.ep_inv);
        result.Add(A("attack_speed"), (long) stats.asp);
        result.Add(A("movement_speed"), (long) stats.msp);
        result.Add(A("accuracy"), (long) stats.atp);
        result.Add(A("evasion"), (long) stats.evp);
        result.Add(A("critical_rate"), (long) stats.cap);
        result.Add(A("critical_damage"), (long) stats.cad);
        result.Add(A("critical_evasion"), (long) stats.car);
        result.Add(A("defense"), (long) stats.ndd);
        result.Add(A("perfect_guard"), (long) stats.abp);
        result.Add(A("jump_height"), (long) stats.jmp);
        result.Add(A("physical_atk"), (long) stats.pap);
        result.Add(A("magical_atk"), (long) stats.map);
        result.Add(A("physical_res"), (long) stats.par);
        result.Add(A("magical_res"), (long) stats.mar);
        result.Add(A("min_weapon_atk"), (long) stats.wapmin);
        result.Add(A("max_weapon_atk"), (long) stats.wapmax);
        result.Add(A("damage"), (long) stats.dmg);
        result.Add(A("piercing"), (long) stats.pen);
        result.Add(A("bonus_atk"), (long) stats.base_atk);
        result.Add(A("pet_bonus_atk"), (long) stats.sp_value);
        return result;
    }
}