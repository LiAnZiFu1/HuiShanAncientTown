using System.Collections.Generic;
using UnityEngine;

public sealed class HuishanShopCrew : MonoBehaviour
{
    private sealed class SalesJob
    {
        internal Transform customer;
        internal bool pitching;
        internal Vector2 destination;
        internal Vector3[] path;
        internal int waypoint;
    }

    [SerializeField] private HuishanApprenticeActor actorPrefab;
    [SerializeField] private Transform[] cashierRoute;
    [SerializeField] private Transform guideStandby;
    [SerializeField] private HuishanShopNavigation navigation;
    [SerializeField] private SpriteRenderer staffedMark;
    [SerializeField] private Color cashierColor = new Color32(119, 147, 119, 255);
    [SerializeField] private Color helperColor = new Color32(155, 92, 119, 255);

    private readonly List<HuishanApprenticeActor> actors = new List<HuishanApprenticeActor>();
    private readonly List<SalesJob> jobs = new List<SalesJob>();
    private readonly HashSet<Transform> claimed = new HashSet<Transform>();

    internal IReadOnlyList<HuishanApprenticeActor> Actors => actors;

    internal HuishanApprenticeActor Cashier
    {
        get
        {
            if (actors.Count == 0 || jobs[0].customer != null)
                return null;

            return ((Vector2)(actors[0].transform.position - cashierRoute[^1].position)).sqrMagnitude < .045f
                ? actors[0] : null;
        }
    }

    // 候客位置按两排错开，六人同岗也不会挤在柜台旁。
    private Vector3 Standby(int index) => guideStandby.position +
        new Vector3((index%3-1)*1.2f, -(index/3)*1.38f, 0);

    internal void Begin(HuishanBusiness business, ApprenticeRole role, Transform workshopSpawn = null)
    {
        Clear();
        foreach (HuishanApprenticeRecord record in business.Hired)
        {
            if (record.role != role)
                continue;

            int index = actors.Count;
            Vector3 spawn = workshopSpawn == null
                ? (index == 0 ? cashierRoute[0].position : Standby(index))
                : workshopSpawn.position + new Vector3(1.25f+index%3*1.28f,-(index/3)*1.4f,0);
            var actor = Instantiate(actorPrefab, spawn, Quaternion.identity, transform);
            actor.Setup(business.Profile(record.id), record.skills, business.SkillSystem,
                index == 0 ? cashierColor : helperColor);
            actor.ShowTask(role == ApprenticeRole.Sales ? "上岗" : "候工");
            actors.Add(actor);
            jobs.Add(new SalesJob());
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
        jobs.Clear();
        claimed.Clear();
        ShowStaffed(false);
    }

    internal void TickSales(HuishanStreetCrowd crowd, bool playerAtRegister, float delta)
    {
        bool waiting = crowd.QueueCount > 0;
        claimed.Clear();
        for (int index = 0; index < actors.Count; index++)
        {
            var actor = actors[index];
            var job = jobs[index];
            // 有顾客排队且玩家没在收银时，第一位销售优先补柜台。余下的人在柜台有人后继续导购。
            bool mayGuide = !waiting || playerAtRegister || (index > 0 && Cashier != null);
            if (mayGuide && crowd.TryFindGuideRequest(actor.transform.position, claimed, job.customer,
                    out Transform customer, out Vector2 destination, out bool browsing))
            {
                claimed.Add(customer);
                job.customer = customer;
                bool arrived = WalkSalesRoute(actor, job, destination, delta);
                job.pitching = arrived && browsing && ((Vector2)(customer.position - actor.transform.position)).sqrMagnitude <= .45f;
                actor.ShowTask(job.pitching ? "推荐泥人" : arrived ? "等候顾客" : "前往招呼");
                continue;
            }

            job.customer = null;
            job.pitching = false;
            if (index == 0 && !playerAtRegister)
            {
                bool arrived = WalkSalesRoute(actor, job, cashierRoute[^1].position, delta);
                actor.ShowTask(!arrived ? "走向柜台" : waiting ? "收银" : "柜台待客");
            }
            else
            {
                Vector2 standby = Standby(index);
                WalkSalesRoute(actor, job, standby, delta);
                actor.ShowTask("候客");
            }
        }
    }

    private bool WalkSalesRoute(HuishanApprenticeActor actor, SalesJob job, Vector2 target, float delta)
    {
        // 顾客换位或需要补柜台时才重新规划，正常行走继续使用已有路线。
        if (job.path == null || job.destination != target)
        {
            job.path = navigation.BuildPath(actor.transform.position, target);
            job.destination = target;
            job.waypoint = 0;
        }

        if (job.path.Length == 0)
            return false;
        if (job.waypoint == job.path.Length)
            return true;

        if (actor.WalkTo(job.path[job.waypoint], delta))
            job.waypoint++;
        return job.waypoint == job.path.Length;
    }

    internal HuishanApprenticeActor GuideFor(Transform customer)
    {
        // 走到顾客身旁并开始推荐后，才把口才、推荐效果和成交经验归给这位学徒。
        for (int index = 0; index < jobs.Count; index++)
        {
            if (jobs[index].customer == customer && jobs[index].pitching)
                return actors[index];
        }
        return null;
    }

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
