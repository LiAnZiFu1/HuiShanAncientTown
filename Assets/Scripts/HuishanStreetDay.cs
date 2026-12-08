using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DefaultExecutionOrder(-100)]
public sealed class HuishanStreetDay : MonoBehaviour
{
    [SerializeField] private HuishanStreetShop shop;
    [SerializeField] private HuishanUpperFloor upperFloor;
    [SerializeField] private TMP_Text clockText;
    [SerializeField] private GameObject dayPanel;
    [SerializeField] private TMP_Text panelTitle;
    [SerializeField] private TMP_Text panelDetails;
    [SerializeField] private TMP_Text saveStatus;
    [SerializeField] private Button primaryButton;
    [SerializeField] private TMP_Text primaryCaption;
    [SerializeField] private Button restButton;
    [SerializeField, Min(1f)] private float openingDuration = 90f;

    private const int OpeningMinute = 8 * 60;
    private const int ClosingMinute = 18 * 60;

    private enum Phase
    {
        Morning,
        Trading,
        Settlement
    }

    private HuishanStreetSaveFile saveFile;
    private HuishanDaySaveData settlement;
    private Phase phase;
    private int day = 1;
    private int shownDay;
    private int shownMinute = -1;
    private float elapsed;
    private bool saved;

    internal int AvailableCash => shop.Cash;

    private void Awake()
    {
        saveFile = new HuishanStreetSaveFile(Path.Combine(Application.persistentDataPath, "huishan-street-day.json"));
        primaryButton.onClick.AddListener(OnPrimaryClick);
        restButton.onClick.AddListener(RestToday);
    }

    private void Start()
    {
        RestoreProgress();
    }

    private void RestoreProgress()
    {
        shop.SetTrading(false);
        settlement = saveFile.Load(out string message);
        if (settlement == null)
        {
            ShowMorning(message);
            return;
        }

        // 日结档回到闭店后的二楼，开张前的进货档回到当天早上。
        day = settlement.day;
        shop.RestoreLedger(settlement.warehouse, settlement.cash, settlement.specialProgress);
        saved = true;
        string restoredMessage = string.IsNullOrEmpty(message) ? "已读取本地存档。" : message;
        if (settlement.morning)
        {
            settlement = null;
            ShowMorning(restoredMessage);
            return;
        }

        phase = Phase.Settlement;
        ShowClock(ClosingMinute);
        ShowSettlement(restoredMessage);
    }

    private void Update()
    {
        if (phase != Phase.Trading)
            return;

        // 营业期间将现实秒数换算为 08:00 到 18:00 的店铺时间。
        elapsed += Time.deltaTime;
        if (elapsed >= openingDuration)
        {
            EndDay(true);
            return;
        }

        int minute = OpeningMinute + Mathf.FloorToInt(elapsed / openingDuration * (ClosingMinute - OpeningMinute));
        ShowClock(minute);
    }

    private void OnPrimaryClick()
    {
        if (phase == Phase.Morning)
        {
            phase = Phase.Trading;
            elapsed = 0f;
            dayPanel.SetActive(false);
            upperFloor.ShowStreet();
            shop.SetTrading(true);
            return;
        }

        if (phase != Phase.Settlement)
            return;

        if (!saved)
        {
            SaveSettlement();
            return;
        }

        day++;
        ShowMorning(string.Empty);
    }

    private void RestToday()
    {
        if (phase == Phase.Morning)
            EndDay(false);
    }

    private void EndDay(bool opened)
    {
        // 先关店并停止计时，再收集结算数据。歇业日直接记为零成交。
        phase = Phase.Settlement;
        shop.SetTrading(false);
        settlement = CaptureCheckpoint(false, opened, opened ? shop.SoldToday : 0, opened ? shop.RevenueToday : 0);

        ShowClock(ClosingMinute);
        SaveSettlement();
    }

    internal string PurchaseStock(FigurineKind kind, int price)
    {
        if (phase == Phase.Trading)
            return "闭店后可以到二楼进货。";

        if (!shop.TryPurchaseStock(kind, price))
            return "现钱不足，进货未完成。";

        // 进货写入当前所处的时段。保存失败时退回钱和货，方便玩家原地重试。
        bool morning = phase == Phase.Morning;
        HuishanDaySaveData checkpoint = morning
            ? CaptureCheckpoint(true, false, 0, 0)
            : CaptureCheckpoint(false, settlement.opened, settlement.sold, settlement.revenue);
        if (!saveFile.TrySave(checkpoint, out string error))
        {
            shop.RefundStockPurchase(kind, price);
            Debug.LogWarning($"进货存档写入失败：{error}", this);
            return "保存失败，本次进货已撤销。";
        }

        if (morning)
        {
            saveStatus.text = "进货已存档。";
        }
        else
        {
            settlement = checkpoint;
            saved = true;
            RefreshSettlement("进货已存档。");
        }

        return $"已进货 1 件普通{HuishanWarehouse.NameOf(kind)}。";
    }

    private HuishanDaySaveData CaptureCheckpoint(bool morning, bool opened, int sold, int revenue)
    {
        return new HuishanDaySaveData
        {
            version = HuishanStreetSaveFile.CurrentVersion,
            day = day,
            morning = morning,
            opened = opened,
            sold = sold,
            revenue = revenue,
            stock = shop.Stock,
            cash = shop.Cash,
            warehouse = shop.SnapshotStock(),
            specialProgress = shop.SpecialProgress
        };
    }

    private void SaveSettlement()
    {
        saved = saveFile.TrySave(settlement, out string error);
        if (!saved)
            Debug.LogWarning($"日结存档写入失败：{error}", this);

        ShowSettlement(saved ? "已自动存档。" : "存档失败，请重试。");
    }

    private void ShowMorning(string message)
    {
        phase = Phase.Morning;
        elapsed = 0f;
        ShowClock(OpeningMinute);
        dayPanel.SetActive(true);
        upperFloor.ShowUpstairs();
        panelTitle.text = $"第 {day} 天 · 开门前";
        panelDetails.text = "今日要开张吗？\n营业时间为 08:00 至 18:00。";
        saveStatus.text = message;
        restButton.gameObject.SetActive(true);
        primaryCaption.text = "开张营业";
    }

    private void ShowSettlement(string message)
    {
        dayPanel.SetActive(true);
        upperFloor.ShowUpstairs();
        RefreshSettlement(message);
    }

    private void RefreshSettlement(string message)
    {
        panelTitle.text = $"第 {day} 天 · {(settlement.opened ? "营业结算" : "歇业结算")}";
        panelDetails.text = $"今日售出 {settlement.sold} 件    收入 {settlement.revenue} 文\n库存 {settlement.stock} 件    现钱 {settlement.cash} 文";
        saveStatus.text = message;
        restButton.gameObject.SetActive(false);
        primaryCaption.text = saved ? "下一天" : "重试存档";
    }

    private void ShowClock(int minute)
    {
        // 日期和时刻一起比较，恢复到前一天的备份时也要刷新时钟。
        if (day == shownDay && minute == shownMinute)
            return;

        shownDay = day;
        shownMinute = minute;
        clockText.text = $"第 {day} 天  ·  {minute / 60:00}:{minute % 60:00}";
    }
}
