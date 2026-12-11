using static Maple2.File.Ingest.Projection.Doc;
using System.Numerics;
using Maple2.Model.Common;
using Maple2.File.Ingest.Etf;
using Maple2.Model.Enum;
using Maple2.Model.Game;
using Maple2.Model.Metadata;

namespace Maple2.File.Ingest.Projection;

/// <summary>
/// Projects the TableMetadata entries ms2ex reads into `table:<filename>`
/// documents: job.xml, itemoption*.xml, nametagsymbol.xml, magicpath.xml, vip.xml.
/// </summary>
public static class TableProjection {
    // upstream TableNames constants use globs for merged tables (e.g. several
    // exp files parsed into one record); we store a single document per table
    internal static readonly Dictionary<string, string> NameOverrides = new() {
        [TableNames.EXP] = "exp.xml",
        [TableNames.INTERACT_OBJECT] = "interactobject.xml",
        [TableNames.GUILD] = "guild.xml",
        [TableNames.VIP] = "vip.xml",
    };

    public static EtfMap? Project(TableMetadata metadata) {
        return metadata.Table switch {
            JobTable job => Wrap(ProjectJob(job)),
            ItemOptionConstantTable constant => Wrap(ProjectOptionConstant(constant)),
            ItemOptionPickTable pick => Wrap(ProjectOptionPick(pick)),
            ItemOptionStaticTable or ItemOptionRandomTable => Wrap(ProjectOptionGeneric(metadata.Table)),
            InsigniaTable insignia => Wrap(ProjectInsignia(insignia)),
            MagicPathTable magicPath => Wrap(ProjectMagicPath(magicPath)),
            ChatStickerTable chatSticker => Wrap(ProjectChatSticker(chatSticker)),
            ExpTable exp => Wrap(ProjectExp(exp)),
            CommonExpTable commonExp => Wrap(ProjectCommonExp(commonExp)),
            PetExpTable petExp => Wrap(ProjectPetExp(petExp)),
            MasteryRecipeTable masteryRecipe => Wrap(ProjectMasteryRecipe(masteryRecipe)),
            MasteryRewardTable masteryReward => Wrap(ProjectMasteryReward(masteryReward)),
            MasteryDifferentialFactorTable factors => Wrap(ProjectMasteryDifferentialFactor(factors)),
            InteractObjectTable interactObject => Wrap(ProjectInteractObject(interactObject)),
            FieldMissionTable fieldMission => Wrap(ProjectFieldMission(fieldMission)),
            InstrumentTable instrument => Wrap(ProjectInstrument(instrument)),
            SmartPushTable smartPush => Wrap(ProjectSmartPush(smartPush)),
            AutoActionTable autoAction => Wrap(ProjectAutoAction(autoAction)),
            UgcDesignTable ugcDesign => Wrap(ProjectUgcDesign(ugcDesign)),
            BannerTable banner => Wrap(ProjectBanner(banner)),
            FishingRodTable fishingRod => Wrap(ProjectFishingRod(fishingRod)),
            GuildTable guild => Wrap(ProjectGuild(guild)),
            PremiumClubTable premiumClub => Wrap(ProjectPremiumClub(premiumClub)),
            GachaInfoTable gachaInfo => Wrap(ProjectGachaInfo(gachaInfo)),
            LearningQuestTable learningQuest => Wrap(ProjectLearningQuest(learningQuest)),
            MeretMarketCategoryTable meretMarketCategory => Wrap(ProjectMeretMarketCategory(meretMarketCategory)),
            _ => null, // not consumed by ms2ex
        };
    }

    private static EtfMap Wrap(EtfMap table) {
        var doc = new EtfMap();
        doc.Add(A("table"), table);
        return doc;
    }

    private static EtfMap ProjectTutorial(JobTable.Tutorial tutorial) {
        var doc = new EtfMap();
        doc.Add(A("start_field"), (long) tutorial.StartField);
        doc.Add(A("skip_field"), (long) tutorial.SkipField);
        doc.Add(A("skip_item"), (long) tutorial.SkipItem);
        doc.Add(A("open_maps"), List(tutorial.OpenMaps, map => (long) map));
        doc.Add(A("open_taxis"), List(tutorial.OpenTaxis, taxi => (long) taxi));

        doc.Add(A("start_items"), List(tutorial.StartItem, item => {
            var itemDoc = new EtfMap();
            itemDoc.Add(A("id"), (long) item.Id);
            itemDoc.Add(A("rarity"), (long) item.Rarity);
            itemDoc.Add(A("count"), (long) item.Count);
            return (object?) itemDoc;
        }));

        doc.Add(A("rewards"), List(tutorial.Reward, item => {
            var itemDoc = new EtfMap();
            itemDoc.Add(A("id"), (long) item.Id);
            itemDoc.Add(A("rarity"), (long) item.Rarity);
            itemDoc.Add(A("count"), (long) item.Count);
            return (object?) itemDoc;
        }));

        return doc;
    }

