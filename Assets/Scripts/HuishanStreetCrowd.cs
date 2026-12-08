using System.Collections.Generic;
using UnityEngine;

public sealed class HuishanStreetCrowd : MonoBehaviour
{
    [SerializeField] private GameObject visitorPrefab;
    [SerializeField] private Transform visitorRoot;
    [SerializeField] private Transform[] eastboundRoute;
    [SerializeField] private Transform[] westboundRoute;
    [SerializeField] private Transform[] shopApproach;
    [SerializeField] private Transform[] shopExit;
    [SerializeField] private Transform[] queueSlots;
    [SerializeField, Min(0.1f)] private float spawnInterval = 2.5f;
    [SerializeField, Min(0.1f)] private float walkSpeed = 3.2f;

    private const float ArrivalDistance = 0.04f;
    private readonly List<Visitor> visitors = new List<Visitor>();
    private readonly List<Visitor> queue = new List<Visitor>();

    private float untilNextVisitor;
    private int arrivals;
    private bool eastbound;
    private bool shopOpen;

    private enum Motion
    {
        Walking,
        Approaching,
        Queued,
        Leaving
    }

    private sealed class Visitor
    {
        public Transform figure;
        public Transform[] route;
        public Motion motion;
        public int waypoint;
    }

    public int QueueCount => queue.Count;
    public int QueueCapacity => queueSlots.Length;

    public bool CanServe =>
        queue.Count > 0
        && queue[0].motion == Motion.Queued
        && IsAt(queue[0].figure, queueSlots[0]);

    public void SetShopOpen(bool open)
    {
        if (shopOpen == open)
            return;

        shopOpen = open;
        if (open)
        {
            arrivals = 0;
            untilNextVisitor = 0f;
            return;
        }

        // 镜头上楼时清空一楼的临时路人。下次开张从空队列重新刷新。
        foreach (Visitor visitor in visitors)
            Destroy(visitor.figure.gameObject);

        visitors.Clear();
        queue.Clear();
    }

    private void Update()
    {
        untilNextVisitor -= Time.deltaTime;
        if (untilNextVisitor <= 0f)
        {
            SpawnVisitor();
            untilNextVisitor = spawnInterval;
        }

        float distance = walkSpeed * Time.deltaTime;
        for (int i = visitors.Count - 1; i >= 0; i--)
        {
            Visitor visitor = visitors[i];
            if (visitor.motion == Motion.Queued)
            {
                // 销售完成后，队列索引会自动前移，剩下的顾客沿等候线补位。
                int slot = queue.IndexOf(visitor);
                MoveTowards(visitor.figure, queueSlots[slot], distance);
                continue;
            }

            Transform target = visitor.route[visitor.waypoint];
            MoveTowards(visitor.figure, target, distance);
            if (!IsAt(visitor.figure, target))
                continue;

            visitor.waypoint++;
            if (visitor.waypoint < visitor.route.Length)
                continue;

            if (visitor.motion == Motion.Approaching)
            {
                visitor.motion = Motion.Queued;
                continue;
            }

            Destroy(visitor.figure.gameObject);
            visitors.RemoveAt(i);
        }
    }

    private void SpawnVisitor()
    {
        arrivals++;
        // 买家在走向店铺时就占一个队位。队伍满了，后来的人继续沿街通行。
        bool wantsToBuy = shopOpen && arrivals % 3 != 2 && queue.Count < queueSlots.Length;
        Transform[] route = wantsToBuy ? shopApproach : NextWalkingRoute();
        GameObject figure = Instantiate(visitorPrefab, route[0].position, Quaternion.identity, visitorRoot);
        figure.name = wantsToBuy ? "排队顾客" : "街道路人";

        var visitor = new Visitor
        {
            figure = figure.transform,
            route = route,
            motion = wantsToBuy ? Motion.Approaching : Motion.Walking,
            waypoint = 1
        };

        SpriteRenderer clothes = figure.GetComponent<SpriteRenderer>();
        clothes.color = wantsToBuy ? new Color32(153, 84, 64, 255) : new Color32(88, 109, 126, 255);
        visitors.Add(visitor);
        if (wantsToBuy)
            queue.Add(visitor);
    }

    private Transform[] NextWalkingRoute()
    {
        eastbound = !eastbound;
        return eastbound ? eastboundRoute : westboundRoute;
    }

    public bool TryServe()
    {
        // 只有走到柜台前的队首能成交。成交后先离开等候线，再走出街道。
        if (!CanServe)
            return false;

        Visitor first = queue[0];
        queue.RemoveAt(0);
        first.motion = Motion.Leaving;
        first.route = shopExit;
        first.waypoint = 0;
        first.figure.name = "已购买顾客";
        return true;
    }

    private static void MoveTowards(Transform figure, Transform point, float distance)
    {
        figure.position = Vector3.MoveTowards(figure.position, point.position, distance);
    }

    private static bool IsAt(Transform figure, Transform point)
    {
        return (figure.position - point.position).sqrMagnitude <= ArrivalDistance * ArrivalDistance;
    }
}
