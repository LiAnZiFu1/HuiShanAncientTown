using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static HuishanShopWidgets;

// 标题页盖在经营界面上，沿用同一套遮罩和黑幕。进入游戏后释放标题页的临时精灵。
internal sealed class HuishanTitleScreen : IDisposable
{
    private readonly HuishanPanelKit ui;
    private readonly RectTransform root, cover, panel, page;
    private readonly TMP_Text notice;
    private readonly HuishanFigurineMenu menu;
    private readonly Action<bool> enter;
    private readonly HuishanStreetSaveFile file;
    private readonly CanvasGroup input;
    // 5 列 × 8 行，每格是原画尺寸 352 × 240。只在换帧时修改 UV，按钮与文字保持静止。
    private const int Columns=5, Rows=8, FramesPerSecond=8;
    private readonly RawImage coverImage;
    private readonly Texture2D coverSheet;
    private readonly float firstFrameTime;
    private int lastFrame=-1;
    private Vector2 lastSize;
    private static readonly Color Indigo = new Color32(27, 38, 54, 255);
    private static readonly Color Brass = new Color32(176, 132, 94, 255);
    private static readonly Color Parchment = new Color32(233, 199, 144, 255);

    internal HuishanTitleScreen(HuishanFigurineMenu menu, TMP_FontAsset font,
        HuishanStreetSaveFile file, Action<bool> enter)
    {
        this.menu = menu;
        this.file = file;
        this.enter = enter;
        ui = new HuishanPanelKit(font);
        var overlay = menu.Overlay;
        var backdrop = ui.Box(overlay.parent, "主菜单", 0, 0, 0, 0, Indigo);
        backdrop.raycastTarget = true;
        root = backdrop.rectTransform;
        root.SetSiblingIndex(overlay.GetSiblingIndex());
        root.anchorMin = Vector2.zero;
        root.anchorMax = Vector2.one;
        root.pivot = Vector2.one * .5f;
        root.offsetMin = root.offsetMax = Vector2.zero;
        input = root.gameObject.AddComponent<CanvasGroup>();

        // 封面按原始像素等比取景，右侧保留店招与两尊泥人，左侧水面可适度裁切。
        var art = new GameObject("掌灯 · 惠山泥人铺",typeof(RectTransform),typeof(RawImage)).GetComponent<RawImage>();
        coverImage=art;
        coverSheet=Resources.Load<Texture2D>("夏日/掌灯动画");
        art.texture = coverSheet ? coverSheet : Resources.Load<Texture2D>("夏日/惠山泥人铺");
        firstFrameTime=Time.unscaledTime;
        art.raycastTarget = false;
        cover = art.rectTransform;
        cover.SetParent(root,false);
        cover.anchorMin = cover.anchorMax = cover.pivot = new Vector2(1,.5f);

        panel = ui.Box(root, "靛青门扉", 0, 0, 480, 0, Indigo).rectTransform;
        panel.anchorMin = Vector2.zero;
        panel.anchorMax = Vector2.up;
        panel.pivot = new Vector2(0,.5f);
        var trim = ui.Box(panel, "铜边", 467, 0, 3, 0, Brass).rectTransform;
        trim.anchorMin = Vector2.right;
        trim.anchorMax = Vector2.one;
        trim.anchoredPosition = new Vector2(-13,0);
        page = ui.Box(panel, "菜单选项", 0, 0, 464, 720, Color.clear).rectTransform;
        page.anchorMin = page.anchorMax = Vector2.one*.5f;
        page.pivot = Vector2.one*.5f;
        page.anchoredPosition = new Vector2(-6,0);

        ui.Box(page,"上横线",56,89,90,2,Brass);
        ui.Box(page,"下横线",318,89,90,2,Brass);
        ui.Label(page,"无 锡   ·   惠 山",142,69,180,40,21,Parchment,true);
        ui.Label(page,"惠山泥人铺",51,118,374,104,68,new Color32(7,16,28,255),true);
        ui.Label(page,"惠山泥人铺",48,112,374,104,68,Rice,true);
        ui.Label(page,"泥 塑   ·   传 承",68,219,328,44,27,Parchment,true);

        var checkpoint = file.Load(out string message);
        string detail = checkpoint == null ? "暂无可用存档" :
            $"第{checkpoint.day}天 · {Period(checkpoint)} · {checkpoint.cash}元";
        var load = Entry("加载游戏","日志",313,detail,checkpoint != null, () => enter(false));
        load.interactable = checkpoint != null;
        Entry("开始新游戏","泥作",423,"",checkpoint == null, NewGame);
        Small("游戏设置",56,menu.OpenSettings);
        Small("退出游戏",238,Quit);
        notice = ui.Label(page,message,24,619,416,66,19,Parchment,true);
        Tick();
    }

