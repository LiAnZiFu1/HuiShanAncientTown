using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static HuishanShopWidgets;

// 新摊位共用原有的弹窗、暂停、重开和退出逻辑，局内操作不扣钱，也不写入存档。
internal sealed partial class HuishanVisits
{
    private readonly Dictionary<string, Transform> activities = new();
    private readonly string[] fruitNames = { "柠檬", "蜜桃", "葡萄" };
    private readonly int[] sweetness = { 2, 3, 5 };
    private readonly List<int> recipe = new();
    private readonly Sprite[] fruitIcons = new Sprite[3];
    private readonly Image[] layers = new Image[5];
    private TMP_Text order, amount;
    private Image juice;
    private int requested, required, portions, served;
    private readonly Button[] plots = new Button[9], shelves = new Button[3], drums = new Button[3];
    private readonly Image[] buds = new Image[9];
    private Sprite bud, bloom;
    private TMP_Text garden, stackInfo, beatInfo;
    private int blossoms, solution, moves, selected;
    private readonly Stack<int>[] piles = { new(), new(), new() };
    private readonly RectTransform[] books = new RectTransform[4];
    private readonly string[] sounds = { "木扣", "拍泥", "迎客铃" };
    private readonly int[] rhythm = new int[5];
    private int length, played, cursor, flashing;
    private float nextBeat, flashLeft;

    private Transform Page(Transform parent, string key)
    {
        Transform panel = ui.Card(parent,key,32,137,782,276);
        activities.Add(key,panel);
        return panel;
    }

    private void BuildActivities(Transform root)
    {
        var tea = Page(root,"调饮");
        ui.Box(tea,"调饮台",12,12,224,252,Jade);
        ui.Picture(tea,"铺子/茶杯",16,26,216,216);
        juice=ui.Box(tea,"茶汤",88,216,72,0,Amber);
        juice.rectTransform.pivot=Vector2.zero;
        for (int i=0;i<5;i++)
            layers[i] = ui.Picture(tea,"铺子/柠檬",63+i%2*52,137-i*22,72,72);
        order = ui.Label(tea,"",250,20,520,44,23,Ink,true);
        amount = ui.Label(tea,"",250,66,520,39,21,Rust,true);
        for (int i=0;i<3;i++)
        {
            int j=i;
            var button=ui.Button(tea,"",259+170*i,116,157,83,Ink,()=>Pour(j));
            fruitIcons[i]=ui.Picture(button.transform,"铺子/"+fruitNames[i],4,12,60,60).sprite;
            ui.Label(button.transform,fruitNames[i]+"\n+"+sweetness[i],65,5,85,73,21,Rice,true);
        }
        ui.Button(tea,"撤回",259,212,157,48,HuishanPanelKit.Quiet,UndoFruit);
        ui.Button(tea,"摇匀出杯",429,212,327,48,Jade,Serve);

        var field=Page(root,"开花");
        for (int i=0;i<9;i++)
        {
            int j=i;
            plots[i]=ui.Button(field,"",24+i%3*88,10+i/3*86,82,80,Jade,()=>Water(j));
            buds[i]=ui.Picture(plots[i].transform,"铺子/花苞",5,4,72,72);
        }
        bud=buds[0].sprite;
        bloom=ui.Picture(field,"铺子/花开",330,34,96,96).sprite;
        garden=ui.Label(field,"",440,44,300,63,26,Jade);
        ui.Label(field,"花苞会绽开，开花的会合拢。",338,121,426,48,22,Ink);
        ui.Button(field,"提示下一步",346,187,352,56,Jade,Hint);

        var library=Page(root,"归架");
        stackInfo=ui.Label(library,"",10,5,762,42,22,Ink,true);
        for (int i=0;i<3;i++)
        {
            int j=i;
            shelves[i]=ui.Button(library,"",14+i*254,50,244,209,i==2?Jade:Ink,()=>MoveBook(j));
            ui.Box(shelves[i].transform,"木搁板",8,153,228,8,HuishanPanelKit.Edge);
            ui.Label(shelves[i].transform,new[]{"左架","中架","右架 · 目标"}[i],0,162,244,44,21,Rice,true);
        }
        Color[] covers={ new Color32(158,64,69,255),new Color32(162,108,36,255),new Color32(55,98,151,255),new Color32(120,86,140,255) };
        for (int i=0;i<4;i++)
        {
            int w=104+i*36;
            var spine=ui.Box(library,"线装书 "+(i+1),0,0,w,33,covers[i]);
            books[i]=spine.rectTransform;
            for(int side=0;side<2;side++)
                ui.Box(spine.transform,"包角",side==0?8:w-12,0,4,33,Amber);
            ui.Label(spine.transform,"卷 "+(i+1),0,0,w,33,20,Rice,true);
        }

        var band=Page(root,"记拍");
        beatInfo=ui.Label(band,"",8,6,766,50,24,Ink,true);
        string[] names={"木鱼","小鼓","铜铃"};
        for(int i=0;i<3;i++)
        {
            int j=i;
            drums[i]=ui.Button(band,"",18+251*i,64,242,194,Ink,()=>RepeatBeat(j));
            ui.Picture(drums[i].transform,"铺子/"+names[i],49,4,144,144);
            ui.Label(drums[i].transform,names[i],0,148,242,36,21,Rice,true);
        }
    }

