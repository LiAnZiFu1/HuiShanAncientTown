using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// 采用独立的等比舞台。剧本决定镜头和说话人，演出只在最后一句或选择确认后回调一次。
internal sealed partial class HuishanSummerFilm : MonoBehaviour
{
    private sealed class Sequence
    {
        internal string title;
        internal readonly List<string[]> lines = new List<string[]>();
    }

    private readonly Dictionary<string,Sequence> book = new Dictionary<string,Sequence>();
    private readonly Dictionary<string,Sprite> actors = new Dictionary<string,Sprite>();
    private GameObject curtain;
    private RectTransform frame, screen;
    private TMP_FontAsset font;
    private TMP_Text title, speaker, sentence, counter;
    private Button[] buttons;
    private CanvasGroup opacity;
    private AudioSource music;
    private Sequence script;
    private Action<int> finished;
    private string[] options;
    private int line, inputFrame;
    private float started, earliest;
    private string shot;
    private bool choices;
    private static readonly Color Navy = new Color32(17,25,41,255);
    private static readonly Color Apricot = new Color32(255,203,131,255);
    private static readonly Color Fog = new Color32(163,202,198,255);
    private static readonly Color Paper = new Color32(255,245,222,255);

    internal int Style { get; set; }
    internal bool WaterBase { get; set; }
    internal string Series { get; set; }
    internal string Partner { get; set; }
    internal bool Playing => script != null;
    internal bool Has(string key) => book.ContainsKey(key);

    internal void Setup(TMP_FontAsset type)
    {
        font = type;
        Sequence entry = null;
        foreach (var raw in Resources.Load<TextAsset>("收摊/夏夜剧本").text.Split('\n'))
        {
            string row = raw.Trim();
            if (row.Length == 0) continue;
            string[] cells = row.Split('|');
            if (row[0] == '#')
            {
                entry = new Sequence { title = cells[1] };
                book.Add(cells[0].Substring(1),entry);
            }
            else entry.lines.Add(cells);
        }
        music = gameObject.AddComponent<AudioSource>();
        music.playOnAwake = false;
        music.spatialBlend = 0;
        music.volume = .72f;
    }

    private static RectTransform Rect(Transform parent,string label,float x,float y,float w,float h)
    {
        var t = new GameObject(label,typeof(RectTransform)).GetComponent<RectTransform>();
        t.SetParent(parent,false);
        t.anchorMin = t.anchorMax = t.pivot = new Vector2(.5f,.5f);
        t.sizeDelta = new Vector2(w,h);
        t.anchoredPosition = new Vector2(x,-y);
        return t;
    }

    private static Image Box(Transform parent,string label,float x,float y,float w,float h,Color color)
    {
        var g = Rect(parent,label,x,y,w,h).gameObject.AddComponent<Image>();
        g.color = color;
        g.raycastTarget = false;
        return g;
    }

    private TMP_Text Label(Transform parent,string name,float x,float y,float w,float h,float size,Color color,bool center=false)
    {
        var t = Rect(parent,name,x,y,w,h).gameObject.AddComponent<TextMeshProUGUI>();
        t.font = font;
        t.fontSize = size;
        t.color = color;
        t.alignment = center ? TextAlignmentOptions.Center : TextAlignmentOptions.MidlineLeft;
        t.raycastTarget = false;
        t.enableAutoSizing = true;
        t.fontSizeMax = size;
        t.fontSizeMin = size*.74f;
        return t;
    }

    private void Build()
    {
        curtain = new GameObject("夏夜演出",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
        curtain.transform.SetParent(transform,false);
        var canvas = curtain.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;
        var scaler = curtain.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280,720);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        var mask = Box(curtain.transform,"舞台遮罩",0,0,8192,8192,Navy);
        mask.raycastTarget = true;
        frame = Rect(curtain.transform,"画框",0,0,1280,720);
        opacity = frame.gameObject.AddComponent<CanvasGroup>();
        var crop = Rect(frame,"镜头取景",0,-83,1280,450);
        crop.gameObject.AddComponent<RectMask2D>();
        screen = Rect(crop,"像素布景",0,0,1296,552);
        BuildArt();

        Box(frame,"夏夜印记",-578,-334,8,19,Apricot);
        title = Label(frame,"分幕",-123,-334,870,42,21,Paper);
        counter = Label(frame,"镜次",484,-334,238,42,18,Fog,true);
        Box(frame,"压边",0,142,1280,2,new Color32(137,100,72,255));
        Box(frame,"落款",-570,181,24,4,Apricot);
        speaker = Label(frame,"说话人",-112,181,854,40,24,Apricot);
        sentence = Label(frame,"字幕",0,236,1164,74,29,Paper);
        var advance = Box(frame,"轻触继续",0,0,1280,720,Color.clear);
        advance.raycastTarget = true;
        var next = advance.gameObject.AddComponent<Button>();
        next.transition = Selectable.Transition.None;
        next.navigation = new Navigation { mode = Navigation.Mode.None };
        next.onClick.AddListener(Advance);
        buttons = new Button[3];
        for (int i=0;i<buttons.Length;i++)
        {
            int pick=i;
            var face = Box(frame,"选择 "+(i+1),0,310,354,60,new Color32(50,83,88,255));
            face.raycastTarget = true;
            var button = face.gameObject.AddComponent<Button>();
            button.targetGraphic = face;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            var colors=button.colors;
            colors.highlightedColor = new Color(1.45f,1.45f,1.32f);
            colors.pressedColor = Apricot;
            button.colors=colors;
            button.onClick.AddListener(()=>Choose(pick));
            Label(face.transform,"选项",0,0,344,50,23,Paper,true);
            buttons[i]=button;
        }
    }

