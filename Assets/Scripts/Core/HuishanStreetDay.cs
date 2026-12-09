using System;
using System.Collections;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DefaultExecutionOrder(-100)]
public sealed class HuishanStreetDay : MonoBehaviour
{
    [SerializeField] private HuishanStreetShop shop;
    [SerializeField] private HuishanUpperFloor upperFloor;
    [SerializeField] private HuishanSceneFade sceneFade;
    [SerializeField] private HuishanSalesSummaryWindow summaryWindow;
    [SerializeField] private HuishanOutingRoute outingRoute;
    [SerializeField] private HuishanStoryDirector story;
    [SerializeField] private TMP_Text clockText;
    [SerializeField] private GameObject dayPanel;
    [SerializeField] private TMP_Text panelTitle;
    [SerializeField] private TMP_Text panelDetails;
    [SerializeField] private TMP_Text saveStatus;
    [SerializeField] private Button primaryButton;
    [SerializeField] private TMP_Text primaryCaption;
    [SerializeField] private Button restButton;
    [SerializeField] private Button craftButton;
    [SerializeField] private Button outingButton;
    [SerializeField] private Button finishSlotButton;
    [SerializeField, Min(1f)] private float workDurationSeconds = 45f;

    internal const int LastSlot = 2;
    private static readonly string[] SlotNames = { "上午", "下午", "夜晚" };
    private static readonly int[] SlotBoundaries = { 8 * 60, 13 * 60, 18 * 60, 22 * 60 };

    private enum Phase
    {
        Planning,
        Sales,
        Crafting,
        Outing,
        Resting,
        Settlement
    }

    private HuishanStreetSaveFile saveFile;
    private HuishanDaySaveData settlement;
    private Phase phase;
    private int day = 1;
    private int slot;
    private int shownDay;
    private int shownSlot = -1;
    private int shownMinute = -1;
    private float elapsed;
    private bool saved;
    private bool openedToday;
    private bool switching;
    private int salesBeforeSlot;
    private int revenueBeforeSlot;
    private bool hasClosingSales;
    private int closingSold;
    private int closingRevenue;
    private TMP_Text finishSlotCaption;

    internal int AvailableCash => shop.Cash;
    internal bool CanManageStaff => !switching && !summaryWindow.IsOpen && !story.PausesWorld &&
        (phase == Phase.Planning || phase == Phase.Resting || phase == Phase.Settlement);
    private bool WorkSlotRunning => phase == Phase.Sales || phase == Phase.Crafting || phase == Phase.Outing;

    private void Awake()
    {
        saveFile = new HuishanStreetSaveFile(Path.Combine(Application.persistentDataPath, "huishan-street-day.json"));
        primaryButton.onClick.AddListener(OnPrimaryClick);
        restButton.onClick.AddListener(StartRest);
        craftButton.onClick.AddListener(StartCrafting);
        outingButton.onClick.AddListener(StartOuting);
        finishSlotCaption = finishSlotButton.GetComponentInChildren<TMP_Text>(true);
        finishSlotButton.onClick.AddListener(EndSlot);
        summaryWindow.Dismissed += OnSummaryDismissed;
        summaryWindow.RetryRequested += SaveSettlement;
        finishSlotButton.gameObject.SetActive(false);
    }

    private void Start()
    {
        BeginTransition(RestoreProgress, () => upperFloor.IsUpstairsLoaded, true);
    }

    private void BeginTransition(Action change, Func<bool> ready = null, bool initial = false, Action onFailure = null)
    {
        if (switching)
            return;

        switching = true;
        shop.SetTransitionPaused(true);
        StartCoroutine(SwitchScene(change, ready, initial, onFailure));
    }

