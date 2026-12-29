using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static HuishanShopWidgets;

// 只借用游戏已有录音。场景与剧情使用不同资源目录，按曲目加载，避免打开设置就解码整张曲单。
public sealed class HuishanMusicRoom : MonoBehaviour
{
    private readonly struct Song
    {
        internal readonly string title, scene, art, path;
        internal readonly float gain;

        internal Song(string title, string scene, string art, float gain = .32f, bool story = false)
        {
            this.title = title;
            this.scene = scene;
            this.art = art;
            this.gain = gain;
            path = (story ? "收摊/" : "夏日/声景/") + title;
        }
    }

    private static readonly Song[] Songs =
    {
        new("惠山晨曲", "清晨 · 古镇街巷", "日间远山"),
        new("小铺开门", "营业 · 泥人铺", "铺内一角", .39f),
        new("掌心春", "制作 · 后台作坊", "铺内一角"),
        new("桥下听水", "漫步 · 沿河小径", "日间远山"),
        new("灯影入河", "夜游 · 古镇灯火", "运河夜市"),
        new("二泉映月", "夜晚 · 阿炳广场", "窗外远山"),
        new("隔岸", "剧情 · 广场试音", "乐台", .68f, true),
        new("敲拍", "剧情片段 · 摊前的木匣", "运河夜市", .68f, true),
        new("第一排夜曲", "剧情 · 第一排", "乐台", .68f, true)
    };

    private HuishanSound sound;
    private AudioSource player;
    private HuishanPanelKit ui;
    private readonly Button[] rows = new Button[Songs.Length];
    private TMP_Text title, subtitle, clock, playLabel, modeLabel, percent;
    private Image cover;
    private Slider seek, volume, settingsVolume;
    private int index = -1, second = -1;
    private bool paused, started, changedVolume;
    private float pausedAt;

    internal void Build(HuishanPanelKit kit, HuishanSound sound, Slider music, Action back)
    {
        this.sound = sound;
        ui = kit;
        settingsVolume = music;
        player = gameObject.AddComponent<AudioSource>();
        player.playOnAwake = false;
        player.spatialBlend = 0;

        var panel = ui.Window(gameObject,"配乐欣赏","巷灯",880,604);
        ui.Button(panel,"返回设置",708,16,138,44,Jade,back);
        var list = ui.Card(panel,"曲目单",28,95,328,473);
        for (int i = 0; i < Songs.Length; i++)
        {
            int row = i;
            var button = ui.Button(list,"",9,10+51*i,310,46,Rice,() => Select(row));
            button.name = "试听 · " + Songs[i].title;
            ui.Label(button.transform,(i+1).ToString("00"),4,0,62,46,19,Rust,true);
            ui.Label(button.transform,Songs[i].title,72,0,220,46,23,Ink);
            rows[i] = button;
        }

        var card = ui.Card(panel,"唱片",374,95,478,473);
        cover = ui.Picture(card,Songs[0].art,23,18,432,184);
        cover.name = "曲目插画";
        title = ui.Label(card,"",23,210,286,44,29,Ink);
        subtitle = ui.Label(card,"",23,254,432,32,20,HuishanPanelKit.Quiet);
        modeLabel = ui.Button(card,"顺序循环",325,216,130,40,HuishanPanelKit.Quiet,() =>
        {
            player.loop = !player.loop;
            modeLabel.text = player.loop ? "单曲循环" : "顺序循环";
        }).GetComponentInChildren<TMP_Text>(true);
        seek = Bar(card,"播放进度",23,292,432,Seek);
        clock = ui.Label(card,"",23,320,432,32,19,Ink,true);
        ui.Button(card,"上一曲",23,360,128,50,Ink,() => Select(index-1));
        playLabel = ui.Button(card,"暂停",164,360,150,50,Jade,Toggle)
            .GetComponentInChildren<TMP_Text>(true);
        ui.Button(card,"下一曲",327,360,128,50,Ink,() => Select(index+1));

        // 通过设置页的音乐滑块写入，和原来的即时音量、百分比及存储共用同一条回调。
        ui.Label(card,"音乐",23,420,62,38,20,Ink);
        volume = Bar(card,"音乐音量",88,423,284,v =>
        {
            settingsVolume.value = v;
            changedVolume = true;
            ApplyVolume();
        });
        percent = ui.Label(card,"",376,420,78,38,19,Ink,true);
    }