    private static string Period(HuishanDaySaveData data) =>
        data.phase == HuishanSavePhase.Settlement ? "日结" :
        data.slot == 0 ? "上午" : data.slot == 1 ? "下午" : "夜晚";

    private Button Entry(string label, string icon, int y, string detail, bool primary, Action action)
    {
        bool twoLines = detail.Length > 0;
        var button = ui.Button(page,"",56,y,352,90,primary ? Parchment : new Color32(38,63,78,255),action);
        var t = button.transform;
        button.name = label;
        Color color = primary ? Ink : Rice;
        ui.Box(t,"下沿",0,86,352,4,primary ? Brass : new Color32(55,86,95,255));
        ui.Picture(t,icon,22,23,40,40);
        ui.Label(t,label,83,twoLines ? 8 : 19,220,46,29,color);
        if (twoLines)
        {
            var summary = ui.Label(t,detail,84,47,238,32,19,primary ? Ink : Mist);
            summary.textWrappingMode = TextWrappingModes.NoWrap;
            summary.enableAutoSizing = true;
            summary.fontSizeMin = 13;
            summary.fontSizeMax = 19;
        }
        ui.Label(t,">",306,17,32,46,32,color,true);
        return button;
    }

    private void Small(string title, int x, Action action)
    {
        var button = ui.Button(page,title,x,539,170,60,new Color32(35,56,71,255),action);
        button.GetComponentInChildren<TMP_Text>().fontSize = 23;
        ui.Box(button.transform,"底线",0,58,170,2,Brass);
    }

    private void NewGame()
    {
        if (!file.HasFiles) { enter(true); return; }
        menu.Confirm("开始新游戏", "将从第 1 天上午重新开始，并覆盖当前存档。", "确认新建", () => enter(true));
    }

    private void Quit()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        // 浏览器只能由玩家关闭标签页，保留标题页和存档。
        Report("网页版请关闭当前标签页退出游戏。");
#else
        menu.Confirm("退出游戏", "确定离开惠山古镇吗？已有存档将保留。", "确认退出", () =>
        {
            PlayerPrefs.Save();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        });
#endif
    }

    internal void Report(string text) => notice.text = text;

    internal void Tick()
    {
        input.interactable = !menu.IsOpen;
        if (coverSheet)
        {
            int frame=Mathf.FloorToInt((Time.unscaledTime-firstFrameTime)*FramesPerSecond)%(Columns*Rows);
            if(frame!=lastFrame)
            {
                // 贴图坐标从左下开始，画稿从左上向右逐格排列。
                lastFrame=frame;
                coverImage.uvRect=new Rect((frame%Columns)/(float)Columns,
                    (Rows-1-frame/Columns)/(float)Rows,1f/Columns,1f/Rows);
            }
        }
        Vector2 size = root.rect.size;
        if (size != lastSize)
        {
            lastSize = size;
            float left = Mathf.Max(480f,size.x - size.y * 1.63f);
            panel.sizeDelta = new Vector2(left,0);
            float scale = Mathf.Clamp(size.y / 240f, (size.x-left)/352f, (size.x-left)/280f);
            cover.sizeDelta = new Vector2(352,240) * scale;
        }
    }

    public void Dispose()
    {
        // 动画图集只供标题页使用。进入游戏后不让整张图集常驻显存。
        if (coverSheet && coverImage)
        {
            coverImage.texture=null;
            Resources.UnloadAsset(coverSheet);
        }
        if (root) UnityEngine.Object.Destroy(root.gameObject);
        ui.Dispose();
    }
}