    private IEnumerator SwitchScene(Action change, Func<bool> ready, bool initial, Action onFailure)
    {
        // 把镜头和界面切换放在全黑之后，渐亮完成前保持停表，也不响应工作输入。
        yield return sceneFade.Cover(initial);
        float deadline = Time.realtimeSinceStartup + 8f;
        while (ready != null && !ready() && Time.realtimeSinceStartup < deadline)
            yield return null;

        bool loaded = ready == null || ready();
        if (loaded || initial)
            change();
        if (!loaded)
        {
            if (onFailure == null)
                saveStatus.text = "场景仍在加载，请稍后再试。";
            else
                onFailure();
        }

        yield return new WaitForSecondsRealtime(.12f);
        yield return sceneFade.Reveal();
        shop.SetTransitionPaused(false);
        switching = false;
    }

    private void RestoreProgress()
    {
        summaryWindow.CloseImmediately();
        outingRoute.End();
        shop.SetTrading(false);
        HuishanDaySaveData checkpoint = saveFile.Load(out string message);
        if (checkpoint == null)
        {
            story.Restore(null);
            ShowPlanning(message);
            return;
        }

        // 日结恢复晚间结算，休息进货档恢复到对应时段。当天已经成交的账一起恢复。
        day = checkpoint.day;
        slot = checkpoint.slot;
        openedToday = checkpoint.opened;
        hasClosingSales = checkpoint.hasClosingSales;
        closingSold = checkpoint.closingSold;
        closingRevenue = checkpoint.closingRevenue;
        shop.RestoreLedger(checkpoint.warehouse, checkpoint.cash, checkpoint.specialProgress);
        shop.RestoreDailySales(checkpoint.sold, checkpoint.revenue);
        shop.RestoreWorkpiece(checkpoint.workshopStep, checkpoint.workshopKind, checkpoint.workshopQuality);
        shop.RestoreBusiness(checkpoint.playerSkills, checkpoint.staff);
        story.Restore(checkpoint.story);

        string restoredMessage = string.IsNullOrEmpty(message) ? "已读取本地存档。" : message;
        switch (checkpoint.phase)
        {
            case HuishanSavePhase.Resting:
                // 旧版可能在夜晚休息中存档。先展示日结，等玩家确认后写入日结档。
                if (slot == LastSlot)
                {
                    phase = Phase.Settlement;
                    settlement = CaptureCheckpoint(HuishanSavePhase.Settlement);
                    saved = false;
                    ShowDailySummary("旧存档已恢复，请保存本日结算。");
                }
                else
                {
                    CompleteSlot(restoredMessage);
                }
                break;
            case HuishanSavePhase.Planning:
                ShowPlanning(restoredMessage);
                break;
            default:
                settlement = checkpoint;
                saved = true;
                phase = Phase.Settlement;
                ShowDailySummary(restoredMessage);
                break;
        }
    }

    private void Update()
    {
        if (switching || !WorkSlotRunning || shop.StoryPaused)
            return;

        // 营业、制作和外出共用同一时段计时。跨地图的黑幕期间停表。
        elapsed += Time.deltaTime;
        if (elapsed >= workDurationSeconds)
        {
            EndSlot();
            return;
        }

        int start = SlotBoundaries[slot];
        int duration = SlotBoundaries[slot + 1] - start;
        ShowClock(start + Mathf.FloorToInt(elapsed / workDurationSeconds * duration));

        if (phase == Phase.Outing && outingRoute.EnteredGate(shop.Position))
            CrossOutingBoundary();
    }

    private void OnPrimaryClick()
    {
        if (switching || summaryWindow.IsOpen || story.PausesWorld)
            return;

        switch (phase)
        {
            case Phase.Planning:
                BeginTransition(() =>
                {
                    openedToday = true;
                    salesBeforeSlot = shop.SoldToday;
                    revenueBeforeSlot = shop.RevenueToday;
                    BeginWork(Phase.Sales);
                    upperFloor.ShowStreet();
                    shop.SetTrading(true);
                });
                break;
            case Phase.Resting:
                CompleteSlot();
                break;
            case Phase.Settlement when saved:
                BeginTransition(SleepUntilMorning);
                break;
            case Phase.Settlement:
                SaveSettlement();
                break;
        }
    }

