using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

public sealed class HuishanStreetShop : MonoBehaviour
{
    [SerializeField] private Rigidbody2D player;
    [SerializeField] private Transform playerHands;
    [SerializeField] private HuishanShopCrew crew;
    [SerializeField] private HuishanStoryDirector story;
    [SerializeField] private HuishanNoticeQueue notices;
    [SerializeField, Min(.1f)] private float talkRadius = 1.35f;
    [SerializeField, Min(.1f)] private float cashierRadius = .42f;

    [SerializeField] private Transform salesSpot;
    [SerializeField] private Transform warehouseSpot;
    [SerializeField] private HuishanFigurineMenu figurineMenu;
    [SerializeField] private HuishanStreetCrowd crowd;
    [SerializeField] private HuishanGameConfig businessConfig;
    [SerializeField] private HuishanShopShelf[] shelves;
    [SerializeField] private TMP_Text stockText;
    [SerializeField] private TMP_Text cashText;
    [SerializeField] private TMP_Text queueText;
    [SerializeField] private TMP_Text promptText;
    [SerializeField] private TMP_Text noticeText;

    [SerializeField, Min(0.1f)] private float moveSpeed = 4.6f;
    [SerializeField, Min(0.1f)] private float workRadius = 0.92f;

    private enum Station
    {
        None,
        Sales,
        Warehouse
    }

    private Vector2 movement;
    private Vector2 walkOrigin;
    private bool walkPending;
    private Vector2 streetSpawn;
    private HuishanWorkshopRoom workshopRoom;
    private HuishanOutingRoute outingRoute;
    private HuishanWorkshopProduction production;
    private readonly HuishanWarehouse warehouse = new HuishanWarehouse();
    private readonly int[,] reserved = new int[HuishanWarehouse.KindCount, HuishanWarehouse.QualityCount];
    private int cash;
    private int shownQueueCount = -1;
    private bool isTrading;
    private bool transitionPaused;

    internal Vector2 Position => player.position;
    public int Stock => warehouse.Total;
    public int SpecialProgress { get; private set; }
    public int Cash => cash;
    public int SoldToday { get; private set; }
    public int RevenueToday { get; private set; }
    internal HuishanGameConfig BusinessConfig => businessConfig;
    internal HuishanBusiness Business { get; private set; }
    internal event Action BusinessChanged;
    internal HuishanCraftStep WorkshopStep => production.Next;
    internal FigurineKind WorkshopKind => production.Kind;
    internal FigurineQuality WorkshopQuality => production.Quality;
    internal bool StoryPaused => story.PausesWorld;
    internal bool WaitsForStoryCustomer => story.WantsCustomer;
    internal bool HasCashier => isTrading && !transitionPaused && !StoryPaused && (PlayerAtRegister || crew.Cashier != null);
    internal float CheckoutRate => 1f / (1f - Mathf.Clamp(crew.Cashier?.Profile.checkoutSpeed ?? 0f, 0f, .8f));

    private bool PlayerAtRegister =>
        (player.position - (Vector2)salesSpot.position).sqrMagnitude <= cashierRadius * cashierRadius;

    internal HuishanApprenticeActor GuideAt(Transform shelf) => crew.GuideAt(shelf);

    internal void RestoreWorkpiece(HuishanCraftStep step, FigurineKind kind, FigurineQuality quality)
        => production.Restore(step, kind, quality);

    private void Awake()
    {
        streetSpawn = player.position;
        Business = new HuishanBusiness(businessConfig);
        Business.SkillSystem.Changed += NotifyStaffChanged;
        production = new HuishanWorkshopProduction(Business, playerHands, ShowNotice, StoreFinishedFigurine);
    }

    internal void RestoreBusiness(HuishanCharacterSkills playerSkills, HuishanStaffState staff)
    {
        Business.Restore(playerSkills, staff);
        BusinessChanged?.Invoke();
    }

    internal void ChangeStaffCash(int cost)
    {
        cash -= cost;
        RefreshTotals();
    }