    internal void Play(string id, Action<int> onDone, params string[] answers)
    {
        if (Playing) return;
        if (!curtain) Build();
        script = book[id];
        finished = onDone;
        options = answers;
        curtain.SetActive(true);
        title.text = script.title;
        line = 0;
        Draw();
    }

    private void Draw()
    {
        string[] row = script.lines[line];
        inputFrame = Time.frameCount;
        started = Time.unscaledTime;
        shot = row[0];
        speaker.text = row[1] == "学徒的消息" && !string.IsNullOrEmpty(Partner) ? Partner+"的消息" : row[1];
        sentence.text = shot=="橱" && !string.IsNullOrEmpty(Series) ? "《"+Series+"》   "+row[2] : row[2];
        sentence.maxVisibleCharacters = 0;
        counter.text = "惠山   /   夏      "+(line+1).ToString("00")+"   ·   "+script.lines.Count.ToString("00");
        choices=false;
        foreach(var b in buttons) b.gameObject.SetActive(false);
        earliest = shot switch { "奏" or "拍" => 2.5f, "终" => 3.4f, "合" => 3f, "摊" => 1.7f, _ => .22f };
        SetArt();
        Animate(0);
    }

    private void Update()
    {
        if (!Playing) return;
        float t = Time.unscaledTime-started;
        Animate(t);
        sentence.maxVisibleCharacters = Mathf.Max(sentence.maxVisibleCharacters,(int)(t*36));
        if (t >= earliest && sentence.maxVisibleCharacters >= sentence.text.Length)
        {
            if (line==script.lines.Count-1 && options.Length>0)
            {
                if(!choices)
                {
                    choices=true;
                    for(int i=0;i<options.Length;i++)
                    {
                        var b=buttons[i];
                        b.gameObject.SetActive(true);
                        ((RectTransform)b.transform).anchoredPosition = new Vector2((i-(options.Length-1)*.5f)*378,-310);
                        b.GetComponentInChildren<TMP_Text>().text = (i+1)+"   "+options[i];
                    }
                }
            }
        }
        // 终曲的最后一个长音在第 13 秒。静候时自动切入第一排，扇子刚好举至最高点。
        // 手动提前切镜仍然有效，谢幕一镜留给玩家自己收起。
        if (shot == "终" || shot == "合")
        {
            if (Time.unscaledTime - scoreStart >= (shot == "终" ? 10.9f : 14.2f))
            {
                Advance();
                return;
            }
        }
        var k = Keyboard.current;
        if (k==null || Time.frameCount==inputFrame) return;
        if (choices)
        {
            if (k.digit1Key.wasPressedThisFrame) Choose(0);
            if (k.digit2Key.wasPressedThisFrame) Choose(1);
            if (k.digit3Key.wasPressedThisFrame) Choose(2);
        }
        else if(k.eKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame) Advance();
    }

    private void Advance()
    {
        if (!Playing || choices || inputFrame==Time.frameCount) return;
        inputFrame=Time.frameCount;
        if(sentence.maxVisibleCharacters<sentence.text.Length)
        {
            sentence.maxVisibleCharacters=sentence.text.Length;
            return;
        }
        if(Time.unscaledTime-started<earliest) return;
        if(line+1<script.lines.Count) { line++;Draw(); }
        else if(options.Length==0) Finish(0);
    }

    private void Choose(int pick)
    {
        if (!Playing || !choices || pick>=options.Length || inputFrame==Time.frameCount) return;
        HuishanSound.Cue("木扣",.46f);
        Finish(pick);
    }

    private void Finish(int pick)
    {
        // 先拆掉本段的输入和回调，下一段可以在同一帧接上，且不会吃到上一段的点击。
        var callback=finished;
        finished=null;
        script=null;
        curtain.SetActive(false);
        music.Stop();
        callback?.Invoke(pick);
    }

    private void OnDestroy()
    {
        foreach(var sprite in actors.Values) if(sprite) Destroy(sprite);
        if(curtain) Destroy(curtain);
    }
}
