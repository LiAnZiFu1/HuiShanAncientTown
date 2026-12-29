using UnityEngine;

// 演出的单位是世界坐标。现有顾客、学徒与街坊只临时切换姿势，绝不改导航点、刚体或库存。
internal sealed partial class HuishanScenePlay
{
    private HuishanStreetShop shop;
    private Transform focus, cast, visitor, hero;
    private SpriteRenderer display, rack;
    private HuishanWalker performer, mother;
    private bool staging, upstairs;
    // 动作帧与「行人」使用相同的原点、像素密度及渲染器，切换时鞋底位置不变。
    private readonly Sprite[] poses = new Sprite[24];
    private Texture2D poseSheet;
    private float bowStart, tapStart;
    private bool playingMusic;
    private Vector3 origin, walkFrom, walkTo, propFrom, propTo, lookAt;
    private float walkStart, propStart, cameraBlend;
    private string action;
    private Sprite Pose(int index)
    {
        if (poses[index]) return poses[index];
        if (!poseSheet) poseSheet=Resources.Load<Texture2D>("夏日/演出动作");
        if (!poseSheet) return null;
        var rect=new Rect(index%8*32,poseSheet.height-(index/8+1)*40,32,40);
        return poses[index]=Sprite.Create(poseSheet,rect,Vector2.one*.5f,29,0,SpriteMeshType.FullRect);
    }

    internal void Meet(Transform actor) => focus = actor;

    internal Sprite Actor(string key)
    {
        if (actors.TryGetValue(key,out var sprite)) return sprite;
        var image = Resources.Load<Texture2D>("收摊/" + key);
        if (!image) return null;
        sprite = Sprite.Create(image,new Rect(0,0,image.width,image.height),Vector2.one*.5f,38,0,SpriteMeshType.FullRect);
        sprite.name = key;
        actors.Add(key,sprite);
        return sprite;
    }

    // 二楼平时没有可操纵的角色。用同一套主角步行动画从楼梯走到桌前。
    private void BeginScene()
    {
        staging = true;
        playingMusic = false;
        if (Recalling) return;
        upstairs = !shop.IsOuting && !shop.OpenForSales && !shop.InWorkshop;
        var room = FindAnyObjectByType<HuishanUpperFloor>().StoryRoom;
        origin = upstairs && room ? room.Frame.center : (Vector3)shop.VisualPosition;
        if (upstairs) focus=null;
        cast = new GameObject("剧情 · 临时人物与物件").transform;
        var host = shop.IsOuting ? shop.OutingArea.transform : room ? room.transform : shop.transform;
        cast.SetParent(host,false);
        cast.localScale = new Vector3(1f/host.lossyScale.x,1f/host.lossyScale.y,1);
        lookAt = focus ? (origin + focus.position)*.5f : origin;
        if (upstairs)
        {
            hero=Walker("店主",0,origin+new Vector3(-2.4f,-1.42f));
            walkFrom=hero.position;
            walkTo=origin+new Vector3(-.52f,.48f);
            walkStart=Time.unscaledTime;
            lookAt=origin+Vector3.up*.72f;
        }
    }

    private Transform Walker(string label,int row,Vector3 position)
    {
        var actor = new GameObject(label).transform;
        actor.SetParent(cast,false);
        actor.position=position;
        HuishanWalker.Dress(actor,row);
        return actor;
    }

    private SpriteRenderer Place(string label,string art,Vector3 point,float height,int order=22)
    {
        var item = new GameObject(label).AddComponent<SpriteRenderer>();
        item.transform.SetParent(cast,false);
        item.transform.position=point;
        item.sprite=Actor(art);
        item.sortingOrder=order;
        if(item.sprite) item.transform.localScale=Vector3.one*(height/item.sprite.bounds.size.y);
        return item;
    }

    // 剧情会暂停街上的队伍。只临时隐去演员身边及入场路径上重叠的游客，
    // 保留外围观众，不改变同行队形、路线和原有的淡入淡出透明度。
    private readonly System.Collections.Generic.List<SpriteRenderer> occludingTourists = new();

    private void ClearStage(Vector3 from, Vector3 to)
    {
        if (!shop.IsOuting) return;
        var zone = new Bounds(origin, Vector3.zero);
        zone.Encapsulate(from);
        zone.Encapsulate(to);
        zone.Expand(new Vector3(1.75f, 2.15f, 0f));
        foreach (var lane in shop.OutingArea.GetComponentsInChildren<HuishanStreetLife>())
        foreach (var tourist in lane.GetComponentsInChildren<HuishanWalker>())
        {
            var p = tourist.transform.position;
            if (p.x < zone.min.x || p.x > zone.max.x || p.y < zone.min.y || p.y > zone.max.y) continue;
            var sprite = tourist.GetComponentInChildren<SpriteRenderer>();
            if (!sprite || sprite.forceRenderingOff) continue;
            sprite.forceRenderingOff = true;
            occludingTourists.Add(sprite);
        }
    }

