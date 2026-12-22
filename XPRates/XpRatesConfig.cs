using System.Text.Json;
using System.Text.Json.Serialization;

namespace XPRates;

/// <summary>
///     Shown in the SIC config editor (http://127.0.0.1:6969 -> Configs -> Mod configs -> XP Rates).
///     The editor has no descriptions, so the JSON names are written to explain themselves.
///     Every multiplier: 1.0 = default, 2.0 = double, 0.5 = half, 0 = none.
/// </summary>
public class XpRatesConfig
{
    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; } = true;

    /// <summary>Applied on top of every character XP multiplier below (not skills)</summary>
    [JsonPropertyName("allCharacterXpMultiplier")]
    public double AllCharacterXpMultiplier { get; set; } = 1.0;

    [JsonPropertyName("quests")]
    public QuestXpSettings Quests { get; set; } = new();

    [JsonPropertyName("kills")]
    public KillXpSettings Kills { get; set; } = new();

    [JsonPropertyName("looting")]
    public LootingXpSettings Looting { get; set; } = new();

    [JsonPropertyName("healing")]
    public HealingXpSettings Healing { get; set; } = new();

    [JsonPropertyName("raidEnd")]
    public RaidEndXpSettings RaidEnd { get; set; } = new();

    [JsonPropertyName("skills")]
    public SkillXpSettings Skills { get; set; } = new();

    [JsonPropertyName("logChangesToServerConsole")]
    public bool LogChangesToServerConsole { get; set; } = true;

    /// <summary>Deep copies values into this instance, so references held by SIC stay valid</summary>
    public void CopyFrom(XpRatesConfig other)
    {
        Enabled = other.Enabled;
        AllCharacterXpMultiplier = other.AllCharacterXpMultiplier;
        Quests = DeepClone(other.Quests) ?? new QuestXpSettings();
        Kills = DeepClone(other.Kills) ?? new KillXpSettings();
        Looting = DeepClone(other.Looting) ?? new LootingXpSettings();
        Healing = DeepClone(other.Healing) ?? new HealingXpSettings();
        RaidEnd = DeepClone(other.RaidEnd) ?? new RaidEndXpSettings();
        Skills = DeepClone(other.Skills) ?? new SkillXpSettings();
        LogChangesToServerConsole = other.LogChangesToServerConsole;
    }

    public XpRatesConfig Clone()
    {
        var copy = new XpRatesConfig();
        copy.CopyFrom(this);
        return copy;
    }

    private static T? DeepClone<T>(T? value)
        where T : class
    {
        return value is null ? null : JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(value));
    }
}

public class QuestXpSettings
{
    /// <summary>XP rewards of story and trader quests</summary>
    [JsonPropertyName("traderQuestXpMultiplier")]
    public double TraderQuestXpMultiplier { get; set; } = 1.0;

    /// <summary>XP of daily and weekly quests (new ones generated after the change)</summary>
    [JsonPropertyName("dailyWeeklyQuestXpMultiplier")]
    public double DailyWeeklyQuestXpMultiplier { get; set; } = 1.0;
}

public class KillXpSettings
{
    /// <summary>XP for killing scavs, raiders, rogues, bosses and PMCs</summary>
    [JsonPropertyName("killXpMultiplier")]
    public double KillXpMultiplier { get; set; } = 1.0;

    /// <summary>XP for damage dealt to enemies</summary>
    [JsonPropertyName("damageXpMultiplier")]
    public double DamageXpMultiplier { get; set; } = 1.0;
}

public class LootingXpSettings
{
    /// <summary>XP for searching containers, bodies and stashes</summary>
    [JsonPropertyName("searchContainersXpMultiplier")]
    public double SearchContainersXpMultiplier { get; set; } = 1.0;

    /// <summary>XP for picking up items for the first time</summary>
    [JsonPropertyName("pickUpItemsXpMultiplier")]
    public double PickUpItemsXpMultiplier { get; set; } = 1.0;

    /// <summary>XP for examining unknown items</summary>
    [JsonPropertyName("examineItemsXpMultiplier")]
    public double ExamineItemsXpMultiplier { get; set; } = 1.0;

    /// <summary>XP for unlocking or breaching locked doors</summary>
    [JsonPropertyName("unlockDoorsXpMultiplier")]
    public double UnlockDoorsXpMultiplier { get; set; } = 1.0;
}

public class HealingXpSettings
{
    /// <summary>XP for healing, eating and drinking</summary>
    [JsonPropertyName("healingEatingDrinkingXpMultiplier")]
    public double HealingEatingDrinkingXpMultiplier { get; set; } = 1.0;
}

public class RaidEndXpSettings
{
    /// <summary>Flat XP bonuses at raid end: survived, run through, MIA and transit</summary>
    [JsonPropertyName("exitBonusXpMultiplier")]
    public double ExitBonusXpMultiplier { get; set; } = 1.0;
}

public class SkillXpSettings
{
    /// <summary>Progress speed of all non-weapon skills (Endurance, Strength, Vitality, ...)</summary>
    [JsonPropertyName("skillProgressMultiplier")]
    public double SkillProgressMultiplier { get; set; } = 1.0;

    /// <summary>Progress speed of weapon skills (Assault Rifles, Pistols, ...)</summary>
    [JsonPropertyName("weaponSkillProgressMultiplier")]
    public double WeaponSkillProgressMultiplier { get; set; } = 1.0;
}
