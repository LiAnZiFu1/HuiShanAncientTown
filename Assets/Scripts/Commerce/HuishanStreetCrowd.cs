using System.Collections.Generic;
using UnityEngine;

public sealed class HuishanStreetCrowd : MonoBehaviour
{
    [SerializeField] private HuishanStreetShop shop;
    [SerializeField] private GameObject visitorPrefab;
    [SerializeField] private Transform visitorRoot;
    [SerializeField] private Transform[] eastboundRoute;
    [SerializeField] private Transform[] westboundRoute;
    [SerializeField] private Transform[] eastboundEntrance;
    [SerializeField] private Transform[] westboundEntrance;
    [SerializeField] private Transform[] checkoutApproach;
    [SerializeField] private Transform[] shopExit;
    [SerializeField] private Transform[] queueSlots;
    [SerializeField, Min(0.1f)] private float spawnInterval = 2.5f;
    [SerializeField, Min(0.1f)] private float walkSpeed = 3.2f;
    [SerializeField, Range(0, 100)] private int enterChance = 52;
    [SerializeField, Min(0f)] private float checkoutSeconds = .65f;
    [SerializeField, Min(1f)] private float guidedBrowseRate = 2f;

    private const float ArrivalDistance = .04f;
    private readonly List<Visitor> visitors = new List<Visitor>();
    private readonly List<Visitor> queue = new List<Visitor>();

    private float untilNextVisitor;
    private int shoppersInStore;
    private bool eastbound;
    private bool shopOpen;

    private enum Motion
    {
        Passing,
        Entering,
        WaitingForConversation,
        ApproachingShelf,
        Browsing,
        ApproachingCheckout,
        Queued,
        Leaving
    }

    private sealed class Visitor
    {
        public Transform figure;
        public GameObject heldItem;
        public Transform[] route;
        public Motion motion;
        public int waypoint;
        public float wait;
        public FigurineKind kind;
        public FigurineQuality quality;
        public HuishanApprenticeActor guide;
        public bool customer;
        public bool storyGuest;
    }

    public int QueueCount => queue.Count;
    public int QueueCapacity => queueSlots.Length;

    public void SetShopOpen(bool open)
    {
        if (shopOpen == open)
            return;

        shopOpen = open;
        if (open)
        {
            untilNextVisitor = 0f;
            return;
        }

        // 一楼的路人只属于当天。关店后清空队伍和手中尚未结账的泥人显示。
        foreach (Visitor visitor in visitors)
            Destroy(visitor.figure.gameObject);

        visitors.Clear();
        queue.Clear();
        shoppersInStore = 0;
    }

    private void Update()
    {
        if (!shopOpen || shop.StoryPaused)
            return;

        float delta = Time.deltaTime;
        untilNextVisitor -= delta;
        if (untilNextVisitor <= 0f)
        {
            SpawnVisitor();
            untilNextVisitor = spawnInterval;
        }

        for (int i = visitors.Count - 1; i >= 0; i--)
        {
            Visitor visitor = visitors[i];
            if (!AdvanceVisitor(visitor, delta))
                continue;

            if (visitor.motion == Motion.Leaving)
                shoppersInStore--;

            Destroy(visitor.figure.gameObject);
            visitors.RemoveAt(i);
        }
    }

    private void SpawnVisitor()
    {
        // 两个街道方向都有人。每位路人独立决定是否进店，店内人满时沿原路走过。
        eastbound = !eastbound;
        Transform[] streetRoute = eastbound ? eastboundRoute : westboundRoute;
        bool storyGuest = shop.WaitsForStoryCustomer && !visitors.Exists(visitor => visitor.storyGuest);
        bool enters = shoppersInStore < queueSlots.Length && (storyGuest || Random.Range(0, 100) < enterChance);
        GameObject figure = Instantiate(visitorPrefab, streetRoute[0].position, Quaternion.identity, visitorRoot);
        figure.name = enters ? "准备进店的顾客" : "街道路人";
        figure.GetComponent<SpriteRenderer>().color = enters
            ? new Color32(153, 84, 64, 255) : new Color32(88, 109, 126, 255);

        var visitor = new Visitor
        {
            figure = figure.transform,
            heldItem = figure.transform.Find("手持泥人").gameObject,
            customer = enters,
            storyGuest = enters && storyGuest
        };
        if (enters)
        {
            shoppersInStore++;
            Follow(visitor, Motion.Entering, eastbound ? eastboundEntrance : westboundEntrance);
        }
        else
        {
            Follow(visitor, Motion.Passing, streetRoute);
            visitor.waypoint = 1;
        }
        visitors.Add(visitor);
    }