    private static EtfMap ProjectJob(JobTable job) {
        var entries = new EtfMap();
        foreach ((JobCode code, JobTable.Entry entry) in job.Entries) {
            var skills = new EtfMap();
            foreach ((SkillRank rank, JobTable.Skill[]? rankSkills) in entry.Skills) {
                skills.Add(A(ToSnake(rank.ToString())), List(rankSkills ?? [], skill => {
                    var skillDoc = new EtfMap();
                    skillDoc.Add(A("main"), (long) skill.Main);
                    skillDoc.Add(A("sub"), List(skill.Sub, sub => (long) sub));
                    return (object?) skillDoc;
                }));
            }

            var jobDoc = new EtfMap();
            jobDoc.Add(A("skills"), skills);
            jobDoc.Add(A("base_skills"), List(entry.BaseSkills, s => (long) s));
            jobDoc.Add(A("tutorial"), ProjectTutorial(entry.Tutorial));
            entries.Add((long) code, jobDoc);
        }

        var table = new EtfMap();
        table.Add(A("entries"), entries);
        return table;
    }

    private static EtfMap ProjectOptionConstant(ItemOptionConstantTable constant) {
        var options = new EtfMap();
        foreach ((int id, IReadOnlyDictionary<int, ItemOptionConstant> rarities) in constant.Options) {
            var rarityDocs = new EtfMap();
            foreach ((int rarity, ItemOptionConstant option) in rarities) {
                var opt = new EtfMap();
                opt.Add(A("values"), StatMapInt(option.Values, attr => ToSnake(attr.ToString())));
                opt.Add(A("rates"), StatMap(option.Rates, attr => ToSnake(attr.ToString())));
                opt.Add(A("special_values"), StatMapInt(option.SpecialValues, attr => ToSnake(attr.ToString())));
                opt.Add(A("special_rates"), StatMap(option.SpecialRates, attr => ToSnake(attr.ToString())));
                rarityDocs.Add(rarity.ToString(), opt);
            }

            options.Add(id.ToString(), rarityDocs);
        }

        var table = new EtfMap();
        table.Add(A("options"), options);
        return table;
    }

    private static EtfMap ProjectOptionPick(ItemOptionPickTable pick) {
        var options = new EtfMap();
        foreach ((int id, IReadOnlyDictionary<int, ItemOptionPickTable.Option> rarities) in pick.Options) {
            var rarityDocs = new EtfMap();
            foreach ((int rarity, ItemOptionPickTable.Option option) in rarities) {
                var opt = new EtfMap();
                opt.Add(A("constant_value"), TupleList(option.ConstantValue));
                opt.Add(A("constant_rate"), TupleList(option.ConstantRate));
                opt.Add(A("static_value"), TupleList(option.StaticValue));
                opt.Add(A("static_rate"), TupleList(option.StaticRate));
                opt.Add(A("random_value"), TupleList(option.RandomValue));
                opt.Add(A("random_rate"), TupleList(option.RandomRate));
                rarityDocs.Add(rarity.ToString(), opt);
            }

            options.Add(id.ToString(), rarityDocs);
        }

        var table = new EtfMap();
        table.Add(A("options"), options);
        return table;
    }

    private static EtfMap ProjectOptionGeneric(Table tableData) {
        var options = new EtfMap();
        IReadOnlyDictionary<int, IReadOnlyDictionary<int, ItemOption>> source =
            tableData is ItemOptionRandomTable random ? random.Options : ((ItemOptionStaticTable) tableData).Options;

        foreach ((int id, IReadOnlyDictionary<int, ItemOption> rarities) in source) {
            var rarityDocs = new EtfMap();
            foreach ((int rarity, ItemOption option) in rarities) {
                var opt = new EtfMap();

                var numPick = new EtfMap();
                numPick.Add(A("min"), (long) option.NumPick.Min);
                numPick.Add(A("max"), (long) option.NumPick.Max);
                opt.Add(A("num_pick"), numPick);

                var entries = new List<object?>();
                foreach (ItemOption.Entry entry in option.Entries) {
                    var entryDoc = new EtfMap();
                    if (entry.BasicAttribute.HasValue) {
                        entryDoc.Add(A("basic_attribute"), (long) entry.BasicAttribute.Value);
                    } else if (entry.SpecialAttribute.HasValue) {
                        entryDoc.Add(A("special_attribute"), (long) entry.SpecialAttribute.Value);
                    }

                    if (entry.Values.HasValue) {
                        entryDoc.Add(A("values"), RangeDoc(entry.Values.Value.Min, entry.Values.Value.Max));
                    } else if (entry.Rates.HasValue) {
                        entryDoc.Add(A("rates"), RangeDoc(entry.Rates.Value.Min, entry.Rates.Value.Max));
                    }

                    entries.Add(entryDoc);
                }

                opt.Add(A("entries"), entries);
                rarityDocs.Add(rarity.ToString(), opt);
            }

            options.Add(id.ToString(), rarityDocs);
        }

        var table = new EtfMap();
        table.Add(A("options"), options);
        return table;
    }

