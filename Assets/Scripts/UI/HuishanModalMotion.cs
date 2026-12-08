using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public sealed class HuishanModalMotion : MonoBehaviour
{
    private sealed class Panel
    {
        internal RectTransform rect;
        internal CanvasGroup group;
        internal Vector2 home;
        internal float progress;
    }

    [SerializeField] private RectTransform overlay;
    [SerializeField, Min(.05f)] private float openSeconds = .29f;
    [SerializeField, Min(.05f)] private float closeSeconds = .22f;
    [SerializeField, Min(.05f)] private float backdropSeconds = .22f;
    [SerializeField, Min(0f)] private float edgePadding = 26f;

    private readonly Dictionary<GameObject, Panel> panels = new Dictionary<GameObject, Panel>();
    private Panel current;
    private Panel outgoing;
    private Image scrim;
    private Color scrimColor;
    private float darkness;
    internal bool IsVisible => current != null || outgoing != null;

    internal bool IsShowing(GameObject target) => current != null && current.rect.gameObject == target;
    internal bool IsReady(GameObject target) => IsShowing(target) && current.progress >= 1f;

    private void Awake()
    {
        scrim = overlay.GetComponent<Image>();
        scrimColor = scrim.color;
        PaintBackdrop();
        overlay.gameObject.SetActive(false);
    }

    internal void Show(GameObject target)
    {
        if (IsShowing(target))
            return;

        Panel next = Resolve(target);
        // 只保留当前和正在退场的两个窗口。重新打开退场中的窗口时从现有位置返回。
        if (outgoing != null && outgoing != next)
            Hide(outgoing);

        outgoing = current;
        if (outgoing != null)
            SetInput(outgoing, false);

        current = next;
        current.rect.SetAsLastSibling();
        overlay.gameObject.SetActive(true);
        current.rect.gameObject.SetActive(true);
        Canvas.ForceUpdateCanvases();
        PaintPanel(current, false);
    }

    internal void Close()
    {
        if (current == null)
            return;

        if (outgoing != null)
            Hide(outgoing);

        outgoing = current;
        current = null;
        SetInput(outgoing, false);
    }

    internal void CloseImmediately()
    {
        if (current != null)
            Hide(current);
        if (outgoing != null)
            Hide(outgoing);

        current = outgoing = null;
        darkness = 0f;
        PaintBackdrop();
        overlay.gameObject.SetActive(false);
    }

    private Panel Resolve(GameObject target)
    {
        if (panels.TryGetValue(target, out Panel item))
            return item;

        var r = (RectTransform)target.transform;
        var g = target.GetComponent<CanvasGroup>();
        if (g == null)
            g = target.AddComponent<CanvasGroup>();
        item = new Panel { rect = r, group = g, home = r.anchoredPosition };
        panels.Add(target, item);
        return item;
    }

    private void Update()
    {
        if (!overlay.gameObject.activeSelf)
            return;

        // UI 使用真实时间，游戏停表时也能继续播放入场与退场。
        float dt = Time.unscaledDeltaTime;
        darkness = Mathf.MoveTowards(darkness, current == null ? 0f : 1f, dt / backdropSeconds);
        PaintBackdrop();

        if (outgoing != null)
        {
            outgoing.progress = Mathf.MoveTowards(outgoing.progress, 0f, dt / closeSeconds);
            PaintPanel(outgoing, false);
            if (outgoing.progress <= 0f)
            {
                Hide(outgoing);
                outgoing = null;
            }
        }

        if (current != null)
        {
            current.progress = Mathf.MoveTowards(current.progress, 1f, dt / openSeconds);
            PaintPanel(current, current.progress >= 1f);
        }

        // 窗口退完前保留遮罩拦截，避免关闭按钮的点击穿透到场景。
        if (!IsVisible && darkness <= 0f)
            overlay.gameObject.SetActive(false);
    }

    private void PaintPanel(Panel panel, bool ready)
    {
        float topAtHome = panel.rect.localPosition.y + panel.rect.rect.yMax
            - (panel.rect.anchoredPosition.y - panel.home.y);
        float travel = Mathf.Max(edgePadding, topAtHome - overlay.rect.yMin + edgePadding);
        float eased = 1f - Mathf.Pow(1f - panel.progress, 3f);
        panel.rect.anchoredPosition = panel.home + Vector2.down * (travel * (1f - eased));
        SetInput(panel, ready);
    }

    private void PaintBackdrop()
    {
        Color tint = scrimColor;
        tint.a *= darkness;
        scrim.color = tint;
    }

    private static void SetInput(Panel panel, bool enabled)
    {
        panel.group.interactable = enabled;
        panel.group.blocksRaycasts = enabled;
    }

    private static void Hide(Panel panel)
    {
        panel.rect.gameObject.SetActive(false);
        panel.rect.anchoredPosition = panel.home;
        panel.progress = 0f;
        SetInput(panel, false);
    }
}