    private void StartActivity()
    {
        moves=0;
        switch(game.mode)
        {
            case "调饮":
                instructions.text="按订单配三杯果茶。每种果肉甜度不同，点击加入，可重复选。";
                served=0;
                NextOrder();
                break;
            case "开花":
                instructions.text="点击一格，同时切换自己和上下左右的花。让九朵花全部开放。";
                // 从终局逆推，记录每格被翻转的奇偶性，提示始终有解。
                do
                {
                    solution=0;
                    blossoms=511;
                    while(CountBits(solution)<4)
                    {
                        int i=random.Next(9);
                        if((solution&(1<<i))==0) Toggle(i);
                    }
                } while(blossoms==511);
                ShowFlowers();
                feedback.text="把这一小片花圃浇开吧。";
                break;
            case "归架":
                instructions.text="把四本书移到右架。每次只搬最上面一本，大书不能压在小书上。";
                foreach(var pile in piles) pile.Clear();
                for (int i=3;i>=0;i--) piles[0].Push(i);
                selected=-1;
                ArrangeBooks();
                feedback.text="先选取书的架子，再点要放到的架子。";
                break;
            case "记拍":
                instructions.text="先看亮起的乐器，再按相同顺序点击。连续完成三轮。";
                length=3;
                for(int i=0;i<rhythm.Length;i++) rhythm[i]=random.Next(3);
                StartBeat();
                break;
        }
    }

    // 每单先生成一份可行配方再计算甜度，玩家也可以用别的组合完成。
    private void NextOrder()
    {
        portions=3+served;
        required=random.Next(3);
        requested=sweetness[required];
        for(int i=1;i<portions;i++) requested+=sweetness[random.Next(3)];
        recipe.Clear();
        order.text=$"第 {served+1} 杯   ·   要有{fruitNames[required]}   ·   甜度 {requested}";
        feedback.text="加满指定份数，甜度正好就能出杯。";
        ShowDrink();
    }

    private int Total()
    {
        int value=0;
        foreach(int i in recipe) value+=sweetness[i];
        return value;
    }

    private void ShowDrink()
    {
        amount.text=$"果肉  {recipe.Count} / {portions}  份      当前甜度  {Total()}";
        juice.rectTransform.sizeDelta=new Vector2(72,recipe.Count*24);
        if(recipe.Count>0)
            juice.color=recipe[^1]==0?Amber:recipe[^1]==1?new Color32(255,157,119,255):new Color32(214,153,181,255);
        for(int i=0;i<layers.Length;i++) layers[i].gameObject.SetActive(i<recipe.Count);
    }

    private void Pour(int i)
    {
        if(finished || recipe.Count>=portions) return;
        layers[recipe.Count].sprite=fruitIcons[i];
        recipe.Add(i);
        HuishanSound.Cue("落签",.42f);
        feedback.text=recipe.Count==portions ? "检查一下订单，再摇匀出杯。" : "还可以继续加果肉。";
        ShowDrink();
    }

    private void UndoFruit()
    {
        if(finished || recipe.Count==0) return;
        recipe.RemoveAt(recipe.Count-1);
        feedback.text="已撤回最后一份。";
        ShowDrink();
    }

    private void Serve()
    {
        if(finished) return;
        if(recipe.Count!=portions || Total()!=requested || !recipe.Contains(required))
        {
            feedback.text=recipe.Count!=portions ? "果肉份数还不够。" :
                !recipe.Contains(required) ? "客人还想要一份"+fruitNames[required]+"。" : "甜度不对，撤回一份换种水果吧。";
            HuishanSound.Cue("失手",.4f);
            return;
        }
        HuishanSound.Cue("答对",.44f);
        if(++served==3) Finish("三杯果茶都调好了！");
        else NextOrder();
    }

    private static int CountBits(int value)
    {
        int count=0;
        while(value>0) { count++; value&=value-1; }
        return count;
    }