    private void SleepUntilMorning()
    {
        // 先在黑屏中写好次日存档。写入失败时留在已经结算的夜晚，可重新尝试睡觉。
        HuishanDaySaveData morning = CaptureCheckpoint(HuishanSavePhase.Planning);
        morning.day++;
        morning.slot = 0;
        morning.morning = true;
        morning.opened = false;
        morning.hasClosingSales = false;
        morning.closingSold = morning.closingRevenue = morning.sold = morning.revenue = 0;
        if (!saveFile.TrySave(morning, out string error))
        {
            saveStatus.text = "次日存档写入失败，请再试一次。";
            Debug.LogWarning($"睡觉存档写入失败：{error}", this);
            return;
        }

        day = morning.day;
        slot = morning.slot;
        openedToday = hasClosingSales = saved = false;
        closingSold = closingRevenue = 0;
        settlement = null;
        shop.RestoreDailySales(0, 0);
        ShowPlanning("已保存次日上午的进度。");
    }

    private void StartCrafting()
    {
        if (switching || phase != Phase.Planning)
            return;

        BeginTransition(() =>
        {
            if (!upperFloor.TryGetWorkshop(out HuishanWorkshopRoom room))
                return;

            BeginWork(Phase.Crafting);
            upperFloor.ShowWorkshop();
            shop.EnterWorkshop(room);
        }, () => upperFloor.TryGetWorkshop(out _));
    }

    private void StartOuting()
    {
        if (switching || phase != Phase.Planning)
            return;

        BeginTransition(() =>
        {
            BeginWork(Phase.Outing);
            outingRoute.Begin();
            upperFloor.ShowOutingStreet();
            shop.EnterOuting(outingRoute);
        });
    }

    private void CrossOutingBoundary()
    {
        bool toTown = !outingRoute.InTown;
        if (toTown && !outingRoute.RequestTown())
        {
            shop.ReportOuting("这条路暂时无法通行。");
            return;
        }

        BeginTransition(() =>
        {
            Vector2 landing = outingRoute.SwitchMap(toTown);
            if (toTown)
                upperFloor.ShowOutingArea(outingRoute.Area);
            else
                upperFloor.ShowOutingStreet();
            shop.MoveOnOuting(landing);
            if (toTown)
                story.Observe(HuishanStorySignal.TownVisit);
        }, toTown ? outingRoute.TownReady : null, onFailure: () => shop.ReportOuting("场景仍在加载，请离开界碑后再试。"));
    }

    private void BeginWork(Phase work)
    {
        phase = work;
        elapsed = 0f;
        dayPanel.SetActive(false);
        finishSlotCaption.text = work == Phase.Outing ? "结束外出" : "结束本时段";
        finishSlotButton.gameObject.SetActive(true);
    }

    private void StartRest()
    {
        if (switching || phase != Phase.Planning)
            return;

        if (slot == 0)
            ShowMorningRest();
        else
            CompleteSlot();
    }

    private void EndSlot()
    {
        if (switching || story.PausesWorld)
            return;

        if (phase == Phase.Sales)
        {
            BeginTransition(FinishSales);
        }
        else if (phase == Phase.Crafting || phase == Phase.Outing)
        {
            BeginTransition(() =>
            {
                outingRoute.End();
                shop.SetTrading(false);
                CompleteSlot();
            });
        }
    }

    private void FinishSales()
    {
        int units = shop.SoldToday - salesBeforeSlot;
        int income = shop.RevenueToday - revenueBeforeSlot;
        shop.SetTrading(false);
        if (slot == LastSlot)
        {
            // 夜晚收店直接进入日结，保留夜晚单独的营业小计。
            hasClosingSales = true;
            closingSold = units;
            closingRevenue = income;
            CompleteSlot();
            return;
        }

        string title = $"{SlotNames[slot]}营业总结";
        // 时段先自动推进。账单盖在下一时段的活动选择上，关掉即可看到新的安排。
        CompleteSlot();
        summaryWindow.Show(title, day, units, income, shop.Stock, shop.Cash,
            "本时段", DailyTotal(shop.SoldToday, shop.RevenueToday), string.Empty, true);
    }

