using System;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static HuishanShopWidgets;

public sealed partial class HuishanFigurineMenu
{
    private const string MusicKey = "Huishan.Settings.Music";
    private const string EffectsKey = "Huishan.Settings.Effects";
    private const string AmbientKey = "Huishan.Settings.Ambient";
    private const string DisplayKey = "Huishan.Settings.Display";
    private const string FullKey = "Huishan.Settings.Fullscreen";
    private static readonly Vector2Int[] Resolutions =
    {
        new(960,540), new(1280,720), new(1366,768), new(1600,900), new(1920,1080), new(2560,1440)
    };

    internal static float MusicVolume { get; private set; }
    internal static float EffectVolume { get; private set; }
    internal static float AmbienceVolume { get; private set; }
    internal Transform Overlay => settingsPanel.transform.parent;
    internal bool AtTitle => day && day.AtTitle;

    private HuishanPanelKit settingsKit;
    private HuishanPanelKit Kit => settingsKit ??= new HuishanPanelKit(stockHint.font);
    private int displayIndex;
    private bool fullscreen;
    private TMP_Text resolutionLabel, modeLabel, displayHint;
    private Button returnButton;
    private HuishanMusicRoom musicRoom;
    internal bool Listening => musicRoom && musicRoom.isActiveAndEnabled;
    private GameObject confirmation;
    private TMP_Text question, heading, acceptText;
    private Action confirmed;

    // 声音即时试听。显示模式只有按下应用才写入，关掉窗口会丢弃未确认的选择。
    private void LoadSettings()
    {
        AudioListener.volume = ReadVolume(VolumeKey);
        MusicVolume = ReadVolume(MusicKey);
        EffectVolume = ReadVolume(EffectsKey);
        AmbienceVolume = ReadVolume(AmbientKey);
        fastFade = PlayerPrefs.GetInt(FastFadeKey,0) != 0;
        sceneFade.SetFastMode(fastFade);
        ReadDisplay();
        if (PlayerPrefs.HasKey(DisplayKey)) SetDisplay();
    }

    private static float ReadVolume(string key) => Mathf.Clamp01(PlayerPrefs.GetFloat(key,1f));

    private void ReadDisplay()
    {
        int closest = 0;
        for (int i = 1; i < Resolutions.Length; i++)
            if (Mathf.Abs(Resolutions[i].x-Screen.width) < Mathf.Abs(Resolutions[closest].x-Screen.width))
                closest = i;
        displayIndex = Mathf.Clamp(PlayerPrefs.GetInt(DisplayKey,closest),0,Resolutions.Length-1);
        fullscreen = PlayerPrefs.GetInt(FullKey,Screen.fullScreen ? 1 : 0) != 0;
    }

    internal void OpenSettings()
    {
        if (!resolutionLabel) BuildSettings();
        ReadDisplay();
        RefreshDisplay();
        returnButton.gameObject.SetActive(!AtTitle);
        TogglePanel(settingsPanel);
    }

    private void BuildSettings()
    {
        var panel = Kit.Window(settingsPanel,"游戏设置","选项",880,604);
        // 先复制场景里的滑块，再绑定各自的回调，避免复制主音量监听。
        var music = Instantiate(volumeSlider,panel,false);
        var effects = Instantiate(volumeSlider,panel,false);
        var ambience = Instantiate(volumeSlider,panel,false);
        volumeLabel = AudioRow(volumeSlider,"总音量",94,VolumeKey,v => AudioListener.volume = v);
        AudioRow(music,"音乐",146,MusicKey,v => MusicVolume = v);
        AudioRow(effects,"音效",198,EffectsKey,v => { EffectVolume = v; HuishanSound.Cue("轻点",.45f,.18f); });
        AudioRow(ambience,"环境声",250,AmbientKey,v => AmbienceVolume = v);

        Kit.Box(panel,"分隔线",38,310,804,2,HuishanPanelKit.Edge);
        Kit.Label(panel,"分辨率",42,333,135,50,24,Ink);
        Kit.Button(panel,"<",175,333,54,50,Jade,() => CycleDisplay(-1));
        resolutionLabel = Kit.Label(panel,"",231,333,203,50,24,Ink,true);
        Kit.Button(panel,">",436,333,54,50,Jade,() => CycleDisplay(1));
        modeLabel = Kit.Button(panel,"窗口",508,333,156,50,HuishanPanelKit.Quiet,() =>
        {
            fullscreen = !fullscreen;
            RefreshDisplay();
        }).GetComponentInChildren<TMP_Text>(true);
        Kit.Button(panel,"应用显示",682,333,156,50,Jade,ApplyDisplay);
        displayHint = Kit.Label(panel,"",175,390,660,40,19,HuishanPanelKit.Quiet);

        Kit.Label(panel,"转场速度",42,440,135,50,24,Ink);
        fadeSpeedButton = Kit.Button(panel,fastFade ? "快速" : "标准",175,440,156,50,Jade,() =>
        {
            fastFade = !fastFade;
            sceneFade.SetFastMode(fastFade);
            PlayerPrefs.SetInt(FastFadeKey,fastFade ? 1 : 0);
            fadeSpeedLabel.text = fastFade ? "快速" : "标准";
        });
        fadeSpeedLabel = fadeSpeedButton.GetComponentInChildren<TMP_Text>(true);
        Kit.Button(panel,"配乐欣赏",651,440,187,50,Jade,() => OpenMusicRoom(music));
        Kit.Box(panel,"底线",38,511,804,2,HuishanPanelKit.Edge);
        Kit.Label(panel,"声音和转场速度会自动保存",42,527,480,48,20,HuishanPanelKit.Quiet);
        returnButton = Kit.Button(panel,"返回主菜单",651,527,187,48,Rust,() =>
            Confirm("返回主菜单","尚未存档的进度会丢失，确定返回吗？","确定返回",
                () => SceneManager.LoadScene(day.gameObject.scene.name)));
    }

