using System;
using UnityEngine;

internal enum HuishanSkill
{
    Stamina,
    Craft,
    Speech
}

[Serializable]
internal sealed class HuishanCharacterSkills
{
    public int staminaExperience;
    public int craftExperience;
    public int speechExperience;
    public float distanceRemainder;

    internal int Experience(HuishanSkill kind) => kind switch
    {
        HuishanSkill.Stamina => staminaExperience,
        HuishanSkill.Craft => craftExperience,
        _ => speechExperience
    };

    internal void SetExperience(HuishanSkill kind, int experience)
    {
        switch (kind)
        {
            case HuishanSkill.Stamina:
                staminaExperience = experience;
                break;
            case HuishanSkill.Craft:
                craftExperience = experience;
                break;
            case HuishanSkill.Speech:
                speechExperience = experience;
                break;
        }
    }

    internal HuishanCharacterSkills Copy() => (HuishanCharacterSkills)MemberwiseClone();

    internal static bool IsValid(HuishanCharacterSkills value) => value != null
        && value.staminaExperience >= 0 && value.craftExperience >= 0 && value.speechExperience >= 0
        && value.distanceRemainder >= 0f && !float.IsInfinity(value.distanceRemainder);
}

internal sealed class HuishanSkillSystem
{
    private readonly HuishanGameConfig config;
    internal event Action Changed;

    internal HuishanSkillSystem(HuishanGameConfig config)
    {
        this.config = config;
    }

    internal int MaxLevel => config.SkillTiers.Length;
    internal int LevelFloor(int level) => config.SkillTiers[Mathf.Clamp(level, 1, MaxLevel) - 1].experience;

    internal int Level(HuishanCharacterSkills skills, HuishanSkill kind)
    {
        int xp = skills.Experience(kind);
        int index = 0;
        while (index + 1 < MaxLevel && xp >= config.SkillTiers[index + 1].experience)
            index++;

        return index + 1;
    }

    private HuishanGameConfig.SkillTier Tier(HuishanCharacterSkills skills, HuishanSkill kind) =>
        config.SkillTiers[Level(skills, kind) - 1];

    internal HuishanCharacterSkills NewApprentice(HuishanGameConfig.ApprenticeProfile profile) =>
        new HuishanCharacterSkills
        {
            staminaExperience = LevelFloor(profile.startingStamina),
            craftExperience = LevelFloor(profile.startingCraft),
            speechExperience = LevelFloor(profile.startingSpeech)
        };

    internal float MovementBonus(HuishanCharacterSkills skills) => Tier(skills, HuishanSkill.Stamina).moveSpeed;
    internal float CraftReduction(HuishanCharacterSkills skills) => Tier(skills, HuishanSkill.Craft).craftSpeed;
    internal float SpeechBonus(HuishanCharacterSkills skills) => Tier(skills, HuishanSkill.Speech).salesBonus;

    internal Vector2 QualityChances(HuishanCharacterSkills skills, Vector2 bonus = default)
    {
        var tier = Tier(skills, HuishanSkill.Craft);
        return config.QualityChances(tier.fineBonus + bonus.x, tier.rareBonus + bonus.y);
    }

    internal float StepSeconds(HuishanCraftStep step, HuishanCharacterSkills operatorSkills) =>
        Mathf.Max(.1f, config.StepSeconds(step) * (1f - CraftReduction(operatorSkills)));

    internal FigurineQuality RollQuality(float random, HuishanCharacterSkills painter, Vector2 bonus = default)
    {
        Vector2 chance = QualityChances(painter, bonus);
        if (random < chance.y)
            return FigurineQuality.Treasured;

        return random < chance.y + chance.x ? FigurineQuality.Fine : FigurineQuality.Common;
    }

    internal int SalePrice(FigurineKind kind, FigurineQuality quality, HuishanCharacterSkills cashier,
        HuishanCharacterSkills guide)
    {
        int regular = config.Price(kind, quality);
        int cashierBonus = Mathf.RoundToInt(regular * SpeechBonus(cashier));
        int guideBonus = guide == null ? 0
            : Mathf.RoundToInt(regular * config.GuideSpeechShare * SpeechBonus(guide));
        return regular + cashierBonus + guideBonus;
    }

    internal void RecordWalk(HuishanCharacterSkills skills, float meters)
    {
        if (meters <= 0f || Level(skills, HuishanSkill.Stamina) == MaxLevel)
            return;

        // 只累计已经移动的距离。跨工位或存档后继续累计未凑整的部分。
        float total = skills.distanceRemainder + meters;
        float unit = config.DistancePerStaminaXp;
        int xp = Mathf.FloorToInt(total / unit);
        skills.distanceRemainder = Mathf.Max(0f, total - xp * unit);
        if (xp > 0)
            Award(skills, HuishanSkill.Stamina, xp);
    }

    internal bool RecordStep(HuishanCharacterSkills skills, HuishanCraftStep step, int bonus = 0) =>
        Award(skills, HuishanSkill.Craft, config.StepExperience(step) + bonus);

    internal bool RecordCashier(HuishanCharacterSkills skills) =>
        Award(skills, HuishanSkill.Speech, config.SaleExperience);

    internal bool RecordGuide(HuishanCharacterSkills skills) =>
        Award(skills, HuishanSkill.Speech, config.GuideExperience);

    private bool Award(HuishanCharacterSkills skills, HuishanSkill kind, int xp)
    {
        int before = skills.Experience(kind);
        int after = (int)Math.Min(LevelFloor(MaxLevel), (long)before + xp);
        if (after <= before)
            return false;

        int oldLevel = Level(skills, kind);
        skills.SetExperience(kind, after);
        Changed?.Invoke();
        return Level(skills, kind) > oldLevel;
    }
}