    internal void NotifyStaffChanged() => BusinessChanged?.Invoke();

    internal void RestoreDailySales(int sold, int revenue)
    {
        SoldToday = sold;
        RevenueToday = revenue;
    }

    internal void RestoreLedger(System.Collections.Generic.IReadOnlyList<HuishanFigurineStack> stacks, int savedCash, int specialProgress)
    {
        warehouse.Restore(stacks);
        cash = savedCash;
        SpecialProgress = specialProgress;
        RefreshTotals();
        RefreshShelves();
        figurineMenu.RefreshWarehouse();
    }

    internal int Count(FigurineKind kind, FigurineQuality quality) => warehouse.Count(kind, quality);

    internal System.Collections.Generic.List<HuishanFigurineStack> SnapshotStock() => warehouse.Snapshot();

    internal bool TryPurchaseStock(FigurineKind kind, int price)
    {
        if (price <= 0 || cash < price || !HuishanWarehouse.IsStockKind(kind, FigurineQuality.Common))
            return false;

        cash -= price;
        warehouse.Add(kind, FigurineQuality.Common);
        RefreshTotals();
        figurineMenu.RefreshWarehouse();
        return true;
    }

    internal void RefundStockPurchase(FigurineKind kind, int price)
    {
        warehouse.TryTake(kind, FigurineQuality.Common);
        cash += price;
        RefreshTotals();
        figurineMenu.RefreshWarehouse();
    }

    internal void SetTransitionPaused(bool paused)
    {
        transitionPaused = paused;
        crowd.enabled = isTrading && !paused;
        if (paused)
        {
            // 黑幕拉下时即停止一楼和作坊操作，避免在两个场景之间结账或扣时长。
            movement = Vector2.zero;
            player.linearVelocity = Vector2.zero;
            walkPending = false;
        }
    }

    public void SetTrading(bool allowed)
    {
        production.Leave();
        workshopRoom = null;
        outingRoute = null;
        crew.Clear();
        isTrading = allowed;
        crowd.SetShopOpen(allowed);
        crowd.enabled = allowed && !transitionPaused;
        if (allowed)
        {
            MovePlayerTo(streetSpawn);
            crew.Begin(Business, ApprenticeRole.Sales);
            RefreshPrompt(StationInReach());
            ShowNotice("顾客会在柜台排队。站到柜台后方的收银位，或安排销售学徒值守。");
        }
        else
        {
            movement = Vector2.zero;
            // 拿在顾客手上而尚未付款的货仍在账上。闭店释放对应的预留。
            System.Array.Clear(reserved, 0, reserved.Length);
            figurineMenu.CloseImmediately();
            promptText.text = "店铺关闭";
            ShowNotice("下次开张后可以继续制作和销售。");
        }

        RefreshTotals();
        RefreshShelves();
    }

    internal void EnterWorkshop(HuishanWorkshopRoom room)
    {
        SetTrading(false);
        workshopRoom = room;
        MovePlayerTo(room.PlayerSpawn.position);
        crew.Begin(Business, ApprenticeRole.Workshop, room.PlayerSpawn);
        production.Enter(room, crew.Actors);
        RefreshTotals();
        UpdateWorkshop(false);
    }

    internal void EnterOuting(HuishanOutingRoute route)
    {
        SetTrading(false);
        outingRoute = route;
        MoveOnOuting(route.StartPoint);
        RefreshTotals();
    }

    internal void MoveOnOuting(Vector2 point)
    {
        MovePlayerTo(point);
        SetPrompt("外出探索");
        ReportOuting(outingRoute.Directions);
    }

    internal void ReportOuting(string text) => ShowNotice(text);

    private void MovePlayerTo(Vector2 point)
    {
        // 切换场景时把现有玩家移到对应入口，并清掉上一个场景的移动输入。
        movement = Vector2.zero;
        walkPending = false;
        player.position = point;
        player.transform.position = point;
        player.linearVelocity = Vector2.zero;
    }

