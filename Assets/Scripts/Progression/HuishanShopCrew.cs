using System.Collections.Generic;
using UnityEngine;

public sealed class HuishanShopCrew : MonoBehaviour
{
    [SerializeField] private HuishanApprenticeActor actorPrefab;
    [SerializeField] private Transform[] cashierRoute;
    [SerializeField] private Transform guideStandby;
    [SerializeField] private Transform guideAisle;
    [SerializeField] private SpriteRenderer staffedMark;
    [SerializeField] private Color cashierColor = new Color32(119, 147, 119, 255);
    [SerializeField] private Color helperColor = new Color32(155, 92, 119, 255);

    private readonly List<HuishanApprenticeActor> actors = new List<HuishanApprenticeActor>();
    private int cashierWaypoint;
    private Transform guidedShelf;
    private bool guideArrived;

    internal IReadOnlyList<HuishanApprenticeActor> Actors => actors;

    internal HuishanApprenticeActor Cashier
    {
        get
        {
            if (actors.Count == 0 || cashierWaypoint != cashierRoute.Length)
                return null;
            return ((Vector2)(actors[0].transform.position - cashierRoute[^1].position)).sqrMagnitude < .045f
                ? actors[0] : null;
        }
    }

    internal void Begin(HuishanBusiness business, ApprenticeRole role, Transform workshopSpawn = null)
    {
        Clear();
        foreach (HuishanApprenticeRecord record in business.Hired)
        {
            if (record.role != role)
                continue;

            int index = actors.Count;
            Vector3 spawn = workshopSpawn == null
                ? (index == 0 ? cashierRoute[0].position : guideStandby.position)
                : workshopSpawn.position + Vector3.right * (1.0f + index * .82f);
            var actor = Instantiate(actorPrefab, spawn, Quaternion.identity, transform);
            actor.Setup(business.Profile(record.id), record.skills, business.SkillSystem,
                index == 0 ? cashierColor : helperColor);
            actor.ShowTask(role == ApprenticeRole.Sales ? "上岗" : "候工");
            actors.Add(actor);
        }
    }

    internal void Clear()
    {
        foreach (var actor in actors)
        {
            actor.gameObject.SetActive(false);
            Destroy(actor.gameObject);
        }

        actors.Clear();
        cashierWaypoint = 0;
        guidedShelf = null;
        guideArrived = false;
        ShowStaffed(false);
    }

    internal void TickSales(HuishanStreetCrowd crowd, float delta)
    {
        if (actors.Count == 0)
            return;

        var cashier = actors[0];
        int target = Mathf.Min(cashierWaypoint, cashierRoute.Length - 1);
        bool arrived = cashier.WalkTo(cashierRoute[target].position, delta);
        if (arrived && cashierWaypoint < cashierRoute.Length)
            cashierWaypoint++;
        cashier.ShowTask(Cashier == null ? "走向柜台" : crowd.QueueCount > 0 ? "收银" : "柜台待客");

        if (actors.Count < 2)
            return;

        // 第二位销售学徒去找正在挑选泥人的顾客，到达附近才会协助挑选。
        guidedShelf = crowd.BrowsingRequest();
        var guide = actors[1];
        Vector2 destination = guidedShelf == null ? guideStandby.position
            : guidedShelf.position + new Vector3(-.39f, -.50f, 0f);
        guideArrived = WalkAlongAisle(guide, destination, guideAisle.position.y, delta);
        guide.ShowTask(guidedShelf == null ? "候客" : guideArrived ? "介绍泥人" : "前往货架");
    }

    internal HuishanApprenticeActor GuideAt(Transform shelf) => guideArrived && guidedShelf == shelf ? actors[1] : null;

    internal void ShowStaffed(bool staffed)
    {
        if (staffedMark.gameObject.activeSelf != staffed)
            staffedMark.gameObject.SetActive(staffed);
    }

    internal static bool WalkAlongAisle(HuishanApprenticeActor actor, Vector2 destination, float aisle, float delta)
    {
        // 横向换工位先退到通道，再走到目标的同一列，避免穿过柜台和工作桌。
        Vector2 point = actor.transform.position;
        if (Mathf.Abs(point.x - destination.x) > .06f)
        {
            if (Mathf.Abs(point.y - aisle) > .04f)
                actor.WalkTo(new Vector2(point.x, aisle), delta);
            else
                actor.WalkTo(new Vector2(destination.x, aisle), delta);
            return false;
        }

        return actor.WalkTo(destination, delta);
    }
}
