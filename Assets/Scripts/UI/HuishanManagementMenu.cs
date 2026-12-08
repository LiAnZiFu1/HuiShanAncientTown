using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class HuishanManagementMenu : MonoBehaviour
{
    [Serializable]
    private sealed class SkillCard
    {
        [SerializeField] private TMP_Text level;
        [SerializeField] private TMP_Text experience;
        [SerializeField] private TMP_Text effects;
        [SerializeField] private Image fill;

        public void Show(HuishanSkillSystem progression, HuishanCharacterSkills skills, HuishanSkill skill, string details)
        {
            int rank = progression.Level(skills, skill);
            int xp = skills.Experience(skill);
            level.text = $"等级 {rank}";
            effects.text = details;
            int floor = progression.LevelFloor(rank);
            if (rank >= progression.MaxLevel)
            {
                experience.text = "已满级";
                fill.fillAmount = 1f;
                return;
            }

            int next = progression.LevelFloor(rank + 1);
            experience.text = $"经验 {xp} / {next}";
            fill.fillAmount = next == floor ? 1f : Mathf.Clamp01((xp - floor) / (float)(next - floor));
        }
    }

    [Serializable]
    private sealed class CandidateCard
    {
        public GameObject root;
        public TMP_Text title;
        public TMP_Text effects;
        public TMP_Text price;
        public Button hire;
        public string Id { get; private set; }

        public void Show(HuishanGameConfig.ApprenticeProfile profile, HuishanSkillSystem progression, bool canHire)
        {
            Id = profile.id;
            title.text = profile.displayName;
            effects.text = Levels(progression, progression.NewApprentice(profile));
            price.text = $"雇佣 · {profile.hirePrice} 文";
            hire.interactable = canHire;
            root.SetActive(true);
        }
    }

    [Serializable]
    private sealed class ApprenticeRow
    {
        public GameObject root;
        public TMP_Text title;
        public Button[] roles;
        public string Id { get; private set; }

        public void Show(HuishanGameConfig.ApprenticeProfile profile, HuishanApprenticeRecord apprentice,
            HuishanSkillSystem progression, bool canAssign)
        {
            Id = profile.id;
            title.text = $"{profile.displayName}  ·  {Levels(progression, apprentice.skills)}";
            for (int index = 0; index < roles.Length; index++)
            {
                bool selected = index == (int)apprentice.role;
                roles[index].targetGraphic.color = selected ? ActiveRole : InactiveRole;
                // 保持选中岗位有底色。相同岗位无需重复写存档。
                roles[index].interactable = canAssign && !selected;
            }

            root.SetActive(true);
        }
    }

    [SerializeField] private HuishanStreetDay day;
    [SerializeField] private HuishanStreetShop shop;
    [SerializeField] private HuishanFigurineMenu menu;
    [SerializeField] private Button skillsButton;
    [SerializeField] private Button staffButton;
    [SerializeField] private GameObject skillsPanel;
    [SerializeField] private GameObject staffPanel;
    [SerializeField] private Button closeSkills;
    [SerializeField] private Button closeStaff;
    [SerializeField] private SkillCard[] skillCards;
    [SerializeField] private Button[] skillCharacters;
    [SerializeField] private TMP_Text summary;
    [SerializeField] private TMP_Text notice;
    [SerializeField] private TMP_Text noCandidates;
    [SerializeField] private TMP_Text noStaff;
    [SerializeField] private Button refreshButton;
    [SerializeField] private TMP_Text refreshLabel;
    [SerializeField] private CandidateCard[] candidates;
    [SerializeField] private ApprenticeRow[] apprentices;

    private static readonly Color32 ActiveRole = new Color32(224, 182, 112, 255);
    private static readonly Color32 InactiveRole = new Color32(242, 222, 186, 255);
    private string selectedCharacter;

    private void Awake()
    {
        skillsButton.onClick.AddListener(() => Toggle(skillsPanel));
        staffButton.onClick.AddListener(() => Toggle(staffPanel));
        closeSkills.onClick.AddListener(menu.Close);
        closeStaff.onClick.AddListener(menu.Close);
        refreshButton.onClick.AddListener(() => Change(StaffAction.Refresh, null, ApprenticeRole.Idle));

        for (int index = 0; index < skillCharacters.Length; index++)
        {
            int character = index;
            skillCharacters[index].onClick.AddListener(() => SelectSkills(character));
        }

        foreach (CandidateCard card in candidates)
            card.hire.onClick.AddListener(() => Change(StaffAction.Hire, card.Id, ApprenticeRole.Idle));

        foreach (ApprenticeRow row in apprentices)
        {
            for (int index = 0; index < row.roles.Length; index++)
            {
                ApprenticeRole role = (ApprenticeRole)index;
                row.roles[index].onClick.AddListener(() => Change(StaffAction.Assign, row.Id, role));
            }
        }

        shop.BusinessChanged += RefreshVisible;
    }

    private void OnDestroy() => shop.BusinessChanged -= RefreshVisible;

    private void Toggle(GameObject panel)
    {
        menu.TogglePanel(panel);
        if (panel == staffPanel && menu.IsShowing(panel))
            notice.text = day.CanManageStaff ? "销售学徒到店收银，制作学徒进作坊接手工件。" : "回二楼选择时段、休息或日结时，可以安排学徒。";

        RefreshVisible();
    }

    private void Change(StaffAction action, string id, ApprenticeRole role)
    {
        notice.text = day.ChangeStaff(action, id, role);
        RefreshStaff();
    }

    private void RefreshVisible()
    {
        if (menu.IsShowing(skillsPanel))
            RefreshSkills();
        if (menu.IsShowing(staffPanel))
            RefreshStaff();
    }

    private void SelectSkills(int tab)
    {
        var roster = shop.Business.Hired;
        selectedCharacter = tab > 0 && tab <= roster.Count ? roster[tab - 1].id : null;
        RefreshSkills();
    }

    private void RefreshSkills()
    {
        var business = shop.Business;
        var progression = business.SkillSystem;
        HuishanCharacterSkills skills = business.PlayerSkills;
        int selected = 0;
        for (int index = 1; index < skillCharacters.Length; index++)
        {
            var tab = skillCharacters[index];
            bool present = index <= business.Hired.Count;
            tab.gameObject.SetActive(present);
            if (!present)
                continue;

            var person = business.Hired[index - 1];
            tab.GetComponentInChildren<TMP_Text>().text = business.Profile(person.id).displayName;
            if (person.id == selectedCharacter)
            {
                selected = index;
                skills = person.skills;
            }
        }

        if (selected == 0)
            selectedCharacter = null;
        for (int index = 0; index < skillCharacters.Length; index++)
            skillCharacters[index].targetGraphic.color = index == selected ? ActiveRole : InactiveRole;

        string stamina = $"移速 +{Percent(progression.MovementBonus(skills))}\n实际移动获得经验";
        skillCards[0].Show(progression, skills, HuishanSkill.Stamina, stamina);

        Vector2 chances = progression.QualityChances(skills);
        string craft = $"加工耗时 −{Percent(progression.CraftReduction(skills))}\n精良 {Percent(chances.x)}  ·  珍品 {Percent(chances.y)}";
        skillCards[1].Show(progression, skills, HuishanSkill.Craft, craft);

        string speech = $"本人收银 +{Percent(progression.SpeechBonus(skills))}\n收银或导购成交获得经验";
        skillCards[2].Show(progression, skills, HuishanSkill.Speech, speech);
    }

    private void RefreshStaff()
    {
        var business = shop.Business;
        var rules = shop.BusinessConfig;
        bool canChange = day.CanManageStaff;
        summary.text = $"现钱 {shop.Cash} 文    ·    名额 {business.Hired.Count}/{rules.ApprenticeLimit}";
        refreshLabel.text = $"刷新候选 · {rules.RefreshPrice} 文";
        refreshButton.interactable = canChange && business.CanRefresh && shop.Cash >= rules.RefreshPrice;

        noCandidates.gameObject.SetActive(business.Candidates.Count == 0);
        for (int index = 0; index < candidates.Length; index++)
        {
            CandidateCard card = candidates[index];
            if (index >= business.Candidates.Count)
            {
                card.root.SetActive(false);
                continue;
            }

            var profile = business.Profile(business.Candidates[index]);
            card.Show(profile, business.SkillSystem,
                canChange && business.Hired.Count < rules.ApprenticeLimit && shop.Cash >= profile.hirePrice);
        }

        noStaff.gameObject.SetActive(business.Hired.Count == 0);
        for (int index = 0; index < apprentices.Length; index++)
        {
            ApprenticeRow row = apprentices[index];
            if (index >= business.Hired.Count)
            {
                row.root.SetActive(false);
                continue;
            }

            var person = business.Hired[index];
            row.Show(business.Profile(person.id), person, business.SkillSystem, canChange);
        }
    }

    private static string Percent(float value) => $"{Mathf.RoundToInt(value * 100f)}%";
    private static string Levels(HuishanSkillSystem progression, HuishanCharacterSkills skills) =>
        $"体力 {progression.Level(skills, HuishanSkill.Stamina)}  ·  技艺 {progression.Level(skills, HuishanSkill.Craft)}  ·  口才 {progression.Level(skills, HuishanSkill.Speech)}";
}
