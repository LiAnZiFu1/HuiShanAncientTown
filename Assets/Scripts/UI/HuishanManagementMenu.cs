using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static HuishanShopWidgets;
using static HuishanPanelKit;

// 两个窗口依旧由全局菜单统一处理遮罩与关闭。卡片只创建一次，事件发生时刷新数据。
public sealed partial class HuishanManagementMenu : MonoBehaviour
{
    [SerializeField] private HuishanStreetDay day;
    [SerializeField] private HuishanStreetShop shop;
    [SerializeField] private HuishanFigurineMenu menu;
    [SerializeField] private Button skillsButton;
    [SerializeField] private Button staffButton;
    [SerializeField] private GameObject skillsPanel;
    [SerializeField] private GameObject staffPanel;

    private HuishanPanelKit ui;
    private Button rosterTab, hiringTab, refreshButton;
    private TMP_Text summary, notice, noCandidates;
    private StaffCard[] staff;
    private CandidateCard[] candidates;
    // 每页保留两张完整人物卡。招聘成功后自动翻到新人所在页。
    private const int PageSize = 2;
    private int page;
    private Button prev, next;
    private TMP_Text pageLabel;
    private bool recruiting;
    private string feedback;

    private void Awake()
    {
        skillsButton.onClick.AddListener(() => Toggle(skillsPanel));
        staffButton.onClick.AddListener(() => Toggle(staffPanel));
        shop.BusinessChanged += RefreshVisible;
    }

    private void OnDestroy()
    {
        shop.BusinessChanged -= RefreshVisible;
        ui?.Dispose();
    }

    private void Toggle(GameObject panel)
    {
        if (ui == null)
        {
            ui = new HuishanPanelKit(skillsButton.GetComponentInChildren<TMP_Text>(true).font);
            BuildStaff();
            BuildSkills();
        }
        if (panel == staffPanel)
        {
            recruiting = false;
            feedback = null;
        }
        menu.TogglePanel(panel);
        RefreshVisible();
    }

    private void RefreshVisible()
    {
        if (menu.IsShowing(skillsPanel)) RefreshSkills();
        if (menu.IsShowing(staffPanel)) RefreshStaff();
    }

    private void SwitchPage(bool hiring)
    {
        recruiting = hiring;
        feedback = null;
        RefreshStaff();
    }

    private void Change(StaffAction action, string id, ApprenticeRole role = ApprenticeRole.Idle)
    {
        int previous = shop.Business.Hired.Count;
        feedback = day.ChangeStaff(action,id,role);
        // 只在确实录用并成功存档时回到名册，方便给新学徒安排岗位。
        if (action == StaffAction.Hire && shop.Business.Hired.Count > previous)
        {
            page = previous / PageSize;
            recruiting = false;
        }
        RefreshStaff();
    }

    private void BuildStaff()
    {
        var root = ui.Window(staffPanel,"学徒名册","学徒",1000,550);
        rosterTab = ui.Tab(root,"已招聘",263,144,()=>SwitchPage(false));
        hiringTab = ui.Tab(root,"招聘",419,120,()=>SwitchPage(true));
        ui.Picture(root,"现钱",608,24,29,29);
        summary = ui.Label(root,"",650,16,330,46,22,Rice);
        staff = new StaffCard[shop.BusinessConfig.ApprenticeLimit];
        for (int i=0;i<staff.Length;i++)
            staff[i] = new StaffCard(this,root,staff.Length==1 ? 266 : 24+484*(i%PageSize),i%3);
        prev = ui.Button(root,"上页",729,480,82,47,Ink,()=>{ page--; RefreshStaff(); });
        next = ui.Button(root,"下页",894,480,82,47,Ink,()=>{ page++; RefreshStaff(); });
        pageLabel = ui.Label(root,"",811,480,83,47,20,Ink,true);
        candidates = new CandidateCard[shop.BusinessConfig.CandidateCount];
        for (int i=0;i<candidates.Length;i++)
            candidates[i] = new CandidateCard(this,root,i);
        noCandidates = ui.Label(root,"还没有候选人，可以刷新招聘名单。",40,200,920,104,26,Ink,true);
        notice = ui.Label(root,"",28,478,704,53,20,Ink);
        refreshButton = ui.Button(root,"刷新名单",747,480,226,47,Ink,()=>Change(StaffAction.Refresh,null));
    }

