using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static HuishanShopWidgets;
using static HuishanPanelKit;

// 配方页显示当前角色亲自彩绘时的品质概率。最终品质仍按实际负责彩绘的人结算。
internal sealed class HuishanRecipeCards : IDisposable
{
    private readonly HuishanPanelKit ui;
    private readonly HuishanStreetShop shop;
    private readonly TMP_Text odds, reward, tip;
    private readonly TMP_Text[] quantities = new TMP_Text[HuishanWarehouse.CraftKindCount];
    private readonly TMP_Text[] captions = new TMP_Text[HuishanWarehouse.CraftKindCount];
    private readonly Image[] steps = new Image[HuishanWarehouse.CraftsPerSpecial];
    private readonly Button[] choices = new Button[HuishanWarehouse.CraftKindCount];

    internal HuishanRecipeCards(GameObject panel,TMP_FontAsset font,HuishanStreetShop shop,Sprite[] art)
    {
        this.shop = shop;
        ui = new HuishanPanelKit(font);
        var root = ui.Window(panel,"选择泥人","泥作",1000,534);
        odds = ui.Label(root,"",287,13,677,50,21,Rice);
        odds.alignment = TextAlignmentOptions.MidlineRight;
        Color[] glazes = { new Color32(248,216,180,255),Mist,new Color32(221,224,232,255) };
        for (int i=0;i<choices.Length;i++)
        {
            var kind = (FigurineKind)i;
            string name = HuishanWarehouse.NameOf(kind);
            var page = ui.Card(root,name+"样品",26+320*i,96,308,317);
            ui.Box(page,"衬纸",9,9,290,138,glazes[i]);
            ui.Box(page,"底座",73,129,162,10,Edge);
            ui.Box(page,"台沿",64,124,180,7,Ink);
            var icon = ui.Box(page,"泥人样品",88,4,132,132,Color.white);
            icon.sprite = art[i];
            icon.preserveAspect = true;
            ui.Label(page,name,8,152,292,51,30,Ink,true);
            quantities[i] = ui.Label(page,"",6,201,296,40,19,Quiet,true);

            // 卡片整块可点，按钮色带和样品共用一次点击，防止重复备泥。
            var choice = choices[i] = page.gameObject.AddComponent<Button>();
            var bar = ui.Box(page,"制作色带",16,251,276,50,Jade);
            choice.targetGraphic = bar;
            page.GetComponent<Image>().raycastTarget = true;
            captions[i] = ui.Label(page,"开始备泥",16,251,276,50,22,Rice,true);
            choice.onClick.AddListener(()=> { HuishanSound.Cue("轻点",.38f); shop.BeginCraft(kind); });
        }
        ui.Box(root,"奖励底色",26,435,948,72,Ink);
        var golden = ui.Box(root,"金彩阿福",41,443,56,56,Color.white);
        golden.sprite = art[(int)FigurineKind.GoldenAfu];
        golden.preserveAspect = true;
        reward = ui.Label(root,"",109,444,183,54,21,Amber);
        for (int i=0;i<steps.Length;i++)
            steps[i] = ui.Box(root,"奖励进度 "+(i+1),302+i*30,463,24,16,Amber);
        tip = ui.Label(root,"",464,439,490,64,19,Rice);
        tip.alignment = TextAlignmentOptions.MidlineRight;
    }

    internal void Refresh()
    {
        var business = shop.Business;
        Vector2 oddsByGrade = business.SkillSystem.QualityChances(business.PlayerSkills,shop.Supplies.PaintBonus);
        int fine = Mathf.RoundToInt(oddsByGrade.x*100), rare = Mathf.RoundToInt(oddsByGrade.y*100);
        odds.text = $"亲自彩绘     普通 {100-fine-rare}%   ·   精良 {fine}%   ·   珍品 {rare}%";
        for (int i=0;i<choices.Length;i++)
        {
            var kind = (FigurineKind)i;
            int price = shop.BusinessConfig.Price(kind,FigurineQuality.Common);
            quantities[i].text = $"库存 {shop.StoryStock(kind)} 件   ·   普通售价 {price} 元";
            bool commission = shop.Commission && kind==FigurineKind.Opera;
            choices[i].image.color = commission ? Rust : Jade;
            captions[i].text = commission ? "制作委托" : "开始备泥";
        }
        reward.text = $"金彩阿福   {shop.SpecialProgress}/{steps.Length}";
        for (int i=0;i<steps.Length;i++) steps[i].color = i<shop.SpecialProgress ? Amber : Quiet;
        tip.text = shop.Commission ? "委托的手捏戏文完成后将为陆遥单独装盒。" : "E 取件或加工，备泥台按 R 另备一件。";
    }

    public void Dispose() => ui.Dispose();
}
