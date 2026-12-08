using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class HuishanNoticeView : MonoBehaviour
{
    [SerializeField] private CanvasGroup opacity;
    [SerializeField] private Image accent;
    [SerializeField] private TMP_Text heading;
    [SerializeField] private TMP_Text detail;
    [SerializeField] private TMP_Text amount;

    private Vector2 detailWithAmount;

    internal RectTransform Rect => (RectTransform)transform;

    private void Awake()
    {
        detailWithAmount = detail.rectTransform.sizeDelta;
    }

    internal void Show(string title, string description, string value, Color color)
    {
        heading.text = title;
        detail.text = description;
        bool hasAmount = !string.IsNullOrEmpty(value);
        amount.gameObject.SetActive(hasAmount);
        detail.rectTransform.sizeDelta = hasAmount
            ? detailWithAmount : detailWithAmount + Vector2.right * amount.rectTransform.rect.width;
        amount.text = value;
        accent.color = color;
        amount.color = color;
    }

    internal void SetAlpha(float alpha) => opacity.alpha = alpha;
}
