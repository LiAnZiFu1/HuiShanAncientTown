using System.Collections.Generic;
using UnityEngine;

// 常驻在泥人铺主场景。两路配乐交叉淡化，水声和短音效独立，全部服从设置中的主音量。
public sealed class HuishanSound : MonoBehaviour
{
    private const string PlazaNight = "二泉映月";
    private const string PlazaScene = "惠山古镇阿炳雕像";
    private static HuishanSound current;
    private static readonly string[] Steps = { "青石步1", "青石步2", "青石步3", "青石步4" };
    private readonly Dictionary<string, AudioClip> clips = new();
    private readonly Dictionary<string, float> nextCue = new();
    private HuishanStreetShop shop;
    private HuishanSummerView view;
    private HuishanStreetDay day;
    private AudioSource music, outgoing, water, effects;
    private string track;
    private float stepDistance;
    private int stepIndex;
    private bool pendingClick;
    private int effectFrame = -1;
    private float clickVolume;

    private AudioClip Load(string title, bool optional = false)
    {
        if (!clips.TryGetValue(title, out var clip))
        {
            clip = Resources.Load<AudioClip>("夏日/声景/" + title);
            clips.Add(title, clip);
            if (!clip && !optional) Debug.LogWarning($"缺少声景资源：{title}", this);
        }
        return clip;
    }

    private AudioSource Channel(bool loop)
    {
        var source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0;
        source.loop = loop;
        source.volume = loop ? 0f : 1f;
        return source;
    }

    private void Awake()
    {
        current = this;
        day = FindAnyObjectByType<HuishanStreetDay>();
        shop = GetComponent<HuishanStreetShop>();
        view = GetComponent<HuishanSummerView>();
        music = Channel(true);
        outgoing = Channel(true);
        water = Channel(true);
        effects = Channel(false);
    }

    private string SelectTrack(float river)
    {
        if (day && day.AtTitle) return "灯影入河";
        if (shop.InWorkshop) return "掌心春";
        if (shop.OpenForSales) return "小铺开门";
        if (HuishanSummerView.Minute >= 18 * 60)
        {
            // 广场夜曲从 Resources/夏日/声景/二泉映月 加载，文件扩展名由 Unity 处理。
            // 未放入录音时沿用原夜曲，避免进广场后静音。加载结果与其他曲目一起缓存。
            var area = shop.OutingArea;
            if (area && area.gameObject.scene.name == PlazaScene && Load(PlazaNight, optional: true))
                return PlazaNight;
            return "灯影入河";
        }
        // 同一街区只选一次曲风。水声随距离变化，走近又走远不会反复切歌。
        if (shop.IsOuting && river >= 0f) return "桥下听水";
        return "惠山晨曲";
    }

    private void SwitchTrack(string title)
    {
        if (title == track) return;
        track = title;
        // 刚离开又回到同一房间时，直接把仍在淡出的曲子推回来。
        var clip = Load(title);
        if (outgoing.clip == clip || music.volume >= outgoing.volume)
            (music, outgoing) = (outgoing, music);
        if (music.clip != clip)
        {
            music.Stop();
            music.volume = 0f;
            music.clip = clip;
        }
    }

    private static void Fade(AudioSource source, float target, float speed)
    {
        source.volume = Mathf.MoveTowards(source.volume, target, speed * Time.unscaledDeltaTime);
        if (target == 0f && source.volume == 0f && source.isPlaying) source.Stop();
    }

    // 试听使用独立音源。暂停原声道而不换掉 clip，离开后从之前的进度继续淡入淡出。
    internal string CurrentTrack => track;
    private bool listening;

    internal void SetListening(bool active)
    {
        if (active == listening) return;
        listening = active;
        if (active)
        {
            music.Pause();
            outgoing.Pause();
            water.Pause();
        }
        else
        {
            music.UnPause();
            outgoing.UnPause();
            water.UnPause();
        }
    }

    private void Update()
    {
        effects.volume = HuishanFigurineMenu.EffectVolume;
        if (listening) return;
        bool acting = shop.Performing;
        float river = shop.IsOuting ? view.RiverLevel(shop.OutingArea, shop.Position) : -1f;
        SwitchTrack(SelectTrack(river));
        if (music.clip && !music.isPlaying && HuishanFigurineMenu.MusicVolume > 0f) music.Play();

        float gain = track == "小铺开门" ? .39f : .32f;
        if (shop.StoryPaused) gain *= .55f;
        float speed = acting ? 1.5f : .24f;
        if (HuishanFigurineMenu.MusicVolume <= 0f) music.volume = outgoing.volume = 0f;
        Fade(music, (acting ? .36f : 1f) * gain * HuishanFigurineMenu.MusicVolume, speed);
        Fade(outgoing, 0f, speed);

        float waterLevel = Mathf.Max(0f, river) * (shop.StoryPaused ? .10f : .22f);
        waterLevel *= HuishanFigurineMenu.AmbienceVolume;
        if (waterLevel > 0f && !water.isPlaying)
        {
            water.clip = Load("河埠轻浪");
            if (water.clip) water.Play();
        }
        Fade(water, waterLevel, acting ? 1f : .32f);
        if (!shop.IsOuting) stepDistance = 0f;
    }

    // 来自上一帧物理移动的实际距离。忽略传送和碰撞造成的微小位移。
    internal static void Walk(float distance)
    {
        if (!current || distance < .001f || distance > .6f) return;
        current.stepDistance += distance;
        if (current.stepDistance < 1.45f) return;
        current.stepDistance -= 1.45f;
        Cue(Steps[current.stepIndex], .22f);
        current.stepIndex = (current.stepIndex + 1) % Steps.Length;
    }

    internal static void Cue(string name, float volume = .6f, float cooldown = .08f)
    {
        if (!current) return;
        float now = Time.unscaledTime;
        if (current.nextCue.TryGetValue(name, out float next) && now < next) return;
        current.nextCue[name] = now + cooldown;
        // 通用按钮点击留到帧尾。若这次点击已经触发翻牌、扫码等专属声音，只放专属声音。
        if (name == "轻点")
        {
            current.pendingClick = true;
            current.clickVolume = volume;
            return;
        }
        current.pendingClick = false;
        current.effectFrame = Time.frameCount;
        current.PlayEffect(name, volume);
    }

    private void LateUpdate()
    {
        if (!pendingClick) return;
        pendingClick = false;
        if (effectFrame != Time.frameCount) PlayEffect("轻点", clickVolume);
    }

    private void PlayEffect(string name, float volume)
    {
        var clip = Load(name);
        if (clip) effects.PlayOneShot(clip, volume);
    }

    private void OnDestroy()
    {
        if (current == this) current = null;
    }
}