    private void BeginBeat(string id)
    {
        if(Recalling) return;
        if(upstairs && (id is "trial" or "sample" or "after" or "ready" or "order" or "end0" or "end1"))
        {
            var name = id=="trial" ? "程乐" : id.StartsWith("end") ? "顾晴" : "陆遥";
            if (hero && !visitor)
            {
                hero.position=origin+new Vector3(.74f,.32f);
                walkFrom=walkTo=hero.position;
            }
            if(visitor) Destroy(visitor.gameObject);
            visitor=Walker(name,HuishanWalker.Portrait(name),origin+new Vector3(-2.5f,-1.36f));
            walkFrom=visitor.position;
            walkTo=origin+new Vector3(-.74f,.32f);
            walkStart=Time.unscaledTime;
        }
        if(id=="practice" && focus) ClearStage(origin,focus.position);
        if(id=="bridge" || id=="listen")
        {
            float side=1f;
            if (!focus && shop.IsOuting && origin.x>shop.OutingArea.CameraPosition.x) side=-1f;
            if (focus && focus.position.x<origin.x) side=-1f;
            var at=focus ? focus.position : origin+Vector3.right*side*1.24f;
            performer=Performer("顾晴",at);
            propFrom=at+new Vector3(side*(id=="listen" ? 1.1f : .45f),-.18f);
            propTo=propFrom;
            ClearStage(at,propFrom+Vector3.right*side*(id=="bridge" ? .92f : 0));
            rack=Place("团扇架","扇架",propFrom,.77f,24);
            lookAt=(origin+at)*.5f;
        }
        if(id=="concert")
        {
            var at=focus ? focus.position : origin+Vector3.right;
            performer=Performer("陆遥",at);
            var side=origin.x>at.x ? -1f : 1f;
            propTo=at+new Vector3(side*1.38f,-.22f);
            propFrom=propTo+Vector3.right*side*1.5f;
            ClearStage(at,propFrom);
            mother=Walker("顾晴 · 赶来听琴",HuishanWalker.Portrait("顾晴"),propFrom).GetComponent<HuishanWalker>();
            mother.gameObject.SetActive(false);
            lookAt=(origin+at+propTo)/3f;
        }
        if (id=="signature" || id=="counter")
        {
            string name=id=="counter" ? "取扇的客人" : Partner;
            visitor=Walker(name,id=="counter" ? 8 : HuishanWalker.Portrait(name),origin);
            walkTo=id=="counter" ? shop.PickupPoint : origin+Vector3.right*1.19f;
            walkFrom=walkTo+(id=="counter" ? Vector3.left : Vector3.down)*1.35f;
            ClearStage(walkFrom,walkTo);
            visitor.position=walkFrom;
            walkStart=Time.unscaledTime;
            lookAt=(walkTo+origin)*.5f;
        }
    }

    // 已在街上的角色直接演，只有桥头等临时出场的人物才随演出创建和释放。
    private HuishanWalker Performer(string person,Vector3 at)
    {
        if (focus && focus.TryGetComponent<HuishanWalker>(out var actor)) return actor;
        return Walker(person,HuishanWalker.Portrait(person),at).GetComponent<HuishanWalker>();
    }

    private void Sound(string id,bool effects=false)
    {
        score.Stop();
        score.volume=effects ? HuishanFigurineMenu.EffectVolume : HuishanFigurineMenu.MusicVolume*.68f;
        score.clip=Resources.Load<AudioClip>("收摊/"+id);
        if(score.clip) score.Play();
    }

    private void Direct(string cue)
    {
        action=cue;
        if(cue=="取景" && focus)
            lookAt=Vector3.Lerp(origin,focus.position,.68f);
        if(cue=="比画" && focus) lookAt=focus.position;
        if(cue=="来电" && line==0) HuishanSound.Cue("轻点",.4f);
        if(cue=="挪架")
        {
            propStart=Time.unscaledTime;
            propTo=propFrom+Vector3.right*(propFrom.x>origin.x ? .92f : -.92f);
            HuishanSound.Cue("木扣");
        }
        if(cue=="运弓")
        {
            performer=Performer("陆遥",focus ? focus.position : origin+Vector3.right);
            Sound("隔岸");
        }
        if(cue=="敲拍" && !score.isPlaying)
        {
            tapStart=Time.unscaledTime;
            Sound("敲拍",true);
        }
        if(cue=="入座") { mother.gameObject.SetActive(true); propStart=Time.unscaledTime; }
        if(cue=="独奏") Sound("第一排夜曲");
        if(cue is "独奏" or "运弓")
        {
            bowStart=Time.unscaledTime;
            playingMusic=true;
        }
        else if(cue is "谢幕" or "收弓") playingMusic=false;

        string art = cue switch
        {
            "递猫" or "低头" => "看书猫",
            "望月" => "望月猫",
            "试样" => WaterBase ? "隔水听" : "第一排",
            "装盒" or "交件" or "碰头" => "礼盒",
            "拆盒" => Style==1 ? "隔水听" : "第一排",
            "留影" => "自画像",
            _ => null
        };
        if(art!=null)
        {
            if(display && display.sprite==Actor(art)) return;
            if(display) Destroy(display.gameObject);
            propFrom=lookAt+Vector3.down*.46f;
            propTo=lookAt+Vector3.down*.12f;
            propStart=Time.unscaledTime;
            display=Place("手里的物件",art,propFrom,.76f,26);
            HuishanSound.Cue("木扣",.36f);
        }
    }

