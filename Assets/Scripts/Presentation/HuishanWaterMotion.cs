using System.Collections.Generic;
using UnityEngine;

// 一个街区共用四张像素序列图。每张图按从左到右、从上到下排列，首帧在左上角。
// 水纹在贴图内向右流，岸灯的倒影只在原地散开，避免整条河和台阶一起移动。
internal sealed class HuishanWaterMotion
{
    private const int Columns = 8, Rows = 4, Count = Columns * Rows;
    private enum Effect { Current, Reflection, Fountain, Shore }
    private readonly Dictionary<Effect, Sprite[]> strips = new();
    private readonly List<(SpriteRenderer layer, Sprite[] frames, Effect effect, int phase, int rate)> parts = new();
    private int lastTick = -1;

    private Sprite[] Frames(Effect effect, string name)
    {
        if (strips.TryGetValue(effect, out var frames)) return frames;
        var texture = Resources.Load<Texture2D>("夏日/街景/" + name);
        int width = texture.width / Columns, height = texture.height / Rows;
        frames = new Sprite[Count];
        for (int i = 0; i < Count; i++)
        {
            var rect = new Rect(i % Columns * width, (Rows - 1 - i / Columns) * height, width, height);
            frames[i] = Sprite.Create(texture, rect, Vector2.one * .5f, 24, 0, SpriteMeshType.FullRect);
            frames[i].name = name + i;
        }
        strips.Add(effect, frames);
        return frames;
    }

    // 位置按父贴图左上角的像素坐标填写。特效随父节点卸载，不添加碰撞。
    private void Add(SpriteRenderer source, Material material, Effect effect, string name,
        int x, int y, int phase, int rate, bool flipY = false)
    {
        var art = source.sprite;
        var frames = Frames(effect, name);
        var layer = new GameObject(name).AddComponent<SpriteRenderer>();
        layer.transform.SetParent(source.transform, false);
        layer.transform.localPosition = new Vector3(x - art.pivot.x, art.rect.height - art.pivot.y - y, 0) / art.pixelsPerUnit;
        layer.sharedMaterial = material;
        layer.sortingLayerID = source.sortingLayerID;
        // 水流盖过原有的静态灯影，仍处在台阶、桥面和游船下面。
        layer.sortingOrder = source.sortingOrder + 2;
        layer.flipY = flipY;
        layer.sprite = frames[phase % Count];
        layer.enabled = effect != Effect.Reflection;
        layer.color = Color.clear;
        parts.Add((layer, frames, effect, phase, rate));
        lastTick = -1;
    }

    internal void AddCanal(SpriteRenderer river, Material material)
    {
        int width = (int)river.sprite.rect.width, height = (int)river.sprite.rect.height;
        // 错开相邻波纹的速度、位置和起始帧。两侧预留台阶、荷叶以及园前水埠。
        bool garden = river.sprite.name == "园外河浜";
        int left = garden ? 46 : 0;
        for (int row = 0; row < 6; row++)
        {
            int first = left + 56 + row * 37 % 45;
            for (int x = first; x <= width - 56; x += 112)
            {
                int seed = row * 71 + x * 13;
                int y = 71 + row * 29 + seed % 11;
                Add(river, material, Effect.Current, "顺流碎波", x, y, seed, 8 + seed % 5);
            }
        }

        // 园门一侧的两盏灯面向河头，水纹避开中段石阶。
        if (garden)
        {
            Add(river, material, Effect.Reflection, "岸灯倒影", 26, 108, 4, 12);
            Add(river, material, Effect.Reflection, "岸灯倒影", 26, 220, 21, 13);
            Add(river, material, Effect.Shore, "岸边浅波", 32, 137, 12, 10);
            Add(river, material, Effect.Shore, "岸边浅波", 32, 184, 27, 11);
            return;
        }

        // 河岸灯每隔 108 像素一盏，按两岸落水台阶所在的位置留空。
        for (int x = 117; x < width - 16; x += 108)
        {
            if (x != 549 && x != 1305) Bank(x, false);
            if (x != 981) Bank(x, true);
        }

        void Bank(int x, bool lower)
        {
            int phase = x / 9 + (lower ? 7 : 0);
            int y = lower ? height - 44 : 44;
            Add(river, material, Effect.Reflection, "岸灯倒影", x, y, phase, lower ? 11 : 13, lower);
            // 在灯影下方掠过石岸，贴近台阶的波纹略向外让开。
            int u = lower ? x : (x == 117 || x == 873 ? x - 14 : x + 2);
            int depth = lower && (x == 225 || x == 657) ? 50 : 32;
            Add(river, material, Effect.Shore, "岸边浅波", u, lower ? height - depth : depth, phase + 9, 9, lower);
        }
    }

    internal void AddPond(SpriteRenderer garden, Material material)
    {
        // 锦汇漪只在两块开阔的水面起波，避免覆盖石桥或岸边的植物。
        Add(garden, material, Effect.Current, "顺流碎波", 212, 248, 11, 5);
        Add(garden, material, Effect.Current, "顺流碎波", 212, 402, 23, 6);
    }

    internal void AddFountain(SpriteRenderer statue, Material material)
    {
        // 与池内六处喷口同一像素网格，画布覆盖雕像底图第 80 至 131 行。
        Add(statue, material, Effect.Fountain, "广场喷泉", 60, 106, 0, 16);
    }

    internal void Tick(float time, float night)
    {
        int tick = Mathf.FloorToInt(time * 24f);
        if (tick == lastTick) return;
        lastTick = tick;
        foreach (var part in parts)
        {
            var layer = part.layer;
            if (!layer) continue;
            bool reflection = part.effect == Effect.Reflection;
            bool enabled = !reflection || night > .01f;
            if (layer.enabled != enabled) layer.enabled = enabled;
            if (!enabled || !layer.isVisible) continue;
            int index = (Mathf.FloorToInt(time * part.rate) + part.phase) % Count;
            if (layer.sprite != part.frames[index]) layer.sprite = part.frames[index];
            float alpha = reflection ? night : part.effect == Effect.Fountain ? .92f : .83f - night * .47f;
            layer.color = new Color(1f, 1f, 1f, alpha);
        }
    }

    internal void ForgetUnloaded() => parts.RemoveAll(part => !part.layer);

    internal void Dispose()
    {
        foreach (var frames in strips.Values)
            foreach (var frame in frames) Object.Destroy(frame);
        strips.Clear();
        parts.Clear();
    }
}