    private void Update()
    {
        if (transitionPaused || (!isTrading && workshopRoom == null && outingRoute == null))
            return;

        if (StoryPaused)
        {
            movement = Vector2.zero;
            player.linearVelocity = Vector2.zero;
            return;
        }

        if (workshopRoom != null)
        {
            production.Tick(Time.deltaTime);
            SetPrompt(production.Hint(player.position, workRadius * workRadius));
        }
        else if (isTrading)
        {
            crew.TickSales(crowd, Time.deltaTime);
            crew.ShowStaffed(HasCashier);
        }
        if (shownQueueCount != crowd.QueueCount)
            RefreshTotals();

        Keyboard keyboard = Keyboard.current;
        if (figurineMenu.IsOpen || production.PlayerBusy)
        {
            movement = Vector2.zero;
            return;
        }

        movement = keyboard == null ? Vector2.zero : ReadMovement(keyboard);
        bool interact = keyboard != null && keyboard.eKey.wasPressedThisFrame;
        if (outingRoute != null)
        {
            bool atSign = outingRoute.TryRead(player.position, workRadius * workRadius, out string title, out string description);
            SetPrompt(atSign ? $"E  查看{title}" : "外出探索");
            if (atSign && interact)
                ShowNotice(description);
            return;
        }

        if (workshopRoom != null)
        {
            bool atWork = workshopRoom.StepInReach(player.position, workRadius * workRadius) != HuishanCraftStep.None;
            if (!TryTalk(keyboard, interact, atWork, out string workshopTalk))
                UpdateWorkshop(interact, workshopTalk);
            return;
        }

        Station station = StationInReach();
        if (TryTalk(keyboard, interact, station != Station.None, out string streetTalk))
            return;

        if (interact)
            WorkAt(station);

        RefreshPrompt(station, streetTalk);
    }

    private bool TryTalk(Keyboard keyboard, bool interact, bool atWork, out string hint)
    {
        Vector2 point = player.position;
        float maxDistance = talkRadius * talkRadius;
        Transform guest = isTrading ? crowd.NearbyCustomer(point, maxDistance) : null;
        float bestDistance = guest == null ? maxDistance : ((Vector2)guest.position - point).sqrMagnitude;
        string name = guest == null ? null : "顾客";
        HuishanDialogueRole role = HuishanDialogueRole.Customer;
        foreach (var actor in crew.Actors)
        {
            float distance = ((Vector2)actor.transform.position - point).sqrMagnitude;
            if (distance >= bestDistance)
                continue;

            bestDistance = distance;
            name = actor.Profile.displayName;
            role = HuishanDialogueRole.Apprentice;
        }

        hint = null;
        if (name == null)
            return false;

        // 工位旁保留 E 操作，F 专门交谈。空地上两种按键都能打开对话。
        hint = atWork ? "F  交谈" : $"E  与{name}交谈";
        bool talkKey = keyboard != null && keyboard.fKey.wasPressedThisFrame;
        if ((!talkKey && (!interact || atWork)) || !story.Converse(role, name))
            return false;

        movement = Vector2.zero;
        player.linearVelocity = Vector2.zero;
        return true;
    }

    private void FixedUpdate()
    {
        if (StoryPaused)
        {
            movement = Vector2.zero;
            walkPending = false;
            return;
        }

        // 上一步物理模拟之后再计距离。撞墙或切换场景不会按尝试的位移加经验。
        if (walkPending)
            Business.SkillSystem.RecordWalk(Business.PlayerSkills, Vector2.Distance(walkOrigin, player.position));

        walkPending = movement.sqrMagnitude > 0f;
        if (!walkPending)
            return;

        walkOrigin = player.position;
        float speed = moveSpeed * (1f + Business.SkillSystem.MovementBonus(Business.PlayerSkills));
        player.MovePosition(player.position + movement * (speed * Time.fixedDeltaTime));
    }

