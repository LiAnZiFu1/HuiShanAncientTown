using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// 只绘制对话与选择。角色、道具和镜头留在正在游玩的房间或街区。
[DefaultExecutionOrder(180)]
internal sealed partial class HuishanScenePlay : MonoBehaviour
{
    private sealed class Sequence
    {
        internal string title;
        internal readonly List<string[]> lines = new List<string[]>();
    }

    private readonly Dictionary<string,Sequence> book = new Dictionary<string,Sequence>();
    private readonly Dictionary<string,Sprite> actors = new Dictionary<string,Sprite>();
    private GameObject layer;
    private TMP_FontAsset font;
    private TMP_Text speaker, sentence;
    private Button[] buttons;
    private RectTransform card;
    private AudioSource score;
    private Sequence script;
    private Action<int> finished;
    private string[] options;
    private int line, inputFrame;
    private float started;
    private bool choices;
    private CanvasGroup hud;
    private float previousAlpha;
    private bool previousInteraction;
    private static readonly Color Navy = new Color32(25,55,61,255);
    private static readonly Color Apricot = new Color32(226,181,112,255);
    private static readonly Color Paper = new Color32(255,242,211,255);

    internal int Style { get; set; }
    internal bool WaterBase { get; set; }
    internal string Series { get; set; }
    internal string Partner { get; set; }
    internal bool Playing => script != null;
    internal bool Has(string key) => book.ContainsKey(key);
    internal bool Recalling { get; set; }

    internal void Setup(HuishanStoryUI view, HuishanStreetShop owner)
    {
        shop = owner;
        var canvas = view.StoryCanvas;
        if (!canvas.TryGetComponent(out hud)) hud = canvas.gameObject.AddComponent<CanvasGroup>();
        font = view.StoryFont;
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
        score = gameObject.AddComponent<AudioSource>();
        score.playOnAwake = false;
        score.spatialBlend = 0;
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
        layer = new GameObject("街坊对话",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
        var canvas = layer.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;
        var scaler = layer.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280,720);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        // 透明点击层只拦截输入，不给当前场景盖图或压暗灯光。
        var touch = Box(layer.transform,"轻触翻页",0,0,0,0,Color.clear);
        touch.rectTransform.anchorMin = Vector2.zero;
        touch.rectTransform.anchorMax = Vector2.one;
        touch.raycastTarget = true;
        var next = touch.gameObject.AddComponent<Button>();
        next.transition = Selectable.Transition.None;
        next.navigation = new Navigation { mode = Navigation.Mode.None };
        next.onClick.AddListener(Advance);

        card = Rect(layer.transform,"对话框",0,0,994,153);
        card.anchorMin = card.anchorMax = card.pivot = new Vector2(.5f,0);
        Box(card,"投影",0,5,998,154,new Color32(16,23,31,120));
        Box(card,"黛色外沿",0,0,994,153,Navy);
        Box(card,"内衬",0,0,984,143,Paper);
        Box(card,"姓名笺",-360,-68,208,48,Navy);
        Box(card,"金线",-457,-68,5,30,Apricot);
        speaker = Label(card,"说话人",-354,-68,182,39,24,Paper,true);
        sentence = Label(card,"对话正文",0,8,904,97,28,Navy);
        sentence.lineSpacing = 7;
        buttons = new Button[3];
        for(int i=0;i<buttons.Length;i++)
        {
            int pick=i;
            var face=Box(card,"回答 "+(i+1),0,0,310,55,Navy);
            face.raycastTarget=true;
            var button=face.gameObject.AddComponent<Button>();
            button.targetGraphic=face;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            var colors=button.colors;
            colors.highlightedColor = new Color(1.5f,1.55f,1.58f);
            button.colors=colors;
            button.onClick.AddListener(()=>Choose(pick));
            Label(face.transform,"选项",0,0,294,46,22,Paper,true);
            buttons[i]=button;
        }
    }

    internal void Play(string id, Action<int> onDone, params string[] answers)
    {
        if (Playing) return;
        if (!layer) Build();
        script = book[id];
        finished = onDone;
        options = answers;
        line = 0;
        if (!staging)
        {
            previousAlpha = hud.alpha;
            previousInteraction = hud.interactable;
            hud.alpha = 0;
            hud.interactable = false;
            layer.SetActive(true);
            BeginScene();
        }
        BeginBeat(id);
        Draw();
    }

    private void Draw()
    {
        string[] row = script.lines[line];
        inputFrame = Time.frameCount;
        started = Time.unscaledTime;
        speaker.text = row[1]=="学徒" && !string.IsNullOrEmpty(Partner) ? Partner : row[1];
        sentence.text = row[2].Replace("{系列}",Series);
        sentence.maxVisibleCharacters = 0;
        choices = false;
        foreach(var b in buttons) b.gameObject.SetActive(false);
        card.anchoredPosition = new Vector2(0,26);
        if (!Recalling) Direct(row[0]);
    }

    private void Update()
    {
        if (!Playing) return;
        float elapsed = Time.unscaledTime-started;
        sentence.maxVisibleCharacters = Mathf.Max(sentence.maxVisibleCharacters,(int)(elapsed*32));
        if (!choices && line==script.lines.Count-1 && options.Length>0 && sentence.maxVisibleCharacters>=sentence.text.Length)
        {
            choices=true;
            card.anchoredPosition = new Vector2(0,93);
            for(int i=0;i<options.Length;i++)
            {
                var b=buttons[i];
                b.gameObject.SetActive(true);
                ((RectTransform)b.transform).anchoredPosition = new Vector2((i-(options.Length-1)*.5f)*337,-116);
                b.GetComponentInChildren<TMP_Text>().text = (i+1)+"   "+options[i];
            }
        }
        var k=Keyboard.current;
        if (k==null || Time.frameCount==inputFrame) return;
        if (Recalling && k.escapeKey.wasPressedThisFrame)
        {
            finished = null;
            Finish(0);
            return;
        }
        if (choices)
        {
            if (k.digit1Key.wasPressedThisFrame) Choose(0);
            else if (k.digit2Key.wasPressedThisFrame) Choose(1);
            else if (k.digit3Key.wasPressedThisFrame) Choose(2);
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
        if (line+1<script.lines.Count) { line++;Draw(); }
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
        // 选择后可能立刻接下一段，等回调结束再决定是否归还场景和输入。
        var callback=finished;
        finished=null;
        script=null;
        try { callback?.Invoke(pick); }
        finally
        {
            if (!Playing)
            {
                EndScene();
                layer.SetActive(false);
                hud.alpha=previousAlpha;
                hud.interactable=previousInteraction;
                Recalling=false;
            }
        }
    }

    private void OnDestroy()
    {
        if (staging) EndScene();
        foreach(var pose in poses) if(pose) Destroy(pose);
        foreach(var sprite in actors.Values) if(sprite) Destroy(sprite);
        if(layer) Destroy(layer);
    }
}
