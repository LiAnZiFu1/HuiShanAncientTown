using UnityEngine;

// 每个角色使用独立的一行像素帧。只根据实际位移切帧，不参与导航和物理移动。
public sealed class HuishanWalker : MonoBehaviour
{
    private SpriteRenderer look;
    private UnityEngine.Rendering.Universal.Light2D fill;
    private Sprite[] frames;
    // 复用同一造型的切片。动画状态属于角色，最后一名使用者离开后释放该行精灵。
    private sealed class Poses
    {
        internal readonly Sprite[] cells = new Sprite[16];
        internal int users;
    }

    private static readonly System.Collections.Generic.Dictionary<int, Poses> outfits = new();
    private int outfit;
    private const int OriginalRows = 14;
    private const int ExtraStyles = 18;

    // 跳过剧情人物和学徒，三套原有路人与新增游客按互质步长轮换。
    internal static int VisitorStyle(int sequence)
    {
        int i = (int)((uint)sequence * 8u % (3 + ExtraStyles));
        return i < 3 ? 7 + i : OriginalRows + i - 3;
    }

    // 此处只选普通成年人。家庭组合单独指定孩子和长者，避免孩子独自出现。
    private static readonly int[] adults = { 7, 8, 9, 14, 15, 16, 19, 20, 21, 23, 24, 25, 26, 27, 29, 30, 31 };
    internal static int AdultStyle(int index) => adults[index % adults.Length];

    private Vector3 last;
    private float stride;
    private int facing;
    private float idleTime;

    internal static int Portrait(string person) => person switch
    {
        "唐小满" => 1, "许秋禾" => 2, "沈舟" => 3, "周巧云" => 4,
        "顾兰生" => 5, "吴阿棠" => 6, "陆遥" => 10, "顾晴" => 11,
        "孙师傅" => 12, _ => 13
    };

    internal static void Dress(Transform body, int row, bool visitor=false)
    {
        var atlas = Resources.Load<Texture2D>(row < OriginalRows ? "夏日/行人" : "夏日/游客");
        if (!atlas || body.GetComponent<HuishanWalker>()) return;
        var walker=body.gameObject.AddComponent<HuishanWalker>();
        walker.last=body.position;
        // 保留原有手持物、工作名牌与犹豫提示。身形不继承旧占位块不等比的缩放。
        var old=body.GetComponentsInChildren<SpriteRenderer>(true);
        foreach (var r in old)
        {
            if (r.name is "手持泥人" or "犹豫底牌" or "学徒名字底板") continue;
            if (r.transform == body || r.name.StartsWith("玩家") || r.name.StartsWith("学徒")
                || r.name is "脸与头部" or "帽檐" or "地面影子") r.enabled=false;
        }
        var go = new GameObject("夏装与行走动画");
        go.transform.SetParent(body,false);
        Vector3 scale=body.lossyScale;
        go.transform.localScale=new Vector3(1/Mathf.Abs(scale.x),1/Mathf.Abs(scale.y),1);
        go.transform.localPosition=new Vector3(0,.22f/scale.y,0);
        walker.look=go.AddComponent<SpriteRenderer>();
        walker.look.sortingOrder=row==0 ? 16 : visitor ? 13 : 14;
        walker.outfit = row;
        if (!outfits.TryGetValue(row, out var poses))
        {
            poses = new Poses();
            int top = row < OriginalRows ? row : row - OriginalRows;
            int y = atlas.height - (top + 1) * 40;
            for (int i = 0; i < 16; i++)
                poses.cells[i] = Sprite.Create(atlas, new Rect(32 * i, y, 32, 40),
                    new Vector2(.5f, .5f), 29, 0, SpriteMeshType.FullRect);
            outfits.Add(row, poses);
        }
        poses.users++;
        walker.frames = poses.cells;
        walker.look.sprite = walker.frames[0];
        if(row==0)
        {
            // 玩家身边很弱的补光只在夜里启用，方便在灯笼之间辨认方向。
            walker.fill=go.AddComponent<UnityEngine.Rendering.Universal.Light2D>();
            walker.fill.lightType=UnityEngine.Rendering.Universal.Light2D.LightType.Point;
            walker.fill.pointLightOuterRadius=1.55f;
            walker.fill.pointLightInnerRadius=.38f;
            walker.fill.color=new Color32(255,216,176,255);
            walker.fill.intensity=0;
        }
    }

    private void LateUpdate()
    {
        if(fill) fill.intensity=.38f*HuishanDaylight.LanternStrength;
        Vector3 delta=transform.position-last;
        last=transform.position;
        if (delta.sqrMagnitude >= 1f)
        {
            // 进出场景、游人绕回路口时，瞬移不算作迈步。
            stride = 0;
        }
        else if (delta.sqrMagnitude > .000001f)
        {
            // 斜向走时两轴几乎等长，沿用之前的主轴，防止浮点误差使朝向反复切换。
            float dx = Mathf.Abs(delta.x), dy = Mathf.Abs(delta.y);
            bool horizontal = facing == 1 || facing == 2;
            if (dx > dy * 1.1f) horizontal = true;
            if (dy > dx * 1.1f) horizontal = false;
            facing = horizontal ? (delta.x > 0 ? 1 : 2) : (delta.y > 0 ? 3 : 0);
            stride = Mathf.Repeat(stride + delta.magnitude * 3.2f, 4);
            idleTime = 0;
        }
        else
        {
            // 偶尔一帧没有新位置时保留原姿势，连续静止才收脚。
            idleTime += Time.deltaTime;
            if (idleTime >= .06f) stride = 0;
        }
        look.sprite = frames[facing * 4 + (int)stride];
    }

    // 对话时只改变朝向，保持脚底碰撞、进店路径和当前工件不变。
    internal void Face(Vector2 target)
    {
        var delta=target-(Vector2)transform.position;
        if(delta.sqrMagnitude<.001f) return;
        facing=Mathf.Abs(delta.x) > Mathf.Abs(delta.y)
            ? (delta.x>0 ? 1 : 2) : (delta.y>0 ? 3 : 0);
        stride=0;
        look.sprite=frames[facing*4];
    }

    // 只替换像素帧，不更改方向、步态、物理位置与头顶的交互标识。
    internal void ShowPose(Sprite pose)
    {
        if (pose && look) look.sprite=pose;
    }

    private void OnDestroy()
    {
        if (frames == null || !outfits.TryGetValue(outfit, out var poses)) return;
        if (--poses.users > 0) return;
        outfits.Remove(outfit);
        foreach (var pose in frames) if (pose) Destroy(pose);
    }
}
