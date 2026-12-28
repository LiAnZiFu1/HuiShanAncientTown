using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// 人物以原生像素帧换姿势，背景和前景分别移动。演出不更改探索摄像机的位置与缩放。
internal sealed partial class HuishanSummerFilm
{
    private readonly Dictionary<string, Texture2D> atlas = new Dictionary<string, Texture2D>();
    private RawImage back, boat, left, right, audience, product, prop, rack, table;
    private readonly Image[] specks = new Image[32];
    private bool riverside, playingBow, closeUp;
    private float scoreStart;
    private RawImage keyLight, fillLight;

    private Texture2D Art(string key)
    {
        if (!atlas.TryGetValue(key,out var texture))
        {
            texture = Resources.Load<Texture2D>("夏日/"+key) ?? Resources.Load<Texture2D>("收摊/"+key);
            texture.filterMode=FilterMode.Point;
            atlas.Add(key,texture);
        }
        return texture;
    }

    internal Sprite Actor(string person)
    {
        if (!actors.TryGetValue(person,out var result))
        {
            var tx=Art(person);
            result=Sprite.Create(tx,new Rect(0,0,tx.width,tx.height),new Vector2(.5f,.5f),38);
            result.name=person;
            actors.Add(person,result);
        }
        return result;
    }

    private RawImage Layer(string label)
    {
        var layer=Rect(screen,label,0,0,1,1).gameObject.AddComponent<RawImage>();
        layer.raycastTarget=false;
        return layer;
    }

    private void BuildArt()
    {
        back=Layer("远景");
        keyLight=Layer("左追光");
        fillLight=Layer("右追光");
        boat=Layer("画舫");
        prop=Layer("道具");
        left=Layer("琴手");
        right=Layer("街坊");
        audience=Layer("前排观众");
        product=Layer("泥人底座");
        table=Layer("市集案台");
        rack=Layer("团扇架");
        for(int i=0;i<specks.Length;i++) specks[i]=Box(screen,"浮光",0,0,4,4,Apricot);
    }

    private void Place(RawImage image, string key, float x, float y, float scale=1)
    {
        var texture=Art(key);
        image.enabled=true;
        image.texture=texture;
        image.rectTransform.sizeDelta=new Vector2(texture.width,texture.height)*3*scale;
        image.rectTransform.anchoredPosition=new Vector2(x,-y);
        image.color=Color.white;
    }

    private void SetArt()
    {
        foreach(var l in new[]{boat,prop,left,right,product,audience,rack,table,keyLight,fillLight}) l.enabled=false;
        playingBow=shot is "台" or "奏" or "终" or "合" or "谢";
        riverside=shot is "水" or "摊" or "架" or "拍";
        closeUp=shot is "拍" or "架";
        Place(back,riverside?"运河夜市":shot.StartsWith("园")?"园林":playingBow||shot=="台空"?"乐台":"铺内一角",0,-24);
        if(playingBow||shot=="台空")
        {
            Place(keyLight,"追光",-272,33);
            Place(fillLight,"追光",264,33);
        }
        if(riverside) Place(boat,"画舫",-235,90,.9f);
        if(shot=="水") PlayScore("隔岸");
        if(shot=="台空") Place(prop,"空椅",85,30,1.2f);
        if(shot=="铺遥"||shot=="园遥") Place(left,"遥0",205,29,1.08f);
        if(shot=="铺孙"||shot=="铺程") Place(right,shot.Substring(1)+"0",-170,34,1.09f);
        if(shot=="摊"||closeUp) Place(right,"顾0",closeUp?20:270,closeUp?10:41,closeUp?1.2f:1);
        if (shot=="摊" || closeUp)
        {
            Place(table,"案台",0,247,1.06f);
            Place(rack,"扇架",10,76,.88f);
        }
        if(shot=="拍") PlayScore("敲拍");
        if(playingBow)
        {
            Place(left,"遥0",shot=="合"?-80:0,6,1);
            if(shot=="终") PlayScore("第一排夜曲");
            if(shot=="奏") PlayScore("隔岸");
            if(shot=="合"||shot=="谢")
            {
                Place(right,"顾0",313,122,.8f);
                Place(audience,"听众",-80,231,2.83f);
            }
        }
        // 回信的物件独立入镜，交付后重温也沿用玩家当初选的眼神。
        if(shot is "猫高" or "猫低" or "盒")
        {
            string item = shot == "猫高" ? "望月猫" : shot == "猫低" ? "看书猫" : "礼盒";
            Place(product,item,0,12,1.35f);
        }
        if(shot=="样")
        {
            Place(left,"隔水听",-289,0,1.12f);
            Place(right,"第一排",289,0,1.12f);
        }
        if(shot=="品"||shot=="橱")
        {
            if(WaterBase)Place(back,"水岸",0,-24);
            if(shot=="橱") Place(product,"自画像",0,4,1.95f);
            else Place(product,Style==2?"第一排":"隔水听",0,4,1.5f);
            if(shot=="橱")
            {
                Place(left,"遥0",-400,52,.78f);
                Place(right,"顾0",400,52,.78f);
            }
        }
    }

