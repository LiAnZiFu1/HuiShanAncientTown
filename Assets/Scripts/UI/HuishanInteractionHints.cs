using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class HuishanInteractionHints : MonoBehaviour
{
    private sealed class Prompt
    {
        internal RectTransform root;
        internal RectTransform frame;
        internal RectTransform badge;
        internal CanvasGroup group;
        internal TextMeshProUGUI label;
        internal Image[] corners;
        internal Transform target;
        internal SpriteRenderer[] renderers;
        internal Rect badgeRect;
        internal bool fixedReading;
    }

    [SerializeField] private Camera worldCamera;
    [SerializeField] private TMP_FontAsset font;

    private static readonly Color32 WorkColor = new Color32(255, 208, 117, 255);
    private static readonly Color32 TalkColor = new Color32(183, 225, 214, 255);
    private RectTransform canvasSpace;
    private Prompt work;
    private Prompt talk;

    private void Awake()
    {
        canvasSpace = (RectTransform)transform;
        work = MakePrompt("工位交互", WorkColor);
        talk = MakePrompt("角色交谈", TalkColor);
    }

    internal void ShowWork(Transform target, string key, string action) => Set(work, target, key, action);

    // 地标可能横跨数个画面。阅读提示只占用底栏上方的固定位置，不投影建筑边缘。
    internal void ShowReading(string title) => Set(work, null, "F", "读一读 · " + title, true);

    internal void ShowTalk(Transform target, string key, string speaker) =>
        Set(talk, target, key, target == null ? null : $"与{speaker}交谈");

    internal void Clear()
    {
        if (work == null)
            return;

        ShowWork(null, null, null);
        ShowTalk(null, null, null);
    }

    private static void Set(Prompt prompt, Transform target, string key, string action, bool reading = false)
    {
        if (prompt.fixedReading != reading)
        {
            prompt.fixedReading = reading;
            prompt.frame.gameObject.SetActive(!reading);
        }

        if (prompt.target != target || (target == null && prompt.renderers != null))
        {
            prompt.target = target;
            // 同一目标移动时复用渲染器缓存，离开范围后再换目标。
            prompt.renderers = target == null ? null : target.GetComponentsInChildren<SpriteRenderer>(true);
        }

        prompt.root.gameObject.SetActive(reading || target != null);
        if (!reading && target == null)
            return;

        string caption = string.IsNullOrEmpty(key) ? action : $"<b>{key}</b>   {action}";
        if (prompt.label.text != caption)
            prompt.label.text = caption;
    }

    private void LateUpdate()
    {
        if (work == null || talk == null)
            return;

        bool hasWork = Place(work);
        if (Place(talk) && hasWork && work.badgeRect.Overlaps(talk.badgeRect))
        {
            // 靠近画面上沿时，交谈提示改放在工位提示下方。
            var position = talk.badge.anchoredPosition;
            position.y = work.badgeRect.yMax + 22f;
            if (position.y > canvasSpace.rect.yMax-18f) position.y = work.badgeRect.yMin-22f;
            talk.badge.anchoredPosition = position;
        }
    }

    private bool Place(Prompt prompt)
    {
        if (prompt.fixedReading)
        {
            // 固定宽度，切换相邻地标时两侧边缘也不会跳动。
            PlaceBadge(prompt, 0f, canvasSpace.rect.yMin + 117f, 236f, 32f);
            prompt.group.alpha = 1f;
            return true;
        }
        if (prompt.target == null || !prompt.target.gameObject.activeInHierarchy)
        {
            prompt.root.gameObject.SetActive(false);
            return false;
        }

        Bounds bounds = TargetBounds(prompt);
        Vector2 bottomLeft = CanvasPoint(bounds.min);
        Vector2 topRight = CanvasPoint(bounds.max);
        Vector2 center = (bottomLeft + topRight) * .5f;
        Vector2 frameSize = Vector2.Max(topRight - bottomLeft + new Vector2(10f, 10f), new Vector2(31f, 25f));
        prompt.frame.anchoredPosition = center;
        prompt.frame.sizeDelta = frameSize;

        float width = Mathf.Clamp(prompt.label.preferredWidth + 28f, 104f, 320f);
        const float height = 32f;
        var viewport = canvasSpace.rect;
        bool inView = viewport.Overlaps(new Rect(center - frameSize * .5f, frameSize));
        float x = Mathf.Clamp(center.x, viewport.xMin + width * .5f + 8f, viewport.xMax - width * .5f - 8f);
        float y = Mathf.Clamp(prompt.frame.anchoredPosition.y + frameSize.y * .5f + 25f,
            viewport.yMin + height * .5f + 8f, viewport.yMax - height * .5f - 8f);

        PlaceBadge(prompt, x, y, width, height);
        prompt.group.alpha = inView ? 1f : 0f;
        float glow = .82f + .18f * Mathf.Sin(Time.unscaledTime * 5f);
        foreach (Image corner in prompt.corners)
            corner.canvasRenderer.SetAlpha(glow);

        return inView;
    }

    private static void PlaceBadge(Prompt prompt, float x, float y, float width, float height)
    {
        prompt.badge.anchoredPosition = new Vector2(x, y);
        prompt.badge.sizeDelta = new Vector2(width, height);
        prompt.badgeRect = new Rect(x - width * .5f, y - height * .5f, width, height);
    }

    private static Bounds TargetBounds(Prompt prompt)
    {
        var bounds = new Bounds(prompt.target.position, new Vector3(.56f, .48f));
        bool found = false;
        foreach (SpriteRenderer sprite in prompt.renderers)
        {
            if (sprite == null || !sprite.enabled || !sprite.gameObject.activeInHierarchy || sprite.sprite == null)
                continue;
            if (found)
                bounds.Encapsulate(sprite.bounds);
            else
                bounds = sprite.bounds;
            found = true;
        }
        return bounds;
    }

    private Vector2 CanvasPoint(Vector3 position)
    {
        // HUD 是屏幕叠加 Canvas，先投影世界坐标，再转换成随分辨率缩放的本地坐标。
        Vector2 screen = worldCamera.WorldToScreenPoint(position);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasSpace, screen, null, out Vector2 result);
        return result;
    }

    private Prompt MakePrompt(string objectName, Color accent)
    {
        RectTransform root = AddRect(canvasSpace, objectName);
        root.anchorMin = Vector2.zero;
        root.anchorMax = Vector2.one;
        root.offsetMin = root.offsetMax = Vector2.zero;
        CanvasGroup group = root.gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;

        RectTransform frame = AddRect(root, "目标高亮");
        Image[] corners = new Image[8];
        for (int i = 0; i < 4; i++)
        {
            var edge = new Vector2(i % 2, i / 2);
            corners[i * 2] = MakeCorner(frame, edge, accent, new Vector2(13f, 2f));
            corners[i * 2 + 1] = MakeCorner(frame, edge, accent, new Vector2(2f, 10f));
        }

        RectTransform badge = AddRect(root, "悬浮按键");
        Fill(badge, new Color32(41, 26, 22, 245));
        RectTransform trim = AddRect(badge, "提示上沿");
        trim.anchorMin = new Vector2(0f, 1f);
        trim.anchorMax = Vector2.one;
        trim.pivot = new Vector2(.5f, 1f);
        trim.sizeDelta = new Vector2(0f, 2f);
        Fill(trim, accent);

        RectTransform text = AddRect(badge, "交互说明");
        text.anchorMin = Vector2.zero;
        text.anchorMax = Vector2.one;
        text.offsetMin = new Vector2(9f, 0f);
        text.offsetMax = new Vector2(-9f, -2f);
        var label = text.gameObject.AddComponent<TextMeshProUGUI>();
        label.font = font;
        label.fontSize = 18f;
        label.color = accent;
        label.alignment = TextAlignmentOptions.Center;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.raycastTarget = false;
        root.gameObject.SetActive(false);
        return new Prompt { root = root, frame = frame, badge = badge, group = group, label = label, corners = corners };
    }

    private static Image MakeCorner(RectTransform parent, Vector2 edge, Color color, Vector2 size)
    {
        RectTransform rect = AddRect(parent, "高亮角线");
        rect.anchorMin = rect.anchorMax = rect.pivot = edge;
        rect.sizeDelta = size;
        return Fill(rect, color);
    }

    private static RectTransform AddRect(Transform parent, string objectName)
    {
        var rect = (RectTransform)new GameObject(objectName, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        return rect;
    }

    private static Image Fill(RectTransform rect, Color color)
    {
        var image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }
}
