using System.Collections.Generic;
using UnityEngine;

public sealed class HuishanStreetCrowd : MonoBehaviour
{
    [SerializeField] private HuishanStreetShop shop;
    private int outfitIndex;
    private float untilNextPasser;
    [SerializeField] private GameObject visitorPrefab;
    [SerializeField] private Transform visitorRoot;
    [SerializeField] private Transform[] eastboundRoute;
    [SerializeField] private Transform[] westboundRoute;
    [SerializeField] private Transform[] eastboundEntrance;
    [SerializeField] private Transform[] westboundEntrance;
    [SerializeField] private HuishanShopNavigation navigation;
    [SerializeField] private Transform queueEntrance;
    [SerializeField] private Transform[] shopExit;
    [SerializeField] private Transform[] queueSlots;
    [SerializeField, Min(1)] private int shoppingCapacity = 7;
    [SerializeField, Min(.1f)] private float spawnInterval = 2.5f;
    [SerializeField, Min(.1f)] private float walkSpeed = 3.2f;
    [SerializeField, Range(0, 100)] private int enterChance = 52;
    [SerializeField, Min(0f)] private float checkoutSeconds = .65f;
    [SerializeField, Min(1f)] private float guidedBrowseRate = 1.6f;
    [SerializeField] private Vector2 browseSeconds = new Vector2(3f, 5.2f);
    [SerializeField, Range(0f, 1f)] private float purchaseChance = .74f;
    [SerializeField, Range(0f, 1f)] private float guidePurchaseBonus = .2f;

    private const float ArrivalDistance = .04f;
    private readonly List<Visitor> visitors = new List<Visitor>();
    private readonly List<Visitor> queue = new List<Visitor>();

