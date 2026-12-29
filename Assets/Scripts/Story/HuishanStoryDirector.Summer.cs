using System;
using UnityEngine;

// 只有可持久化的剧情选择放这里。镜头、临时演员和正在播放的声音都不进入存档。
[Serializable]
internal sealed class SummerProgress
{
    public bool started, met, askedPhoto, garden, rehearsal, taps, waterBase;
    public int trial, sold, payDay, catEyes, style, order, ending, showDay;
    public string partner, signature, series;
    public int partners, shared;
    public SummerProgress Copy() => (SummerProgress)MemberwiseClone();
}

public sealed partial class HuishanStoryDirector
{
    // 箱子在二楼才交给程乐。在此之前同批库存留在仓库，不参与普通顾客挑选。
    internal int Held(FigurineKind kind)
    {
        if (kind == FigurineKind.SilkwormCat && Step == "cat") return 1;
        if (kind != FigurineKind.Afu) return 0;
        if (Step == "trial" && summer.trial == 2) return 4;
        return Step == "orders" ? Mathf.Max(0, summer.order) : 0;
    }

    private void CheckStock()
    {
        if (Step == "make-a-sample" && shop.StoryStock(FigurineKind.Afu) > 0) Complete();
    }

    // 定制件沿用作坊的三道工序和跨时段半成品，送到入库台时单独封盒。
    internal bool Crafted(FigurineKind kind, string helper)
    {
        RecordHelp(helper);
        if (Step == "pair" && kind == FigurineKind.Opera)
        {
            Complete();
            return true;
        }
        if (Step == "make-a-sample" && kind == FigurineKind.Afu) Complete();
        if (Held(kind) > 0) NotifyProgressChanged();
        return false;
    }

    internal void Sold(FigurineKind kind, string cashier)
    {
        RecordHelp(cashier);
        if (Step == "first-sale") Complete();
        else if (Step == "trial" && summer.trial == 1 && kind == FigurineKind.Afu)
        {
            if (++summer.sold >= 2) Complete();
            else NotifyProgressChanged();
        }
    }

    // 二楼只在时段选择页处理来信，避开营业总结、黑幕、仓库和正在交谈的窗口。
    internal void Planning(int day)
    {
        if (Performing || shop.MenuBusy) return;
        if (!summer.started && Step=="make-a-sample")
        {
            play.Play("open",_=> { summer.started=true; NotifyProgressChanged(); });
            return;
        }
        play.Style = summer.style;
        play.WaterBase = summer.waterBase;
        if (completed.Contains("first-customer") && !summer.met)
        {
            play.Play("letter", _ => { summer.met = true; NotifyProgressChanged(); });
            return;
        }
        CheckStock();
        if (summer.payDay > 0 && day >= summer.payDay)
        {
            play.Play("paid", _ => { summer.payDay = 0; shop.Credit(32); NotifyProgressChanged(); });
            return;
        }
        int afu = shop.StoryStock(FigurineKind.Afu);
        if (Step == "trial")
        {
            if (summer.trial == 0)
                play.Play("trial", i => { summer.trial = i + 1; NotifyProgressChanged(); }, "留店卖两只", "四只寄售 · 32 元");
            else if (summer.trial == 2 && afu >= 4 && shop.Deliver(FigurineKind.Afu, 4))
            {
                summer.payDay = day + 1;
                Complete();
            }
        }
        else if (Step == "orders")
        {
            if (summer.style == 0)
                play.Play("sample", i => { summer.style = i + 1; NotifyProgressChanged(); }, "隔水听", "第一排");
            else if (summer.order == 0)
                play.Play("order", i =>
                {
                    summer.order = i == 0 ? 6 : i == 1 ? 3 : -1;
                    NotifyProgressChanged();
                }, "六只 · 54 元", "三只 · 27 元", "这次不接");
            else if (afu >= summer.order)
                play.Play("ready", _ =>
                {
                    int n = Mathf.Max(0, summer.order);
                    if (n > 0 && !shop.Deliver(FigurineKind.Afu, n)) return;
                    shop.Credit(18 + 9 * n);
                    Complete();
                });
        }
        else if (Step == "after" && day > summer.showDay)
        {
            play.Play(summer.style == 1 ? "end0" : "end1", _ => play.Play("after", i =>
            {
                summer.series = new[] { "隔岸有声", "第一排", "等我收了摊" }[i];
                play.Series = summer.series;
                play.Play("credit", _ => Complete());
            }, "隔岸有声", "第一排", "等我收了摊"));
        }
    }