    private static EtfMap ProjectInsignia(InsigniaTable insignia) {
        var entries = new EtfMap();
        foreach ((int id, InsigniaTable.Entry entry) in insignia.Entries) {
            var entryDoc = new EtfMap();
            entryDoc.Add(A("type"), (long) entry.Type);
            entryDoc.Add(A("code"), (long) entry.Code);
            entryDoc.Add(A("title_id"), (long) entry.Code); // ms2ex reads title_id for title-type insignias
            entryDoc.Add(A("buff_id"), (long) entry.BuffId);
            entryDoc.Add(A("buff_level"), (long) entry.BuffLevel);
            entries.Add(id.ToString(), entryDoc);
        }

        var table = new EtfMap();
        table.Add(A("entries"), entries);
        return table;
    }

    private static EtfMap ProjectPremiumClub(PremiumClubTable premiumClub) {
        var buffs = new EtfMap();
        foreach ((int id, PremiumClubTable.Buff buff) in premiumClub.Buffs) {
            var entry = new EtfMap();
            entry.Add(A("id"), (long) buff.Id);
            entry.Add(A("level"), (long) buff.Level);
            buffs.Add(id.ToString(), entry);
        }

        var items = new EtfMap();
        foreach ((int id, PremiumClubTable.Item item) in premiumClub.Items) {
            var entry = new EtfMap();
            entry.Add(A("item_id"), (long) item.Id);
            entry.Add(A("amount"), (long) item.Amount);
            entry.Add(A("rarity"), (long) item.Rarity);
            entry.Add(A("period"), (long) item.Period);
            items.Add(id.ToString(), entry);
        }

        var packages = new EtfMap();
        foreach ((int id, PremiumClubTable.Package package) in premiumClub.Packages) {
            var entry = new EtfMap();
            entry.Add(A("disabled"), package.Disabled);
            entry.Add(A("start_date"), package.StartDate);
            entry.Add(A("end_date"), package.EndDate);
            entry.Add(A("period"), package.Period);
            entry.Add(A("price"), package.Price);
            entry.Add(A("bonus_items"), List(package.BonusItems, item => {
                var itemDoc = new EtfMap();
                itemDoc.Add(A("item_id"), (long) item.Id);
                itemDoc.Add(A("amount"), (long) item.Amount);
                itemDoc.Add(A("rarity"), (long) item.Rarity);
                itemDoc.Add(A("period"), (long) item.Period);
                return (object?) itemDoc;
            }));
            packages.Add(id.ToString(), entry);
        }

        var table = new EtfMap();
        table.Add(A("buffs"), buffs);
        table.Add(A("items"), items);
        table.Add(A("packages"), packages);
        return table;
    }

    private static EtfMap ProjectGachaInfo(GachaInfoTable table) {
        var entries = new EtfMap();

        foreach ((int id, GachaInfoTable.Entry entry) in table.Entries) {
            var projected = new EtfMap();
            projected.Add(A("random_box_group"), (long) entry.RandomBoxGroup);
            projected.Add(A("drop_box_id"), (long) entry.DropBoxId);
            projected.Add(A("shop_id"), (long) entry.ShopId);
            projected.Add(A("coin_item_id"), (long) entry.CoinItemId);
            projected.Add(A("coin_item_amount"), (long) entry.CoinItemAmount);
            entries.Add(id.ToString(), projected);
        }

        var result = new EtfMap();
        result.Add(A("entries"), entries);
        return result;
    }

