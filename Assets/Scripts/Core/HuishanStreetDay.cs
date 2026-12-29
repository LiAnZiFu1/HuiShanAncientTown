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
    [SerializeField] private HuishanDaylight daylight;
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
    [SerializeField, Min(1f)] private float outingDurationSeconds = 120f;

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
    private HuishanTitleScreen title;
    internal bool AtTitle => title != null;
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
    private Vector2 finishAnchor, finishPosition;

    internal HuishanSupplies Supplies => shop.Supplies;
    internal int AvailableCash => shop.Cash;
    internal bool CanManageStaff => CanUseUpstairs;
    internal bool CanUseUpstairs => !AtTitle && !switching && !summaryWindow.IsOpen && !story.PausesWorld &&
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
        var finishRect = (RectTransform)finishSlotButton.transform;
        finishAnchor = finishRect.anchorMin;
        finishPosition = finishRect.anchoredPosition;
        summaryWindow.Dismissed += OnSummaryDismissed;
        summaryWindow.RetryRequested += SaveSettlement;
        finishSlotButton.gameObject.SetActive(false);
    }

    private void Start()
    {
        // 启动时只读取存档摘要。等玩家做出选择才恢复经营、推进剧情或写入进度。
        shop.SetTransitionPaused(true);
        shop.SetTrading(false);
        dayPanel.SetActive(false);
        summaryWindow.CloseImmediately();
        var menu = FindAnyObjectByType<HuishanFigurineMenu>();
        title = new HuishanTitleScreen(menu, clockText.font, saveFile, EnterGame);
        StartCoroutine(sceneFade.Reveal());
    }

    private void EnterGame(bool fresh)
    {
        if (!AtTitle || switching) return;
        HuishanDaySaveData checkpoint = null;
        string message = string.Empty;
        if (!upperFloor.IsUpstairsLoaded)
        {
            title.Report("二楼正在加载，请稍后再试。");
            return;
        }
        if (fresh)
        {
            // 尚未恢复过旧账本，商店、学徒和库存均为初始值。沿用原存档的原子替换与备份。
            story.Restore(null);
            if (!saveFile.TrySave(CaptureCheckpoint(HuishanSavePhase.Planning), out string error))
            {
                Debug.LogWarning($"新游戏存档失败：{error}", this);
                title.Report("无法写入存档，请检查可用空间后重试。");
                return;
            }
        }
        else
        {
            checkpoint = saveFile.Load(out message);
            if (checkpoint == null)
            {
                title.Report("未找到可读取的存档。");
                return;
            }
        }

        BeginTransition(() =>
        {
            title.Dispose();
            title = null;
            if (fresh) ShowPlanning("新游戏已存档。");
            else RestoreProgress(checkpoint, message);
        });
    }

    private void BeginTransition(Action change, Func<bool> ready = null, Action onFailure = null)
    {
        if (switching)
            return;

        switching = true;
        shop.SetTransitionPaused(true);
        StartCoroutine(SwitchScene(change, ready, onFailure));
    }

    private IEnumerator SwitchScene(Action change, Func<bool> ready, Action onFailure)
    {
        // 把镜头和界面切换放在全黑之后，渐亮完成前保持停表，也不响应工作输入。
        yield return sceneFade.Cover(false);
        float deadline = Time.realtimeSinceStartup + 8f;
        while (ready != null && !ready() && Time.realtimeSinceStartup < deadline)
            yield return null;

        bool loaded = ready == null || ready();
        if (loaded)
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

    private void RestoreProgress(HuishanDaySaveData checkpoint, string message)
    {
        summaryWindow.CloseImmediately();
        shop.SetTrading(false);
        // 日结恢复晚间结算，休息购物档恢复到对应时段。当天已经成交的账一起恢复。
        day = checkpoint.day;
        slot = checkpoint.slot;
        openedToday = checkpoint.opened;
        hasClosingSales = checkpoint.hasClosingSales;
        closingSold = checkpoint.closingSold;
        closingRevenue = checkpoint.closingRevenue;
        shop.RestoreLedger(checkpoint.warehouse, checkpoint.cash, checkpoint.specialProgress);
        shop.RestoreDailySales(checkpoint.sold, checkpoint.revenue);
        shop.RestoreWork(checkpoint.work);
        Supplies.Restore(checkpoint.supplies);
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

    internal void FrameStory(Camera camera)
    {
        if (!AtTitle && !switching) story.Frame(camera);
    }

    private void Update()
    {
        if (AtTitle)
        {
            title.Tick();
            return;
        }
        if (switching || shop.StoryPaused || summaryWindow.IsOpen) return;
        story.SetTime(day, slot);
        if (phase == Phase.Planning)
        {
            story.Planning(day);
            return;
        }
        if (phase == Phase.Sales && slot == LastSlot && story.AtShow && shop.AtCounter)
        {
            story.TryCounter(day);
            if (story.Performing) return;
        }
        if (!WorkSlotRunning)
            return;

        // 第一次完成操作后，引导玩家自己结束时段，保留继续制作和销售的自由。
        if (phase==Phase.Crafting && story.WantsCustomer)
            finishSlotCaption.text = "已入库 · 回二楼";
        if (phase==Phase.Sales && story.WaitingForTrial)
            finishSlotCaption.text = "已收款 · 回二楼";

        // 营业、制作和外出共用同一时段计时。跨地图的黑幕期间停表。
        float length = phase == Phase.Outing ? outingDurationSeconds : workDurationSeconds;
        elapsed += Time.deltaTime;
        if (elapsed >= length)
        {
            EndSlot();
            return;
        }

        int start = SlotBoundaries[slot];
        int duration = SlotBoundaries[slot + 1] - start;
        ShowClock(start + Mathf.FloorToInt(elapsed / length * duration));

        if (phase == Phase.Outing && shop.CanCrossOutingBoundary)
        {
            var passage = outingRoute.Area.PassageAt(shop.Position);
            if (passage != null)
                CrossOutingBoundary(passage);
        }
    }

    private void OnPrimaryClick()
    {
        if (AtTitle || switching || summaryWindow.IsOpen || story.PausesWorld)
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
                    shop.SetTrading(true);
                    upperFloor.ShowStreet();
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
        if (AtTitle || switching || story.Performing || phase != Phase.Planning)
            return;

        BeginTransition(() =>
        {
            if (!upperFloor.TryGetWorkshop(out HuishanWorkshopRoom room))
                return;

            BeginWork(Phase.Crafting);
            shop.EnterWorkshop(room);
            upperFloor.ShowWorkshop();
        }, () => upperFloor.TryGetWorkshop(out _));
    }

    private void StartOuting()
    {
        if (AtTitle || switching || story.Performing || phase != Phase.Planning)
            return;

        if (!outingRoute.RequestStart())
        {
            saveStatus.text = "古镇场景暂时无法打开。";
            return;
        }

        BeginTransition(() =>
        {
            BeginWork(Phase.Outing);
            shop.EnterOuting(outingRoute, outingRoute.Arrive());
            upperFloor.ShowOutingArea(outingRoute.Area, shop);
        }, outingRoute.DestinationReady, onFailure: () =>
        {
            outingRoute.CancelPending();
            saveStatus.text = "古镇场景暂时无法打开。";
        });
    }

    private void CrossOutingBoundary(HuishanOutingArea.Passage passage)
    {
        void ReturnToStreet()
        {
            outingRoute.CancelPending();
            shop.MoveOnOuting(passage.Arrival);
            shop.ReportOuting("这条街暂时无法进入，请稍后再试。");
        }

        if (!outingRoute.RequestPassage(passage))
        {
            ReturnToStreet();
            return;
        }

        // 区域切换只移动玩家和镜头，当前外出时段和已经过的时间继续沿用。
        BeginTransition(() =>
        {
            shop.MoveOnOuting(outingRoute.Arrive());
            upperFloor.ShowOutingArea(outingRoute.Area, shop);
        }, outingRoute.DestinationReady, onFailure: ReturnToStreet);
    }

    private void BeginWork(Phase work)
    {
        phase = work;
        elapsed = 0f;
        dayPanel.SetActive(false);
        finishSlotCaption.text = work == Phase.Outing ? "结束外出" : "结束本时段";
        // 横向铺面的右下角是收银台。营业时把按钮放到余额左侧，其他时段沿用场景原位。
        var finishRect = (RectTransform)finishSlotButton.transform;
        finishRect.anchorMin = finishRect.anchorMax = work == Phase.Sales ? Vector2.one : finishAnchor;
        finishRect.anchoredPosition = work == Phase.Sales ? new Vector2(-493f, -14f) : finishPosition;
        finishSlotButton.gameObject.SetActive(true);
    }

    private void StartRest()
    {
        if (AtTitle || switching || story.Performing || phase != Phase.Planning)
            return;

        if (slot < LastSlot)
            ShowDaytimeRest();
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
                bool wasOuting = phase == Phase.Outing;
                shop.SetTrading(false);
                CompleteSlot();
                if (wasOuting)
                    outingRoute.End();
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

    internal bool FinishRestActivity()
    {
        if (switching || phase != Phase.Resting || slot >= LastSlot)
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

        shop.SpendCash(cost);
        bool taskChanged = action == StaffAction.Hire;
        HuishanSavePhase current = phase == Phase.Settlement ? HuishanSavePhase.Settlement : HuishanSavePhase.Planning;
        HuishanDaySaveData checkpoint = CaptureCheckpoint(current);
        // 名单、岗位和费用写入同一存档。磁盘失败时恢复名单及余额。
        if (!saveFile.TrySave(checkpoint, out string error))
        {
            shop.Business.RestoreStaff(previous);
            shop.SpendCash(-cost);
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
        {
            HuishanSound.Cue("答对", .48f);
            story.NotifyProgressChanged();
        }

        saveStatus.text = "学徒安排已存档。";
        shop.NotifyStaffChanged();
        return message;
    }

    // 电脑商城只在休息时下单。备好或撤下消耗品也可以在二楼选择时段时完成。
    internal string ChangeSupply(HuishanProduct item, bool buy)
    {
        if (!CanUseUpstairs || (buy && phase == Phase.Planning)) return "请在二楼休息时操作。";
        if (buy && item.permanent && Supplies.Active(item)) return "已拥有，无需重复购买。";
        if (buy && shop.Cash < item.price) return "余额不足。";
        var previous = Supplies.Snapshot();
        if (!Supplies.TryChange(item, buy)) return "商品状态已变化。";
        int cost = buy ? item.price : 0;
        shop.SpendCash(cost);

        // 购买成功后重进游戏也要进入下一时段，避免下午购物读档后又回到下午。
        var checkpoint = CaptureCheckpoint(phase == Phase.Settlement ? HuishanSavePhase.Settlement : HuishanSavePhase.Planning);
        if (phase == Phase.Resting) checkpoint.slot = slot + 1;
        if (!saveFile.TrySave(checkpoint, out string error))
        {
            Supplies.Restore(previous);
            shop.SpendCash(-cost);
            Debug.LogWarning($"道具存档写入失败：{error}", this);
            return "保存失败，操作已撤销。";
        }

        if (phase == Phase.Settlement)
        {
            settlement = checkpoint;
            saved = true;
            primaryCaption.text = "睡觉";
        }
        saveStatus.text = "道具已存档。";
        shop.NotifyStaffChanged();
        if (buy)
        {
            HuishanSound.Cue("扫码", .44f);
            return item.permanent ? item.title + "已安装，永久生效。" : item.title + "已入库，可在仓库备好。";
        }
        return Supplies.Ready(item) ? $"已备好，下次{item.Period}时使用。" : "已撤下，数量不变。";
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
            work = shop.SnapshotWork(),
            supplies = Supplies.Snapshot(),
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

    private void ShowDaytimeRest()
    {
        phase = Phase.Resting;
        ShowUpstairs(true);
        panelTitle.text = "二楼休息";
        panelDetails.text = $"逛电脑商城，或读一篇泥人小志。\n结束休息后进入{SlotNames[slot + 1]}。";
        saveStatus.text = string.Empty;
        primaryCaption.text = "结束休息";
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

    private static string DailyTotal(int units, int income) => $"全天累计  {units} 件    ·    {income} 元";

    private void ShowClock(int minute)
    {
        if (day == shownDay && slot == shownSlot && minute == shownMinute)
            return;

        shownDay = day;
        shownSlot = slot;
        shownMinute = minute;
        clockText.text = $"第 {day} 天 · {SlotNames[slot]} {FormatTime(minute)}";
        daylight?.SetMinute(minute);
    }

    private void OnDestroy() => title?.Dispose();

    private static string FormatTime(int minute) => $"{minute / 60:00}:{minute % 60:00}";
}
