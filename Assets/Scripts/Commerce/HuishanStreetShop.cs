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
    [SerializeField] private Transform salesFocus;
    [SerializeField] private Transform warehouseFocus;
    [SerializeField] private HuishanInteractionHints interactionHints;
    [SerializeField] private HuishanFigurineMenu figurineMenu;
    [SerializeField] private HuishanStreetCrowd crowd;
    [SerializeField] private HuishanGameConfig businessConfig;
    [SerializeField] private HuishanShopShelf[] shelves;
    [SerializeField] private TMP_Text cashText;

    [SerializeField, Min(0.1f)] private float moveSpeed = 4.6f;
    [SerializeField, Min(0.1f)] private float workRadius = 0.92f;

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
    private readonly int[,] displayStock = new int[HuishanWarehouse.KindCount, HuishanWarehouse.QualityCount];
    private bool isTrading;
    private bool transitionPaused;

    // 判定、交互读刚体位置。相机和画面遮挡读插值后的显示位置，避免两者错开一个物理帧。
    internal Vector3 PickupPoint => crowd.PickupPoint;
    internal Transform StoryPlayer => player.transform;
    internal Vector2 Position => player.position;
    internal Vector2 VisualPosition => player.transform.position;
    internal bool InWorkshop => workshopRoom != null;
    internal bool OpenForSales => isTrading;
    internal bool IsOuting => outingRoute != null;
    internal bool CanCrossOutingBoundary => IsOuting && !figurineMenu.IsOpen;
    // 滚动窗口内容、阅读对话或黑屏转场时，镜头不接收滚轮输入。
    internal bool CanZoomOuting => IsOuting && !transitionPaused && !StoryPaused && !figurineMenu.IsOpen;
    internal HuishanOutingArea OutingArea => outingRoute?.Area;
    public int Stock => warehouse.Total;
    public int SpecialProgress { get; private set; }
    public int Cash => cash;
    public int SoldToday { get; private set; }
    public int RevenueToday { get; private set; }
    internal HuishanGameConfig BusinessConfig => businessConfig;
    internal HuishanBusiness Business { get; private set; }
    internal event Action BusinessChanged;
    internal HuishanSupplies Supplies { get; } = new();
    internal System.Collections.Generic.List<HuishanWorkRecord> SnapshotWork() => production.Snapshot();
    internal bool StoryPaused => story.PausesWorld || figurineMenu.IsTownMapOpen || figurineMenu.Listening;
    internal bool MenuBusy => figurineMenu.IsOpen;
    internal bool Performing => story.Performing;
    internal bool Commission => story.IsCommission;
    internal bool WaitsForStoryCustomer => story.WantsCustomer;
    internal bool HasCashier => isTrading && !transitionPaused && !StoryPaused && (PlayerAtRegister || crew.Cashier != null);
    internal float CheckoutRate => 1f / (1f - Mathf.Clamp(crew.Cashier?.Profile.checkoutSpeed ?? 0f, 0f, .8f));

    internal string WorkshopGoal => production.FirstLesson(out _) ?? "等这一步做完，按 E 拿起工件，送到下一张台面。";
    internal string Lesson(string step,out Vector2 point)
    {
        point=default;
        if (transitionPaused || StoryPaused || MenuBusy) return null;
        if (workshopRoom && step=="make-a-sample")
        {
            var lesson=production.FirstLesson(out point);
            // 在工位旁由原本的 E / R 交互提示接手，避免两张卡片挡住工件。
            if ((Position-point).sqrMagnitude<=workRadius*workRadius) return null;
            return lesson;
        }
        if (!isTrading) return null;
        if (step=="first-customer" && crowd.WaitingGuest is Transform actor)
        {
            point=(Vector2)actor.position+Vector2.up*.52f;
            return Vector2.Distance(actor.position,player.position)>talkRadius ? "陆遥 · 走近交谈" : null;
        }
        if (step=="first-sale" && !PlayerAtRegister && Stock>0)
        {
            point=salesSpot.position;
            return "站到这里 · 自动收银";
        }
        return null;
    }
    internal bool AtCounter => PlayerAtRegister;
    private bool PlayerAtRegister =>
        (player.position - (Vector2)salesSpot.position).sqrMagnitude <= cashierRadius * cashierRadius;

    internal HuishanApprenticeActor GuideFor(Transform customer) => crew.GuideFor(customer);

    internal void RestoreWork(System.Collections.Generic.List<HuishanWorkRecord> work) => production.Restore(work);

    private void Awake()
    {
        streetSpawn = player.position;
        HuishanWalker.Dress(player.transform,0);
        var marker=player.transform.Find("玩家头顶标识");
        if(marker) marker.gameObject.SetActive(false);
        gameObject.AddComponent<HuishanSummerView>();
        gameObject.AddComponent<HuishanSound>();
        gameObject.AddComponent<HuishanSummerUI>();
        Business = new HuishanBusiness(businessConfig);
        Business.SkillSystem.Changed += NotifyStaffChanged;
        Supplies.Load();
        production = new HuishanWorkshopProduction(Business, Supplies, playerHands, notices.LevelUp, StoreFinishedFigurine);
    }

    internal void RestoreBusiness(HuishanCharacterSkills playerSkills, HuishanStaffState staff)
    {
        Business.Restore(playerSkills, staff);
        BusinessChanged?.Invoke();
    }

    internal void SpendCash(int cost)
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

    internal void SetTransitionPaused(bool paused)
    {
        transitionPaused = paused;
        crowd.enabled = isTrading && !paused;
        if (paused)
        {
            // 黑幕拉下时即停止一楼和作坊操作，避免在两个场景之间结账或扣时长。
            interactionHints.Clear();
            movement = Vector2.zero;
            player.linearVelocity = Vector2.zero;
            walkPending = false;
        }
    }

    private void ActivateSupplies(bool workshop)
    {
        Supplies.Begin(workshop);
        foreach (var item in Supplies.Products)
            if (!item.permanent && Supplies.Active(item)) notices.SupplyUsed(item);
    }

    public void SetTrading(bool allowed)
    {
        interactionHints.Clear();
        production.Leave();
        workshopRoom = null;
        outingRoute = null;
        crew.Clear();
        if (allowed && !isTrading) ActivateSupplies(false);
        else if (!allowed) Supplies.End();
        isTrading = allowed;
        crowd.SetShopOpen(allowed);
        crowd.enabled = allowed && !transitionPaused;
        if (allowed)
        {
            story.DisplayPortrait(salesFocus);
            MovePlayerTo(streetSpawn);
            crew.Begin(Business, ApprenticeRole.Sales);
        }
        else
        {
            movement = Vector2.zero;
            // 拿在顾客手上而尚未付款的货仍在账上。闭店释放对应的预留。
            System.Array.Clear(reserved, 0, reserved.Length);
            figurineMenu.CloseImmediately();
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
        ActivateSupplies(true);
        production.Enter(room, crew.Actors);
        RefreshTotals();
    }

    internal void EnterOuting(HuishanOutingRoute route, Vector2 arrival)
    {
        SetTrading(false);
        outingRoute = route;
        MoveOnOuting(arrival);
        RefreshTotals();
    }

    internal void MoveOnOuting(Vector2 point)
    {
        MovePlayerTo(point);
    }

    internal void ReportOuting(string text) => notices.Outing(text);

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
            interactionHints.Clear();
            movement = Vector2.zero;
            player.linearVelocity = Vector2.zero;
            return;
        }

        if (workshopRoom != null)
        {
            production.Tick(Time.deltaTime);
        }
        else if (isTrading)
        {
            crew.TickSales(crowd, PlayerAtRegister, Time.deltaTime);
            crew.ShowStaffed(HasCashier);
        }

        Keyboard keyboard = Keyboard.current;
        if (figurineMenu.IsOpen || production.PlayerBusy)
        {
            interactionHints.Clear();
            movement = Vector2.zero;
            return;
        }

        movement = keyboard == null ? Vector2.zero : ReadMovement(keyboard);
        bool interact = keyboard != null && keyboard.eKey.wasPressedThisFrame;
        if (outingRoute != null)
        {
            story.Explore(outingRoute.Area, player.position, interact, interactionHints);
            if (StoryPaused) SuspendPlayer();
            return;
        }
        float workDistance = workRadius * workRadius;

        Transform workTarget = null;
        string workKey = null;
        string action = null;
        if (workshopRoom != null)
        {
            // 备泥与取件共用泥料架，额外保留一个独立开工入口。
            if (keyboard?.rKey.wasPressedThisFrame == true && production.CanPrepare(player.position, workDistance))
            {
                figurineMenu.OpenRecipes();
                SuspendPlayer();
                return;
            }
            action = production.InteractionHint(player.position, workDistance, out workTarget);
            if (workTarget != null)
            {
                workKey = "E";
                if (story.TeachingCraft && action=="选择泥人") action="选大阿福";
            }
        }
        else if (!PlayerAtRegister && (player.position - (Vector2)warehouseSpot.position).sqrMagnitude <= workDistance)
        {
            workTarget = warehouseFocus;
            workKey = "E";
            action = "查看仓库";
        }
        else if ((player.position - (Vector2)salesSpot.position).sqrMagnitude <= workDistance)
        {
            workTarget = salesFocus;
            action = HasCashier ? "自动结账" : "靠近收银位";
        }

        // 只有 E 真正有工作可做时才占用它。工位和角色同时在范围内时分别显示 E 与 F。
        Transform talkTarget = NearbySpeaker(out HuishanDialogueRole role, out string speaker);
        bool workUsesE = workKey != null;
        bool talkKey = keyboard?.fKey.wasPressedThisFrame == true || (interact && !workUsesE);
        if (talkTarget != null && talkKey && story.Converse(role, speaker, talkTarget))
        {
            SuspendPlayer();
            return;
        }

        if (interact && workUsesE)
        {
            if (workshopRoom == null)
                figurineMenu.OpenWarehouse();
            else if (production.Use(player.position, workDistance))
                figurineMenu.OpenRecipes();

            // 取件、放件和加工会改变可用工位，下一帧重新寻找目标。
            if (figurineMenu.IsOpen || production.PlayerBusy)
                SuspendPlayer();
            else
                interactionHints.Clear();
            return;
        }

        interactionHints.ShowWork(workTarget, workKey, action);
        interactionHints.ShowTalk(talkTarget, workUsesE ? "F" : "E", speaker);
    }

    private void SuspendPlayer()
    {
        interactionHints.Clear();
        movement = Vector2.zero;
        player.linearVelocity = Vector2.zero;
    }

    private Transform NearbySpeaker(out HuishanDialogueRole role, out string speaker)
    {
        Vector2 point = player.position;
        float radiusSquared = talkRadius * talkRadius;
        Transform nearest = isTrading ? crowd.NearbyCustomer(point, radiusSquared) : null;
        float bestDistance = nearest == null ? radiusSquared : ((Vector2)nearest.position - point).sqrMagnitude;
        speaker = nearest == null ? null : crowd.IsStoryGuest(nearest) && story.WantsCustomer ? "陆遥" : "顾客";
        role = HuishanDialogueRole.Customer;
        foreach (var actor in crew.Actors)
        {
            float distance = ((Vector2)actor.transform.position - point).sqrMagnitude;
            if (distance >= bestDistance)
                continue;

            bestDistance = distance;
            nearest = actor.transform;
            speaker = actor.Profile.displayName;
            role = HuishanDialogueRole.Apprentice;
        }
        return nearest;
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
        {
            float distance = Vector2.Distance(walkOrigin, player.position);
            Business.SkillSystem.RecordWalk(Business.PlayerSkills, distance);
            if (IsOuting) HuishanSound.Walk(distance);
        }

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

    internal void BeginCraft(FigurineKind kind)
    {
        if (transitionPaused || workshopRoom == null)
            return;

        production.SelectRecipe(kind, player.position, workRadius * workRadius);
        if (production.PlayerBusy)
            figurineMenu.Close();
    }

    private void StoreFinishedFigurine(FigurineKind kind, FigurineQuality quality, string helper)
    {
        // 入库只记库存和成品奖励。具体工序的技艺经验已发给实际加工的人。
        bool commission = story.Crafted(kind, helper);
        if (!commission) warehouse.Add(kind, quality);

        SpecialProgress++;
        notices.FinishedFigurine(commission ? "双人小像 · 已封盒" : $"{HuishanWarehouse.QualityName(quality)}{HuishanWarehouse.NameOf(kind)}");
        if (SpecialProgress == HuishanWarehouse.CraftsPerSpecial)
        {
            warehouse.Add(FigurineKind.GoldenAfu, FigurineQuality.Treasured);
            SpecialProgress = 0;
            notices.FinishedFigurine("珍品金彩阿福", true);
        }

        RefreshTotals();
        RefreshShelves();
        figurineMenu.RefreshWarehouse();
        BusinessChanged?.Invoke();
    }


    internal HuishanShopShelf PickShelf(Predicate<HuishanShopShelf> isFree, HuishanShopShelf previous = null)
    {
        HuishanShopShelf stocked = null;
        HuishanShopShelf empty = null;
        int stockedCount = 0;
        int emptyCount = 0;
        foreach (HuishanShopShelf shelf in shelves)
        {
            if (shelf == previous || !isFree(shelf))
                continue;

            // 分别在有货与空置货架中随机抽取，有现货时优先去看现货。
            if (shelf.Displayed > 0)
            {
                if (UnityEngine.Random.Range(0, ++stockedCount) == 0)
                    stocked = shelf;
            }
            else if (UnityEngine.Random.Range(0, ++emptyCount) == 0)
            {
                empty = shelf;
            }
        }

        return stocked != null ? stocked : empty;
    }

    internal bool TryReserve(HuishanShopShelf shelf, out FigurineQuality quality)
    {
        quality = FigurineQuality.Common;
        if (!isTrading || !shelf.TryPickDisplayed(out quality))
            return false;

        // 拿走陈列品时先预留，仓库后备库存可自动补位。付款后才真正扣除仓库中的这一件。
        reserved[(int)shelf.Kind, (int)quality]++;
        RefreshShelves();
        return true;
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
        int price = skills.SalePrice(kind, quality, cashierSkills, guideSkills) + Supplies.PriceBonus;
        bool cashierGrew = skills.RecordCashier(cashierSkills);
        bool guideGrew = guideSkills != null && skills.RecordGuide(guideSkills);
        cash += price;
        RevenueToday += price;
        SoldToday++;
        story.Sold(kind, cashier?.Profile.displayName ?? guide?.Profile.displayName);
        RefreshTotals();
        RefreshShelves();
        figurineMenu.RefreshWarehouse();
        HuishanSound.Cue("收款", .43f);
        notices.Income($"{HuishanWarehouse.QualityName(quality)}{HuishanWarehouse.NameOf(kind)}", price);
        if (cashierGrew)
            notices.LevelUp($"{(cashier == null ? "你的" : cashier.Profile.displayName + "的")}口才升到 {skills.Level(cashierSkills, HuishanSkill.Speech)} 级");
        if (guideGrew)
            notices.LevelUp($"{guide.Profile.displayName}的口才升到 {skills.Level(guideSkills, HuishanSkill.Speech)} 级");
        BusinessChanged?.Invoke();
        return true;
    }

    private void RefreshShelves()
    {
        int largestRack = 0;
        foreach (HuishanShopShelf shelf in shelves)
        {
            shelf.ClearDisplay();
            largestRack = Mathf.Max(largestRack, shelf.Capacity);
        }

        if (isTrading)
        {
            for (int kind = 0; kind < HuishanWarehouse.KindCount; kind++)
            {
                for (int quality = 0; quality < HuishanWarehouse.QualityCount; quality++)
                    displayStock[kind, quality] = warehouse.Count((FigurineKind)kind, (FigurineQuality)quality)
                        - reserved[kind, quality];
            }

            // 委托库存优先从普通品质留起，与交付时的扣减顺序一致。
            for (int k = 0; k < HuishanWarehouse.KindCount; k++)
            {
                int hold = story.Held((FigurineKind)k);
                for (int q = 0; q < HuishanWarehouse.QualityCount && hold > 0; q++)
                {
                    int take = Mathf.Min(hold, displayStock[k,q]);
                    displayStock[k,q] -= take;
                    hold -= take;
                }
            }

            // 逐层轮流补各货架，同一品类少量库存也能分散陈列。超出格位的存货留在仓库。
            for (int slot = 0; slot < largestRack; slot++)
            {
                for (int rack = 0; rack < shelves.Length; rack++)
                {
                    var shelf = shelves[rack];
                    if (slot >= shelf.Capacity)
                        continue;

                    int kind = (int)shelf.Kind;
                    for (int offset = 0; offset < HuishanWarehouse.QualityCount; offset++)
                    {
                        int quality = (slot + rack + offset) % HuishanWarehouse.QualityCount;
                        if (displayStock[kind, quality] <= 0)
                            continue;

                        shelf.AddDisplay((FigurineQuality)quality);
                        displayStock[kind, quality]--;
                        break;
                    }
                }
            }
        }

        foreach (HuishanShopShelf shelf in shelves)
            shelf.RefreshDisplay();
    }

    internal int StoryStock(FigurineKind kind)
    {
        int total = 0;
        for (int q=0;q<HuishanWarehouse.QualityCount;q++)
            total += warehouse.Count(kind,(FigurineQuality)q);
        return total;
    }

    internal bool Deliver(FigurineKind kind, int amount)
    {
        if (isTrading || amount <= 0 || StoryStock(kind) < amount) return false;
        for (int q=0;q<HuishanWarehouse.QualityCount && amount>0;q++)
            while (amount > 0 && warehouse.TryTake(kind,(FigurineQuality)q)) amount--;
        figurineMenu.RefreshWarehouse();
        RefreshShelves();
        BusinessChanged?.Invoke();
        return true;
    }

    internal void Credit(int amount)
    {
        cash += amount;
        RevenueToday += amount;
        HuishanSound.Cue("风铃",.46f);
        notices.Income("夏夜委托", amount);
        RefreshTotals();
        BusinessChanged?.Invoke();
    }

    private void RefreshTotals() => cashText.text = $"余额  {cash} 元";

}