    internal bool AtShow => Step == "show";
    internal bool IsCommission => Step == "pair";

    // 收银或合作做工后再交谈，才算一起完成过一单。每个学徒的回信只收录一次。
    private int PartnerBit(string name)
    {
        int i = Array.FindIndex(shop.BusinessConfig.ApprenticeProfiles, a => a != null && a.displayName == name);
        return i < 0 ? 0 : 1 << i;
    }

    private void RecordHelp(string name)
    {
        if (string.IsNullOrEmpty(name)) return;
        int bit = PartnerBit(name);
        if ((summer.shared & bit) == 0) { summer.shared |= bit; NotifyProgressChanged(); }
    }

    private bool PartnerStory(string name,Transform actor)
    {
        int bit = PartnerBit(name);
        if ((summer.shared & bit) == 0 || (summer.partners & bit) != 0 || !play.Has(name)) return false;
        play.Meet(actor);
        play.Play(name, _ =>
        {
            summer.partner = name;
            summer.partners |= bit;
            NotifyProgressChanged();
        });
        return true;
    }

    private string ActivePartner()
    {
        foreach (var actor in shop.Business.Hired)
        {
            var name = shop.Business.Profile(actor.id)?.displayName;
            if (actor.role == ApprenticeRole.Sales && (summer.partners & PartnerBit(name)) != 0) return name;
        }
        return null;
    }

    private void Finale(int day, int ending)
    {
        summer.signature = ending == 3 ? ActivePartner() : null;
        play.Partner = summer.signature;
        play.Play(ending == 1 ? "concert" : ending == 2 ? "counter" : "joint", _ =>
            play.Play(ending==1 ? "music" : "remote", __ =>
            {
                summer.showDay = day;
                summer.ending = ending;
                Complete();
            }));
    }

    internal void TryCounter(int day)
    {
        if (AtShow && !Performing && !shop.MenuBusy) Finale(day, 2);
    }

    internal string Objective
    {
        get
        {
            int afu = shop.StoryStock(FigurineKind.Afu);
            switch (Step)
            {
                case "make-a-sample" when shop.InWorkshop: return shop.WorkshopGoal;
                case "first-sale" when shop.Stock==0: return "架子上没货了。下个时段先做一只泥人入库，再开店收银。";
                case "first-sale" when shop.OpenForSales: return "走到收银台里侧，等顾客排到柜前。站稳就会自动结账。";
                case "trial" when summer.trial == 1: return $"留店试卖大阿福  {summer.sold}/2。"+(afu==0 ? "先去作坊补货，再开张。" : "开张后到收银台，学徒代收也算。");
                case "trial" when summer.trial == 2: return $"大阿福留货  {Math.Min(afu,4)}/4。备齐回二楼交付，次日结款。";
                case "cat" when shop.StoryStock(FigurineKind.SilkwormCat) > 0: return "已留一只蚕猫。到西岸茶楼交给孙师傅。";
                case "clues":
                    return (summer.garden ? "园中已取景" : "白天去寄畅园池东找陆遥") + "  /  " +
                        (summer.taps ? "已听见敲拍" : summer.rehearsal ? "夜访商业区十字口的顾晴" : "夜去阿炳雕像右侧听排练");
                case "orders" when summer.order > 0: return $"阿福留货  {Math.Min(afu,summer.order)}/{summer.order}。备齐回二楼，与双人像一起交付。";
                case "show": return "夜晚开张到收银位，或外出去阿炳广场。" + (ActivePartner() != null ? "桥心可选师徒落款。" : "与帮过工的学徒交谈可解锁合作。");
                default: return Current?.objective ?? $"《{summer.series}》已落款。欢迎继续营业。";
            }
        }
    }