    private void Toggle(int i)
    {
        solution^=1<<i;
        for(int j=0;j<9;j++)
            if(Mathf.Abs(j/3-i/3)+Mathf.Abs(j%3-i%3)<=1) blossoms^=1<<j;
    }

    private void ShowFlowers()
    {
        for(int j=0;j<9;j++)
        {
            bool open=(blossoms&(1<<j))!=0;
            buds[j].sprite=open?bloom:bud;
            plots[j].image.color=open?Mist:Jade;
        }
        garden.text=$"开花 {CountBits(blossoms)} / 9   ·   {moves} 步";
    }

    private void Water(int i)
    {
        if(finished) return;
        Toggle(i);
        moves++;
        ShowFlowers();
        feedback.text="再浇同一格可以还原上一步。";
        HuishanSound.Cue(blossoms==511?"答对":"落签",.45f);
        if(blossoms==511) Finish($"满园花开！共浇了 {moves} 次。");
    }

    private void Hint()
    {
        if(finished) return;
        ShowFlowers();
        for(int j=0;j<9;j++)
            if((solution&(1<<j))!=0)
            {
                plots[j].image.color=Amber;
                feedback.text="试试金色的这一格。";
                break;
            }
    }

    private void ArrangeBooks()
    {
        for(int i=0;i<3;i++)
        {
            shelves[i].image.color=selected==i?HuishanPanelKit.Quiet:i==2?Jade:Ink;
            int h=piles[i].Count;
            foreach(int book in piles[i])
            {
                RectTransform rect=books[book];
                rect.anchoredPosition=new Vector2(136+i*254-rect.sizeDelta.x/2, -203+35*h--);
            }
        }
        stackInfo.text=$"已移动 {moves} 次    ·    最少 15 次";
    }

    private void MoveBook(int i)
    {
        if(finished) return;
        if(selected<0 || i==selected)
        {
            if(piles[i].Count==0) { feedback.text="这个架子是空的。"; return; }
            selected=selected<0?i:-1;
            feedback.text=selected<0?"已放回原架。":"再点一个架子放书。";
        }
        else
        {
            if(piles[i].Count>0 && piles[i].Peek()<piles[selected].Peek())
            {
                feedback.text="大书不能放在小书上，换一个架子。";
                HuishanSound.Cue("失手",.42f);
                return;
            }
            piles[i].Push(piles[selected].Pop());
            selected=-1;
            moves++;
            feedback.text="继续整理剩下的书。";
            HuishanSound.Cue(piles[2].Count==4?"答对":"翻牌",.44f);
            if(piles[2].Count==4) Finish($"四卷归架！共移动 {moves} 次。");
        }
        ArrangeBooks();
    }

    private void StartBeat()
    {
        played=cursor=0;
        nextBeat=.65f;
        flashing=-1;
        flashLeft=0;
        foreach(var drum in drums) drum.image.color=Ink;
        beatInfo.text=$"第 {length-2} 轮    ·    先听 {length} 拍";
        feedback.text="跟着高亮记住顺序，静音时也能玩。";
    }

    private void Flash(int i)
    {
        if(flashing>=0) drums[flashing].image.color=Ink;
        flashing=i;
        drums[i].image.color=Rust;
        flashLeft=.32f;
        HuishanSound.Cue(sounds[i],.52f);
    }

    // 演示和输入都只在窗口可用时推进，关闭后没有延迟回调或残留音效任务。
    private void TickActivity()
    {
        if(game.mode!="记拍") return;
        float dt=Time.unscaledDeltaTime;
        if(flashing>=0 && (flashLeft-=dt)<=0)
        {
            drums[flashing].image.color=Ink;
            flashing=-1;
        }
        if(played>length || (nextBeat-=dt)>0) return;
        if(played<length)
        {
            Flash(rhythm[played++]);
            nextBeat=.68f;
        }
        else
        {
            played++;
            beatInfo.text="轮到你了    ·    0 / "+length;
            feedback.text="依次点刚才亮起的乐器。";
        }
    }

    private void RepeatBeat(int i)
    {
        if(finished || played<=length) return;
        if(i!=rhythm[cursor])
        {
            StartBeat();
            feedback.text="差了一拍，再看一次。";
            HuishanSound.Cue("失手",.38f);
            return;
        }
        Flash(i);
        cursor++;
        beatInfo.text=$"轮到你了    ·    {cursor} / {length}";
        if(cursor<length) return;
        if(length<5) { length++; StartBeat(); }
        else { HuishanSound.Cue("答对",.44f); Finish("三轮全对，合奏成功！"); }
    }
}