    // 滑条的透明点击范围高于可见轨道，小窗口中也方便点选与拖动。
    private Slider Bar(Transform parent,string name,int x,int y,int w,Action<float> change)
    {
        var hit = ui.Box(parent,name,x,y,w,32,Color.clear);
        hit.raycastTarget = true;
        var bar = hit.gameObject.AddComponent<Slider>();
        var line = ui.Box(hit.transform,"底槽",6,12,w-12,8,HuishanPanelKit.Sand);
        var fill = ui.Box(line.transform,"进度",0,0,0,0,Jade).rectTransform;
        var handle = ui.Box(line.transform,"滑块",0,0,12,12,Rust).rectTransform;
        fill.pivot = handle.pivot = Vector2.one*.5f;
        bar.fillRect = fill;
        bar.handleRect = handle;
        bar.transition = Selectable.Transition.None;
        bar.onValueChanged.AddListener(v => change(v));
        return bar;
    }

    private void OnEnable()
    {
        sound.SetListening(true);
        volume.SetValueWithoutNotify(settingsVolume.value);
        // 首次进入默认试听所在场景，之后记住本次游戏上次听的曲目。
        if (index < 0) index = Mathf.Max(0,Array.FindIndex(Songs,s => s.title == sound.CurrentTrack));
        Select(index);
    }

    private void OnDisable()
    {
        if (player)
        {
            player.Stop();
            player.clip = null;
        }
        if (sound) sound.SetListening(false);
        if (changedVolume) PlayerPrefs.Save();
        changedVolume = false;
    }

    private void Select(int next)
    {
        index = (next + Songs.Length) % Songs.Length;
        var song = Songs[index];
        for (int i = 0; i < rows.Length; i++)
        {
            bool selected = i == index;
            rows[i].image.color = selected ? Jade : Rice;
            var labels = rows[i].GetComponentsInChildren<TMP_Text>(true);
            labels[0].color = selected ? Amber : Rust;
            labels[1].color = selected ? Rice : Ink;
        }

        title.text = song.title;
        cover.sprite = ui.Art(song.art);
        player.Stop();
        player.clip = Resources.Load<AudioClip>(song.path);
        paused = started = false;
        second = -1;
        seek.SetValueWithoutNotify(0);
        seek.interactable = player.clip;
        ApplyVolume();
        if (!player.clip)
        {
            playLabel.text = "重试";
            clock.text = "--:--";
            subtitle.text = "未找到录音，请选择其他曲目";
            return;
        }
        playLabel.text = "暂停";
        player.Play();
        started = player.isPlaying;
        Progress(0f);
    }

    private void ApplyVolume()
    {
        float level = HuishanFigurineMenu.MusicVolume;
        player.volume = Songs[index].gain * level;
        percent.text = $"{Mathf.RoundToInt(level*100)}%";
        subtitle.text = AudioListener.volume <= 0 ? "总音量已静音，请返回设置调整" :
            level <= 0 ? "音乐已静音，请调整下方音量" : Songs[index].scene;
    }

    private void Toggle()
    {
        if (!player.clip) { Select(index); return; }
        paused = !paused;
        if (paused)
        {
            pausedAt = player.time;
            player.Pause();
        }
        else
        {
            player.UnPause();
            player.time = pausedAt;
        }
        playLabel.text = paused ? "继续" : "暂停";
    }

    private void Seek(float value)
    {
        if (!player.clip) return;
        float position = Mathf.Clamp(value * player.clip.length,0,player.clip.length-.01f);
        if (paused) pausedAt = position;
        else player.time = position;
        Progress(position);
    }

    private static string Stamp(int seconds) => $"{seconds/60:00}:{seconds%60:00}";

    private void Progress(float position)
    {
        seek.SetValueWithoutNotify(position / player.clip.length);
        int now = Mathf.FloorToInt(position);
        if (now == second) return;
        second = now;
        clock.text = Stamp(now) + "  /  " + Stamp(Mathf.CeilToInt(player.clip.length));
    }

    private void Update()
    {
        if (paused || !player.clip) return;
        if (player.isPlaying)
        {
            started = true;
            Progress(player.time);
        }
        // 只有音源确实开始过才判定为播完，避免浏览器尚在加载时连续跳曲。
        else if (started && !AudioListener.pause)
            Select(player.loop ? index : index+1);
    }
}
