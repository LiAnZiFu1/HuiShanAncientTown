using System;
using System.Collections.Generic;
using UnityEngine;

// 街景配置以道路的实际边界为基准。移动道路预制体后，装饰和行人路线随之移动。
// along 从左端或下端量起，across 从中线向上或向右量，单位均为 Unity 世界单位。
[Serializable]
internal sealed class HuishanStreetLayout
{
    [Serializable]
    internal struct Prop
    {
        public string art;
        public float along, across;
    }

    [Serializable]
    internal sealed class Road
    {
        public string road;
        public int count;
        public bool vertical;
        public float spacing, trimStart, trimEnd;
        public Prop[] props;
    }

    public Road[] roads;

    internal static HuishanStreetLayout Load()
    {
        var file = Resources.Load<TextAsset>("夏日/街景布置");
        return file ? JsonUtility.FromJson<HuishanStreetLayout>(file.text) : null;
    }

    internal Road Find(string key)
    {
        foreach (var row in roads)
            if (row.road == key) return row;
        return null;
    }
}

// 先按方向分配道路的原有人数，再组织成家庭、同行伙伴或独行客。
// 同伴跟着同一段行程走，前后错半步。停步、起步、转场都以小组为单位。
public sealed class HuishanStreetLife : MonoBehaviour
{
    private sealed class Party
    {
        internal float position, direction, speed, width, pause, nextStop, phase;
        internal Member[] members;
    }

    private struct Member
    {
        internal Transform body;
        internal SpriteRenderer look;
        internal float behind, side, sway;
    }

    private readonly List<Party> parties = new();
    private Vector3 start, along, across;
    private float length, clock;
    private bool behindStatue;
    private System.Random random;
    private HuishanStreetShop shop;
    private float Range(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());

    internal static void Populate(Transform parent, HuishanStreetLayout.Road plan,
        Vector3 origin, Vector3 axis, Vector3 normal, float span, int seed, HuishanStreetShop shop)
    {
        float distance = span - plan.trimStart - plan.trimEnd;
        if (distance <= 1 || plan.count <= 0) return;
        var life = parent.gameObject.AddComponent<HuishanStreetLife>();
        life.shop = shop;
        life.start = origin + axis * plan.trimStart;
        life.along = axis;
        life.across = normal;
        life.length = distance;
        life.behindStatue = plan.road == "广场拼花";
        // 不消耗 Unity 的经营随机数。每次进街区时重新组合同行者。
        life.random = new System.Random(seed ^ Environment.TickCount);
        life.BuildLane(plan, (plan.count + 1) / 2, 1);
        life.BuildLane(plan, plan.count / 2, -1);
        life.Move(0);
    }

    // 先按人数给独行客留位，再分同伴。若只随机抽队伍，四人家庭和独行客各占一队，
    // 实际画面中却只有五分之一的人在独行。短支路两人时让来回两个方向有所区别。
    private List<int> PlanParties(int total, int direction)
    {
        var sizes = new List<int>();
        int singles = total == 2 ? (direction > 0 ? 2 : 0) : Mathf.RoundToInt(total * .45f);
        for (int i = 0; i < singles; i++) sizes.Add(1);
        int left = total - singles;
        while (left > 0)
        {
            int n = left <= 5 ? left : random.Next(2, Mathf.Min(5, left - 2) + 1);
            sizes.Add(n);
            left -= n;
        }

        // 打散先后顺序，让独行客穿插在家庭和朋友之间。
        for (int i = sizes.Count - 1; i > 0; i--)
        {
            int j = random.Next(i + 1);
            (sizes[i], sizes[j]) = (sizes[j], sizes[i]);
        }
        return sizes;
    }