    internal bool FinishMorningActivity()
    {
        if (switching || phase != Phase.Resting || slot != 0)
            return false;

        CompleteSlot();
        return true;
    }

    private void CompleteSlot(string message = "")
    {
        if (slot < LastSlot)
        {
            slot++;
            ShowPlanning(message);
            return;
        }

        phase = Phase.Settlement;
        settlement = CaptureCheckpoint(HuishanSavePhase.Settlement);
        SaveSettlement();
    }

    private void OnSummaryDismissed()
    {
        if (switching || !summaryWindow.IsOpen)
            return;

        summaryWindow.Close();
        if (phase == Phase.Settlement)
            ShowBedtime();
    }

    internal string ChangeStaff(StaffAction action, string id, ApprenticeRole role)
    {
        if (!CanManageStaff)
            return "需要在二楼选择时段、休息或日结时安排学徒。";

        HuishanStaffState previous = shop.Business.CaptureStaff();
        HuishanStoryProgress previousStory = story.Capture();
        if (!shop.Business.TryChange(action, id, role, shop.Cash, out int cost, out string message))
            return message;

        shop.ChangeStaffCash(cost);
        bool taskChanged = story.ReconcileRoster();
        HuishanSavePhase current = phase == Phase.Settlement ? HuishanSavePhase.Settlement : HuishanSavePhase.Planning;
        HuishanDaySaveData checkpoint = CaptureCheckpoint(current);
        // 名单、岗位和费用写入同一存档。磁盘失败时恢复名单及现钱。
        if (!saveFile.TrySave(checkpoint, out string error))
        {
            shop.Business.RestoreStaff(previous);
            shop.ChangeStaffCash(-cost);
            story.Restore(previousStory);
            Debug.LogWarning($"学徒存档写入失败：{error}", this);
            return "存档失败，本次学徒操作已撤销。";
        }

        if (current == HuishanSavePhase.Settlement)
        {
            settlement = checkpoint;
            saved = true;
        }

        // 招募任务只在名单和费用保存成功后发布更新，回滚时不会亮起误报。
        if (taskChanged)
            story.NotifyProgressChanged();

        saveStatus.text = "学徒安排已存档。";
        shop.NotifyStaffChanged();
        return message;
    }

    internal string PurchaseStock(FigurineKind kind, int price)
    {
        if (switching || summaryWindow.IsOpen || (phase != Phase.Resting && phase != Phase.Settlement))
            return "选择休息活动后可以从二楼进货。";

        if (!shop.TryPurchaseStock(kind, price))
            return "现钱不足，进货未完成。";

        // 进货存档记录当前时段和整天的累计账。写入失败则同时退回钱和货。
        bool resting = phase == Phase.Resting;
        HuishanDaySaveData checkpoint = CaptureCheckpoint(resting ? HuishanSavePhase.Planning : HuishanSavePhase.Settlement);
        if (resting)
            checkpoint.slot = 1;
        if (!saveFile.TrySave(checkpoint, out string error))
        {
            shop.RefundStockPurchase(kind, price);
            Debug.LogWarning($"进货存档写入失败：{error}", this);
            return "保存失败，本次进货已撤销。";
        }

        if (!resting)
        {
            settlement = checkpoint;
            saved = true;
        }

        saveStatus.text = "进货已存档。";
        return $"已进货 1 件普通{HuishanWarehouse.NameOf(kind)}。";
    }

