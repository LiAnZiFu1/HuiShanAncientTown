using System.Collections.Generic;
using UnityEngine;

public sealed class HuishanNoticeQueue : MonoBehaviour
{
    private readonly struct Notice
    {
        internal readonly string Title;
        internal readonly string Detail;
        internal readonly string Amount;
        internal readonly Color Accent;

        internal Notice(string title, string detail, string amount, Color accent)
        {
            Title = title;
            Detail = detail;
            Amount = amount;
            Accent = accent;
        }
    }

    private sealed class Visible
    {
        internal HuishanNoticeView view;
        internal float age;
    }

    [SerializeField] private RectTransform container;
    [SerializeField] private HuishanNoticeView template;
    [SerializeField, Min(1)] private int visibleLimit = 4;
    [SerializeField, Min(0f)] private float spacing = 8f;
    [SerializeField, Min(.05f)] private float fadeIn = .24f;
    [SerializeField, Min(.1f)] private float hold = 2.35f;
    [SerializeField, Min(.05f)] private float fadeOut = .38f;
    [SerializeField] private Color craftColor = new Color32(191, 220, 165, 255);
    [SerializeField] private Color incomeColor = new Color32(255, 209, 124, 255);
    [SerializeField] private Color levelColor = new Color32(214, 185, 232, 255);

    private readonly Queue<Notice> pending = new Queue<Notice>();
    private readonly List<Visible> active = new List<Visible>();
    private readonly Stack<Visible> pool = new Stack<Visible>();

    internal void FinishedFigurine(string name, bool special = false) =>
        Enqueue(new Notice(special ? "特殊奖励入库" : "泥人已入库", name, "+1 件", special ? incomeColor : craftColor));

    internal void Income(string sale, int value) =>
        Enqueue(new Notice("营业收入", sale, $"+{value} 元", incomeColor));

    internal void LevelUp(string detail)
    {
        HuishanSound.Cue("答对", .41f, 1.2f);
        Enqueue(new Notice("技能提升", detail, string.Empty, levelColor));
    }

    internal void SupplyUsed(HuishanProduct item) =>
        Enqueue(new Notice(item.title + "生效", item.Effect, "-1 件", craftColor));

    internal void Outing(string detail) =>
        Enqueue(new Notice("外出探索", detail, string.Empty, craftColor));

    private void Enqueue(Notice notice)
    {
        pending.Enqueue(notice);
        FillVisible();
    }

    private void FillVisible()
    {
        while (pending.Count > 0 && active.Count < visibleLimit)
        {
            Notice next = pending.Dequeue();
            var item = pool.Count == 0
                ? new Visible { view = Instantiate(template, container) }
                : pool.Pop();
            item.age = 0f;
            item.view.gameObject.SetActive(true);
            item.view.Show(next.Title, next.Detail, next.Amount, next.Accent);
            item.view.SetAlpha(0f);
            item.view.Rect.anchoredPosition = new Vector2(-14f, RowY(active.Count));
            active.Add(item);
        }
    }

    private float RowY(int index) => -index * (template.Rect.rect.height + spacing);

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        float ttl = fadeIn + hold + fadeOut;
        for (int i = active.Count - 1; i >= 0; i--)
        {
            var item = active[i];
            item.age += dt;
            if (item.age < ttl)
                continue;

            item.view.gameObject.SetActive(false);
            active.RemoveAt(i);
            pool.Push(item);
        }

        FillVisible();
        for (int i = 0; i < active.Count; i++)
        {
            var item = active[i];
            float alpha = Mathf.Min(Mathf.Clamp01(item.age / fadeIn), Mathf.Clamp01((ttl - item.age) / fadeOut));
            item.view.SetAlpha(Mathf.SmoothStep(0f, 1f, alpha));
            var rect = item.view.Rect;
            float y = Mathf.MoveTowards(rect.anchoredPosition.y, RowY(i), 550f * dt);
            rect.anchoredPosition = new Vector2(-14f * (1f - alpha), y);
        }
    }
}
