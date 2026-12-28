using System;
using static HuishanShopWidgets;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 电脑单独作为一张弹窗交给原有遮罩，保留点击窗外、Esc 和滑入滑出。
internal sealed class HuishanComputerStore
{
    internal GameObject Window { get; }
    private readonly HuishanStreetDay day;
    private readonly Button[] cards;
    private readonly Button[] tabs = new Button[3];
    private readonly TMP_Text[] prices;
    private readonly Button buy;
    private readonly Image preview;
    private readonly TMP_Text balance, name, mode, description, effect, status, caption, message;
    private readonly HuishanProduct[] items;
    private const int PageSize = 6;
    private readonly Button previous, next;
    private readonly TMP_Text pageNumber;
    private int selected, filter, page;

    internal HuishanComputerStore(Transform parent, TMP_FontAsset font, HuishanStreetDay day)
    {
        this.day = day;
        items = day.Supplies.Products;
        var ui = new HuishanShopWidgets(font);
        var border = ui.Box(parent, "惠山百货 · 电脑商城",0,0,1010,584,Ink);
        border.raycastTarget = true;
        Window = border.gameObject;
        Window.SetActive(false);
        var screen = border.rectTransform;
        screen.anchorMin = screen.anchorMax = screen.pivot = Vector2.one * .5f;
        screen.anchoredPosition = Vector2.zero;
        ui.Box(screen,"屏幕",8,8,994,568,Mist);
        ui.Box(screen,"浏览器栏",8,8,994,55,Ink);
        for (int i=0;i<3;i++) ui.Box(screen,"指示灯",26+i*20,28,12,12,i==0 ? Amber : i==1 ? Mist : Jade);
        ui.Label(screen,"惠山百货",102,10,146,47,28,Rice);
        ui.Box(screen,"地址栏",262,16,434,36,Jade);
        ui.Label(screen,"惠山直街   /   泥人铺采购站",285,16,400,36,18,Rice);
        balance = ui.Label(screen,"",718,10,255,47,24,Amber,true);

        string[] categories = { "全部好物", "消耗品", "永久提升" };
        for (int i=0;i<tabs.Length;i++)
        {
            int index = i;
            tabs[i] = ui.Button(screen,categories[i],28+134*i,82,126,42,Jade,()=>Filter(index));
        }
        previous = ui.Button(screen,"上页",440,82,70,42,Ink,()=>ShowPage(page-1));
        pageNumber = ui.Label(screen,"",510,82,64,42,18,Ink,true);
        next = ui.Button(screen,"下页",574,82,70,42,Ink,()=>ShowPage(page+1));

        cards = new Button[items.Length];
        prices = new TMP_Text[items.Length];
        for (int i=0;i<items.Length;i++)
        {
            int index = i;
            var item = items[i];
            var card = cards[i] = ui.Button(screen,"",0,0,196,176,Jade,()=>Select(index));
            card.name = "商品 · " + item.title;
            var root = card.transform;
            ui.Box(root,"卡纸",4,4,188,168,Rice);
            ui.Label(root,item.permanent ? "永久" : "单次",14,7,62,28,16,item.permanent ? Rust : Jade);
            ui.Box(root,"道具图",56,12,84,84,Color.white).sprite = HuishanProductIcons.Get(item.id);
            ui.Label(root,item.title,4,92,188,36,23,Ink,true);
            prices[i] = ui.Label(root,"",4,128,188,34,21,Rust,true);
        }

        var detail = ui.Box(screen,"订单",665,82,315,427,Rice).transform;
        ui.Box(detail,"订单顶沿",0,0,315,5,Jade);
        mode = ui.Label(detail,"",12,14,291,33,19,Jade,true);
        preview = ui.Box(detail,"大图",101,47,112,112,Color.white);
        name = ui.Label(detail,"",12,161,291,39,27,Ink,true);
        effect = ui.Label(detail,"",10,204,295,34,22,Rust,true);
        description = ui.Label(detail,"",21,242,273,69,19,Ink);
        status = ui.Label(detail,"",12,312,291,35,18,Jade,true);
        buy = ui.Button(detail,"确认购买",22,357,271,51,Rust,Purchase);
        caption = buy.GetComponentInChildren<TMP_Text>(true);
        ui.Box(screen,"通知栏",8,528,994,48,Ink);
        message = ui.Label(screen,"",30,528,935,48,20,Rice);
    }

    internal void Open() => Filter(0);

    private void Filter(int value)
    {
        filter = value;
        ShowPage(0);
    }

    private bool Matches(int i) => filter==0 || items[i].permanent==(filter==2);

    // 先筛选再分页，商品仍用原表下标选购，避免切页买错。
    private void ShowPage(int target)
    {
        int count = 0;
        for (int i=0;i<cards.Length;i++) if (Matches(i)) count++;
        int pages = Mathf.Max(1,Mathf.CeilToInt(count/(float)PageSize));
        page = Mathf.Clamp(target,0,pages-1);
        pageNumber.text = $"{page+1}/{pages}";
        previous.interactable = page>0;
        next.interactable = page+1<pages;
        int first = -1, n = 0, index = 0;
        for (int i = 0; i < cards.Length; i++)
        {
            int position = Matches(i) ? index++ : -1;
            bool show = position>=page*PageSize && position<(page+1)*PageSize;
            cards[i].gameObject.SetActive(show);
            if (!show) continue;
            if (first < 0) first = i;
            ((RectTransform)cards[i].transform).anchoredPosition = new Vector2(28+208*(n%3),-143-189*(n/3));
            n++;
        }
        Select(first);
    }

    private void Purchase()
    {
        string result = day.ChangeSupply(items[selected],true);
        Select(selected);
        message.text = result;
    }

    private void Select(int index)
    {
        selected = index;
        for (int i=0;i<tabs.Length;i++) tabs[i].image.color = filter==i ? Jade : Ink;
        for (int i=0;i<cards.Length;i++)
        {
            cards[i].image.color = selected==i ? Rust : Color.Lerp(Mist,Ink,.28f);
            prices[i].text = items[i].permanent && day.Supplies.Active(items[i]) ? "已安装" : items[i].price+" 元";
        }
        var item = items[index];
        balance.text = $"账户余额   {day.AvailableCash} 元";
        name.text = item.title;
        mode.text = item.permanent ? "永久提升   /   自动安装" : $"消耗品   /   一次{item.Period}";
        preview.sprite = HuishanProductIcons.Get(item.id);
        description.text = item.description;
        effect.text = item.Effect;
        bool owned = item.permanent && day.Supplies.Active(item);
        status.text = owned ? "永久生效中" : $"仓库已有  {day.Supplies.Count(item)} 件";
        buy.interactable = !owned && day.AvailableCash >= item.price;
        buy.image.color = buy.interactable ? Rust : Ink;
        caption.text = owned ? "已拥有" : !buy.interactable ? "余额不足" : $"购买一件    {item.price} 元";
        message.text = item.permanent ? "永久提升只需购买一次，师徒共享。" : "在仓库备好消耗品，下次对应时段自动使用一件。";
    }
}