    private static EtfMap ProjectMagicPath(MagicPathTable magicPath) {
        var entries = new EtfMap();
        foreach ((long id, IReadOnlyList<MagicPath> paths) in magicPath.Entries) {
            var pathList = new List<object?>();
            foreach (MagicPath path in paths) {
                var pathDoc = new EtfMap();
                pathDoc.Add(A("align"), path.Align);
                pathDoc.Add(A("align_height"), (long) path.AlignHeight);
                pathDoc.Add(A("rotate?"), path.Rotate);
                pathDoc.Add(A("look_at_type"), (long) path.LookAtType);
                pathDoc.Add(A("ignore_adjust"), path.IgnoreAdjust);
                pathDoc.Add(A("direction"), VecF(path.Direction));
                pathDoc.Add(A("fire_offset"), VecF(path.FireOffset));
                pathDoc.Add(A("fire_fixed"), VecF(path.FireFixed));
                pathDoc.Add(A("control_value_0"), VecF(path.ControlValue0));
                pathDoc.Add(A("control_value_1"), VecF(path.ControlValue1));
                pathDoc.Add(A("velocity"), (double) path.Velocity);
                pathDoc.Add(A("distance"), (double) path.Distance);
                pathDoc.Add(A("rotate_z_degree"), (double) path.RotateZDegree);
                pathDoc.Add(A("life_time"), (double) path.LifeTime);
                pathDoc.Add(A("delay_time"), (double) path.DelayTime);
                pathDoc.Add(A("spawn_time"), (double) path.SpawnTime);
                pathDoc.Add(A("destroy_time"), (double) path.DestroyTime);
                pathList.Add(pathDoc);
            }

            entries.Add(id.ToString(), pathList);
        }

        var table = new EtfMap();
        table.Add(A("entries"), entries);
        return table;
    }

    private static EtfMap ProjectChatSticker(ChatStickerTable chatSticker) {
        var entries = new EtfMap();
        foreach ((int id, ChatStickerMetadata sticker) in chatSticker.Entries) {
            var entryDoc = new EtfMap();
            entryDoc.Add(A("id"), (long) sticker.Id);
            entryDoc.Add(A("group_id"), (long) sticker.GroupId);
            entries.Add(id.ToString(), entryDoc);
        }

        var table = new EtfMap();
        table.Add(A("entries"), entries);
        return table;
    }

    // mob spawns on interact are not consumed by ms2ex yet
    private static EtfMap ProjectInteractObject(InteractObjectTable table) {
        var entries = new EtfMap();
        foreach ((int id, InteractObjectMetadata entry) in table.Entries) {
            var doc = new EtfMap();
            doc.Add(A("type"), A(ToSnake(entry.Type.ToString())));
            doc.Add(A("react_count"), (long) entry.ReactCount);
            doc.Add(A("target_portal_id"), (long) entry.TargetPortalId);

            var item = new EtfMap();
            item.Add(A("id"), (long) entry.Item.Id);
            item.Add(A("amount"), (long) entry.Item.Amount);
            item.Add(A("rarity"), (long) entry.Item.Rarity);
            item.Add(A("check_amount"), (long) entry.Item.CheckAmount);
            item.Add(A("recipe_id"), (long) entry.Item.RecipeId);
            doc.Add(A("item"), item);

            var time = new EtfMap();
            time.Add(A("reset"), (long) entry.Time.Reset);
            time.Add(A("react"), (long) entry.Time.React);
            time.Add(A("hide"), (long) entry.Time.Hide);
            doc.Add(A("time"), time);

            var drop = new EtfMap();
            drop.Add(A("rarity"), (long) entry.Drop.Rarity);
            drop.Add(A("global_drop_box_ids"), List(entry.Drop.GlobalDropBoxIds, box => (object?) (long) box));
            drop.Add(A("individual_drop_box_ids"), List(entry.Drop.IndividualDropBoxIds, box => (object?) (long) box));
            drop.Add(A("drop_height"), (double) entry.Drop.DropHeight);
            drop.Add(A("drop_distance"), (double) entry.Drop.DropDistance);
            doc.Add(A("drop"), drop);

            var effect = new EtfMap();
            effect.Add(A("invoke"), List(entry.AdditionalEffect.Invoke, invoke => {
                var invokeDoc = new EtfMap();
                invokeDoc.Add(A("id"), (long) invoke.Id);
                invokeDoc.Add(A("level"), (long) invoke.Level);
                invokeDoc.Add(A("probability"), (long) invoke.Probability);
                return (object?) invokeDoc;
            }));
            effect.Add(A("modify_code"), (long) entry.AdditionalEffect.ModifyCode);
            effect.Add(A("modify_time"), (long) entry.AdditionalEffect.ModifyTime);
            doc.Add(A("additional_effect"), effect);

            entries.Add((long) id, doc);
        }

        var interact = new EtfMap();
        interact.Add(A("entries"), entries);
        return interact;
    }

