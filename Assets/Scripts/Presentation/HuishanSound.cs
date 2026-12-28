using UnityEngine;

// 两条街景配乐交叉淡化。剧情起奏时让出声音，所有音源统一跟随设置里的主音量。
public sealed class HuishanSound : MonoBehaviour
{
    private static HuishanSound current;
    private AudioSource daylight, evening, effects;
    private HuishanStoryDirector story;
    private float lastTap;
    private AudioSource Track(string title)
    {
        var source=gameObject.AddComponent<AudioSource>();
        source.playOnAwake=false;
        source.spatialBlend=0;
        if(title!=null)
        {
            source.volume=0;
            source.loop=true;
            source.clip=Resources.Load<AudioClip>("夏日/声景/"+title);
            if(source.clip) source.Play();
        }
        return source;
    }

    private void Awake()
    {
        current=this;
        story=FindAnyObjectByType<HuishanStoryDirector>();
        daylight=Track("惠山晨曲");
        evening=Track("灯影入河");
        effects=Track(null);
    }

    private void Update()
    {
        float k=Mathf.SmoothStep(0,1,Mathf.InverseLerp(985,1080,HuishanSummerView.Minute));
        bool film=story && story.Performing;
        float level=film?0:.31f;
        float fade=Time.unscaledDeltaTime*(film?1.4f:.22f);
        daylight.volume=Mathf.MoveTowards(daylight.volume,level*(1-k),fade);
        evening.volume=Mathf.MoveTowards(evening.volume,level*k,fade);
    }

    internal static void Cue(string name,float volume=.6f)
    {
        if(!current) return;
        if(name=="轻点")
        {
            if(Time.unscaledTime-current.lastTap<.07f) return;
            current.lastTap=Time.unscaledTime;
        }
        var clip=Resources.Load<AudioClip>("夏日/声景/"+name);
        if(clip) current.effects.PlayOneShot(clip,volume);
    }

    private void OnDestroy()
    {
        if (current==this) current=null;
    }
}
