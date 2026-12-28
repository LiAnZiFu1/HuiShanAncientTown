using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 所有面板保留原按钮事件、快捷键和滑入动画。仅重排显示内容与替换边框图案。
public sealed class HuishanSummerUI : MonoBehaviour
{
    private readonly Dictionary<string,Sprite> graphics=new();
    private Image sceneStrip;
    private int shown=-1;
    private HuishanStoryDirector journal;
    private TMP_Text task;
    private string caption;
    private static readonly Color Ink=new Color32(27,58,64,255);
    private static readonly Color Paper=new Color32(255,242,209,255);
    private Sprite Icon(string id,bool panel=false)
    {
        if(graphics.TryGetValue(id,out var icon)) return icon;
        var t=Resources.Load<Texture2D>("夏日/"+id);
        if(!t) return null;
        icon=Sprite.Create(t,new Rect(0,0,t.width,t.height),Vector2.one*.5f,100,0,SpriteMeshType.FullRect,panel?Vector4.one*9:Vector4.zero);
        graphics.Add(id,icon);
        return icon;
    }

    private void Skin(Image g,string name,Color color)
    {
        g.sprite=Icon(name,true);
        g.type=Image.Type.Sliced;
        g.color=color;
    }

    private static Image Decor(Transform parent,string title,Vector2 point,Vector2 size)
    {
        var go=new GameObject(title,typeof(RectTransform),typeof(Image));
        var r=(RectTransform)go.transform;
        r.SetParent(parent,false);
        r.anchorMin=r.anchorMax=r.pivot=new Vector2(0,1);
        r.anchoredPosition=point;
        r.sizeDelta=size;
        var image=go.GetComponent<Image>();
        image.raycastTarget=false;
        return image;
    }

    private static string Symbol(string name) => name switch
    {
        "开张与次日按钮"=>"开张","制作泥人时段按钮"=>"泥作","今日歇业按钮"=>"歇息",
        "外出探索时段按钮"=>"闲游","购物进货按钮"=>"进货","阅读小志按钮"=>"小志",
        "仓库按钮"=>"库房","设置按钮"=>"选项","技能按钮"=>"手艺","学徒按钮"=>"学徒",
        "任务日志按钮"=>"日志","古镇地图按钮"=>"全图",_=>null
    };

