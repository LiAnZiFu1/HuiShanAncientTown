using System;
using UnityEngine;

[CreateAssetMenu(menuName = "惠山古镇/经营配置", fileName = "泥人铺经营配置")]
public sealed class HuishanGameConfig : ScriptableObject
{
    [Serializable]
    internal struct SkillTier
    {
        [Min(0)] public int experience;
        [Range(0, 1)] public float moveSpeed;
        [Range(0, 1)] public float salesBonus;
        [Range(0, .8f)] public float craftSpeed;
        [Range(0, 1)] public float fineBonus;
        [Range(0, 1)] public float rareBonus;
    }

    [Serializable]
    internal sealed class ApprenticeProfile
    {
        [Tooltip("读档以此编号匹配学徒。发布后保留现有编号。")]
        public string id;
        public string displayName;
        [TextArea(2, 3)] public string introduction;
        [Min(0)] public int hirePrice;
        [Min(1)] public int startingStamina = 1;
        [Min(1)] public int startingCraft = 1;
        [Min(1)] public int startingSpeech = 1;
        [Tooltip("学徒本人值守时的基础收银速度修正。")]
        [Range(0, .8f)] public float checkoutSpeed;
    }

    [Header("经验与等级 · 按经验门槛升序")]
    [SerializeField] private SkillTier[] skillTiers = new SkillTier[1];
    [SerializeField, Min(1)] private int saleExperience = 5;
    [SerializeField, Min(.1f)] private float distancePerStaminaXp = 5f;
    [SerializeField] private Vector3Int craftExperienceByStep = new Vector3Int(2, 3, 3);
    [SerializeField, Min(0)] private int guideExperience = 2;
    [SerializeField, Range(0, 1)] private float guideSpeechShare = .35f;

    [Header("定价 · 顺序与泥人种类和品质一致")]
    [SerializeField, Min(1)] private int baseSalePrice = 6;
    [SerializeField] private int[] figurinePriceBonus = new int[HuishanWarehouse.KindCount];
    [SerializeField] private int[] qualityPriceBonus = new int[HuishanWarehouse.QualityCount];

    [Header("制作 · 备泥、制坯、彩绘")]
    [SerializeField] private Vector3 craftStepSeconds = new Vector3(1.2f, 1.2f, 1.2f);
    [SerializeField, Range(0, 1)] private float fineChance = .24f;
    [SerializeField, Range(0, 1)] private float rareChance = .06f;

    [Header("招聘")]
    [SerializeField] private ApprenticeProfile[] apprenticeProfiles = Array.Empty<ApprenticeProfile>();
    [SerializeField, Min(0)] private int refreshPrice = 3;
    [SerializeField, Range(1, 3)] private int candidateCount = 3;
    [SerializeField, Range(1, 6)] private int apprenticeLimit = 6;

    internal SkillTier[] SkillTiers => skillTiers;
    internal ApprenticeProfile[] ApprenticeProfiles => apprenticeProfiles;
    internal int SaleExperience => saleExperience;
    internal float DistancePerStaminaXp => Mathf.Max(.1f, distancePerStaminaXp);
    internal int StepExperience(HuishanCraftStep step) => Mathf.Max(0, craftExperienceByStep[(int)step - 1]);
    internal int GuideExperience => guideExperience;
    internal float GuideSpeechShare => guideSpeechShare;
    internal int RefreshPrice => refreshPrice;
    internal int CandidateCount => candidateCount;
    internal int ApprenticeLimit => apprenticeLimit;

    internal int Price(FigurineKind kind, FigurineQuality quality) =>
        Mathf.Max(1, baseSalePrice + BonusAt(figurinePriceBonus, (int)kind) + BonusAt(qualityPriceBonus, (int)quality));

    private static int BonusAt(int[] values, int index) =>
        values != null && (uint)index < (uint)values.Length ? values[index] : 0;

    internal float StepSeconds(HuishanCraftStep step) => Mathf.Max(.1f, craftStepSeconds[(int)step - 1]);

    internal Vector2 QualityChances(float extraFine, float extraRare)
    {
        // 先保留珍品概率，精良只占余下部分，避免叠加后总概率超过 100%。
        float rare = Mathf.Clamp01(rareChance + extraRare);
        return new Vector2(Mathf.Clamp(fineChance + extraFine, 0f, 1f - rare), rare);
    }

    private void OnValidate()
    {
        if (skillTiers == null || skillTiers.Length == 0)
            skillTiers = new SkillTier[1];

        Array.Sort(skillTiers, (a, b) => a.experience.CompareTo(b.experience));
        skillTiers[0].experience = 0;
    }
}