    private void RefreshStaff()
    {
        var business = shop.Business;
        var config = shop.BusinessConfig;
        int count = business.Hired.Count;
        bool canChange = day.CanManageStaff;
        bool full = count >= config.ApprenticeLimit;
        Select(rosterTab,!recruiting);
        Select(hiringTab,recruiting);
        summary.text = $"{shop.Cash} 元       学徒名额   {count} / {config.ApprenticeLimit}";
        int pages = Mathf.CeilToInt(staff.Length/(float)PageSize);
        page = Mathf.Clamp(page,0,pages-1);
        prev.gameObject.SetActive(!recruiting);
        next.gameObject.SetActive(!recruiting);
        pageLabel.gameObject.SetActive(!recruiting);
        pageLabel.text = $"{page+1}/{pages}";
        prev.interactable = page>0;
        next.interactable = page+1<pages;
        for (int i=0;i<staff.Length;i++)
        {
            var card = staff[i];
            bool visible = !recruiting && i/PageSize==page;
            card.root.gameObject.SetActive(visible);
            if (visible) card.Show(i<count ? business.Hired[i] : null,canChange);
        }

        int shown = Mathf.Min(candidates.Length,business.Candidates.Count);
        for (int i=0;i<candidates.Length;i++)
        {
            var card = candidates[i];
            bool visible = recruiting && i<shown;
            card.root.gameObject.SetActive(visible);
            if (visible)
            {
                card.root.anchoredPosition = new Vector2(500-shown*160+6+i*320,-97);
                card.Show(business.Profile(business.Candidates[i]),canChange,full);
            }
        }
        noCandidates.text = full ? "名额已满，可以回名册安排工作。" : "还没有候选人，可以刷新招聘名单。";
        noCandidates.gameObject.SetActive(recruiting && shown==0);
        refreshButton.gameObject.SetActive(recruiting);
        bool canRefresh = canChange && !full && business.CanRefresh && shop.Cash>=config.RefreshPrice;
        SetButton(refreshButton,$"刷新名单  ·  {config.RefreshPrice} 元",canRefresh);
        string tip = !canChange ? "回到二楼后，可以招聘学徒和安排岗位。" :
            !recruiting ? "销售学徒负责导购和收银，制作学徒优先接手未完成的泥人。" :
            full ? "学徒名额已满，可以查看候选人资料。" :
            !business.CanRefresh ? "目前没有其他候选人。" :
            shop.Cash < config.RefreshPrice ? "余额不足，暂时无法刷新。" : "录用后，可在已招聘页安排岗位。";
        notice.text = feedback ?? tip;
    }

    private sealed class StaffCard
    {
        internal readonly Transform root;
        private readonly GameObject content, vacancy;
        private readonly Image portrait;
        private readonly TMP_Text name, bio, job;
        private readonly Button[] roles = new Button[3];
        private readonly HuishanSkillMeter[] meters = new HuishanSkillMeter[3];
        private readonly HuishanManagementMenu owner;
        private string id;