    private static EtfMap ProjectExp(ExpTable exp) {
        // expBase is keyed by table id then level; table 2 holds mob kill exp
        var expBase = new EtfMap();
        foreach ((int tableId, IReadOnlyDictionary<int, long> levels) in exp.ExpBase) {
            var levelDoc = new EtfMap();
            foreach ((int level, long value) in levels) {
                levelDoc.Add(level.ToString(), value);
            }
            expBase.Add(tableId.ToString(), levelDoc);
        }

        var nextExp = new EtfMap();
        foreach ((int level, long tnl) in exp.NextExp) {
            nextExp.Add(level.ToString(), tnl);
        }

        var table = new EtfMap();
        table.Add(A("exp_base"), expBase);
        table.Add(A("next_exp"), nextExp);
        return table;
    }

    // exp type -> the exp*.xml table its base values live in, plus the
    // per-type factor applied on top
    private static EtfMap ProjectCommonExp(CommonExpTable commonExp) {
        var entries = new EtfMap();
        foreach ((ExpType type, CommonExpTable.Entry entry) in commonExp.Entries) {
            var entryDoc = new EtfMap();
            entryDoc.Add(A("exp_table_id"), (long) entry.ExpTableId);
            entryDoc.Add(A("factor"), (double) entry.Factor);
            entries.Add(A(ToSnake(type.ToString())), entryDoc);
        }

        var table = new EtfMap();
        table.Add(A("entries"), entries);
        return table;
    }

    // level -> rarity (1 = normal .. 6 = artifact) -> exp to next level
    private static EtfMap ProjectPetExp(PetExpTable petExp) {
        var levels = new EtfMap();
        foreach ((short level, IReadOnlyDictionary<int, long> rarities) in petExp.Exp) {
            var rarityDoc = new EtfMap();
            foreach ((int rarity, long exp) in rarities) {
                rarityDoc.Add(rarity.ToString(), exp);
            }
            levels.Add(level.ToString(), rarityDoc);
        }

        var table = new EtfMap();
        table.Add(A("levels"), levels);
        return table;
    }

    private static EtfMap ItemComponentDoc(ItemComponent item) {
        var doc = new EtfMap();
        doc.Add(A("item_id"), (long) item.ItemId);
        doc.Add(A("rarity"), (long) item.Rarity);
        doc.Add(A("amount"), (long) item.Amount);
        doc.Add(A("tag"), A(ToSnake(item.Tag.ToString())));
        return doc;
    }

    // gathering nodes and craft recipes share this table; the interact
    // object's recipe id is the key
    private static EtfMap ProjectMasteryRecipe(MasteryRecipeTable masteryRecipe) {
        var entries = new EtfMap();
        foreach ((int id, MasteryRecipeTable.Entry entry) in masteryRecipe.Entries) {
            var entryDoc = new EtfMap();
            entryDoc.Add(A("id"), (long) entry.Id);
            entryDoc.Add(A("type"), A(ToSnake(entry.Type.ToString())));
            entryDoc.Add(A("no_reward_exp"), entry.NoRewardExp);
            entryDoc.Add(A("required_mastery"), (long) entry.RequiredMastery);
            entryDoc.Add(A("required_meso"), entry.RequiredMeso);
            entryDoc.Add(A("required_quests"), List(entry.RequiredQuests, quest => (object?) (long) quest));
            entryDoc.Add(A("reward_exp"), entry.RewardExp);
            entryDoc.Add(A("reward_mastery"), (long) entry.RewardMastery);
            entryDoc.Add(A("high_rate_limit_count"), (long) entry.HighRateLimitCount);
            entryDoc.Add(A("normal_rate_limit_count"), (long) entry.NormalRateLimitCount);
            entryDoc.Add(A("required_items"), List(entry.RequiredItems, item => (object?) ItemComponentDoc(item)));
            entryDoc.Add(A("habitat_map_ids"), List(entry.HabitatMapId, map => (object?) (long) map));
            entryDoc.Add(A("reward_items"), List(entry.RewardItems, item => (object?) ItemComponentDoc(item)));
            entries.Add((long) id, entryDoc);
        }

        var table = new EtfMap();
        table.Add(A("entries"), entries);
        return table;
    }

    // mastery type -> grade -> the mastery value the grade starts at and the
    // reward box handed out for reaching it
    private static EtfMap ProjectMasteryReward(MasteryRewardTable masteryReward) {
        var entries = new EtfMap();
        foreach ((MasteryType type, IReadOnlyDictionary<int, MasteryRewardTable.Entry> grades) in masteryReward.Entries) {
            var gradeDocs = new EtfMap();
            foreach ((int grade, MasteryRewardTable.Entry entry) in grades) {
                var gradeDoc = new EtfMap();
                gradeDoc.Add(A("value"), (long) entry.Value);
                gradeDoc.Add(A("item_id"), (long) entry.ItemId);
                gradeDoc.Add(A("item_rarity"), (long) entry.ItemRarity);
                gradeDoc.Add(A("item_amount"), (long) entry.ItemAmount);
                gradeDocs.Add((long) grade, gradeDoc);
            }

            entries.Add(A(ToSnake(type.ToString())), gradeDocs);
        }

        var table = new EtfMap();
        table.Add(A("entries"), entries);
        return table;
    }

