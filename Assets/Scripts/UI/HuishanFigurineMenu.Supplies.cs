using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static HuishanShopWidgets;

public sealed partial class HuishanFigurineMenu
{
    private readonly List<HuishanProduct> goods = new();
    private readonly Button[] sections = new Button[3];
    private int section;
    private string chosen;
    private HuishanStreetDay day;
    private GameObject supplyDetails;
    private Image supplyIcon;
    private TMP_Text supplyName, supplyEffect, supplyState, supplyHint, useCaption;
    private Button use;

    private void BuildSupplyTabs()
    {
        day = FindAnyObjectByType<HuishanStreetDay>();
        var ui = new HuishanShopWidgets(stockHint.font);
        var root = stockPanel.transform;
        root.Find("仓库标题区/仓库标题").GetComponent<TMP_Text>().text = "铺子仓库";
        ((RectTransform)stockHint.transform.parent).anchoredPosition = new Vector2(155,-29);
        stockHint.alignment = TextAlignmentOptions.Center;
        stockHint.fontSize = 19;
        string[] names = { "泥人", "消耗品", "永久提升" };
        for (int i=0; i<sections.Length; i++)
        {
            int tab = i;
            sections[i] = ui.Button(root,names[i],487+i*126,21,118,43,Ink,() =>
            {
                section = tab;
                RefreshWarehouse();
            });
        }
        supplyHint = ui.Label(root,"",28,97,514,59,20,Ink);
        var pane = ui.Box(root,"道具详情",561,105,297,323,Ink).transform;
        supplyDetails = pane.gameObject;
        ui.Box(pane,"铜边",0,0,297,4,Amber);
        supplyIcon = ui.Box(pane,"道具图",100,10,96,96,Color.white);
        supplyName = ui.Label(pane,"",6,107,285,40,26,Rice,true);
        supplyEffect = ui.Label(pane,"",4,149,289,36,21,Amber,true);
        supplyState = ui.Label(pane,"",12,189,273,59,18,Rice,true);
        use = ui.Button(pane,"备好一件",28,255,241,48,Jade,ToggleReady);
        useCaption = use.GetComponentInChildren<TMP_Text>(true);
    }

    private void RefreshTabs()
    {
        for (int i=0;i<sections.Length;i++) sections[i].image.color = i==section ? Jade : Ink;
        foreach (var button in categoryButtons) button.gameObject.SetActive(section==0);
        supplyHint.gameObject.SetActive(section!=0);
        supplyDetails.SetActive(false);
        if (section!=0) itemDetails.SetActive(false);
    }

    private void RefreshSupplies()
    {
        var stock = shop.Supplies;
        goods.Clear();
        int total = 0;
        foreach (var item in stock.Products)
        {
            int count = stock.Count(item);
            if (item.permanent != (section==2) || count==0) continue;
            goods.Add(item);
            total += count;
        }
        stockHint.text = $"共 {goods.Count} 种  /  {total} 件";
        emptyHint.gameObject.SetActive(false);
        supplyHint.text = total == 0 ? "暂无库存，可在二楼电脑商城购买。" :
            section==2 ? "已安装的道具长期生效，师徒共享。" : "在二楼备好，下次对应时段自动使用一件。";
        var selected = goods.Find(g => g.id == chosen);
        if (selected == null && goods.Count > 0) selected = goods[0];
        chosen = selected?.id;
        for (int i=0;i<slots.Length;i++)
        {
            slots[i].gameObject.SetActive(i<goods.Count);
            if (i<goods.Count)
            {
                var item = goods[i];
                slots[i].ShowSupply(item,stock.Count(item),stock.Ready(item),item==selected);
            }
        }
        supplyDetails.SetActive(selected!=null);
        if (selected==null) return;
        supplyName.text = selected.title;
        supplyIcon.sprite = HuishanProductIcons.Get(selected.id);
        supplyEffect.text = selected.Effect;
        bool ready = stock.Ready(selected);
        supplyState.text = selected.permanent ? "已安装   ·   永久生效" :
            $"库存 {stock.Count(selected)} 件   /   {(ready ? "已备好" : "未备好")}\n持续一个{selected.Period}时段";
        use.gameObject.SetActive(!selected.permanent);
        use.interactable = day.CanUseUpstairs;
        useCaption.text = !use.interactable ? "回二楼备货" : ready ? "撤下" : "备好一件";
    }

    private void ToggleReady()
    {
        var item = goods.Find(g => g.id==chosen);
        if (item==null) return;
        string message = day.ChangeSupply(item,false);
        RefreshSupplies();
        supplyHint.text = message;
    }

    private void OnDestroy()
    {
        settingsKit?.Dispose();
        recipeCards?.Dispose();
        HuishanProductIcons.Release();
    }
}
