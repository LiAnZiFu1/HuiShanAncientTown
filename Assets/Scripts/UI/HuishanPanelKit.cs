using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 保留场景里原有的窗口、遮罩与滑入动画，只重排卡片内容。
// 精灵切片按窗口复用。销毁时只释放自己生成的 Sprite，不释放角色共用的图集。
internal sealed class HuishanPanelKit : HuishanShopWidgets, IDisposable
{
    internal static readonly Color Sand = new Color32(238, 220, 180, 255);
    internal static readonly Color Edge = new Color32(180, 137, 85, 255);
    internal static readonly Color Quiet = new Color32(62, 89, 84, 255);
    internal static readonly Color[] SkillColors = { Jade, new Color32(177, 99, 33, 255), new Color32(56, 95, 140, 255) };
    internal static readonly string[] SkillNames = { "体力", "技艺", "口才" };
    private readonly Dictionary<string,Sprite> slices = new();

    internal HuishanPanelKit(TMP_FontAsset font) : base(font) { }

    internal Sprite Art(string name)
    {
        if (slices.TryGetValue(name, out var sprite)) return sprite;
        var tex = Resources.Load<Texture2D>("夏日/" + name);
        return slices[name] = Sprite.Create(tex, new Rect(0,0,tex.width,tex.height),
            Vector2.one*.5f,100,0,SpriteMeshType.FullRect, name=="青瓷" ? Vector4.one*9 : Vector4.zero);
    }

    internal Sprite Portrait(string name)
    {
        int row = name == null ? 0 : HuishanWalker.Portrait(name);
        string id = "角色" + row;
        if (slices.TryGetValue(id,out var sprite)) return sprite;
        var tex = Resources.Load<Texture2D>("夏日/行人");
        return slices[id] = Sprite.Create(tex, new Rect(0,tex.height-40*(row+1),32,40),
            Vector2.one*.5f,100,0,SpriteMeshType.FullRect);
    }

    internal Image Picture(Transform parent, string art, int x, int y, int w, int h)
    {
        var image = Box(parent,art,x,y,w,h,Color.white);
        image.sprite = Art(art);
        return image;
    }

    internal Transform Window(GameObject panel, string title, string icon, int width, int height)
    {
        var root = (RectTransform)panel.transform;
        foreach (Transform child in root) child.gameObject.SetActive(false);
        root.anchorMin = root.anchorMax = root.pivot = Vector2.one*.5f;
        root.sizeDelta = new Vector2(width,height);
        root.anchoredPosition = Vector2.zero;
        var frame = panel.GetComponent<Image>();
        frame.sprite = Art("青瓷");
        frame.type = Image.Type.Sliced;
        frame.color = Color.white;
        frame.raycastTarget = true;
        Box(root,"内页",10,77,width-20,height-87,Sand);
        Box(root,"铜线",10,73,width-20,4,Edge);
        Picture(root,icon,28,18,40,40);
        Label(root,title,81,12,208,52,31,Rice);
        return root;
    }

    internal Transform Card(Transform parent, string title, int x, int y, int w, int h)
    {
        var card = Box(parent,title,x,y,w,h,Edge).transform;
        Box(card,"下沿",0,h,w,4,new Color32(191,159,112,255));
        Box(card,"纸面",2,2,w-4,h-4,Rice);
        return card;
    }

    internal Button Tab(Transform parent, string name, int x, int width, Action onClick)
    {
        var tab = Button(parent,name,x,16,width,46,Quiet,onClick);
        Box(tab.transform,"选中标记",0,43,width,4,Amber);
        return tab;
    }

    internal static void Select(Button tab, bool selected)
    {
        tab.image.color = selected ? Jade : Quiet;
        tab.transform.Find("选中标记").gameObject.SetActive(selected);
        tab.GetComponentInChildren<TMP_Text>(true).color = selected ? Amber : Rice;
    }

    internal static void SetButton(Button button, string title, bool available, bool selected = false)
    {
        button.interactable = available;
        button.image.color = selected ? Jade : available ? Ink : Quiet;
        button.GetComponentInChildren<TMP_Text>(true).text = title;
        // 当前岗位禁用重复点击，但保留清晰的选中底色。
        var colors = button.colors;
        colors.disabledColor = selected ? Color.white : new Color(1,1,1,.68f);
        button.colors = colors;
    }

    public void Dispose()
    {
        foreach (var sprite in slices.Values) if (sprite) UnityEngine.Object.Destroy(sprite);
        slices.Clear();
    }
}

// 学徒卡和角色详情使用同一经验口径。条形进度与左右数字都从本级起点算起。
internal sealed class HuishanSkillMeter
{
    private readonly TMP_Text rank, experience;
    private readonly RectTransform fill;
    private readonly int length;
    private readonly HuishanSkill skill;

    internal HuishanSkillMeter(HuishanPanelKit ui, Transform parent, int x, int y, int width, int index)
    {
        skill = (HuishanSkill)index;
        var ink = HuishanShopWidgets.Ink;
        var tint = HuishanPanelKit.SkillColors[index];
        ui.Label(parent,HuishanPanelKit.SkillNames[index],x,y,63,38,22,ink);
        rank = ui.Label(parent,"",x+63,y,62,38,20,tint);
        length = width-252;
        ui.Box(parent,"经验底槽",x+121,y+12,length+4,14,HuishanPanelKit.Sand);
        fill = ui.Box(parent,"本级进度",x+123,y+14,length,10,tint).rectTransform;
        experience = ui.Label(parent,"",x+width-125,y,125,38,18,ink);
        experience.alignment = TextAlignmentOptions.MidlineRight;
    }

    internal void Show(HuishanSkillSystem system, HuishanCharacterSkills skills)
    {
        int level = system.Level(skills,skill);
        int start = system.LevelFloor(level);
        int needed = system.LevelFloor(level+1) - start;
        int earned = skills.Experience(skill)-start;
        bool full = level >= system.MaxLevel || needed <= 0;
        rank.text = level+" 级";
        experience.text = full ? "已满级" : $"经验 {earned}/{needed}";
        fill.sizeDelta = new Vector2(full ? length : Mathf.Round(length*Mathf.Clamp01((float)earned/needed)),10);
    }
}