    private void BuildLane(HuishanStreetLayout.Road road, int total, int direction)
    {
        float offset = Range(0, length);
        bool narrow = road.spacing < .52f;
        int used = 0;
        bool firstGroup = true;
        foreach (int size in PlanParties(total, direction))
        {
            bool family = size >= 3 && ((firstGroup && direction > 0) || random.Next(4) != 0);
            if (size >= 3) firstGroup = false;
            bool senior = (used == 0 && direction < 0 && total >= 4) || random.Next(5) == 0;
            int child = family ? random.Next(1, size) : -1;
            var party = new Party
            {
                // 同伴排列在领队身后，领队放在本队预留区的前端，避免后排压住前一位独行客。
                position = Mathf.Repeat(offset + length * (used + size) / total, length),
                direction = direction, speed = senior ? Range(.73f,.92f) : Range(1.02f,1.41f),
                phase = Range(0, 6.28f), nextStop = Range(2, 12),
                members = new Member[size]
            };
            var root = new GameObject(family ? "一家人" : size == 1 ? "独行客" : "结伴游人").transform;
            root.SetParent(transform, false);
            int startStyle = random.Next(17);
            float variation = size == 1 && !narrow ? .25f : .1f;
            float lane = road.spacing + Range(-variation, variation);
            // 广场北线绕到雕像背后，预留鞋底和地面阴影的宽度。
            if (behindStatue && direction > 0) lane += .85f;
            for (int i = 0; i < size; i++)
            {
                int outfit = i == child ? 32 + random.Next(4) :
                    i == 0 && senior ? 36 + random.Next(4) :
                    HuishanWalker.AdultStyle(startStyle + i);
                string kind = i == child ? "小朋友" : outfit >= 36 ? "长者" : "游客";
                var body = new GameObject(kind).transform;
                body.SetParent(root, false);
                HuishanWalker.Dress(body, outfit, true);
                var look = body.GetComponentInChildren<SpriteRenderer>();
                HuishanNeighbor.Bind(body, kind, true);
                // 窄河埠排成前后错步，宽街可两人并肩；广场两侧的路线保留雕塑净空。
                float side = size == 1 ? 0f : (i % 2 == 0 ? -.31f : .31f);
                if (narrow) side *= .48f;
                float behind = narrow ? i * .88f : (i / 2) * 1.35f + (i % 2) * .53f;
                if (i > 0) behind += Range(-.10f, .10f);
                party.members[i] = new Member
                {
                    body = body, look = look, behind = behind,
                    side = direction * (lane + side), sway = Range(0, 6.28f)
                };
                party.width = behind;
            }
            parties.Add(party);
            used += size;
        }
    }

    private void Update()
    {
        if (shop && shop.StoryPaused) return;
        Move(Time.deltaTime);
    }

    private void Move(float dt)
    {
        clock += dt;
        foreach (var p in parties)
        {
            p.nextStop -= dt;
            if (p.nextStop <= 0)
            {
                p.pause = Range(.6f, 2.25f);
                p.nextStop = Range(8, 20);
            }
            p.pause = Mathf.Max(0, p.pause - dt);
            float step = p.pause > 0 ? 0 : dt * (p.speed + .12f * Mathf.Sin(clock + p.phase));
            // 同向小组追上前面停下的家庭时，先等一等，避免穿过或合成一团。
            foreach (var other in parties)
            {
                if (other == p || other.direction != p.direction) continue;
                float gap = Mathf.Repeat(other.position - p.position, length) - other.width;
                step = Mathf.Min(step, Mathf.Max(0, gap - 1.42f));
            }
            p.position = Mathf.Repeat(p.position + step, length);
            foreach (var m in p.members)
            {
                float progress = Mathf.Repeat(p.position - m.behind, length);
                float x = p.direction > 0 ? progress : length - progress;
                float side = m.side + .08f * Mathf.Sin(p.position * .76f + m.sway);
                m.body.position = start + along * x + across * side;
                float alpha = Mathf.Clamp01(Mathf.Min(x, length - x) / .68f);
                m.look.color = new Color(1, 1, 1, alpha);
                m.look.sortingOrder = behindStatue && side > 0 ? 4 :
                    (along.y == 0 ? side : p.direction) > 0 ? 12 : 13;
            }
        }
    }
}