    // 翻阅对话只读存档选择，绝不调用原始结算回调，也不会重新弹出选项。
    private string ReplayKey(string id) => id switch
    {
        "make-a-sample" => "open",
        "first-customer" => "intro",
        "trial" => "trial",
        "bridge" => "bridge",
        "sun" => "sun",
        "cat" => summer.catEyes == 1 ? "cat0" : "cat1",
        "clues" => "listen",
        "orders" => "sample",
        "show" => summer.ending == 3 ? "joint" : summer.ending == 2 ? "counter" : "concert",
        "after" => summer.style == 1 ? "end0" : "end1",
        _ => null
    };

    internal bool CanReplay(string id) => completed.Contains(id) && ReplayKey(id) != null;

    internal void Replay(string id)
    {
        if (Performing || !CanReplay(id)) return;
        play.Style = summer.style;
        play.WaterBase = summer.waterBase;
        play.Partner = summer.signature;
        play.Recalling = true;
        play.Series = null;
        play.Play(ReplayKey(id), _ =>
        {
            if (id == "show") play.Play(summer.ending==1 ? "music":"remote", null);
            if (id == "first-customer") play.Play(summer.askedPhoto ? "photo":"seat",null);
            if (id == "orders") play.Play("ready", null);
            if (id == "after") play.Play("after", __ =>
            {
                play.Series = summer.series;
                play.Play("credit", null);
            });
        });
    }

    private SpriteRenderer portrait;

    // 通关后把自画像留在收银台一角。跟随柜台移动，无碰撞，也不占可售库存。
    internal void DisplayPortrait(Transform counter)
    {
        if (!completed.Contains("after") || portrait || !counter) return;
        var desk = counter.GetComponent<SpriteRenderer>();
        if (!desk) return;
        portrait = new GameObject("夏夜纪念 · " + summer.series).AddComponent<SpriteRenderer>();
        portrait.transform.SetParent(counter, false);
        portrait.sprite = play.Actor("自画像");
        portrait.sortingLayerID = desk.sortingLayerID;
        portrait.sortingOrder = desk.sortingOrder + 1;
        portrait.transform.position = desk.bounds.center + Vector3.up * desk.bounds.extents.y * .64f;
        portrait.transform.localScale = Vector3.one * (.76f * desk.bounds.size.x / portrait.bounds.size.x);
    }

    internal string Keepsake(string id) => id switch
    {
        "make-a-sample" => "第一只阿福已经入库。再做一只时，可以按 R 在泥料架另开一件。很忙的话，交给作坊学徒接手。",
        "first-customer" => "陆遥想把妈妈捏进第一排。她晚上在宝善桥边卖扇子。",
        "first-sale" => "第一单收到了钱。下回开张，站到柜台里侧就能接着收银。",
        "trial" => summer.payDay > 0 ? $"第 {summer.payDay} 天程乐结款 32 元。" : summer.trial == 1 ? "两只阿福在店里找到了主人。" : "程乐已结清四只阿福的寄售款。",
        "cat" => summer.catEyes == 1 ? "孙女的回信：猫在监督我写作业。" : "孙女的画：猫在望着月亮。",
        "clues" => summer.waterBase ? "锦汇漪的水纹，配上木匣的三声轻响。" : "一角回廊，两短一长。",
        "orders" => (summer.style == 1 ? "《隔水听》" : "《第一排》") + $"已交付。合计 {18 + Math.Max(0,summer.order)*9} 元。",
        "show" => summer.ending == 3 ? $"师徒的落款 · 与{summer.signature}合作" : summer.ending == 2 ? "街坊的灯火 · 柜台边的直播" : "桥上的观众 · 赴约",
        "after" => $"原创系列《{summer.series}》  " + (string.IsNullOrEmpty(summer.partner) ? "继续营业，收集街坊的故事。" : $"学徒回信 · {summer.partner}"),
        _ => null
    };
}