    private static void Turn(Transform actor,Vector3 to)
    {
        if (actor && actor.TryGetComponent<HuishanWalker>(out var outfit)) outfit.Face(to);
    }

    private void LateUpdate()
    {
        if(!Playing || Recalling) return;
        float t=Time.unscaledTime-started;
        float u=Mathf.SmoothStep(0,1,(Time.unscaledTime-propStart)/.59f);
        if(visitor || hero)
        {
            var body=visitor ? visitor : hero;
            body.position=Vector3.Lerp(walkFrom,walkTo,Mathf.SmoothStep(0,1,(Time.unscaledTime-walkStart)/1.06f));
        }
        // 行走时继续用步行动画，停下后双方再转向对方。电话另一端不在房间里。
        var player=upstairs ? hero : shop.StoryPlayer;
        var other=focus ? focus : visitor;
        if(other)
        {
            Turn(player,other.position);
            if(!visitor || Time.unscaledTime-walkStart>=1.06f) Turn(other,player.position);
        }
        else if(performer) Turn(player,performer.transform.position);
        else if(hero && Time.unscaledTime-walkStart>=1.06f) Turn(hero,hero.position+Vector3.down);
        if(rack) rack.transform.position=Vector3.Lerp(propFrom,propTo,u);
        if(display) display.transform.position=Vector3.Lerp(propFrom,propTo,u);
        // 本脚本在行走逻辑之后执行。只覆写当前帧，结束后下一帧自然恢复行走。
        if(performer)
        {
            if (playingMusic)
                performer.ShowPose(Pose((int)((Time.unscaledTime-bowStart)*8)%8));
            else if(action is "收弓" or "谢幕" or "赴约" or "入座")
                performer.ShowPose(Pose(0));
            else if(action=="敲拍")
            {
                // 两短一长。换下一句对白时仍沿用同一次敲拍的起点。
                float dt=Time.unscaledTime-tapStart;
                float phase=dt<.29f ? dt : dt<.72f ? dt-.29f : dt-.72f;
                int frame=phase<.08f ? 4 : phase<.15f ? 3 : phase<.22f ? 1 : phase<.29f ? 2 : 0;
                performer.ShowPose(Pose(8+frame));
            }
            else if(action is "摆摊" or "挪架" or "望桥" or "回话")
                performer.ShowPose(Pose(13+(action=="挪架" ? Mathf.RoundToInt(2*Mathf.Sin(u*Mathf.PI)) : 0)));
        }
        if(mother && mother.gameObject.activeSelf)
        {
            mother.transform.position=Vector3.Lerp(propFrom,propTo,u);
            if(u>=1f)
            {
                int lift=action=="举扇" ? Mathf.Min(7,(int)(t*10)) :
                         action=="谢幕" ? Mathf.Max(0,7-(int)(t*9)) : 0;
                mother.ShowPose(Pose(16+lift));
            }
        }
    }

    // 在楼层控制器算好正常取景之后做短推镜。返回时使用原跟随位置与滚轮视宽。
    internal void Frame(Camera camera)
    {
        bool live=Playing && !Recalling;
        cameraBlend=Mathf.MoveTowards(cameraBlend,live ? 1 : 0,Time.unscaledDeltaTime*2.45f);
        if(cameraBlend<=0) return;
        float a=Mathf.SmoothStep(0,1,cameraBlend);
        float size=Mathf.Min(camera.orthographicSize,upstairs ? 3.95f : 2.72f);
        Vector3 target=lookAt+Vector3.down*size*.32f;
        target.z=camera.transform.position.z;
        camera.orthographicSize=Mathf.Lerp(camera.orthographicSize,size,a);
        camera.transform.position=Vector3.Lerp(camera.transform.position,target,a);
    }

    private void EndScene()
    {
        foreach (var sprite in occludingTourists)
            if (sprite) sprite.forceRenderingOff = false;
        occludingTourists.Clear();
        staging=false;
        if(score) score.Stop();
        if(cast) {cast.gameObject.SetActive(false);Destroy(cast.gameObject);}
        focus=hero=visitor=cast=null;
        performer=mother=null;
        rack=display=null;
    }
}