    private HuishanDaySaveData CaptureCheckpoint(HuishanSavePhase checkpoint)
    {
        return new HuishanDaySaveData
        {
            version = HuishanStreetSaveFile.CurrentVersion,
            day = day,
            slot = slot,
            phase = checkpoint,
            opened = openedToday,
            sold = shop.SoldToday,
            revenue = shop.RevenueToday,
            hasClosingSales = hasClosingSales,
            closingSold = closingSold,
            closingRevenue = closingRevenue,
            stock = shop.Stock,
            cash = shop.Cash,
            warehouse = shop.SnapshotStock(),
            specialProgress = shop.SpecialProgress,
            workshopStep = shop.WorkshopStep,
            workshopKind = shop.WorkshopKind,
            workshopQuality = shop.WorkshopQuality,
            playerSkills = shop.Business.PlayerSkills.Copy(),
            staff = shop.Business.CaptureStaff(),
            story = story.Capture()
        };
    }

    private void SaveSettlement()
    {
        saved = saveFile.TrySave(settlement, out string error);
        if (!saved)
            Debug.LogWarning($"日结存档写入失败：{error}", this);

        ShowDailySummary(saved ? "已自动存档。" : "存档失败，请重试。");
    }

    private void ShowPlanning(string message)
    {
        phase = Phase.Planning;
        elapsed = 0f;
        ShowClock(SlotBoundaries[slot]);
        ShowUpstairs(false);
        panelTitle.text = $"第 {day} 天 · {SlotNames[slot]}";
        panelDetails.text = $"时段  {FormatTime(SlotBoundaries[slot])} 至 {FormatTime(SlotBoundaries[slot + 1])}\n选一项活动开始。";
        saveStatus.text = message;
        primaryCaption.text = "开张销售";
        restButton.gameObject.SetActive(true);
        craftButton.gameObject.SetActive(true);
        outingButton.gameObject.SetActive(true);
    }

    private void ShowMorningRest()
    {
        phase = Phase.Resting;
        ShowUpstairs(true);
        panelTitle.text = "二楼休息";
        panelDetails.text = "可以购物或阅读。结束活动后进入下午。";
        saveStatus.text = string.Empty;
        primaryCaption.text = "返回选择";
        restButton.gameObject.SetActive(false);
        craftButton.gameObject.SetActive(false);
        outingButton.gameObject.SetActive(false);
    }

    private void ShowBedtime()
    {
        elapsed = 0f;
        ShowClock(SlotBoundaries[slot + 1]);
        ShowUpstairs(true);
        panelTitle.text = "二楼休息";
        panelDetails.text = $"第 {day} 天已结束。";
        saveStatus.text = saved ? "本日已存档。" : "存档失败，请重试。";
        primaryCaption.text = saved ? "睡觉" : "重试存档";
        restButton.gameObject.SetActive(false);
        craftButton.gameObject.SetActive(false);
        outingButton.gameObject.SetActive(false);
    }

    private void ShowUpstairs(bool activities)
    {
        finishSlotButton.gameObject.SetActive(false);
        dayPanel.SetActive(true);
        upperFloor.ShowUpstairs(activities);
    }

    private void ShowSummaryBackdrop()
    {
        ShowClock(SlotBoundaries[slot + 1]);
        ShowUpstairs(false);
        dayPanel.SetActive(false);
    }

    private void ShowDailySummary(string message)
    {
        ShowSummaryBackdrop();
        bool nightly = settlement.hasClosingSales;
        summaryWindow.Show(nightly ? "夜晚营业总结" : "今日结算", day,
            nightly ? settlement.closingSold : settlement.sold,
            nightly ? settlement.closingRevenue : settlement.revenue,
            settlement.stock, settlement.cash, nightly ? "夜晚" : "全天",
            nightly ? DailyTotal(settlement.sold, settlement.revenue) : string.Empty, message, saved);
    }

    private static string DailyTotal(int units, int income) => $"全天累计  {units} 件    ·    {income} 文";

    private void ShowClock(int minute)
    {
        if (day == shownDay && slot == shownSlot && minute == shownMinute)
            return;

        shownDay = day;
        shownSlot = slot;
        shownMinute = minute;
        clockText.text = $"第 {day} 天 · {SlotNames[slot]} {FormatTime(minute)}";
    }

    private static string FormatTime(int minute) => $"{minute / 60:00}:{minute % 60:00}";
}
