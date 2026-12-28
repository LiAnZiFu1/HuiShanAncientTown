using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 商城、仓库和师徒窗口共用像素风控件，坐标从父面板的左上角量起。
internal class HuishanShopWidgets
{
    private readonly TMP_FontAsset font;
    internal static readonly Color Ink = new Color32(31, 60, 64, 255);
    internal static readonly Color Jade = new Color32(35, 112, 99, 255);
    internal static readonly Color Rice = new Color32(255, 247, 221, 255);
    internal static readonly Color Amber = new Color32(255, 201, 108, 255);
    internal static readonly Color Rust = new Color32(171, 71, 40, 255);
    internal static readonly Color Mist = new Color32(219, 233, 221, 255);

    internal HuishanShopWidgets(TMP_FontAsset font) => this.font = font;

    private static RectTransform Rect(Transform parent, string name, int x, int y, int w, int h)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent,false);
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
        rect.sizeDelta = new Vector2(w,h);
        rect.anchoredPosition = new Vector2(x,-y);
        return rect;
    }

    internal Image Box(Transform parent, string name, int x, int y, int w, int h, Color color)
    {
        var image = Rect(parent,name,x,y,w,h).gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    internal TMP_Text Label(Transform parent, string label, int x, int y, int w, int h, int size,
        Color color, bool center = false)
    {
        var t = Rect(parent, string.IsNullOrEmpty(label) ? "动态文字" : label, x,y,w,h)
            .gameObject.AddComponent<TextMeshProUGUI>();
        t.font = font;
        t.fontSize = size;
        t.textWrappingMode = TextWrappingModes.Normal;
        t.fontStyle = FontStyles.Bold;
        t.color = color;
        t.alignment = center ? TextAlignmentOptions.Center : TextAlignmentOptions.MidlineLeft;
        t.raycastTarget = false;
        t.text = label;
        return t;
    }

    internal Button Button(Transform parent, string label, int x, int y, int w, int h, Color color, Action click)
    {
        var bg = Box(parent,label + "按钮",x,y,w,h,color);
        bg.raycastTarget = true;
        var button = bg.gameObject.AddComponent<Button>();
        button.targetGraphic = bg;
        button.onClick.AddListener(() => { HuishanSound.Cue("轻点",.38f); click(); });
        if (!string.IsNullOrEmpty(label)) Label(bg.transform,label,0,0,w,h,21,Rice,true);
        return button;
    }
}