    private static Vector2 ReadMovement(Keyboard keyboard)
    {
        int right = keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed ? 1 : 0;
        int left = keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed ? 1 : 0;
        int up = keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed ? 1 : 0;
        int down = keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed ? 1 : 0;
        return Vector2.ClampMagnitude(new Vector2(right - left, up - down), 1f);
    }

    private Station StationInReach()
    {
        float radiusSquared = workRadius * workRadius;
        if (PlayerAtRegister)
            return Station.Sales;
        if ((player.position - (Vector2)warehouseSpot.position).sqrMagnitude <= radiusSquared)
            return Station.Warehouse;
        return Station.None;
    }

    private void WorkAt(Station station)
    {
        switch (station)
        {
            case Station.Sales:
                ShowNotice("你正在值守收银位。顾客到达队首后会结账。");
                break;
            case Station.Warehouse:
                movement = Vector2.zero;
                figurineMenu.OpenWarehouse();
                break;
            default:
                ShowNotice("按底栏「仓库」查看库存。");
                break;
        }
    }

    private void UpdateWorkshop(bool interact, string talkHint = null)
    {
        if (interact && production.Use(player.position, workRadius * workRadius))
        {
            movement = Vector2.zero;
            figurineMenu.OpenRecipes();
        }

        if (production.PlayerBusy)
        {
            movement = Vector2.zero;
            player.linearVelocity = Vector2.zero;
        }

        string work = production.Hint(player.position, workRadius * workRadius);
        SetPrompt(CombineHints(work, talkHint));
    }

    internal void BeginCraft(FigurineKind kind)
    {
        if (transitionPaused || workshopRoom == null)
            return;

        production.SelectRecipe(kind, player.position, workRadius * workRadius);
        if (production.PlayerBusy)
            figurineMenu.Close();
    }

    private void StoreFinishedFigurine(FigurineKind kind, FigurineQuality quality)
    {
        // 入库只记库存和成品奖励。具体工序的技艺经验已发给实际加工的人。
        warehouse.Add(kind, quality);
        story.Observe(HuishanStorySignal.FinishedFigurine);

        SpecialProgress++;
        notices.FinishedFigurine($"{HuishanWarehouse.QualityName(quality)}{HuishanWarehouse.NameOf(kind)}");
        if (SpecialProgress == HuishanWarehouse.CraftsPerSpecial)
        {
            warehouse.Add(FigurineKind.GoldenAfu, FigurineQuality.Treasured);
            SpecialProgress = 0;
            notices.FinishedFigurine("珍品金彩阿福", true);
        }

        RefreshTotals();
        RefreshShelves();
        figurineMenu.RefreshWarehouse();
        ShowNotice("回备泥台可以选择下一件泥人。");
        BusinessChanged?.Invoke();
    }

    internal Transform BrowsePoint(FigurineKind kind) => shelves[(int)kind].BrowsePoint;

    internal FigurineKind PickShelf()
    {
        // 在有货的货架之间随机挑一个。空店也可以被路人逛到，最后空手离开。
        int stockedShelves = 0;
        var choice = (FigurineKind)UnityEngine.Random.Range(0, shelves.Length);
        for (int index = 0; index < shelves.Length; index++)
        {
            var kind = (FigurineKind)index;
            if (AvailableCount(kind) > 0 && UnityEngine.Random.Range(0, ++stockedShelves) == 0)
                choice = kind;
        }
        return choice;
    }

    internal bool TryReserve(FigurineKind kind, out FigurineQuality quality)
    {
        quality = FigurineQuality.Common;
        if (!isTrading)
            return false;

        int total = AvailableCount(kind);
        if (total == 0)
            return false;

        // 以件为单位随机挑货，并先从可售数量中预留一件，避免多人同时挑中最后一件。
        int pick = UnityEngine.Random.Range(0, total);
        for (int index = 0; index < HuishanWarehouse.QualityCount; index++)
        {
            quality = (FigurineQuality)index;
            pick -= AvailableCount(kind, quality);
            if (pick >= 0)
                continue;

            reserved[(int)kind, index]++;
            RefreshShelves();
            return true;
        }
        return false;
    }

