using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static HuishanShopWidgets;

// 商户沿用街坊系统的距离判定。地标直接读取场景精灵的世界边界，不另设常驻导览点。
internal sealed partial class HuishanVisits : IDisposable
{
#pragma warning disable CS0649
    [Serializable] private sealed class Note
    {
        public string building, title, topic, text, question, source;
        public string[] choices;
        public int answer;
    }
    [Serializable] private sealed class Game { public string key, title, action, mode; }
    [Serializable] private sealed class Guide { public Note[] notes; public Game[] games; }
#pragma warning restore CS0649

    private readonly Guide guide = JsonUtility.FromJson<Guide>(Resources.Load<TextAsset>("夏日/街巷见闻").text);
    private readonly List<(SpriteRenderer building, Note note)> places = new();
    private readonly System.Random random = new();
    private readonly HuishanFigurineMenu menu;
    private readonly HuishanPanelKit ui;
    private readonly GameObject window;
    private readonly Transform reading, pairs, timing;
    private readonly TMP_Text title, instructions, feedback, topic, detail, question, round;
    private readonly Button[] answers = new Button[2], tiles = new Button[8];
    private readonly Image[] pictures = new Image[8];
    private readonly int[] faces = new int[8];
    private readonly Button retry, stop;
    private readonly RectTransform target, needle;
    private readonly RawImage scene;
    private const float Bar = 360f;
    private float frameClock;
    private HuishanOutingArea area;
    private Note note;
    private Game game;
    private int first, second, found, attempts, hits;
    private float wait, phase, goal, tolerance;
    private bool finished;
    internal bool MerchantPrompt { get; private set; }
    internal bool Visible => window && window.activeInHierarchy;

    internal HuishanVisits(HuishanFigurineMenu menu, Transform overlay, TMP_FontAsset font)
    {
        this.menu = menu;
        ui = new HuishanPanelKit(font);
        window = new GameObject("街巷见闻",typeof(RectTransform),typeof(Image));
        window.SetActive(false);
        window.transform.SetParent(overlay,false);
        var root = ui.Window(window,"街巷见闻","闲游",846,504);
        title = ui.Label(root,"",295,12,520,51,26,Amber);
        title.alignment = TextAlignmentOptions.MidlineRight;
        instructions = ui.Label(root,"",34,84,778,50,22,Ink,true);
        feedback = ui.Label(root,"",34,422,600,59,21,Ink);
        retry = ui.Button(root,"再玩一次",649,430,163,46,Jade,Restart);

        reading = ui.Card(root,"古镇小记",32,137,782,276);
        topic = ui.Label(reading,"",30,12,722,47,28,Jade);
        detail = ui.Label(reading,"",30,59,722,104,21,Ink);
        question = ui.Label(reading,"",30,161,720,39,20,HuishanPanelKit.Quiet);
        for (int i=0;i<2;i++)
        {
            int choice = i;
            answers[i] = ui.Button(reading,"选项",30+i*368,209,352,48,Ink,()=>Answer(choice));
        }

        pairs = ui.Box(root,"泥人翻翻乐",32,137,782,276,Color.clear).transform;
        for (int i=0;i<tiles.Length;i++)
        {
            int index = i;
            var tile = tiles[i] = ui.Button(pairs,"",4+i%4*196,2+i/4*139,186,130,Ink,()=>Flip(index));
            tile.name = "泥人牌 "+(i+1);
            ui.Picture(tile.transform,"泥作",67,39,52,52);
            var front = ui.Box(tile.transform,"正面",4,4,178,122,Rice).transform;
            pictures[i] = ui.Box(front,"图样",33,5,112,112,Color.white);
            pictures[i].preserveAspect = true;
        }

        timing = ui.Card(root,"摊位挑战",32,137,782,276);
        var canvas = ui.Box(timing,"摊位动画",12,12,336,252,Ink);
        scene = new GameObject("逐帧画面",typeof(RectTransform),typeof(RawImage)).GetComponent<RawImage>();
        scene.transform.SetParent(canvas.transform,false);
        scene.raycastTarget = false;
        scene.rectTransform.sizeDelta = canvas.rectTransform.sizeDelta;
        round = ui.Label(timing,"",352,25,430,54,23,Ink,true);
        ui.Box(timing,"进度槽",384,108,(int)Bar,32,Ink);
        target = ui.Box(timing,"金色区",384,111,90,26,Amber).rectTransform;
        needle = ui.Box(timing,"指针",380,95,8,58,Rust).rectTransform;
        stop = ui.Button(timing,"出手",428,183,272,61,Jade,Strike);
        BuildActivities(root);
    }