        internal StaffCard(HuishanManagementMenu owner, Transform parent, int x, int index)
        {
            this.owner = owner;
            var ui = owner.ui;
            root = ui.Card(parent,"学徒卡 · "+(index+1),x,97,468,368);
            content = ui.Box(root,"学徒资料",2,2,464,364,Rice).gameObject;
            var page = content.transform;
            ui.Picture(page,"时景"+index,0,0,464,98);
            portrait = ui.Box(page,"学徒立绘",22,0,96,120,Color.white);
            ui.Box(page,"名牌",124,25,312,50,Ink);
            name = ui.Label(page,"",142,25,148,50,27,Rice);
            job = ui.Label(page,"",294,25,139,50,21,Amber,true);
            bio = ui.Label(page,"",24,117,418,53,20,Ink);
            ui.Box(page,"分隔线",24,176,416,2,Sand);
            for (int n=0;n<3;n++)
                meters[n] = new HuishanSkillMeter(ui,page,24,181+n*39,416,n);
            for (int n=0;n<3;n++)
            {
                var role = (ApprenticeRole)n;
                roles[n] = ui.Button(page,RoleNames[n],22+143*n,306,132,44,Ink,
                    ()=>owner.Change(StaffAction.Assign,id,role));
            }

            vacancy = ui.Box(root,"空位",2,2,464,364,Rice).gameObject;
            ui.Picture(vacancy.transform,"时景"+index,0,0,464,98);
            ui.Label(vacancy.transform,"学徒空位",0,131,464,53,28,Ink,true);
            ui.Label(vacancy.transform,"招一位帮手，分担铺里和作坊的活。",0,186,464,42,20,Quiet,true);
            ui.Button(vacancy.transform,"查看招聘",123,256,218,52,Jade,()=>owner.SwitchPage(true));
        }

        internal void Show(HuishanApprenticeRecord person,bool canChange)
        {
            content.SetActive(person!=null);
            vacancy.SetActive(person==null);
            if (person==null) return;
            id = person.id;
            var business = owner.shop.Business;
            var profile = business.Profile(id);
            portrait.sprite = owner.ui.Portrait(profile.displayName);
            name.text = profile.displayName;
            bio.text = profile.introduction;
            job.text = RoleDescriptions[(int)person.role];
            for (int n=0;n<3;n++)
            {
                meters[n].Show(business.SkillSystem,person.skills);
                bool selected = n==(int)person.role;
                SetButton(roles[n],RoleNames[n],canChange && !selected,selected);
            }
        }
    }

    private sealed class CandidateCard
    {
        internal readonly RectTransform root;
        private readonly HuishanManagementMenu owner;
        private readonly Image portrait;
        private readonly TMP_Text name, bio;
        private readonly TMP_Text[] levels = new TMP_Text[3];
        private readonly Button hire;
        private string id;

        internal CandidateCard(HuishanManagementMenu owner, Transform parent,int index)
        {
            this.owner = owner;
            var ui = owner.ui;
            root = (RectTransform)ui.Card(parent,"应聘卡 · "+(index+1),0,97,308,368);
            ui.Picture(root,"时景"+index,2,2,304,64);
            portrait = ui.Box(root,"应聘者立绘",106,6,96,120,Color.white);
            name = ui.Label(root,"",12,126,284,37,26,Ink,true);
            bio = ui.Label(root,"",19,167,270,62,18,Quiet);
            for (int i=0;i<3;i++)
            {
                ui.Label(root,SkillNames[i],13+i*94,230,94,29,18,Quiet,true);
                levels[i] = ui.Label(root,"",13+i*94,260,94,32,21,SkillColors[i],true);
            }
            hire = ui.Button(root,"录用",17,304,274,47,Ink,()=>owner.Change(StaffAction.Hire,id));
        }

        internal void Show(HuishanGameConfig.ApprenticeProfile profile, bool canChange, bool full)
        {
            id = profile.id;
            portrait.sprite = owner.ui.Portrait(profile.displayName);
            name.text = profile.displayName;
            bio.text = profile.introduction;
            var system = owner.shop.Business.SkillSystem;
            var initial = system.NewApprentice(profile);
            for (int i=0;i<3;i++) levels[i].text = system.Level(initial,(HuishanSkill)i)+" 级";
            bool enough = owner.shop.Cash>=profile.hirePrice;
            string action = full ? "名额已满" : !enough ? "余额不足" : "录用";
            SetButton(hire,$"{action}  ·  {profile.hirePrice} 元",canChange && !full && enough);
        }
    }

    private static readonly string[] RoleNames = { "休息","销售","制作" };
    private static readonly string[] RoleDescriptions = { "休息中","店铺销售","作坊制作" };
}