    internal bool CompletePurchase(FigurineKind kind, FigurineQuality quality, HuishanApprenticeActor guide)
    {
        if (!HasCashier || reserved[(int)kind, (int)quality] == 0)
            return false;

        reserved[(int)kind, (int)quality]--;
        if (!warehouse.TryTake(kind, quality))
            return false;

        var cashier = crew.Cashier;
        HuishanCharacterSkills cashierSkills = cashier == null ? Business.PlayerSkills : cashier.Skills;
        var guideSkills = guide == null ? null : guide.Skills;
        var skills = Business.SkillSystem;
        int price = skills.SalePrice(kind, quality, cashierSkills, guideSkills);
        bool cashierGrew = skills.RecordCashier(cashierSkills);
        bool guideGrew = guideSkills != null && skills.RecordGuide(guideSkills);
        cash += price;
        RevenueToday += price;
        SoldToday++;
        story.Observe(HuishanStorySignal.Sale);
        RefreshTotals();
        RefreshShelves();
        figurineMenu.RefreshWarehouse();
        notices.Income($"{HuishanWarehouse.QualityName(quality)}{HuishanWarehouse.NameOf(kind)}", price);
        if (cashierGrew)
            notices.LevelUp($"{(cashier == null ? "你的" : cashier.Profile.displayName + "的")}口才升到 {skills.Level(cashierSkills, HuishanSkill.Speech)} 级");
        if (guideGrew)
            notices.LevelUp($"{guide.Profile.displayName}的口才升到 {skills.Level(guideSkills, HuishanSkill.Speech)} 级");
        BusinessChanged?.Invoke();
        return true;
    }

    private int AvailableCount(FigurineKind kind, FigurineQuality quality)
    {
        return warehouse.Count(kind, quality) - reserved[(int)kind, (int)quality];
    }

    private int AvailableCount(FigurineKind kind)
    {
        return AvailableCount(kind, FigurineQuality.Common)
            + AvailableCount(kind, FigurineQuality.Fine)
            + AvailableCount(kind, FigurineQuality.Treasured);
    }

    private void RefreshShelves()
    {
        for (int index = 0; index < shelves.Length; index++)
        {
            var kind = (FigurineKind)index;
            shelves[index].RefreshDisplay(isTrading, AvailableCount(kind, FigurineQuality.Common),
                AvailableCount(kind, FigurineQuality.Fine), AvailableCount(kind, FigurineQuality.Treasured));
        }
    }

    private void RefreshPrompt(Station station, string talkHint = null)
    {
        string prompt;
        switch (station)
        {
            case Station.Sales:
                prompt = "收银位  ·  你正在值守";
                break;
            case Station.Warehouse:
                prompt = "E  查看仓库";
                break;
            default:
                prompt = HasCashier ? "柜台有人值守"
                    : crowd.QueueCount > 0 ? "顾客正在等候  ·  请到收银位" : "柜台无人  ·  到柜台后方值守";
                break;
        }

        SetPrompt(CombineHints(prompt, talkHint));
    }

    private static string CombineHints(string work, string talk)
    {
        if (talk == null)
            return work;

        return talk.StartsWith("F", StringComparison.Ordinal) ? $"{work}   ·   {talk}" : talk;
    }

    private void SetPrompt(string prompt)
    {
        if (promptText.text != prompt)
            promptText.text = prompt;
    }

    private void RefreshTotals()
    {
        shownQueueCount = crowd.QueueCount;
        stockText.text = $"库存  {Stock} 件";
        cashText.text = $"现钱  {cash} 文";
        queueText.text = isTrading ? $"排队  {shownQueueCount}/{crowd.QueueCapacity}"
            : workshopRoom != null ? "作坊制作" : outingRoute != null ? "外出探索" : "休息中";
    }

    private void ShowNotice(string text)
    {
        noticeText.text = text;
    }
}