    private void Scan(HuishanOutingArea current)
    {
        area = current;
        places.Clear();
        foreach (var root in area.gameObject.scene.GetRootGameObjects())
        foreach (var sprite in root.GetComponentsInChildren<SpriteRenderer>())
        {
            if (!sprite.sprite) continue;
            foreach (var item in guide.notes)
                if (item.building == sprite.sprite.name) places.Add((sprite,item));
        }
    }

    internal bool Prompt(HuishanOutingArea current, Vector2 player, string key, Transform vendor, HuishanInteractionHints hints)
    {
        if (area != current) Scan(current);
        Game activity = null;
        if (key != null)
            foreach (var item in guide.games) if (item.key == key) { activity=item; break; }

        MerchantPrompt = activity!=null;
        Note nearest = null;
        float best = 2.2f * 2.2f;
        if (activity == null)
        {
            foreach (var place in places)
            {
                if (!place.building || place.building.forceRenderingOff) continue;
                var box = place.building.bounds;
                Vector2 point = box.ClosestPoint(new Vector3(player.x,player.y,box.center.z));
                float distance = (player-point).sqrMagnitude;
                if (distance > best) continue;
                best = distance;
                nearest = place.note;
            }
        }
        if (activity == null && nearest == null)
        {
            hints.ShowWork(null,null,null);
            return false;
        }
        // 摊位靠近画面顶端时，两个操作共用一条提示，避免相互覆盖。
        if (MerchantPrompt) hints.ShowWork(vendor,"E 交谈    F",activity.title);
        else hints.ShowReading(nearest.title);
        if (Keyboard.current?.fKey.wasPressedThisFrame != true) return false;
        hints.Clear();
        Open(activity,nearest);
        return true;
    }

    private void Open(Game activity, Note place)
    {
        note = place;
        game = activity;
        reading.gameObject.SetActive(note!=null);
        pairs.gameObject.SetActive(game?.mode == "翻牌");
        timing.gameObject.SetActive(game?.mode == "时机");
        foreach (var page in activities) page.Value.gameObject.SetActive(game?.mode == page.Key);
        title.text = game?.title ?? note.title;
        retry.gameObject.SetActive(false);
        if (game != null) Restart();
        else
        {
            HuishanSound.Cue("翻牌", .38f);
            instructions.text = "古镇小记   /   "+note.title;
            topic.text = note.topic;
            detail.text = note.text;
            question.text = note.question;
            feedback.text = "读完小记，选一个答案。";
            for (int i=0;i<2;i++) HuishanPanelKit.SetButton(answers[i],note.choices[i],true);
        }
        menu.TogglePanel(window);
    }

    private void Answer(int choice)
    {
        bool correct = choice==note.answer;
        HuishanSound.Cue(correct ? "答对" : "失手", .45f);
        feedback.text = correct ? "答对了！  "+note.choices[choice] : "再读读上面的小记，换一个答案试试。";
        if (correct)
            for (int i=0;i<2;i++) HuishanPanelKit.SetButton(answers[i],note.choices[i],false,i==choice);
    }

