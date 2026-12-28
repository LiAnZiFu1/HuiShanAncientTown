using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering.Universal;

// 昼夜图层与原场景精灵共用变换。换场时仅初始化新分区，动态调整时只改颜色。
public sealed class HuishanSummerView : MonoBehaviour
{
    private readonly List<(SpriteRenderer surface, SpriteRenderer glow, bool window)> lights = new();
    private readonly Dictionary<string,Sprite> cache = new();
    private Material unlit;
    private readonly List<(SpriteRenderer surface, Light2D lamp)> lamps=new();
    private Camera lens;
    private Transform landscape;
    private SpriteRenderer daylightBackdrop;
    private readonly List<(Transform hull, Transform foam, Vector3 center, float reach)> boats=new();
    private HuishanStreetLayout streets;
    private readonly List<(SpriteRenderer patch, Vector3 anchor, float phase)> ripples = new();
    private float sun;
    internal static int Minute { get; private set; } = 480;
    internal static void Clock(int time) => Minute=time;

    private void Start()
    {
        // 使用 URP 2D 的精灵材质，保持灯光遮罩与店招像素对齐。
        unlit=new Material(Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default"));
        shop = FindAnyObjectByType<HuishanStreetShop>();
        streets = HuishanStreetLayout.Load();
        lens=Camera.main;
        if(lens)
        {
            landscape=Decoration(lens.transform,"窗外远山",Vector3.forward*15,1,-250).transform;
            daylightBackdrop=Decoration(landscape,"日间远山",Vector3.zero,1,-249);
        }
        for(int i=0;i<SceneManager.sceneCount;i++) Attach(SceneManager.GetSceneAt(i));
        SceneManager.sceneLoaded+=Loaded;
        SceneManager.sceneUnloaded+=Unloaded;
    }

    private void Loaded(Scene scene,LoadSceneMode mode) => Attach(scene);
    private void Unloaded(Scene scene)
    {
        foreground.RemoveAll(item => !item.sprite);
        lights.RemoveAll(item => !item.surface || !item.glow);
        ripples.RemoveAll(r => !r.patch);
        boats.RemoveAll(boat=>!boat.hull);
        lamps.RemoveAll(item => !item.surface || !item.lamp);
    }

    private SpriteRenderer Decoration(Transform parent,string id,Vector3 position,float ppu,int order)
    {
        if(!cache.TryGetValue(id,out var model))
        {
            var t=Resources.Load<Texture2D>("夏日/"+id);
            model=Sprite.Create(t,new Rect(0,0,t.width,t.height),Vector2.one*.5f,ppu,0,SpriteMeshType.FullRect);
            cache.Add(id,model);
        }
        var go=new GameObject(id);
        go.transform.SetParent(parent,false);
        go.transform.localPosition=position;
        var r=go.AddComponent<SpriteRenderer>();
        r.sprite=model;
        r.sortingOrder=order;
        r.sharedMaterial=unlit;
        return r;
    }

    // 点光源照亮走过的角色和石板，窗格自发光层只负责灯芯和水中倒影。
    private void Lamp(SpriteRenderer source,Vector3 world,float radius)
    {
        var go=new GameObject("沿街暖光");
        go.transform.SetParent(source.transform,false);
        go.transform.position=world;
        var lamp=go.AddComponent<Light2D>();
        lamp.lightType=Light2D.LightType.Point;
        lamp.pointLightOuterRadius=radius;
        lamp.pointLightInnerRadius=.19f;
        lamp.color=new Color32(255,164,80,255);
        lamp.intensity=0;
        lamp.falloffIntensity=.68f;
        lamps.Add((source,lamp));
    }

    private readonly List<(SpriteRenderer sprite, Vector3 feet)> foreground = new();
    private HuishanStreetShop shop;

    // 临镜头的树冠遮住后方路人，玩家靠近时逐渐变淡。远侧的树和摊位保持在人物背后。
    private void UpdateForeground()
    {
        if (!shop) return;
        var player = shop.VisualPosition;
        foreach (var item in foreground)
        {
            var prop = item.sprite;
            if (!prop) continue;
            Vector2 delta = player - (Vector2)item.feet;
            float halfWidth = prop.sprite.bounds.extents.x;
            float gap = Mathf.Max(Mathf.Abs(delta.x) - halfWidth,
                Mathf.Max(-delta.y, delta.y - prop.sprite.bounds.size.y + .24f));
            float opacity = Mathf.Lerp(.32f, 1f, Mathf.InverseLerp(-.06f, .45f, gap));
            prop.color = new Color(1, 1, 1, Mathf.MoveTowards(prop.color.a, opacity, Time.deltaTime * 5f));
        }
    }

    // 街景子节点在场景卸载时一起移除。只在独立桥面生成过桥人流。
    // 树冠超出道路矩形的部分仍完整保留。
    private void DressRoad(SpriteRenderer road, HuishanStreetLayout.Road plan)
    {
        if (plan.road == "宝善桥" && road.gameObject.scene.name != "惠山古镇宝善桥") return;
        var b = road.bounds;
        var axis = plan.vertical ? Vector3.up : Vector3.right;
        var normal = plan.vertical ? Vector3.right : Vector3.up;
        float span = plan.vertical ? b.size.y : b.size.x;
        var origin = b.center - axis * (span * .5f);
        var group = new GameObject("沿街陈设与游人").transform;
        group.SetParent(road.transform, false);
        var scale = road.transform.lossyScale;
        group.localScale = new Vector3(1 / scale.x, 1 / scale.y, 1);
        int seed = Mathf.RoundToInt(b.center.x * 31 + b.center.y * 17);
        HuishanStreetLife.Populate(group, plan, origin, axis, normal, span, seed, shop);
        foreach (var item in plan.props)
        {
            string art = item.art;
            bool stall = art.EndsWith("摊");
            Vector3 feet = origin + axis * item.along + normal * item.across;
            var prop = Decoration(group, "街景/" + art, Vector3.zero, 30, 10);
            prop.name = art;
            prop.sharedMaterial = road.sharedMaterial;
            prop.sortingLayerID = road.sortingLayerID;
            prop.transform.position = feet + Vector3.up * (prop.sprite.bounds.extents.y - .14f);
            if (!plan.vertical && item.across < 0f)
            {
                // 14、15 留给近景与灯影，玩家固定在 16，普通游客在 12、13。
                prop.sortingOrder = 14;
                foreground.Add((prop, feet));
            }
            if (stall || art == "河灯" || art == "灯树")
            {
                AddLight(prop, "夜灯/" + art, false);
                Lamp(prop, feet + Vector3.up * .78f, stall ? 2.2f : 1.65f);
            }
            if (stall)
            {
                HuishanNeighbor.Bind(prop.transform, art, false, feet - prop.transform.position);
                // 只让摊车底座占地。篷布和招牌没有碰撞，路口及任务站位保持畅通。
                var baseCollider = prop.gameObject.AddComponent<BoxCollider2D>();
                baseCollider.size = new Vector2(1.82f, .36f);
                baseCollider.offset = new Vector2(0, .22f - prop.sprite.bounds.extents.y);
            }
        }
    }

    private void Attach(Scene scene)
    {
        if(!scene.isLoaded) return;
        foreach(var root in scene.GetRootGameObjects())
        foreach(var sprite in root.GetComponentsInChildren<SpriteRenderer>(true))
        {
            if(!sprite.sprite || !sprite.enabled) continue;
            string key=sprite.sprite.name;
            if(sprite.name=="当前工序站位")
            {
                var size=sprite.bounds.size;
                var marker=Decoration(sprite.transform,"工序提示",Vector3.zero,32,8);
                marker.transform.localScale=new Vector3(size.x/sprite.transform.lossyScale.x,size.y/sprite.transform.lossyScale.y*1.77f,1);
                sprite.enabled=false;
                continue;
            }
            var b=sprite.bounds;
            var plan = streets?.Find(key);
            if (plan != null) DressRoad(sprite, plan);
            if (key is "东岸滨河步道" or "西岸滨河步道") continue;
            // 以小片碎波表现闪动的水面，保留桥面、桥栏和游船各自的层级。
            if (key is "惠山浜" or "拱桥下的惠山浜" or "西岸河浜" or "园外河浜")
            {
                for (int i = 0; i < b.size.x / 3; i++)
                {
                    float x = b.min.x + 1.4f + i * 3f;
                    if (x > b.max.x - 1f) break;
                    float y = b.center.y + ((i * 5) % 9 - 4) * .95f;
                    var patch = Decoration(sprite.transform, "碎波", Vector3.zero, 24, -10);
                    patch.transform.localScale = new Vector3(1 / sprite.transform.lossyScale.x,
                        1 / sprite.transform.lossyScale.y, 1);
                    ripples.Add((patch, new Vector3(x, y, 0), i * 2.38f));
                }
            }
            if(key is "惠山浜" or "拱桥下的惠山浜" or "西岸河浜")
            {
                // 画舫在桥下经过。船、尾波、倒影都排在石桥下方，避免挡住桥上的角色。
                var hull=Decoration(sprite.transform,"游船",Vector3.zero,24,-6);
                var foam=Decoration(sprite.transform,"涟漪",Vector3.zero,24,-7);
                boats.Add((hull.transform,foam.transform,b.center,b.extents.x+2.4f));
            }
            if(key=="宝善桥")
            {
                foreach(float x in new[]{-2.75f,2.75f})
                foreach(float y in new[]{-4.55f,0,4.55f})
                {
                    Vector3 foot=b.center+new Vector3(x,y,0);
                    var post=Decoration(sprite.transform,"巷灯",sprite.transform.InverseTransformPoint(foot+Vector3.up*.53f),34,8);
                    post.transform.localScale=new Vector3(1/sprite.transform.lossyScale.x,1/sprite.transform.lossyScale.y,1);
                    Lamp(sprite,foot+Vector3.up*.55f,2.75f);
                }
            }
            if(key is "收银台" or "彩绘台" or "制作台" or "电脑" or "床" or "陈列桌" or "书桌")
                Lamp(sprite,b.center,3.8f);
            if(key is "东岸老字号" or "惠山泥人铺" or "惠山手作街" or "沿河茶肆" or "水巷小吃" or "西岸连排店" or "范文正公祠"
              or "北段茶楼" or "南段铺面" or "小花铺" or "转角铺面" or "上河塘书肆" or "下河塘茶铺" or "惠山小馆" or "古镇书坊"
              or "映月里商厦" or "甜品店" or "咖啡馆" or "文创商店" or "联街北拱廊" or "联街南铺面" or "阿炳雕塑" or "寄畅园")
            {
                HuishanNeighbor.AtDoors(sprite);
                int count=Mathf.Max(1,Mathf.RoundToInt(b.size.x/4.2f));
                for(int i=0;i<count;i++)
                    Lamp(sprite,new Vector3(b.min.x+b.size.x*(i+.5f)/count,b.min.y+.5f,0),3.35f);
            }
            if(key=="占位色块" || key=="陈列木托") continue;
            AddLight(sprite,"夜灯/"+key,false);
            if(key.EndsWith("地板")) AddLight(sprite,key+"窗光",true);
        }
    }

    private void AddLight(SpriteRenderer source,string path,bool window)
    {
        if(!cache.TryGetValue(path,out var model))
        {
            var t=Resources.Load<Texture2D>("夏日/"+path);
            if(!t) return;
            model=Sprite.Create(t,new Rect(0,0,t.width,t.height),new Vector2(.5f,.5f),source.sprite.pixelsPerUnit,0,SpriteMeshType.FullRect);
            cache.Add(path,model);
        }
        var go=new GameObject(window?"窗棂日光":"檐灯与灯影");
        go.transform.SetParent(source.transform,false);
        var glow=go.AddComponent<SpriteRenderer>();
        glow.sprite=model;
        glow.sharedMaterial=unlit;
        glow.sortingLayerID=source.sortingLayerID;
        glow.sortingOrder=source.sortingOrder+1;
        glow.forceRenderingOff=source.forceRenderingOff;
        lights.Add((source,glow,window));
    }

    private void LateUpdate()
    {
        UpdateForeground();
        float night=HuishanDaylight.LanternStrength;
        if(landscape)
        {
            float span=2*lens.orthographicSize;
            float factor=Mathf.Max(span*lens.aspect/840f,span/320f);
            landscape.localScale=new Vector3(factor,factor,1);
            daylightBackdrop.color=new Color(1,1,1,1-night);
        }
        foreach (var r in ripples)
        {
            if (!r.patch) continue;
            float wave = Time.time * .8f + r.phase;
            float offset = Mathf.Round(Mathf.Sin(wave) * 7f) / 24f;
            r.patch.transform.position = r.anchor + Vector3.right * offset;
            r.patch.color = new Color(1, 1, 1, (.26f + .22f * Mathf.Cos(wave * 2)) * (1 - night * .62f));
        }
        foreach(var boat in boats)
        {
            if(!boat.hull) continue;
            float time=Time.time;
            float x=Mathf.Repeat(time*.92f+boat.reach-4.8f,2*boat.reach)-boat.reach;
            var pos=boat.center+new Vector3(x,.5f+Mathf.Round(Mathf.Sin(time*1.7f)*2)/24f,0);
            boat.hull.position=pos;
            boat.foam.position=pos+new Vector3(-2.3f+Mathf.Sin(time*3)*.08f,-.55f,0);
        }
        foreach(var item in lamps)
        {
            if(!item.lamp || !item.surface) continue;
            item.lamp.enabled=night>.01f && !item.surface.forceRenderingOff;
            if(item.lamp.enabled) item.lamp.intensity=night*1.12f;
        }
        sun=Mathf.InverseLerp(480,1080,Minute);
        foreach(var item in lights)
        {
            if(!item.surface || !item.glow) continue;
            item.glow.forceRenderingOff=item.surface.forceRenderingOff;
            float strength=item.window? (1-night)*.92f : night*(.94f+.05f*Mathf.Sin(Time.time*1.65f));
            item.glow.color=new Color(1,1,1,strength * item.surface.color.a);
            if(item.window) item.glow.transform.localPosition=Vector3.left*(sun*2.4f);
        }
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded-=Loaded;
        SceneManager.sceneUnloaded-=Unloaded;
        foreach(var sprite in cache.Values) if(sprite) Destroy(sprite);
        if(landscape) Destroy(landscape.gameObject);
        if(unlit) Destroy(unlit);
    }
}
