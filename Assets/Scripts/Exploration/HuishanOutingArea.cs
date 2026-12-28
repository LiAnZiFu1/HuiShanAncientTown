using System;
using UnityEngine;

public sealed class HuishanOutingArea : MonoBehaviour
{
    [Serializable]
    internal sealed class Passage
    {
        [SerializeField] private string id;
        [SerializeField] private BoxCollider2D gate;
        [SerializeField] private Transform arrival;
        [SerializeField] private string destinationScene;

        internal string Id => id;
        internal string DestinationScene => destinationScene;
        internal Vector2 Arrival => arrival.position;
        internal bool Contains(Vector2 point) => gate.OverlapPoint(point);
    }

    [SerializeField] private string areaName = "惠山古镇";
    [SerializeField] private Transform arrival;
    [SerializeField] private Transform cameraAnchor;
    [SerializeField] private Vector2 mapSize;
    [SerializeField] private SpriteRenderer sceneFloor;
    [SerializeField] private Rect overviewBounds;
    [SerializeField] private Passage[] passages;

    internal string AreaName => areaName;
    // 地板模块移动或缩放后，镜头边缘和总图定位会沿用新的世界范围。
    internal Vector2 MapSize => sceneFloor == null ? mapSize : (Vector2)sceneFloor.bounds.size;
    internal Vector3 CameraPosition => sceneFloor == null
        ? cameraAnchor.position
        : new Vector3(sceneFloor.bounds.center.x, sceneFloor.bounds.center.y, cameraAnchor.position.z);
    internal bool TryProjectToOverview(Vector2 point, out Vector2 projected)
    {
        projected = default;
        if (overviewBounds.width <= 0f || overviewBounds.height <= 0f)
            return false;

        // 每段场景可以独立搬动或放大。先在本段底板中定位，再映射到总图对应区域。
        Vector2 min = (Vector2)CameraPosition - MapSize * .5f;
        Vector2 max = min + MapSize;
        Vector2 local = new Vector2(Mathf.InverseLerp(min.x, max.x, point.x), Mathf.InverseLerp(min.y, max.y, point.y));
        projected = overviewBounds.min + Vector2.Scale(local, overviewBounds.size);
        return true;
    }

    // 同一条街口在两侧共享编号，两个场景各自指定安全的进图落点。
    internal bool TryGetArrival(string passageId, out Vector2 point)
    {
        if (string.IsNullOrEmpty(passageId))
        {
            point = arrival == null ? default : (Vector2)arrival.position;
            return arrival != null;
        }

        foreach (Passage passage in passages)
        {
            if (passage.Id == passageId)
            {
                point = passage.Arrival;
                return true;
            }
        }

        point = default;
        return false;
    }

    internal Passage PassageAt(Vector2 position)
    {
        foreach (Passage passage in passages)
        {
            if (passage.Contains(position))
                return passage;
        }

        return null;
    }
}