    private void Restart()
    {
        retry.gameObject.SetActive(false);
        finished = false;
        attempts = hits = found = 0;
        wait = 0;
        first = second = -1;
        if (activities.ContainsKey(game.mode)) { StartActivity(); return; }
        if (pairs.gameObject.activeSelf)
        {
            instructions.text = "翻开两张相同的泥人牌，找齐四对。";
            // 每轮洗牌只用小游戏自己的随机源，不干扰进店、顾客选购和成品品质。
            for (int i=0;i<faces.Length;i++)
            {
                int other = random.Next(i+1);
                faces[i] = faces[other];
                faces[other] = i/2;
            }
            for (int i=0;i<tiles.Length;i++)
            {
                pictures[i].sprite = menu.FigureIcon(faces[i]);
                Reveal(i,false);
            }
            feedback.text = "选一张牌开始。";
        }
        else
        {
            frameClock = 0f;
            scene.texture = Resources.Load<Texture2D>("夏日/铺子/" + game.key);
            scene.uvRect = new Rect(0,0,1f/8,1);
            instructions.text = "指针进入金色区时点击按钮，或按空格。";
            feedback.text = "一共三次，越靠后越考验眼力。";
            HuishanPanelKit.SetButton(stop,game.action,true);
            NewRound();
        }
    }

    private void Reveal(int i,bool visible)
    {
        pictures[i].transform.parent.gameObject.SetActive(visible);
        tiles[i].image.color = visible ? Jade : Ink;
    }

    private void Flip(int i)
    {
        if (finished || wait>0 || pictures[i].transform.parent.gameObject.activeSelf) return;
        if (first < 0 || faces[first] != faces[i]) HuishanSound.Cue("翻牌", .48f);
        Reveal(i,true);
        if (first<0) { first=i; return; }
        attempts++;
        if (faces[first]==faces[i])
        {
            first=-1;
            found++;
            HuishanSound.Cue(found == 4 ? "答对" : "迎客铃", .38f);
            if (found==4) Finish($"全部配对成功！一共翻了 {attempts} 组。");
            else feedback.text = $"找到了！  已配对 {found}/4   ·   尝试 {attempts} 次";
        }
        else
        {
            second=i;
            wait=.76f;
            feedback.text = $"记住这两张牌的位置。   已配对 {found}/4";
        }
    }

    private void NewRound()
    {
        goal = random.Next(78,283);
        tolerance = 44-7*attempts;
        phase = 0;
        target.anchoredPosition = new Vector2(384+goal-tolerance,-111);
        target.sizeDelta = new Vector2(2*tolerance,26);
        needle.anchoredPosition = new Vector2(380,-95);
        round.text = $"第 {attempts+1} 次   /   共 3 次      命中 {hits} 次";
    }

    private void Strike()
    {
        if (finished || wait>0 || !menu.IsPanelReady(window)) return;
        bool good = Mathf.Abs(Mathf.PingPong(phase,Bar)-goal)<=tolerance;
        attempts++;
        if (good) hits++;
        HuishanSound.Cue(!good ? "失手" : hits == 3 ? "答对" : "落签", .46f);
        feedback.text = good ? "正好！" : "差一点，注意金色区的位置。";
        if (attempts<3) wait=.65f;
        else
        {
            stop.interactable=false;
            round.text = $"完成三次挑战    ·    命中 {hits} 次";
            Finish(hits==3 ? "三次全中，摊主竖起了大拇指！" : "这轮结束了，可以再试一次。");
        }
    }

    private void Finish(string text)
    {
        feedback.text=text;
        finished=true;
        retry.gameObject.SetActive(true);
    }

    internal void Tick()
    {
        if (!Visible || !menu.IsPanelReady(window) || game==null || finished) return;
        if (activities.ContainsKey(game.mode)) { TickActivity(); return; }
        if (wait>0)
        {
            wait-=Time.unscaledDeltaTime;
            if (wait>0) return;
            if (first>=0)
            {
                Reveal(first,false);
                Reveal(second,false);
                first=second=-1;
            }
            else NewRound();
            return;
        }
        if (!timing.gameObject.activeSelf) return;
        if (Keyboard.current?.spaceKey.wasPressedThisFrame==true) { Strike(); return; }
        // 一张图八格，按真实时间播放，不受外出时钟暂停影响。出手后定格便于对照指针。
        frameClock += Time.unscaledDeltaTime;
        scene.uvRect = new Rect((Mathf.FloorToInt(frameClock * 9f) % 8) / 8f,0,1f/8,1);
        phase+=Time.unscaledDeltaTime*(166+attempts*37);
        needle.anchoredPosition = new Vector2(380+Mathf.PingPong(phase,Bar),-95);
    }

    public void Dispose() => ui.Dispose();
}
