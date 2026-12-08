using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class HuishanWarehouseSlot : MonoBehaviour
{
    [SerializeField] private Button button;
    [SerializeField] private Image icon;
    [SerializeField] private Image selectionBorder;
    [SerializeField] private TMP_Text qualityLabel;
    [SerializeField] private TMP_Text countLabel;

    internal Button Button => button;

    internal void Show(HuishanFigurineStack stack, Sprite figurine, Color qualityColor, bool selected)
    {
        // 泥人图案按种类显示，品质用文字与颜色区分，数量始终贴在槽位右下侧。
        icon.sprite = figurine;
        qualityLabel.text = HuishanWarehouse.QualityName(stack.quality);
        qualityLabel.color = qualityColor;
        countLabel.text = stack.count.ToString();
        selectionBorder.enabled = selected;
    }
}
