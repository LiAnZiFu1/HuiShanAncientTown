using System;
using System.Collections.Generic;
using UnityEngine;

// 场景内只登记可交谈的对象。摊主已画在摊车中，交谈点使用摊车底部而非棚顶。
public sealed class HuishanNeighbor : MonoBehaviour
{
    // 以下字段由 JsonUtility 按名称填充。
#pragma warning disable CS0649
    [Serializable]
    private sealed class Book
    {
        public Voice[] voices;
        public Door[] doors;
    }

    [Serializable]
    private sealed class Voice
    {
        public string key, name;
        public string[] lines;
        [NonSerialized] public int last = -1;
    }

    [Serializable]
    private sealed class Door
    {
        public string building, key;
        public int pixel, style;
        public float offset;
        public bool back;
    }

#pragma warning restore CS0649

    private static readonly List<HuishanNeighbor> active = new();
    private static readonly System.Random random = new();
    private static Book book;
    private Voice voice;
    private bool moving;
    private SpriteRenderer look;
    private Vector3 foot;
    private static Book Data => book ??= JsonUtility.FromJson<Book>(
        Resources.Load<TextAsset>("夏日/街坊闲谈").text);

    internal static void Bind(Transform target, string key, bool visitor, Vector3 offset = default)
    {
        var profile = Array.Find(Data.voices, v => v.key == key);
        if (profile == null) return;
        var actor = target.gameObject.AddComponent<HuishanNeighbor>();
        actor.voice = profile;
        actor.moving = visitor;
        actor.foot = offset;
        actor.look = target.GetComponentInChildren<SpriteRenderer>();
    }

    // 店员跟随店铺的门轴，像素横坐标来自本轮重画的立面，纵向留出迎客位置。
    internal static void AtDoors(SpriteRenderer building)
    {
        foreach (var door in Data.doors)
        {
            if (door.building != building.sprite.name) continue;
            var npc = new GameObject(door.key + " · 门口迎客").transform;
            npc.SetParent(building.transform, false);
            var box = building.bounds;
            npc.position = new Vector3(box.min.x + box.size.x * door.pixel / building.sprite.rect.width,
                (door.back ? box.max.y : box.min.y) + door.offset, box.center.z);
            HuishanWalker.Dress(npc, door.style);
            Bind(npc, door.key, false);
        }
    }

    private void OnEnable() => active.Add(this);
    private void OnDisable() => active.Remove(this);

    internal static void Prompt(HuishanOutingArea area, Vector2 player, bool press,
        HuishanInteractionHints hints, HuishanStoryUI view)
    {
        HuishanNeighbor nearest = null;
        float best = float.MaxValue;
        foreach (var npc in active)
        {
            if (!npc || npc.gameObject.scene != area.gameObject.scene || npc.voice == null) continue;
            if (!npc.look || npc.look.forceRenderingOff || npc.look.color.a < .75f) continue;
            Vector2 spot = npc.transform.position + npc.foot;
            float squared = (player - spot).sqrMagnitude;
            float radius = npc.moving ? 1.02f : 1.74f;
            if (squared > radius * radius) continue;
            // 优先招呼固定商户，防止匆匆经过的游客抢走摊前的提示。
            float score = squared + (npc.moving ? 4f : 0f);
            if (score >= best) continue;
            nearest = npc;
            best = score;
        }
        // 保留原有的 E 交谈。F 只负责附近的摊位体验或地标小记，路人不会盖掉地标。
        if (view.Visits.Prompt(area,player,nearest && !nearest.moving ? nearest.voice.key : null,
            nearest ? nearest.transform : null,hints)) return;
        if (!nearest) { hints.ShowTalk(null,null,null); return; }
        if (view.Visits.MerchantPrompt) hints.ShowTalk(null,null,null);
        else hints.ShowTalk(nearest.transform, "E", nearest.voice.name);
        if (!press) return;
        hints.Clear();
        view.ShowDialogue(nearest.voice.name, Choose(nearest.voice), null);
    }

    // 每个角色类型单独记住上一段，下次抽取时跳过它，不改变制作和销售使用的随机序列。
    private static HuishanStoryConfig.Line[] Choose(Voice profile)
    {
        int n = profile.lines.Length;
        int pick = random.Next(profile.last < 0 || n == 1 ? n : n - 1);
        if (n > 1 && profile.last >= 0 && pick >= profile.last) pick++;
        profile.last = pick;
        string[] beats = profile.lines[pick].Split('|');
        var lines = new HuishanStoryConfig.Line[beats.Length];
        for (int i = 0; i < beats.Length; i++)
            lines[i] = new HuishanStoryConfig.Line { playerSpeaks = i % 2 == 1, text = beats[i] };
        return lines;
    }
}
