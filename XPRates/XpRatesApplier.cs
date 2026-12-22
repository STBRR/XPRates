using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Spt.Config;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Models.Spt.Tables.Globals;

namespace XPRates;

/// <summary>
///     Sets every XP value in the database to original * multiplier.
///     The originals are captured once, so applying again (from SIC) never stacks.
/// </summary>
[Injectable(InjectionType.Singleton)]
public class XpRatesApplier(
    ISptLogger<XpRatesApplier> logger,
    XpRatesConfigStore configStore,
    GlobalTable globals,
    BotTable bots,
    TemplateTable templates,
    QuestConfig questConfig)
{
    // Static world containers: their XP comes from searching them, which has its own multiplier
    private static readonly HashSet<MongoId> ContainerParentIds =
    [
        new("566965d44bdc2d814c8b4571"), // LootContainer
        new("567583764bdc2d98058b456e"), // StationaryContainer
    ];

    private readonly Lock _lock = new();
    private readonly Dictionary<XpCategory, List<ScaledValue>> _values = new();
    private bool _captured;
    private bool _subscribed;

    public void Initialize()
    {
        lock (_lock)
        {
            if (!_subscribed)
            {
                configStore.ConfigChanged += reason => Apply(reason);
                _subscribed = true;
            }
        }

        Apply("server start");
    }

    public void Apply(string reason)
    {
        lock (_lock)
        {
            try
            {
                if (!_captured)
                {
                    Capture();
                    _captured = true;
                }

                var config = configStore.Config;
                var summary = new List<string>();

                foreach (var (category, values) in _values)
                {
                    var multiplier = GetMultiplier(config, category);
                    var applied = 0;
                    foreach (var value in values)
                    {
                        if (value.Apply(multiplier))
                        {
                            applied++;
                        }
                    }

                    if (Math.Abs(multiplier - 1.0) > 0.0001)
                    {
                        summary.Add($"{Describe(category)} x{multiplier:0.##} ({applied})");
                    }
                }

                if (!config.LogChangesToServerConsole)
                {
                    return;
                }

                if (!config.Enabled)
                {
                    logger.Info($"[XP Rates] Disabled, all XP at default values ({reason})");
                }
                else if (summary.Count == 0)
                {
                    logger.Info($"[XP Rates] All multipliers are 1.0, XP at default values ({reason})");
                }
                else
                {
                    logger.Success($"[XP Rates] Applied ({reason}): {string.Join(", ", summary)}");
                }
            }
            catch (Exception ex)
            {
                logger.Error($"[XP Rates] Failed to apply XP multipliers ({reason}): {ex}");
            }
        }
    }

    private void Capture()
    {
        foreach (var category in Enum.GetValues<XpCategory>())
        {
            _values[category] = [];
        }

        // Globals are read from the root every time, so a replaced object is still found
        ExpGlobals? E() => globals.Configuration?.Exp;

        // Kills: flat XP per bot type, plus the level based formulas used by bots with no flat value
        AddDouble(XpCategory.Kill, () => E()?.Kill?.VictimLevelExperience, v => E()!.Kill.VictimLevelExperience = v);
        AddDouble(XpCategory.Kill, () => E()?.Kill?.VictimBotLevelExperience, v => E()!.Kill.VictimBotLevelExperience = v);
        foreach (var botType in bots.Types.Values)
        {
            var rewards = botType?.BotExperience?.Reward;
            if (rewards is null)
            {
                continue;
            }

            foreach (var range in rewards.Values)
            {
                if (range is null)
                {
                    continue;
                }

                // -1 means "use the global formula", which is scaled above
                if (range.Min > 0)
                {
                    AddInt(XpCategory.Kill, () => range.Min, v => range.Min = v);
                }

                if (range.Max > 0)
                {
                    AddInt(XpCategory.Kill, () => range.Max, v => range.Max = v);
                }
            }
        }

        // Damage
        AddDouble(XpCategory.Damage, () => E()?.Kill?.BotExpOnDamageAllHealth, v => E()!.Kill.BotExpOnDamageAllHealth = v);
        AddDouble(XpCategory.Damage, () => E()?.Kill?.PmcExpOnDamageAllHealth, v => E()!.Kill.PmcExpOnDamageAllHealth = v);

        // Searching: one multiplier per search of the same container (first, second, later)
        var lootAttemptCount = E()?.LootAttempts?.Count() ?? 0;
        for (var i = 0; i < lootAttemptCount; i++)
        {
            var index = i;
            AddDouble(
                XpCategory.Search,
                () => E()?.LootAttempts?.ElementAtOrDefault(index)?.KExp,
                v =>
                {
                    var attempt = E()?.LootAttempts?.ElementAtOrDefault(index);
                    if (attempt is not null)
                    {
                        attempt.KExp = v;
                    }
                }
            );
        }

        // Doors
        AddDouble(XpCategory.Door, () => E()?.ExperienceForLockedDoorOpen, v => E()!.ExperienceForLockedDoorOpen = v);
        AddDouble(XpCategory.Door, () => E()?.ExperienceForLockedDoorBreach, v => E()!.ExperienceForLockedDoorBreach = v);

        // Healing, eating, drinking
        AddDouble(XpCategory.Heal, () => E()?.Heal?.ExperienceForHeal, v => E()!.Heal.ExperienceForHeal = v);
        AddDouble(XpCategory.Heal, () => E()?.Heal?.ExperienceForHydration, v => E()!.Heal.ExperienceForHydration = v);
        AddDouble(XpCategory.Heal, () => E()?.Heal?.ExperienceForEnergy, v => E()!.Heal.ExperienceForEnergy = v);

        // Raid end bonuses
        AddDouble(XpCategory.RaidEnd, () => E()?.MatchEnd?.SurvivedExpReward, v => E()!.MatchEnd.SurvivedExpReward = v);
        AddDouble(XpCategory.RaidEnd, () => E()?.MatchEnd?.RunnerExpReward, v => E()!.MatchEnd.RunnerExpReward = v);
        AddDouble(XpCategory.RaidEnd, () => E()?.MatchEnd?.MiaExpReward, v => E()!.MatchEnd.MiaExpReward = v);
        AddDouble(XpCategory.RaidEnd, () => E()?.MatchEnd?.TransitExpReward, v => E()!.MatchEnd.TransitExpReward = v);

        // Skills
        AddDouble(
            XpCategory.Skill,
            () => globals.Configuration?.SkillsSettings?.SkillProgressRate,
            v => globals.Configuration!.SkillsSettings.SkillProgressRate = v
        );
        AddDouble(
            XpCategory.WeaponSkill,
            () => globals.Configuration?.SkillsSettings?.WeaponSkillProgressRate,
            v => globals.Configuration!.SkillsSettings.WeaponSkillProgressRate = v
        );

        // Items: pick up and examine XP
        foreach (var item in templates.Items.Values)
        {
            var props = item?.Properties;
            if (props is null)
            {
                continue;
            }

            if (props.LootExperience > 0 && !ContainerParentIds.Contains(item!.Parent))
            {
                AddInt(XpCategory.Pickup, () => props.LootExperience, v => props.LootExperience = v);
            }

            if (props.ExamineExperience > 0)
            {
                AddInt(XpCategory.Examine, () => props.ExamineExperience, v => props.ExamineExperience = v);
            }
        }

        // Trader and story quests
        foreach (var quest in templates.Quests.Values)
        {
            if (quest?.Rewards is null)
            {
                continue;
            }

            foreach (var rewardList in quest.Rewards.Values)
            {
                if (rewardList is null)
                {
                    continue;
                }

                foreach (var reward in rewardList)
                {
                    if (reward?.Type == RewardType.Experience && reward.Value is > 0)
                    {
                        AddDouble(XpCategory.Quest, () => reward.Value, v => reward.Value = v);
                    }
                }
            }
        }

        // Daily and weekly quests: XP by player level band, read from the root because SIC can replace the quest config lists
        for (var i = 0; i < questConfig.RepeatableQuests.Count; i++)
        {
            var count = questConfig.RepeatableQuests[i]?.RewardScaling?.Experience?.Count ?? 0;
            for (var j = 0; j < count; j++)
            {
                var (qi, xi) = (i, j);
                AddDouble(
                    XpCategory.Repeatable,
                    () =>
                    {
                        var list = questConfig.RepeatableQuests.ElementAtOrDefault(qi)?.RewardScaling?.Experience;
                        return list is not null && xi < list.Count ? list[xi] : null;
                    },
                    v =>
                    {
                        var list = questConfig.RepeatableQuests.ElementAtOrDefault(qi)?.RewardScaling?.Experience;
                        if (list is not null && xi < list.Count)
                        {
                            list[xi] = v;
                        }
                    }
                );
            }
        }

        if (configStore.Config.LogChangesToServerConsole)
        {
            logger.Info(
                $"[XP Rates] Tracking {_values.Sum(x => x.Value.Count)} XP values "
                    + $"({_values[XpCategory.Quest].Count} quest rewards, {_values[XpCategory.Pickup].Count + _values[XpCategory.Examine].Count} item values, "
                    + $"{_values[XpCategory.Kill].Count} kill values)"
            );
        }
    }

    private void AddDouble(XpCategory category, Func<double?> get, Action<double> set)
    {
        if (get() is null)
        {
            return;
        }

        _values[category].Add(new ScaledValue(get, set, false));
    }

    private void AddInt(XpCategory category, Func<int> get, Action<int> set)
    {
        _values[category].Add(new ScaledValue(() => get(), v => set((int)v), true));
    }

    private static double GetMultiplier(XpRatesConfig config, XpCategory category)
    {
        if (!config.Enabled)
        {
            return 1.0;
        }

        var all = Sanitize(config.AllCharacterXpMultiplier);
        var value = category switch
        {
            XpCategory.Quest => all * Sanitize(config.Quests?.TraderQuestXpMultiplier),
            XpCategory.Repeatable => all * Sanitize(config.Quests?.DailyWeeklyQuestXpMultiplier),
            XpCategory.Kill => all * Sanitize(config.Kills?.KillXpMultiplier),
            XpCategory.Damage => all * Sanitize(config.Kills?.DamageXpMultiplier),
            XpCategory.Search => all * Sanitize(config.Looting?.SearchContainersXpMultiplier),
            XpCategory.Pickup => all * Sanitize(config.Looting?.PickUpItemsXpMultiplier),
            XpCategory.Examine => all * Sanitize(config.Looting?.ExamineItemsXpMultiplier),
            XpCategory.Door => all * Sanitize(config.Looting?.UnlockDoorsXpMultiplier),
            XpCategory.Heal => all * Sanitize(config.Healing?.HealingEatingDrinkingXpMultiplier),
            XpCategory.RaidEnd => all * Sanitize(config.RaidEnd?.ExitBonusXpMultiplier),
            // Skills are not character XP, so the all multiplier is left out
            XpCategory.Skill => Sanitize(config.Skills?.SkillProgressMultiplier),
            XpCategory.WeaponSkill => Sanitize(config.Skills?.WeaponSkillProgressMultiplier),
            _ => 1.0,
        };

        return value;
    }

    private static double Sanitize(double? value)
    {
        if (value is null || double.IsNaN(value.Value) || double.IsInfinity(value.Value))
        {
            return 1.0;
        }

        return Math.Max(0, value.Value);
    }

    private static string Describe(XpCategory category)
    {
        return category switch
        {
            XpCategory.Quest => "trader quests",
            XpCategory.Repeatable => "daily/weekly quests",
            XpCategory.Kill => "kills",
            XpCategory.Damage => "damage",
            XpCategory.Search => "searching",
            XpCategory.Pickup => "item pickup",
            XpCategory.Examine => "examining",
            XpCategory.Door => "doors",
            XpCategory.Heal => "healing/eating/drinking",
            XpCategory.RaidEnd => "raid end bonus",
            XpCategory.Skill => "skill speed",
            XpCategory.WeaponSkill => "weapon skill speed",
            _ => category.ToString(),
        };
    }

    private enum XpCategory
    {
        Quest,
        Repeatable,
        Kill,
        Damage,
        Search,
        Pickup,
        Examine,
        Door,
        Heal,
        RaidEnd,
        Skill,
        WeaponSkill,
    }

    /// <summary>
    ///     One value in the database with the original it is scaled from.
    ///     If something else (another mod, the SIC config editor) changes the value, that becomes the new original.
    /// </summary>
    private sealed class ScaledValue
    {
        private readonly Func<double?> _get;
        private readonly Action<double> _set;
        private readonly bool _isInteger;
        private double _original;
        private double _lastWritten;

        public ScaledValue(Func<double?> get, Action<double> set, bool isInteger)
        {
            _get = get;
            _set = set;
            _isInteger = isInteger;
            _original = get() ?? 0;
            _lastWritten = _original;
        }

        public bool Apply(double multiplier)
        {
            var current = _get();
            if (current is null)
            {
                return false;
            }

            if (Math.Abs(current.Value - _lastWritten) > 1e-9)
            {
                _original = current.Value;
            }

            var target = _original * multiplier;
            if (_isInteger)
            {
                target = Math.Round(target, MidpointRounding.AwayFromZero);
                target = Math.Clamp(target, int.MinValue, int.MaxValue);
            }

            _set(target);
            _lastWritten = _get() ?? target;
            return true;
        }
    }
}
