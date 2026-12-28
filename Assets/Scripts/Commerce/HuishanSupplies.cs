using System;
using System.Collections.Generic;
using UnityEngine;

// 道具不占泥人货架、不计入销售库存。存档只存货号，价格与效果从商品表读取。
[Serializable]
internal sealed class HuishanProduct
{
    public string id, title, effect, description;
    public int price, value;
    public bool permanent;
    internal bool Workshop => effect is "Craft" or "Fine" or "Rare" or "Study";
    internal string Period => Workshop ? "制作" : "营业";
    internal string Effect => effect switch
    {
        "Entry" => $"进店率 +{value} 个百分点",
        "Buy" => $"购买率 +{value} 个百分点",
        "Traffic" => $"客流间隔 -{value}%",
        "Price" => $"每件收入 +{value} 元",
        "Checkout" => $"结账耗时 -{value}%",
        "Browse" => $"挑选耗时 -{value}%",
        "Fine" => $"精良率 +{value} 个百分点",
        "Rare" => $"珍品率 +{value} 个百分点",
        "Study" => $"每步技艺经验 +{value}",
        _ => $"工序耗时 -{value}%"
    };
}

[Serializable]
internal sealed class HuishanItemStack
{
    public string id;
    public int count;
    public bool ready;
}

internal sealed class HuishanSupplies
{
    [Serializable] private sealed class Catalog { public HuishanProduct[] items = null; }
    private readonly List<HuishanItemStack> stock = new();
    private readonly HashSet<string> active = new();
    internal HuishanProduct[] Products { get; private set; }

    internal void Load()
    {
        Products = JsonUtility.FromJson<Catalog>(Resources.Load<TextAsset>("夏日/惠山百货").text).items;
    }

    private HuishanItemStack Find(HuishanProduct item) => stock.Find(s => s.id == item.id);
    internal int Count(HuishanProduct item) => Find(item)?.count ?? 0;
    internal bool Ready(HuishanProduct item) => Find(item)?.ready == true;
    internal bool Active(HuishanProduct item) => item.permanent ? Count(item) > 0 : active.Contains(item.id);
    internal List<HuishanItemStack> Snapshot() =>
        stock.ConvertAll(s => new HuishanItemStack { id = s.id, count = s.count, ready = s.ready });

    internal void Restore(List<HuishanItemStack> items)
    {
        active.Clear();
        stock.Clear();
        stock.AddRange(items);
    }

    internal static bool Valid(List<HuishanItemStack> items)
    {
        if (items == null) return false;
        var ids = new HashSet<string>();
        return items.TrueForAll(s => s != null && !string.IsNullOrWhiteSpace(s.id) &&
            ids.Add(s.id) && s.count > 0 && s.count < int.MaxValue);
    }

    internal bool TryChange(HuishanProduct item, bool buy)
    {
        if (Array.IndexOf(Products, item) < 0 || item.price <= 0) return false;
        var stack = Find(item);
        if (!buy)
        {
            if (item.permanent || stack == null) return false;
            stack.ready = !stack.ready;
        }
        else if (stack == null) stock.Add(new HuishanItemStack { id = item.id, count = 1 });
        else if (item.permanent || stack.count >= int.MaxValue - 1) return false;
        else stack.count++;
        return true;
    }

    // 预备时不扣数量。只在对应时段开始时扣一件，结束后清掉临时效果。
    internal void Begin(bool workshop)
    {
        active.Clear();
        foreach (var item in Products)
        {
            if (item.permanent || item.Workshop != workshop) continue;
            var stack = Find(item);
            if (stack == null || !stack.ready) continue;
            stack.ready = false;
            active.Add(item.id);
            if (--stack.count == 0) stock.Remove(stack);
        }
    }

    internal void End() => active.Clear();

    private int Bonus(string effect)
    {
        int sum = 0;
        foreach (var item in Products)
            if (item.effect == effect && Active(item)) sum += item.value;
        return sum;
    }

    internal int PriceBonus => Bonus("Price");
    internal int StepExperience => Bonus("Study");
    internal float TrafficFactor => Mathf.Max(.25f,1f-Bonus("Traffic")*.01f);
    internal float CheckoutFactor => Mathf.Max(.25f,1f-Bonus("Checkout")*.01f);
    internal float BrowseFactor => Mathf.Max(.25f,1f-Bonus("Browse")*.01f);
    internal Vector2 PaintBonus => new Vector2(Bonus("Fine"),Bonus("Rare")) * .01f;
    internal int EntryBonus => Bonus("Entry");
    internal float BuyBonus => Bonus("Buy") * .01f;
    internal float TimeFactor => Mathf.Max(.2f, 1f - Bonus("Craft") * .01f);
}
