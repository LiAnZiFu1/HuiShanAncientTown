using UnityEngine;

// 挂在室内场景的布局根节点上，以实际地板取景，一楼只为入口留出门槛的位置。
public sealed class HuishanRoomView : MonoBehaviour
{
    [SerializeField] private SpriteRenderer floor;
    [SerializeField] private SpriteRenderer sidewalk;
    [SerializeField] private Rect viewport = new Rect(.04f, .14f, .92f, .75f);

    // 一楼保留顶部状态和底部工具栏的空间。作坊和二楼继续读取各自的取景设置。
    internal Rect Viewport => sidewalk ? new Rect(.025f, .11f, .95f, .80f) : viewport;

    internal Bounds Frame
    {
        get
        {
            Bounds bounds = floor.bounds;
            if (sidewalk != null)
                bounds.Encapsulate(bounds.min + Vector3.down * .7f);
            return bounds;
        }
    }

    // 多个房间共用同一世界。宽屏下只显示当前房间，保留其他房间的运行状态。
    private void Awake() => SetVisible(false);

    internal void SetVisible(bool visible)
    {
        foreach (var renderer in GetComponentsInChildren<Renderer>(true))
            renderer.forceRenderingOff = !visible;
    }
}