    private static EtfMap ProjectMasteryDifferentialFactor(MasteryDifferentialFactorTable factors) {
        var entries = new EtfMap();
        foreach ((int id, MasteryDifferentialFactorTable.Entry entry) in factors.Entries) {
            var entryDoc = new EtfMap();
            entryDoc.Add(A("differential"), (long) entry.Differential);
            entryDoc.Add(A("factor"), (long) entry.Factor);
            entries.Add((long) id, entryDoc);
        }

        var table = new EtfMap();
        table.Add(A("entries"), entries);
        return table;
    }

    private static EtfMap ProjectInstrument(InstrumentTable instrument) {
        var entries = new EtfMap();
        foreach ((int id, InstrumentMetadata entry) in instrument.Entries) {
            var entryDoc = new EtfMap();
            entryDoc.Add(A("id"), (long) entry.Id);
            entryDoc.Add(A("equip_id"), (long) entry.EquipId);
            entryDoc.Add(A("score_count"), (long) entry.ScoreCount);
            entryDoc.Add(A("category"), (long) entry.Category);
            entryDoc.Add(A("midi_id"), (long) entry.MidiId);
            entryDoc.Add(A("percussion_id"), (long) entry.PercussionId);
            entries.Add(id.ToString(), entryDoc);
        }

        var table = new EtfMap();
        table.Add(A("entries"), entries);
        return table;
    }

    private static EtfMap ProjectSmartPush(SmartPushTable smartPush) {
        var entries = new EtfMap();
        foreach ((int id, SmartPushMetadata entry) in smartPush.Entries) {
            var requiredItem = new EtfMap();
            requiredItem.Add(A("tag"), A(ToSnake(entry.RequiredItem.Tag.ToString())));
            requiredItem.Add(A("amount"), (long) entry.RequiredItem.Amount);

            var entryDoc = new EtfMap();
            entryDoc.Add(A("id"), (long) entry.Id);
            entryDoc.Add(A("content"), entry.Content ?? string.Empty);
            entryDoc.Add(A("type"), A(ToSnake(entry.Type.ToString())));
            entryDoc.Add(A("value"), entry.Value);
            entryDoc.Add(A("meret_cost"), entry.MeretCost);
            entryDoc.Add(A("required_item"), requiredItem);
            entries.Add(id.ToString(), entryDoc);
        }

        var table = new EtfMap();
        table.Add(A("entries"), entries);
        return table;
    }

    // keyed by the auto-action content name, then by price package
    private static EtfMap ProjectAutoAction(AutoActionTable autoAction) {
        var entries = new EtfMap();
        foreach ((string content, IReadOnlyDictionary<int, AutoActionMetaData> packages) in autoAction.Entries) {
            var packageDocs = new EtfMap();
            foreach ((int id, AutoActionMetaData package) in packages) {
                var packageDoc = new EtfMap();
                packageDoc.Add(A("id"), (long) package.Id);
                packageDoc.Add(A("duration"), (long) package.Duration);
                packageDoc.Add(A("meret_cost"), package.MeretCost);
                packageDoc.Add(A("meso_cost"), package.MesoCost);
                packageDocs.Add(id.ToString(), packageDoc);
            }

            entries.Add(content, packageDocs);
        }

        var table = new EtfMap();
        table.Add(A("entries"), entries);
        return table;
    }

    private static EtfMap ProjectUgcDesign(UgcDesignTable ugcDesign) {
        var entries = new EtfMap();
        foreach ((int id, UgcDesignTable.Entry entry) in ugcDesign.Entries) {
            var entryDoc = new EtfMap();
            entryDoc.Add(A("item_rarity"), (long) entry.ItemRarity);
            entryDoc.Add(A("currency_type"), (long) entry.CurrencyType);
            entryDoc.Add(A("create_price"), entry.CreatePrice);
            entryDoc.Add(A("market_min_price"), entry.MarketMinPrice);
            entryDoc.Add(A("market_max_price"), entry.MarketMaxPrice);
            entries.Add(id.ToString(), entryDoc);
        }

        var table = new EtfMap();
        table.Add(A("entries"), entries);
        return table;
    }

    private static EtfMap ProjectBanner(BannerTable banner) {
        var entries = new EtfMap();
        foreach (BannerTable.Entry entry in banner.Entries) {
            var entryDoc = new EtfMap();
            entryDoc.Add(A("id"), entry.Id);
            entryDoc.Add(A("map_id"), (long) entry.MapId);
            entryDoc.Add(A("prices"), List(entry.Price, price => (object?) price));
            entries.Add(entry.Id.ToString(), entryDoc);
        }

        var table = new EtfMap();
        table.Add(A("entries"), entries);
        return table;
    }

