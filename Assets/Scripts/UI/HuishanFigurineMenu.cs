using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class HuishanFigurineMenu : MonoBehaviour
{
    [SerializeField] private HuishanStreetShop shop;
    [SerializeField] private HuishanSceneFade sceneFade;
    [SerializeField] private HuishanModalMotion motion;
    [SerializeField] private GameObject recipeWindow;
    [SerializeField] private GameObject stockPanel;
    [SerializeField] private GameObject settingsPanel;
    [SerializeField] private TMP_Text craftProgressText;
    private HuishanRecipeCards recipeCards;

    [Header("底栏")]
    [SerializeField] private Button warehouseButton;
    [SerializeField] private Button settingsButton;

    [Header("仓库")]
    [SerializeField] private Button[] categoryButtons;
    [SerializeField] private TMP_Text stockHint;
    [SerializeField] private TMP_Text emptyHint;
    [SerializeField] private GameObject itemDetails;
    [SerializeField] private Image detailIcon;
    [SerializeField] private TMP_Text detailName;
    [SerializeField] private TMP_Text detailQuality;
    [SerializeField] private TMP_Text detailCount;
    [SerializeField] private HuishanWarehouseSlot[] slots;
    [SerializeField] private Sprite[] figurineIcons;

    [Header("设置")]
    [SerializeField] private Slider volumeSlider;
    [SerializeField] private TMP_Text volumeLabel;
    [SerializeField] private Button fadeSpeedButton;
    [SerializeField] private TMP_Text fadeSpeedLabel;

    [Header("古镇地图")]
    [SerializeField] private GameObject townMapPanel;

    private const string VolumeKey = "Huishan.Settings.Volume";
    private const string FastFadeKey = "Huishan.Settings.FastFade";
    private static readonly Color32 ActiveCategory = new Color32(227, 189, 121, 255);
    private static readonly Color32 InactiveCategory = new Color32(248, 234, 206, 255);
    private static readonly Color32[] QualityColors =
    {
        new Color32(224, 206, 173, 255),
        new Color32(167, 221, 169, 255),
        new Color32(255, 208, 116, 255)
    };

    private readonly List<HuishanFigurineStack> shown = new List<HuishanFigurineStack>();
    // 筛选按钮顺序为全部、三种普通泥人、特殊。-1 或空选中表示不限制。
    private int category = -1;
    private int selection = -1;
    private bool fastFade;


    internal Sprite FigureIcon(int index) => figurineIcons[index];
    public bool IsOpen => motion.IsVisible;
    internal bool IsTownMapOpen => townMapPanel != null && townMapPanel.activeInHierarchy;
    internal bool IsShowing(GameObject panel) => motion.IsShowing(panel);
    internal bool IsPanelReady(GameObject panel) => motion.IsReady(panel);

    private void Awake()
    {
        recipeWindow.SetActive(false);
        stockPanel.SetActive(false);
        BuildSupplyTabs();
        settingsPanel.SetActive(false);
        motion.DismissRequested += Close;
        warehouseButton.onClick.AddListener(() => TogglePanel(stockPanel));
        settingsButton.onClick.AddListener(() => TogglePanel(settingsPanel));

        for (int index = 0; index < categoryButtons.Length; index++)
        {
            int filter = index - 1;
            categoryButtons[index].onClick.AddListener(() => SelectCategory(filter));
        }

        for (int index = 0; index < slots.Length; index++)
        {
            int position = index;
            slots[index].Button.onClick.AddListener(() => SelectSlot(position));
        }

        float volume = Mathf.Clamp01(PlayerPrefs.GetFloat(VolumeKey, 1f));
        volumeSlider.SetValueWithoutNotify(volume);
        SetVolume(volume);
        fastFade = PlayerPrefs.GetInt(FastFadeKey, 0) == 1;
        ApplyFadeSpeed();
        volumeSlider.onValueChanged.AddListener(ChangeVolume);
        fadeSpeedButton.onClick.AddListener(ToggleFadeSpeed);
    }

    public void OpenRecipes()
    {
        recipeCards ??= new HuishanRecipeCards(recipeWindow,craftProgressText.font,shop,figurineIcons);
        recipeCards.Refresh();
        ShowPanel(recipeWindow);
    }

    private void OnEnable() => shop.BusinessChanged += RefreshRecipes;
    private void OnDisable() => shop.BusinessChanged -= RefreshRecipes;

    private void RefreshRecipes()
    {
        // 菜单打开时学徒仍可入库，数字和金彩阿福进度随之刷新。
        if (motion.IsShowing(recipeWindow)) recipeCards?.Refresh();
    }

    public void OpenWarehouse()
    {
        ShowPanel(stockPanel);
        RefreshWarehouse();
    }

    public void Close()
    {
        SaveSettingsIfShowing();
        motion.Close();
    }

    internal void CloseImmediately()
    {
        SaveSettingsIfShowing();
        motion.CloseImmediately();
    }

    internal void TogglePanel(GameObject panel)
    {
        if (motion.IsShowing(panel))
        {
            Close();
            return;
        }

        if (panel == stockPanel)
            OpenWarehouse();
        else
            ShowPanel(panel);
    }

    private void ShowPanel(GameObject panel)
    {
        if (panel != settingsPanel)
            SaveSettingsIfShowing();
        motion.Show(panel);
    }

    private void SaveSettingsIfShowing()
    {
        if (motion.IsShowing(settingsPanel))
            PlayerPrefs.Save();
    }

    private void SelectCategory(int filter)
    {
        category = filter;
        selection = -1;
        RefreshWarehouse();
    }

    internal void RefreshWarehouse()
    {
        if (!motion.IsShowing(stockPanel))
            return;

        RefreshTabs();
        if (section != 0)
        {
            RefreshSupplies();
            return;
        }

        // 仅读取实际库存快照。货号由种类和品质决定，货格移动后仍能保持选中。
        shown.Clear();
        int units = 0;
        foreach (HuishanFigurineStack stack in shop.SnapshotStock())
        {
            if (category >= 0 && (int)stack.kind != category)
                continue;

            shown.Add(stack);
            units += stack.count;
        }

        stockHint.text = $"泥人 {units} / {shop.Stock} 件";
        emptyHint.text = shop.Stock == 0 ? "仓库里还没有泥人。" : "这一类还没有库存。";
        emptyHint.gameObject.SetActive(shown.Count == 0);
        for (int index = 0; index < categoryButtons.Length; index++)
            categoryButtons[index].targetGraphic.color = index - 1 == category ? ActiveCategory : InactiveCategory;

        HuishanFigurineStack selected = shown.Find(stack => StackKey(stack) == selection);
        if (selected == null && shown.Count > 0)
            selected = shown[0];

        RenderItems(selected);
    }

    private static int StackKey(HuishanFigurineStack stack) => (int)stack.kind * HuishanWarehouse.QualityCount + (int)stack.quality;

    private void SelectSlot(int index)
    {
        if (section != 0)
        {
            if (index < goods.Count)
            {
                chosen = goods[index].id;
                RefreshSupplies();
            }
            return;
        }
        if (index < shown.Count)
            RenderItems(shown[index]);
    }

    private void RenderItems(HuishanFigurineStack selected)
    {
        selection = selected == null ? -1 : StackKey(selected);
        for (int index = 0; index < slots.Length; index++)
        {
            bool hasItem = index < shown.Count;
            slots[index].gameObject.SetActive(hasItem);
            if (hasItem)
            {
                HuishanFigurineStack stack = shown[index];
                slots[index].Show(stack, figurineIcons[(int)stack.kind], QualityColors[(int)stack.quality], StackKey(stack) == selection);
            }
        }

        itemDetails.SetActive(selected != null);
        if (selected == null)
            return;

        detailIcon.sprite = figurineIcons[(int)selected.kind];
        detailName.text = HuishanWarehouse.NameOf(selected.kind);
        detailQuality.text = HuishanWarehouse.QualityName(selected.quality);
        detailQuality.color = QualityColors[(int)selected.quality];
        detailCount.text = $"库存 {selected.count} 件";
    }

    private void ChangeVolume(float volume)
    {
        SetVolume(volume);
        PlayerPrefs.SetFloat(VolumeKey, volume);
    }

    private void SetVolume(float volume)
    {
        AudioListener.volume = volume;
        volumeLabel.text = $"{Mathf.RoundToInt(volume * 100f)}%";
    }

    private void ToggleFadeSpeed()
    {
        fastFade = !fastFade;
        ApplyFadeSpeed();
        PlayerPrefs.SetInt(FastFadeKey, fastFade ? 1 : 0);
    }

    private void ApplyFadeSpeed()
    {
        sceneFade.SetFastMode(fastFade);
        fadeSpeedLabel.text = fastFade ? "快速" : "标准";
    }
}
