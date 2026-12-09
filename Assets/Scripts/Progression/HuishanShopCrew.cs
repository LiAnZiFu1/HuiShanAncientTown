using System.Collections.Generic;
using UnityEngine;

public sealed class HuishanShopCrew : MonoBehaviour
{
    private sealed class SalesJob
    {
        internal Transform customer;
        internal bool pitching;
    }

    [SerializeField] private HuishanApprenticeActor actorPrefab;
    [SerializeField] private Transform[] cashierRoute;
    [SerializeField] private Transform guideStandby;
    [SerializeField] private Transform guideAisle;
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

    internal void Begin(HuishanBusiness business, ApprenticeRole role, Transform workshopSpawn = null)
    {
        Clear();
        foreach (HuishanApprenticeRecord record in business.Hired)
        {
            if (record.role != role)
                continue;

            int index = actors.Count;
            Vector3 spawn = workshopSpawn == null
                ? (index == 0 ? cashierRoute[0].position : guideStandby.position + Vector3.left * ((index - 1) * .45f))
                : workshopSpawn.position + Vector3.right * (1f + index * .82f);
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
        float aisle = guideAisle.position.y;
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
                bool arrived = WalkAlongAisle(actor, destination, aisle, delta);
                job.pitching = arrived && browsing && ((Vector2)(customer.position - actor.transform.position)).sqrMagnitude <= .45f;
                actor.ShowTask(job.pitching ? "推荐泥人" : arrived ? "等候顾客" : "前往招呼");
                continue;
            }

            job.customer = null;
            job.pitching = false;
            if (index == 0 && !playerAtRegister)
            {
                bool arrived = WalkAlongAisle(actor, cashierRoute[^1].position, aisle, delta);
                actor.ShowTask(!arrived ? "走向柜台" : waiting ? "收银" : "柜台待客");
            }
            else
            {
                Vector2 standby = guideStandby.position + Vector3.left * (index * .45f);
                WalkAlongAisle(actor, standby, aisle, delta);
                actor.ShowTask("候客");
            }
        }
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