    private bool AdvanceVisitor(Visitor visitor, float delta)
    {
        float distance = walkSpeed * delta;
        if (visitor.motion == Motion.WaitingForConversation)
        {
            if (!shop.WaitsForStoryCustomer)
                ApproachShelf(visitor);
            return false;
        }

        if (visitor.motion == Motion.Browsing)
        {
            // 只有在顾客挑选期间实际到场的导购，才参与这次成交的经验和收入。
            var guide = shop.GuideAt(shop.BrowsePoint(visitor.kind));
            if (guide != null)
                visitor.guide = guide;

            visitor.wait -= delta * (guide == null ? 1f : guidedBrowseRate);
            if (visitor.wait <= 0f)
                FinishBrowsing(visitor);
            return false;
        }

        if (visitor.motion == Motion.Queued)
        {
            AdvanceQueue(visitor, distance, delta);
            return false;
        }

        if (!MoveTo(visitor.figure, visitor.route[visitor.waypoint], distance))
            return false;

        visitor.waypoint++;
        if (visitor.waypoint < visitor.route.Length)
            return false;

        switch (visitor.motion)
        {
            case Motion.Entering:
                if (visitor.storyGuest && shop.WaitsForStoryCustomer)
                {
                    visitor.figure.name = "等候招呼的顾客";
                    visitor.motion = Motion.WaitingForConversation;
                }
                else
                {
                    ApproachShelf(visitor);
                }
                break;
            case Motion.ApproachingShelf:
                visitor.figure.name = "正在挑选泥人的顾客";
                visitor.motion = Motion.Browsing;
                visitor.wait = Random.Range(.85f, 1.65f);
                break;
            case Motion.ApproachingCheckout:
                visitor.figure.name = "等候结账的顾客";
                visitor.motion = Motion.Queued;
                visitor.wait = checkoutSeconds;
                queue.Add(visitor);
                break;
            default:
                return true;
        }
        return false;
    }

    internal Transform NearbyCustomer(Vector2 point, float radiusSquared)
    {
        Transform result = null;
        foreach (Visitor visitor in visitors)
        {
            if (!visitor.customer || visitor.motion == Motion.Leaving)
                continue;

            float distance = ((Vector2)visitor.figure.position - point).sqrMagnitude;
            if (distance >= radiusSquared)
                continue;

            result = visitor.figure;
            radiusSquared = distance;
        }
        return result;
    }

    private void ApproachShelf(Visitor visitor)
    {
        visitor.kind = shop.PickShelf();
        visitor.figure.name = "前往货架的顾客";
        Follow(visitor, Motion.ApproachingShelf, new[] { shop.BrowsePoint(visitor.kind) });
    }

    private void FinishBrowsing(Visitor visitor)
    {
        if (!shop.TryReserve(visitor.kind, out visitor.quality))
        {
            Leave(visitor, false);
            return;
        }

        visitor.figure.name = "拿着泥人的顾客";
        visitor.heldItem.GetComponent<SpriteRenderer>().color = HuishanShopShelf.StockColor(visitor.quality);
        visitor.heldItem.SetActive(true);
        Follow(visitor, Motion.ApproachingCheckout, checkoutApproach);
    }

    private void AdvanceQueue(Visitor visitor, float distance, float delta)
    {
        // 收银只处理已经到柜台的队首。成交后其余顾客依次补位。
        int slot = queue.IndexOf(visitor);
        bool atSlot = MoveTo(visitor.figure, queueSlots[slot], distance);
        if (slot != 0 || !atSlot || !shop.HasCashier)
            return;

        // 没人值守时只等候。库存预留与收银进度继续保留，直到有人回来或闭店。
        visitor.wait = Mathf.Max(0f, visitor.wait - delta * shop.CheckoutRate);
        if (visitor.wait > 0f || !shop.CompletePurchase(visitor.kind, visitor.quality, visitor.guide))
            return;

        queue.RemoveAt(0);
        Leave(visitor, true);
    }

    internal Transform BrowsingRequest()
    {
        Transform approaching = null;
        foreach (Visitor visitor in visitors)
        {
            if (visitor.motion == Motion.Browsing)
                return shop.BrowsePoint(visitor.kind);
            if (approaching == null && visitor.motion == Motion.ApproachingShelf)
                approaching = shop.BrowsePoint(visitor.kind);
        }
        return approaching;
    }

    private void Leave(Visitor visitor, bool bought)
    {
        visitor.figure.name = bought ? "买完泥人离店的顾客" : "空手离店的顾客";
        Follow(visitor, Motion.Leaving, shopExit);
    }

    private static void Follow(Visitor visitor, Motion motion, Transform[] route)
    {
        visitor.motion = motion;
        visitor.route = route;
        visitor.waypoint = 0;
    }

    private static bool MoveTo(Transform figure, Transform point, float distance)
    {
        figure.position = Vector3.MoveTowards(figure.position, point.position, distance);
        return (figure.position - point.position).sqrMagnitude <= ArrivalDistance * ArrivalDistance;
    }
}