    private void Start()
    {
        var ui=GameObject.Find("经营界面")?.transform;
        if(!ui) return;
        journal=FindAnyObjectByType<HuishanStoryDirector>();
        foreach(var g in ui.GetComponentsInChildren<Image>(true))
        {
            if(g.name is "日结面板" or "经营清单面板" or "任务日志窗口" or "营业账单" or "人物技能界面"
             or "学徒管理界面" or "购物与阅读面板" or "古镇游览地图")
                Skin(g,"纸笺",Color.white);
            if(g.name is "底栏像素外框" or "日期时钟栏" or "街道标题栏" or "现钱栏" or "结束工作时段按钮")
                Skin(g,"青瓷",Color.white);
            if(g.name is "面板饰线" or "内容分隔线" or "休息活动分隔线") g.color=new Color32(198,152,96,255);
            if(g.name=="现钱栏")
            {
                var cash=Decor(g.transform,"钱包",new Vector2(16,-13),new Vector2(28,28));
                cash.sprite=Icon("现钱");
            }
            if(g.name=="方孔钱图标") g.enabled=false;
            if(g.name=="街道标题栏"||g.name=="日期时钟栏")
            {
                var r=g.rectTransform;
                r.anchorMin=r.anchorMax=r.pivot=new Vector2(0,1);
                // 两个页签保持在同一排，二楼左上角的绿植和楼梯不会被遮住。
                r.anchoredPosition=new Vector2(g.name=="街道标题栏"?19:350,-14);
                if(g.name=="街道标题栏") r.sizeDelta=new Vector2(318,45);
            }
            if(g.name=="日结面板")
            {
                sceneStrip=Decor(g.transform,"窗外 · 一日三景",new Vector2(22,-16),new Vector2(456,96));
                sceneStrip.transform.SetAsFirstSibling();
            }
        }
        foreach(var t in ui.GetComponentsInChildren<TMP_Text>(true))
        {
            if(t.name.EndsWith("标题") && t.color.r<.65f) t.color=Ink;
            if(t.name=="街道标题") t.fontSize=24;
            if(t.name is "街道标题" or "现钱文字" or "日期与时刻") t.color=Paper;
            if(t.name is "日结标题" or "营业说明与结算明细" or "自动存档状态")
            {
                bool title=t.name=="日结标题";
                bool note=t.name=="自动存档状态";
                t.margin=Vector4.zero;
                if(note)
                {
                    task=Instantiate(t,t.transform.parent);
                    task.name="今日委托";
                    task.rectTransform.anchoredPosition=new Vector2(31,-262);
                    task.rectTransform.sizeDelta=new Vector2(438,67);
                    task.color=Ink;
                    task.enableAutoSizing=true;
                    task.fontSizeMin=13;
                    task.fontSizeMax=18;
                    task.alignment=TextAlignmentOptions.MidlineLeft;
                }
                t.rectTransform.anchoredPosition=new Vector2(31,title?-113:note?-214:-164);
                t.rectTransform.sizeDelta=new Vector2(438,title?50:note?33:52);
                t.fontSize=title?29:note?16:19;
                t.enableAutoSizing=true;
                t.fontSizeMax=t.fontSize;
                t.fontSizeMin=14;
                t.alignment=TextAlignmentOptions.MidlineLeft;
            }
        }
        foreach(var button in ui.GetComponentsInChildren<Button>(true))
        {
            button.onClick.AddListener(()=>HuishanSound.Cue("轻点",.38f));
            string symbol=Symbol(button.name);
            if(symbol==null) continue;
            bool action=button.transform.parent.name=="日结面板";
            if(button.image)
                Skin(button.image,"按钮",action ? symbol switch
                {
                    "开张"=>new Color32(33,101,92,255),"泥作"=>new Color32(165,76,46,255),
                    "闲游"=>new Color32(46,93,127,255),_=>new Color32(99,76,75,255)
                } : new Color32(255,235,192,255));
            foreach(var graphic in button.GetComponentsInChildren<Image>(true))
                if(graphic.transform!=button.transform && graphic.transform.parent==button.transform && !graphic.name.Contains("感叹号"))
                    graphic.enabled=false;
            foreach(var t in button.GetComponentsInChildren<TMP_Text>(true))
            {
                if(t.name is "感叹号" or "任务完成数量") continue;
                t.color=action?Paper:Ink;
                if(!action) continue;
                var r=t.rectTransform;
                r.anchorMin=r.anchorMax=r.pivot=new Vector2(0,.5f);
                r.anchoredPosition=new Vector2(58,0);
                r.sizeDelta=new Vector2(145,48);
                t.alignment=TextAlignmentOptions.MidlineLeft;
                t.margin=Vector4.zero;
                t.enableAutoSizing=false;
                t.fontSize=21;
            }
            int side=action?32:26;
            var stamp=Decor(button.transform,symbol+"图案",new Vector2(action?18:10,-(button.GetComponent<RectTransform>().rect.height-side)/2),Vector2.one*side);
            stamp.sprite=Icon(symbol);
        }
    }

    private void Update()
    {
        if(!sceneStrip) return;
        if(task && journal)
        {
            var parent=task.transform.parent;
            bool active=parent.Find("外出探索时段按钮").gameObject.activeSelf;
            if(task.gameObject.activeSelf!=active) task.gameObject.SetActive(active);
            if(active && (Time.frameCount%18==0 || caption==null))
            {
                var objective=journal.Objective;
                if(objective!=caption)
                {
                    caption=objective;
                    task.text=(journal.ActiveIndex<journal.Tasks.Count?"委托  ·  ":"纪念  ·  ")+caption;
                }
            }
        }
        int minute=HuishanSummerView.Minute;
        int slot=minute<780?0:minute<1080?1:2;
        if(slot==shown) return;
        shown=slot;
        sceneStrip.sprite=Icon("时景"+slot);
    }

    private void OnDestroy()
    {
        foreach(var sprite in graphics.Values) if(sprite) Destroy(sprite);
    }
}
