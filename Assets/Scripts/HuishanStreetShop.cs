using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

public sealed class HuishanStreetShop : MonoBehaviour
{
    [SerializeField] private Rigidbody2D player;
    [SerializeField] private Transform craftSpot;
    [SerializeField] private Transform salesSpot;
    [SerializeField] private Transform warehouseSpot;
    [SerializeField] private HuishanFigurineMenu figurineMenu;
    [SerializeField] private HuishanStreetCrowd crowd;
    [SerializeField] private TMP_Text stockText;
    [SerializeField] private TMP_Text cashText;
    [SerializeField] private TMP_Text queueText;
    [SerializeField] private TMP_Text promptText;
    [SerializeField] private TMP_Text noticeText;

    [SerializeField, Min(0.1f)] private float moveSpeed = 4.6f;
    [SerializeField, Min(0.1f)] private float workRadius = 0.92f;
    [SerializeField, Min(0.1f)] private float craftSeconds = 1.2f;
    [SerializeField, Min(1)] private int salePrice = 6;

    private enum Station
    {
        None,
        Craft,
        Sales,
        Warehouse
    }

    private Vector2 movement;
    private readonly HuishanWarehouse warehouse = new HuishanWarehouse();
    private float craftRemaining;
    private FigurineKind craftingKind;
    private int cash;
    private int shownQueueCount = -1;
    private bool isTrading;

    public int Stock => warehouse.Total;
    public int SpecialProgress { get; private set; }
    public int Cash => cash;
    public int SoldToday { get; private set; }
    public int RevenueToday { get; private set; }

    internal void RestoreLedger(System.Collections.Generic.IReadOnlyList<HuishanFigurineStack> stacks, int savedCash, int specialProgress)
    {
        warehouse.Restore(stacks);
        cash = savedCash;
        SpecialProgress = specialProgress;
        RefreshTotals();
    }

    internal int Count(FigurineKind kind, FigurineQuality quality) => warehouse.Count(kind, quality);
    internal int PriceFor(FigurineKind kind, FigurineQuality quality) => HuishanWarehouse.Price(kind, quality, salePrice);
    internal System.Collections.Generic.List<HuishanFigurineStack> SnapshotStock() => warehouse.Snapshot();

    internal bool TryPurchaseStock(FigurineKind kind, int price)
    {
        if (price <= 0 || cash < price || !HuishanWarehouse.IsStockKind(kind, FigurineQuality.Common))
            return false;

        cash -= price;
        warehouse.Add(kind, FigurineQuality.Common);
        RefreshTotals();
        return true;
    }

    internal void RefundStockPurchase(FigurineKind kind, int price)
    {
        warehouse.TryTake(kind, FigurineQuality.Common);
        cash += price;
        RefreshTotals();
    }

    public void SetTrading(bool allowed)
    {
        isTrading = allowed;
        crowd.SetShopOpen(allowed);
        crowd.enabled = allowed;
        if (allowed)
        {
            SoldToday = 0;
            RevenueToday = 0;
            RefreshPrompt(StationInReach());
            ShowNotice("店铺开门了。可以制作、查仓或在柜台出售泥人。");
        }
        else
        {
            // 收店时停下玩家操作和未完成的制作，已做好的泥人留在库存里。
            movement = Vector2.zero;
            craftRemaining = 0f;
            figurineMenu.Close();
            promptText.text = "店铺关闭";
            ShowNotice("下次开张后可以继续制作和销售。");
        }

        RefreshTotals();
    }

    private void Update()
    {
        if (!isTrading)
            return;

        AdvanceCraft();
        if (shownQueueCount != crowd.QueueCount)
            RefreshTotals();

        Keyboard keyboard = Keyboard.current;
        if (figurineMenu.IsOpen)
        {
            movement = Vector2.zero;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
                figurineMenu.Close();
            return;
        }

        movement = keyboard == null ? Vector2.zero : ReadMovement(keyboard);
        Station station = StationInReach();
        if (keyboard != null && keyboard.eKey.wasPressedThisFrame)
            WorkAt(station);

        RefreshPrompt(station);
    }

    private void FixedUpdate()
    {
        // 由 Rigidbody2D 移动玩家，让墙、柜台和河岸的碰撞体阻挡走路。
        if (movement.sqrMagnitude > 0f)
            player.MovePosition(player.position + movement * (moveSpeed * Time.fixedDeltaTime));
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
        if ((player.position - (Vector2)craftSpot.position).sqrMagnitude <= radiusSquared)
            return Station.Craft;
        if ((player.position - (Vector2)salesSpot.position).sqrMagnitude <= radiusSquared)
            return Station.Sales;
        if ((player.position - (Vector2)warehouseSpot.position).sqrMagnitude <= radiusSquared)
            return Station.Warehouse;
        return Station.None;
    }

