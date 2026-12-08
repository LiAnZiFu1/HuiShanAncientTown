using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class HuishanFigurineMenu : MonoBehaviour
{
    [SerializeField] private HuishanStreetShop shop;
    [SerializeField] private GameObject overlay;
    [SerializeField] private GameObject craftPanel;
    [SerializeField] private GameObject stockPanel;
    [SerializeField] private TMP_Text craftProgressText;
    [SerializeField] private TMP_Text stockTitle;
    [SerializeField] private TMP_Text stockHint;
    [SerializeField] private Button closeButton;
    [SerializeField] private Button[] recipes;
    [SerializeField] private Button[] slots;

    private TMP_Text[] slotLabels;
    private bool selling;

    public bool IsOpen => overlay.activeSelf;

    private void Awake()
    {
        // 配方在前，仓格按种类逐行排列。每行固定为普通、精良、珍品三个品质。
        closeButton.onClick.AddListener(Close);
        for (int index = 0; index < recipes.Length; index++)
        {
            var kind = (FigurineKind)index;
            recipes[index].onClick.AddListener(() => shop.BeginCraft(kind));
        }

        slotLabels = new TMP_Text[slots.Length];
        for (int index = 0; index < slots.Length; index++)
        {
            var kind = (FigurineKind)(index / HuishanWarehouse.QualityCount);
            var quality = (FigurineQuality)(index % HuishanWarehouse.QualityCount);
            slotLabels[index] = slots[index].GetComponentInChildren<TMP_Text>(true);
            slots[index].onClick.AddListener(() => Sell(kind, quality));
        }
    }

    public void OpenRecipes()
    {
        selling = false;
        craftProgressText.text =
            $"金彩阿福进度  {shop.SpecialProgress}/{HuishanWarehouse.CraftsPerSpecial}\n每做满 {HuishanWarehouse.CraftsPerSpecial} 件泥人，额外获得 1 件珍品金彩阿福。";
        overlay.SetActive(true);
        craftPanel.SetActive(true);
        stockPanel.SetActive(false);
    }

    public void OpenWarehouse(bool forSale)
    {
        selling = forSale;
        overlay.SetActive(true);
        craftPanel.SetActive(false);
        stockPanel.SetActive(true);
        RefreshWarehouse();
    }

    public void Close()
    {
        selling = false;
        overlay.SetActive(false);
    }

    internal void RefreshWarehouse()
    {
        if (!IsOpen || !stockPanel.activeSelf)
            return;

        stockTitle.text = selling ? "选择出售的泥人" : "泥人仓库";
        stockHint.text = selling
            ? "点击有库存的格子，为队首顾客结账。"
            : $"共 {shop.Stock} 件。每格显示该种类和品质的数量。";

        for (int index = 0; index < slots.Length; index++)
        {
            var kind = (FigurineKind)(index / HuishanWarehouse.QualityCount);
            var quality = (FigurineQuality)(index % HuishanWarehouse.QualityCount);
            bool available = HuishanWarehouse.IsStockKind(kind, quality);
            int count = shop.Count(kind, quality);
            slots[index].interactable = selling && available && count > 0;
            slotLabels[index].text = !available ? "—"
                : selling && count > 0 ? $"{count} 件  ·  {shop.PriceFor(kind, quality)} 文"
                : $"{count} 件";
        }
    }

    private void Sell(FigurineKind kind, FigurineQuality quality)
    {
        if (selling)
            shop.Sell(kind, quality);
    }
}