    private float untilNextVisitor;
    private int shoppersInStore;
    private int checkoutClaims;
    private bool eastbound;
    private bool shopOpen;
    private Vector3[] eastStreet;
    private Vector3[] westStreet;
    private Vector3[] eastEntrance;
    private Vector3[] westEntrance;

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
        public GameObject hesitation;
        public Vector3[] route;
        public Motion motion;
        public int waypoint;
        public float wait;
        public HuishanShopShelf shelf;
        public FigurineQuality quality;
        public HuishanApprenticeActor guide;
        public bool triesAnother;
        public bool decided;
        public bool customer;
        public bool storyGuest;
    }

    // 剧情取货也在顾客一侧排队。用场景中的队首点，柜台改位置后不用重排演出。
    internal Vector3 PickupPoint => queueSlots[0].position;
    public int QueueCount => queue.Count;
    public int QueueCapacity => queueSlots.Length;

    private void Awake()
    {
        eastStreet = Positions(eastboundRoute);
        westStreet = Positions(westboundRoute);
        eastEntrance = Positions(eastboundEntrance);
        westEntrance = Positions(westboundEntrance);
    }

    public void SetShopOpen(bool open)
    {
        if (shopOpen == open)
            return;

        shopOpen = open;
        if (open)
        {
            untilNextVisitor = 0f;
            untilNextPasser = spawnInterval * .5f;
            return;
        }

        // 闭店由经营规则统一释放库存预留，这里清掉店内顾客和他们占用的排队名额。
        foreach (Visitor visitor in visitors)
        {
            visitor.figure.gameObject.SetActive(false);
            Destroy(visitor.figure.gameObject);
        }

        visitors.Clear();
        queue.Clear();
        shoppersInStore = checkoutClaims = 0;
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
            untilNextVisitor = spawnInterval * shop.Supplies.TrafficFactor;
        }

        // 两次原有顾客判定之间补一位只路过的游客，不改变进店、排队和消费概率。
        untilNextPasser -= delta;
        if (untilNextPasser <= 0f)
        {
            SpawnVisitor(true);
            untilNextPasser = spawnInterval;
        }

        for (int i = visitors.Count - 1; i >= 0; i--)
        {
            Visitor visitor = visitors[i];
            if (!AdvanceVisitor(visitor, delta))
                continue;

            if (visitor.customer)
                shoppersInStore--;

            Destroy(visitor.figure.gameObject);
            visitors.RemoveAt(i);
        }
    }

    private void SpawnVisitor(bool passingOnly = false)
    {
        if (!passingOnly) eastbound = !eastbound;
        bool goesEast = passingOnly ? !eastbound : eastbound;
        Vector3[] street = goesEast ? eastStreet : westStreet;
        bool storyGuest = !passingOnly && shop.WaitsForStoryCustomer && !visitors.Exists(visitor => visitor.storyGuest);
        // 陆遥等招呼时，别让其他客人先买走教学用的唯一一只阿福。
        bool enters = !passingOnly && (!shop.WaitsForStoryCustomer || storyGuest) && shoppersInStore < shoppingCapacity && (storyGuest || Random.Range(0, 100) < Mathf.Min(100, enterChance + shop.Supplies.EntryBonus));
        GameObject figure = Instantiate(visitorPrefab, street[0], Quaternion.identity, visitorRoot);
        figure.name = enters ? "准备进店的顾客" : "街道路人";
        figure.GetComponent<SpriteRenderer>().color = enters
            ? new Color32(153, 84, 64, 255) : new Color32(88, 109, 126, 255);

        if (storyGuest && enters) figure.name = "陆遥";

        HuishanWalker.Dress(figure.transform,storyGuest && enters ? 10 : HuishanWalker.VisitorStyle(outfitIndex++),true);
        var visitor = new Visitor
        {
            figure = figure.transform,
            heldItem = figure.transform.Find("手持泥人").gameObject,
            hesitation = figure.transform.Find("挑选犹豫提示")?.gameObject,
            customer = enters,
            storyGuest = enters && storyGuest
        };
        if (enters)
        {
            shoppersInStore++;
            Follow(visitor, Motion.Entering, eastbound ? eastEntrance : westEntrance);
        }
        else
        {
            Follow(visitor, Motion.Passing, street);
            visitor.waypoint = 1;
        }
        visitors.Add(visitor);
    }

    private bool AdvanceVisitor(Visitor visitor, float delta)
    {
        float distance = walkSpeed * delta;
        switch (visitor.motion)
        {
            case Motion.WaitingForConversation:
                if (!shop.WaitsForStoryCustomer)
                    ApproachShelf(visitor);
                return false;
            case Motion.Browsing:
                ConsiderPurchase(visitor, delta);
                return false;
            case Motion.Queued:
                AdvanceQueue(visitor, distance, delta);
                return false;
        }

        if (!MoveTo(visitor.figure, visitor.route[visitor.waypoint], distance))
            return false;

        if (++visitor.waypoint < visitor.route.Length)
            return false;

        switch (visitor.motion)
        {
            case Motion.Entering:
                // 抵达店内才响门铃，同行客人连续进门只响一次。
                HuishanSound.Cue("迎客铃", .27f, 2.6f);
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
                visitor.wait = Random.Range(browseSeconds.x, browseSeconds.y) * shop.Supplies.BrowseFactor;
                visitor.hesitation?.SetActive(true);
                break;
            case Motion.ApproachingCheckout:
                visitor.figure.name = "等候结账的顾客";
                visitor.motion = Motion.Queued;
                visitor.wait = checkoutSeconds * shop.Supplies.CheckoutFactor;
                queue.Add(visitor);
                break;
            default:
                return true;
        }
        return false;
    }

    internal Transform WaitingGuest
    {
        get
        {
            foreach (var v in visitors)
                if (v.storyGuest && v.motion==Motion.WaitingForConversation) return v.figure;
            return null;
        }
    }

    internal bool IsStoryGuest(Transform figure) =>
        visitors.Exists(v => v.figure == figure && v.storyGuest);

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
        HuishanShopShelf target = shop.PickShelf(IsShelfFree, visitor.shelf);
        if (target == null || (visitor.triesAnother && target.Displayed == 0))
        {
            Leave(visitor, false);
            return;
        }
        visitor.shelf = target;
        visitor.guide = null;
        visitor.decided = false;
        visitor.figure.name = "前往货架的顾客";
        visitor.hesitation?.SetActive(false);
        var route = navigation.BuildPath(visitor.figure.position, target.BrowsePoint);
        if (route.Length == 0)
            Leave(visitor, false);
        else
            Follow(visitor, Motion.ApproachingShelf, route);
    }

    private bool IsShelfFree(HuishanShopShelf shelf)
    {
        foreach (Visitor visitor in visitors)
        {
            if (visitor.shelf == shelf && (visitor.motion == Motion.ApproachingShelf || visitor.motion == Motion.Browsing))
                return false;
        }
        return true;
    }

    private void ConsiderPurchase(Visitor visitor, float delta)
    {
        var guide = shop.GuideFor(visitor.figure);
        if (guide != null)
            visitor.guide = guide;

        visitor.wait -= delta * (guide == null ? 1f : guidedBrowseRate);
        if (visitor.wait > 0f)
            return;

        if (visitor.shelf.Displayed == 0)
        {
            // 陈列架恰好被挑空时最多换看一次，避免来回寻找空货架。
            if (visitor.triesAnother)
                Leave(visitor, false);
            else
            {
                visitor.triesAnother = true;
                ApproachShelf(visitor);
            }
            return;
        }

        if (!visitor.decided)
        {
            float chance = purchaseChance + shop.Supplies.BuyBonus + (visitor.guide == null ? 0f : guidePurchaseBonus);
            if (!visitor.storyGuest && Random.value > chance)
            {
                Leave(visitor, false);
                return;
            }
            visitor.decided = true;
        }

        // 取货即占一个结账名额。走向柜台的人也计入容量，顾客不会挤出队位。
        if (checkoutClaims >= QueueCapacity)
            return;

        var route = navigation.BuildPath(visitor.figure.position, queueEntrance.position);
        if (route.Length == 0)
        {
            Leave(visitor, false);
            return;
        }

        if (!shop.TryReserve(visitor.shelf, out visitor.quality))
            return;

        checkoutClaims++;
        visitor.figure.name = "拿着泥人的顾客";
        visitor.hesitation?.SetActive(false);
        visitor.heldItem.GetComponent<SpriteRenderer>().color = HuishanShopShelf.StockColor(visitor.quality);
        visitor.heldItem.SetActive(true);
        Follow(visitor, Motion.ApproachingCheckout, route);
    }

    private void AdvanceQueue(Visitor visitor, float distance, float delta)
    {
        int slot = queue.IndexOf(visitor);
        bool atSlot = MoveTo(visitor.figure, queueSlots[slot].position, distance);
        if (slot != 0 || !atSlot || !shop.HasCashier)
            return;

        visitor.wait = Mathf.Max(0f, visitor.wait - delta * shop.CheckoutRate);
        if (visitor.wait > 0f || !shop.CompletePurchase(visitor.shelf.Kind, visitor.quality, visitor.guide))
            return;

        queue.RemoveAt(0);
        checkoutClaims--;
        Leave(visitor, true);
    }

    internal bool TryFindGuideRequest(Vector2 guide, HashSet<Transform> claimed, Transform current,
        out Transform customer, out Vector2 destination, out bool browsing)
    {
        Visitor selected = null;
        float best = float.PositiveInfinity;
        foreach (Visitor visitor in visitors)
        {
            bool picking = visitor.motion == Motion.Browsing;
            if ((!picking && visitor.motion != Motion.ApproachingShelf) || visitor.shelf.Displayed == 0 ||
                claimed.Contains(visitor.figure))
                continue;

            // 优先服务已开始挑选的顾客；可以提前走向货架等人，接手后保持同一个服务对象。
            float score = (visitor.shelf.BrowsePoint - guide).sqrMagnitude + (picking ? 0f : 200f);
            if (visitor.figure == current)
                score -= 400f;
            if (score >= best)
                continue;

            best = score;
            selected = visitor;
        }

        customer = selected?.figure;
        browsing = selected?.motion == Motion.Browsing;
        destination = selected == null ? default : selected.shelf.GuidePoint;
        return selected != null;
    }

    private void Leave(Visitor visitor, bool bought)
    {
        visitor.figure.name = bought ? "买完泥人离店的顾客" : "空手离店的顾客";
        visitor.hesitation?.SetActive(false);
        var firstLeg = navigation.BuildPath(visitor.figure.position, shopExit[0].position);
        var path = new Vector3[firstLeg.Length + shopExit.Length - 1];
        firstLeg.CopyTo(path, 0);
        for (int i = 1; i < shopExit.Length; i++)
            path[firstLeg.Length + i - 1] = shopExit[i].position;
        Follow(visitor, Motion.Leaving, path);
    }

    private static Vector3[] Positions(Transform[] markers)
    {
        var positions = new Vector3[markers.Length];
        for (int index = 0; index < markers.Length; index++)
            positions[index] = markers[index].position;
        return positions;
    }

    private static void Follow(Visitor visitor, Motion motion, Vector3[] route)
    {
        visitor.motion = motion;
        visitor.route = route;
        visitor.waypoint = 0;
    }

    private static bool MoveTo(Transform figure, Vector3 point, float distance)
    {
        figure.position = Vector3.MoveTowards(figure.position, point, distance);
        return (figure.position - point).sqrMagnitude <= ArrivalDistance * ArrivalDistance;
    }
}