    // 复用同一窗口遮罩与音量设置。返回时保留尚未应用的分辨率选择。
    private void OpenMusicRoom(Slider music)
    {
        if (!musicRoom)
        {
            var root = new GameObject("配乐欣赏",typeof(RectTransform),typeof(Image));
            root.SetActive(false);
            root.transform.SetParent(Overlay,false);
            musicRoom = root.AddComponent<HuishanMusicRoom>();
            musicRoom.Build(Kit,shop.GetComponent<HuishanSound>(),music,() => ShowPanel(settingsPanel));
        }
        ShowPanel(musicRoom.gameObject);
    }

    private TMP_Text AudioRow(Slider slider,string label,int y,string key,Action<float> apply)
    {
        var parent = settingsPanel.transform;
        Kit.Label(parent,label,42,y,130,46,24,Ink);
        var percent = Kit.Label(parent,"",732,y,113,46,22,Ink,true);
        slider.gameObject.SetActive(true);
        // 旧音量条在新内页之前，需要移至纸面之上。
        slider.transform.SetAsLastSibling();
        slider.name = label + "滑块";
        var rect = (RectTransform)slider.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
        rect.anchoredPosition = new Vector2(175,-y-4);
        slider.SetValueWithoutNotify(ReadVolume(key));
        percent.text = $"{Mathf.RoundToInt(slider.value * 100)}%";
        slider.onValueChanged.AddListener(v =>
        {
            apply(v);
            PlayerPrefs.SetFloat(key,v);
            percent.text = $"{Mathf.RoundToInt(v * 100)}%";
        });
        return percent;
    }

    private void CycleDisplay(int delta)
    {
        displayIndex = (displayIndex + delta + Resolutions.Length) % Resolutions.Length;
        RefreshDisplay();
    }

    private void RefreshDisplay()
    {
        var size = Resolutions[displayIndex];
        resolutionLabel.text = $"{size.x} × {size.y}";
        modeLabel.text = fullscreen ? "无边框全屏" : "窗口";
#if UNITY_EDITOR
        displayHint.text = "编辑器保留 Game 视图尺寸，独立版可切换显示。";
#elif UNITY_WEBGL
        displayHint.text = "网页的实际尺寸和全屏权限由浏览器决定。";
#else
        displayHint.text = "选择分辨率和窗口模式后，点击应用显示。";
#endif
    }

    private void SetDisplay()
    {
#if !UNITY_EDITOR
        var size = Resolutions[displayIndex];
        Screen.SetResolution(size.x,size.y,fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
#endif
    }

    private void ApplyDisplay()
    {
        SetDisplay();
        PlayerPrefs.SetInt(DisplayKey,displayIndex);
        PlayerPrefs.SetInt(FullKey,fullscreen ? 1 : 0);
        PlayerPrefs.Save();
#if UNITY_EDITOR
        displayHint.text = "已保存偏好。编辑器保留 Game 视图尺寸。";
#else
        displayHint.text = "显示偏好已保存。";
#endif
    }

    // 确认框与其他窗口共用遮罩。点空白处或按 Esc 只关闭，不执行确认操作。
    internal void Confirm(string title,string text,string accept,Action action)
    {
        if (!confirmation)
        {
            confirmation = new GameObject("二次确认",typeof(RectTransform),typeof(Image));
            confirmation.transform.SetParent(Overlay,false);
            var panel = Kit.Window(confirmation,title,"日志",606,300);
            heading = panel.GetComponentInChildren<TMP_Text>(true);
            question = Kit.Label(panel,"",32,88,542,100,23,Ink,true);
            Kit.Button(panel,"取消",84,205,195,58,HuishanPanelKit.Quiet,Close);
            acceptText = Kit.Button(panel,accept,327,205,195,58,Rust,() =>
            {
                var callback = confirmed;
                confirmed = null;
                CloseImmediately();
                callback?.Invoke();
            }).GetComponentInChildren<TMP_Text>(true);
        }
        heading.text = title;
        question.text = text;
        acceptText.text = accept;
        confirmed = action;
        ShowPanel(confirmation);
    }
}