    private static EtfMap ProjectFieldMission(FieldMissionTable fieldMission) {
        var entries = new EtfMap();
        foreach ((int id, FieldMissionTable.Entry entry) in fieldMission.Entries) {
            var entryDoc = new EtfMap();
            entryDoc.Add(A("mission_count"), (long) entry.MissionCount);
            entryDoc.Add(A("stat_points"), (long) entry.StatPoints);

            if (entry.Item is not null) {
                var item = new EtfMap();
                item.Add(A("id"), (long) entry.Item.ItemId);
                item.Add(A("rarity"), (long) entry.Item.Rarity);
                item.Add(A("amount"), (long) entry.Item.Amount);
                entryDoc.Add(A("item"), item);
            }

            entries.Add(id.ToString(), entryDoc);
        }

        var table = new EtfMap();
        table.Add(A("entries"), entries);
        return table;
    }

    private static EtfMap ProjectLearningQuest(LearningQuestTable learningQuest) {
        var entries = new EtfMap();
        foreach ((int id, LearningQuestTable.Entry entry) in learningQuest.Entries) {
            var entryDoc = new EtfMap();
            entryDoc.Add(A("category"), (long) entry.Category);
            entryDoc.Add(A("required_level"), (long) entry.RequiredLevel);
            entryDoc.Add(A("quest_id"), (long) entry.QuestId);
            entryDoc.Add(A("required_map_id"), (long) entry.RequiredMapId);
            entryDoc.Add(A("go_to_map_id"), (long) entry.GoToMapId);
            entryDoc.Add(A("go_to_portal_id"), (long) entry.GoToPortalId);
            entries.Add(id.ToString(), entryDoc);
        }

        var table = new EtfMap();
        table.Add(A("entries"), entries);
        return table;
    }

    // keyed by section id, then tab id (both stringified, as the consumer
    // looks them up); a parent tab lists its sub-tabs, which are also tabs of
    // the same section. categories are the item categories a (UGC) tab lists.
    private static EtfMap ProjectMeretMarketCategory(MeretMarketCategoryTable layout) {
        var sections = new EtfMap();
        foreach ((int sectionId, IReadOnlyDictionary<int, MeretMarketCategoryTable.Tab> tabs) in layout.Entries) {
            var tabDocs = new EtfMap();
            foreach ((int tabId, MeretMarketCategoryTable.Tab tab) in tabs) {
                var tabDoc = new EtfMap();
                tabDoc.Add(A("categories"), List(tab.Categories, category => (object?) category));
                tabDoc.Add(A("sort_gender"), tab.SortGender);
                tabDoc.Add(A("sort_job"), tab.SortJob);
                tabDoc.Add(A("sub_tab_ids"), List(tab.SubTabIds, id => (object?) (long) id));
                tabDocs.Add(tabId.ToString(), tabDoc);
            }

            sections.Add(sectionId.ToString(), tabDocs);
        }

        var doc = new EtfMap();
        doc.Add(A("sections"), sections);
        return doc;
    }

    // keyed by the rod code an item's FishingRod function parameter carries
    private static EtfMap ProjectFishingRod(FishingRodTable table) {
        var entries = new EtfMap();
        foreach ((int id, FishingRodTable.Entry entry) in table.Entries) {
            var entryDoc = new EtfMap();
            entryDoc.Add(A("item_id"), (long) entry.ItemId);
            entryDoc.Add(A("min_mastery"), (long) entry.MinMastery);
            entryDoc.Add(A("add_mastery"), (long) entry.AddMastery);
            entryDoc.Add(A("reduce_time"), (long) entry.ReduceTime);
            entries.Add((long) id, entryDoc);
        }

        var rods = new EtfMap();
        rods.Add(A("entries"), entries);
        return rods;
    }

