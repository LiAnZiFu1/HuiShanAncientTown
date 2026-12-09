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
    internal bool StoryPaused => story.PausesWorld || figurineMenu.IsReadingLandmark;
    internal bool WaitsForStoryCustomer => story.WantsCustomer;
    internal bool HasCashier => isTrading && !transitionPaused && !StoryPaused && (PlayerAtRegister || crew.Cashier != null);
    internal float CheckoutRate => 1f / (1f - Mathf.Clamp(crew.Cashier?.Profile.checkoutSpeed ?? 0f, 0f, .8f));

    private bool PlayerAtRegister =>
        (player.position - (Vector2)salesSpot.position).sqrMagnitude <= cashierRadius * cashierRadius;

    internal HuishanApprenticeActor GuideFor(Transform customer) => crew.GuideFor(customer);

    internal void RestoreWorkpiece(HuishanCraftStep step, FigurineKind kind, FigurineQuality quality)
        => production.Restore(step, kind, quality);

    private void Awake()
    {
        streetSpawn = player.position;
        Business = new HuishanBusiness(businessConfig);
        Business.SkillSystem.Changed += NotifyStaffChanged;
        production = new HuishanWorkshopProduction(Business, playerHands, notices.LevelUp, StoreFinishedFigurine);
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
            interactionHints.Clear();
            movement = Vector2.zero;
            player.linearVelocity = Vector2.zero;
            walkPending = false;
        }
    }

    public void SetTrading(bool allowed)
    {
        interactionHints.Clear();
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
        production.Enter(room, crew.Actors);
        RefreshTotals();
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
        float workDistance = workRadius * workRadius;
        if (outingRoute != null)
        {
            UpdateOuting(interact, workDistance);
            return;
        }

        Transform workTarget = null;
        string workKey = null;
        string action = null;
        if (workshopRoom != null)
        {
            action = production.InteractionHint(player.position, workDistance, out workTarget);
            if (workTarget != null)
                workKey = "E";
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
        if (talkTarget != null && talkKey && story.Converse(role, speaker))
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

    private void UpdateOuting(bool interact, float distanceSquared)
    {
        Transform sign = outingRoute.FindLandmark(player.position, distanceSquared, out string title, out string description);
        if (sign != null && interact)
        {
            figurineMenu.OpenLandmark(title, description);
            SuspendPlayer();
            return;
        }

        interactionHints.ShowWork(sign, "E", title);
        interactionHints.ShowTalk(null, null, null);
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
        speaker = nearest == null ? null : "顾客";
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

    private void RefreshTotals() => cashText.text = $"现钱  {cash} 文";

}