    private void PlayScore(string key)
    {
        music.clip=Resources.Load<AudioClip>("收摊/"+key);
        scoreStart=Time.unscaledTime;
        music.Play();
    }

    private void Animate(float t)
    {
        float push=1-Mathf.Exp(-.6f*t);
        opacity.alpha=Mathf.SmoothStep(.32f,1,t/.32f);
        back.rectTransform.localScale=Vector3.one*(1.035f+push*.045f);
        back.rectTransform.anchoredPosition=new Vector2((push-.4f)*28,-24);
        // 追光从两侧缓慢合拢，跟随运弓节拍。字幕和观众层保持固定。
        if(keyLight.enabled)
        {
            float angle=16+6*Mathf.Sin((Time.unscaledTime-scoreStart)*.74f);
            keyLight.rectTransform.localRotation=Quaternion.Euler(0,0,angle);
            fillLight.rectTransform.localRotation=Quaternion.Euler(0,0,-angle);
        }
        if(boat.enabled)
            boat.rectTransform.anchoredPosition=new Vector2(-350+Mathf.Repeat(t*19,1110),-103+Mathf.Round(Mathf.Sin(t*2)*3));
        float beat=(Time.unscaledTime-scoreStart-.42f)/.42f;
        if(playingBow)
        {
            int pose = shot=="谢"?0:Mathf.FloorToInt(Mathf.Repeat(beat*2,4));
            left.texture=Art("遥"+pose);
            left.rectTransform.localRotation=Quaternion.Euler(0,0,Mathf.Sin(t*2.6f)*1.45f);
        }
        else left.rectTransform.localRotation=Quaternion.identity;
        if(rack.enabled)
        {
            float x=shot=="摊" ? Mathf.Lerp(90,-125,Mathf.SmoothStep(0,1,(t-.4f)/1.25f)) : -336;
            rack.rectTransform.anchoredPosition=new Vector2(x,-96);
        }
        if(shot=="拍")
        {
            // 音频也用相同的 420 毫秒拍长，静音时仍能看到三次落指。
            float tick=beat;
            right.texture=Art(tick<-.4f||tick>2.5f?"顾0":Mathf.Repeat(tick,1)>.48f?"顾1":"顾3");
        }
        if(shot=="合"||shot=="谢")
        {
            float lift=shot=="谢"?1:Mathf.SmoothStep(0,1,(t-.65f)/1.4f);
            right.texture=Art("顾"+(4+Mathf.RoundToInt(4*lift)));
            right.rectTransform.anchoredPosition=new Vector2(313,-127+lift*46);
        }
        if(product.enabled)product.rectTransform.localScale=Vector3.one*(.94f+.06f*push);
        for(int i=0;i<specks.Length;i++)
        {
            var p=specks[i];
            float a=.5f+.5f*Mathf.Sin(i*8.23f+t*2.6f);
            bool wake=riverside&&i%2==0;
            p.rectTransform.sizeDelta=wake?new Vector2(6+27*a,3):Vector2.one*(i%3==0?5:3);
            p.rectTransform.anchoredPosition=new Vector2(-617+Mathf.Repeat(i*293+t*(wake?9:4),1240),
                wake?-103-i%7*17:Mathf.Repeat(i*103+t*11,433)-214);
            p.color=new Color(1,.83f,.51f,a*(wake ? .6f : .72f));
        }
    }
}