    private static EtfMap ProjectGuild(GuildTable guild) {
        var buffs = new EtfMap();
        foreach ((int id, IReadOnlyDictionary<short, GuildTable.Buff> levels) in guild.Buffs) {
            var levelMap = new EtfMap();
            foreach ((short level, GuildTable.Buff buff) in levels) {
                var buffDoc = new EtfMap();
                buffDoc.Add(A("id"), (long) buff.Id);
                buffDoc.Add(A("level"), (long) buff.Level);
                buffDoc.Add(A("require_level"), (long) buff.RequireLevel);
                buffDoc.Add(A("cost"), (long) buff.Cost);
                buffDoc.Add(A("upgrade_cost"), (long) buff.UpgradeCost);
                buffDoc.Add(A("duration"), (long) buff.Duration);
                levelMap.Add((long) level, buffDoc);
            }
            buffs.Add((long) id, levelMap);
        }

        var houses = new EtfMap();
        foreach ((int rank, IReadOnlyDictionary<int, GuildTable.House> themes) in guild.Houses) {
            var themeMap = new EtfMap();
            foreach ((int theme, GuildTable.House house) in themes) {
                var houseDoc = new EtfMap();
                houseDoc.Add(A("map_id"), (long) house.MapId);
                houseDoc.Add(A("require_level"), (long) house.RequireLevel);
                houseDoc.Add(A("upgrade_cost"), (long) house.UpgradeCost);
                houseDoc.Add(A("retheme_cost"), (long) house.ReThemeCost);
                houseDoc.Add(A("facilities"), List(house.Facilities, f => (object?) (long) f));
                themeMap.Add((long) theme, houseDoc);
            }
            houses.Add((long) rank, themeMap);
        }

        var npcs = new EtfMap();
        foreach ((GuildNpcType type, IReadOnlyDictionary<short, GuildTable.Npc> levels) in guild.Npcs) {
            var levelMap = new EtfMap();
            foreach ((short level, GuildTable.Npc npc) in levels) {
                var npcDoc = new EtfMap();
                npcDoc.Add(A("type"), A(ToSnake(npc.Type.ToString())));
                npcDoc.Add(A("level"), (long) npc.Level);
                npcDoc.Add(A("require_guild_level"), (long) npc.RequireGuildLevel);
                npcDoc.Add(A("require_house_level"), (long) npc.RequireHouseLevel);
                npcDoc.Add(A("upgrade_cost"), (long) npc.UpgradeCost);
                levelMap.Add((long) level, npcDoc);
            }
            npcs.Add(A(ToSnake(type.ToString())), levelMap);
        }

        var properties = new EtfMap();
        foreach ((short level, GuildTable.Property prop) in guild.Properties) {
            var propDoc = new EtfMap();
            propDoc.Add(A("level"), (long) prop.Level);
            propDoc.Add(A("experience"), (long) prop.Experience);
            propDoc.Add(A("capacity"), (long) prop.Capacity);
            propDoc.Add(A("fund_max"), prop.FundMax);
            propDoc.Add(A("donate_max"), (long) prop.DonateMax);
            propDoc.Add(A("check_in_exp"), (long) prop.CheckInExp);
            propDoc.Add(A("win_mini_game_exp"), (long) prop.WinMiniGameExp);
            propDoc.Add(A("lose_mini_game_exp"), (long) prop.LoseMiniGameExp);
            propDoc.Add(A("raid_exp"), (long) prop.RaidExp);
            propDoc.Add(A("check_in_fund"), (long) prop.CheckInFund);
            propDoc.Add(A("win_mini_game_fund"), (long) prop.WinMiniGameFund);
            propDoc.Add(A("lose_mini_game_fund"), (long) prop.LoseMiniGameFund);
            propDoc.Add(A("raid_fund"), (long) prop.RaidFund);
            propDoc.Add(A("check_in_player_exp_rate"), (double) prop.CheckInPlayerExpRate);
            propDoc.Add(A("donate_player_exp_rate"), (double) prop.DonatePlayerExpRate);
            propDoc.Add(A("check_in_coin"), (long) prop.CheckInCoin);
            propDoc.Add(A("donate_coin"), (long) prop.DonateCoin);
            propDoc.Add(A("win_mini_game_coin"), (long) prop.WinMiniGameCoin);
            propDoc.Add(A("lose_mini_game_coin"), (long) prop.LoseMiniGameCoin);
            properties.Add((long) level, propDoc);
        }

        var table = new EtfMap();
        table.Add(A("buffs"), buffs);
        table.Add(A("houses"), houses);
        table.Add(A("npcs"), npcs);
        table.Add(A("properties"), properties);
        return table;
    }

    // stat names are atoms, matching the values/rates maps
    private static List<object?> TupleList(IReadOnlyDictionary<BasicAttribute, int> values) =>        List(values, pair => (object?) new EtfTuple(A(ToSnake(pair.Key.ToString())), (long) pair.Value));

    private static EtfMap RangeDoc<T>(T min, T max) where T : INumber<T>  {
        var range = new EtfMap();
        if (typeof(T) == typeof(int)) {
            range.Add(A("min"), Convert.ToInt64(min));
            range.Add(A("max"), Convert.ToInt64(max));
        } else {
            range.Add(A("min"), Convert.ToDouble(min));
            range.Add(A("max"), Convert.ToDouble(max));
        }

        return range;
    }
}
