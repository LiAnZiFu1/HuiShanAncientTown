using TMPro;
using UnityEngine;

public sealed class HuishanShopShelf : MonoBehaviour
{
    [SerializeField] private Transform browsePoint;
    [SerializeField] private TMP_Text quantityText;
    [SerializeField] private GameObject[] figurinesByQuality;

    public Transform BrowsePoint => browsePoint;

    public void RefreshDisplay(bool visible, int common, int fine, int treasured)
    {
        // 每个亮起的占位泥人代表一种有货的品质，数牌显示该品质的完整可售数量。
        figurinesByQuality[0].SetActive(visible && common > 0);
        figurinesByQuality[1].SetActive(visible && fine > 0);
        figurinesByQuality[2].SetActive(visible && treasured > 0);
        quantityText.text = visible ? $"普{common}  精{fine}  珍{treasured}" : "闭店";
    }

    internal static Color32 StockColor(FigurineQuality quality)
    {
        switch (quality)
        {
            case FigurineQuality.Fine:
                return new Color32(98, 123, 100, 255);
            case FigurineQuality.Treasured:
                return new Color32(224, 168, 77, 255);
            default:
                return new Color32(177, 101, 75, 255);
        }
    }
}