    private void WorkAt(Station station)
    {
        switch (station)
        {
            case Station.Craft:
                if (craftRemaining <= 0f)
                {
                    movement = Vector2.zero;
                    figurineMenu.OpenRecipes();
                }
                break;
            case Station.Sales:
                if (Stock == 0)
                    ShowNotice("库存空了，去制作台做一件泥人。");
                else if (!crowd.CanServe)
                    ShowNotice("请等队首顾客走到柜台前。");
                else
                {
                    movement = Vector2.zero;
                    figurineMenu.OpenWarehouse(true);
                }
                break;
            case Station.Warehouse:
                movement = Vector2.zero;
                figurineMenu.OpenWarehouse(false);
                break;
            default:
                ShowNotice("走到制作台、销售柜台或仓库旁，再按 E。");
                break;
        }
    }

    internal void BeginCraft(FigurineKind kind)
    {
        if (!isTrading || craftRemaining > 0f || (uint)kind >= HuishanWarehouse.CraftKindCount)
            return;

        craftingKind = kind;
        craftRemaining = craftSeconds;
        figurineMenu.Close();
        ShowNotice($"正在制作{HuishanWarehouse.NameOf(kind)}。");
    }

    private void AdvanceCraft()
    {
        if (craftRemaining <= 0f)
            return;

        craftRemaining -= Time.deltaTime;
        if (craftRemaining > 0f)
            return;

        // 普通、精良和珍品分别占 70%、24% 和 6%，品质在制作完成时判定。
        float roll = Random.value;
        var quality = roll < .70f ? FigurineQuality.Common
            : roll < .94f ? FigurineQuality.Fine : FigurineQuality.Treasured;
        warehouse.Add(craftingKind, quality);

        SpecialProgress++;
        string message = $"已入库：{HuishanWarehouse.QualityName(quality)}{HuishanWarehouse.NameOf(craftingKind)}。";
        if (SpecialProgress == HuishanWarehouse.CraftsPerSpecial)
        {
            // 凑齐五件后发放一件特殊珍品，进度清零并随仓库存档。
            warehouse.Add(FigurineKind.GoldenAfu, FigurineQuality.Treasured);
            SpecialProgress = 0;
            message += "额外获得珍品金彩阿福。";
        }

        RefreshTotals();
        figurineMenu.RefreshWarehouse();
        ShowNotice(message);
    }

    internal void Sell(FigurineKind kind, FigurineQuality quality)
    {
        if (!isTrading || !HuishanWarehouse.IsStockKind(kind, quality) || Count(kind, quality) == 0)
            return;

        if (!crowd.TryServe())
        {
            figurineMenu.Close();
            ShowNotice("请等队首顾客走到柜台前。");
            return;
        }

        // 顾客成交后只扣所选仓格的一件货，价格由种类和品质共同决定。
        warehouse.TryTake(kind, quality);
        int price = PriceFor(kind, quality);
        cash += price;
        RevenueToday += price;
        SoldToday++;
        figurineMenu.Close();
        RefreshTotals();
        ShowNotice($"卖出{HuishanWarehouse.QualityName(quality)}{HuishanWarehouse.NameOf(kind)}，收入 {price} 文。");
    }

    private void RefreshPrompt(Station station)
    {
        string prompt;
        switch (station)
        {
            case Station.Craft:
                prompt = craftRemaining > 0f ? "制作台  ·  制作中" : "E  选择要做的泥人";
                break;
            case Station.Sales:
                prompt = Stock == 0 ? "销售柜台  ·  缺货"
                    : crowd.CanServe ? "E  选择要出售的泥人"
                    : "销售柜台  ·  等待顾客";
                break;
            case Station.Warehouse:
                prompt = "E  查看仓库";
                break;
            default:
                prompt = "走到制作台、销售柜台或仓库";
                break;
        }

        if (promptText.text != prompt)
            promptText.text = prompt;
    }

    private void RefreshTotals()
    {
        shownQueueCount = crowd.QueueCount;
        stockText.text = $"库存  {Stock} 件";
        cashText.text = $"现钱  {cash} 文";
        queueText.text = isTrading ? $"排队  {shownQueueCount}/{crowd.QueueCapacity}" : "休息中";
    }

    private void ShowNotice(string text)
    {
        noticeText.text = text;
    }
}
