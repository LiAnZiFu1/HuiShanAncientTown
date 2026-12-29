using System;
using System.Collections.Generic;
using UnityEngine;

// 每件泥人只记录已经完成的工序。跨时段时，搬运中的工件回到上一个工位。
[Serializable]
internal sealed class HuishanWorkRecord
{
    public HuishanCraftStep next;
    public FigurineKind kind;
    public FigurineQuality quality;
    public string lastHelper;

    internal HuishanWorkRecord Copy() => (HuishanWorkRecord)MemberwiseClone();
    internal bool Valid => next >= HuishanCraftStep.PrepareClay && next <= HuishanCraftStep.Store &&
        (uint)kind < HuishanWarehouse.CraftKindCount && (uint)quality < HuishanWarehouse.QualityCount;
}

internal sealed class HuishanWorkshopProduction
{
    private sealed class Job
    {
        internal HuishanWorkRecord data;
        internal HuishanWorkpiece piece;
        internal HuishanApprenticeActor helper;
        internal bool carrying;
        internal float delay, remaining, duration;
        internal HuishanCraftStep Next => data.next;
        internal HuishanCraftStep Source => Next == HuishanCraftStep.PrepareClay ? Next : Next - 1;
    }

    private readonly List<Job> jobs = new();
    private readonly HuishanBusiness business;
    private readonly HuishanSupplies supplies;
    private readonly Transform playerHands;
    private readonly Action<string> levelUp;
    private readonly Action<FigurineKind, FigurineQuality, string> store;
    private HuishanWorkshopRoom room;
    private IReadOnlyList<HuishanApprenticeActor> crew;
    private Job playerJob;
    internal bool PlayerBusy => playerJob != null && playerJob.remaining > 0;

    // 只观察真实工件。未拿起时指向上一张工作台，拿起后再指向下一道工序。
    // 读档、选错品种、跨时段继续制作时，无需额外保存一套教学进度。
    internal string FirstLesson(out Vector2 point)
    {
        point = default;
        if (!room || PlayerBusy) return null;
        var piece = playerJob;
        if (piece==null)
        {
            foreach (var job in jobs)
                if (job.data.kind==FigurineKind.Afu && !job.helper && job.remaining<=0)
                {
                    piece=job;
                    break;
                }
        }
        var stage = piece==null ? HuishanCraftStep.PrepareClay : piece.carrying ? piece.Next : piece.Source;
        point = room.InteractionPoint(stage);
        if (piece==null)
        {
            foreach(var job in jobs)
                if(job.data.kind==FigurineKind.Afu && job.helper)
                {
                    point=job.helper.transform.position;
                    return "学徒正在帮你做阿福";
                }
            return WaitingAt(stage)==null ? "1 · 泥料架 · 按 E 选大阿福" : "泥料架 · 按 R 另做大阿福";
        }
        if (!piece.carrying)
            return piece.Next switch
            {
                HuishanCraftStep.ShapeBlank => "按 E 拿起泥团",
                HuishanCraftStep.Paint => "按 E 拿起泥坯",
                HuishanCraftStep.Store => "按 E 拿起成品",
                _ => "按 E 继续备泥"
            };
        return stage switch
        {
            HuishanCraftStep.ShapeBlank => "2 · 制作台 · 按 E 制坯",
            HuishanCraftStep.Paint => "3 · 彩绘台 · 按 E 上色",
            _ => "4 · 晾干架 · 按 E 入库"
        };
    }

    internal HuishanWorkshopProduction(HuishanBusiness business, HuishanSupplies supplies, Transform hands,
        Action<string> levelUp, Action<FigurineKind, FigurineQuality, string> store)
    {
        this.business = business;
        this.supplies = supplies;
        playerHands = hands;
        this.levelUp = levelUp;
        this.store = store;
    }

    internal List<HuishanWorkRecord> Snapshot() => jobs.ConvertAll(j => j.data.Copy());

    internal void Restore(List<HuishanWorkRecord> records)
    {
        Leave();
        jobs.Clear();
        foreach (var record in records)
            jobs.Add(new Job { data = record.Copy() });
    }

    internal void Enter(HuishanWorkshopRoom stage, IReadOnlyList<HuishanApprenticeActor> apprentices)
    {
        room = stage;
        crew = apprentices;
        foreach (var job in jobs)
        {
            job.piece = room.CreateWorkpiece();
            job.piece.Show(job.data.kind, job.Next);
        }
        Arrange();
    }

    internal void Leave()
    {
        if (!room) return;
        foreach (var job in jobs)
        {
            Release(job);
            RemovePiece(job);
        }
        room.ShowProgress(HuishanCraftStep.None);
        room = null;
        crew = null;
    }

    private static void RemovePiece(Job job)
    {
        job.piece.gameObject.SetActive(false);
        UnityEngine.Object.Destroy(job.piece.gameObject);
        job.piece = null;
    }

    private void Release(Job job)
    {
        if (job == playerJob) playerJob = null;
        if (job.helper) job.helper.ShowTask("候工");
        job.helper = null;
        job.carrying = false;
        job.remaining = 0;
        job.delay = room.AssistDelay;
    }

    // 正在加工的放在正中，完成上一步的依次摆在台边，不会因新建工件被覆盖。
    private void Arrange()
    {
        for (var step = HuishanCraftStep.PrepareClay; step <= HuishanCraftStep.Paint; step++)
        {
            int index = 0;
            foreach (var job in jobs)
            {
                if (job.carrying || job.remaining > 0 || job.Source != step) continue;
                job.piece.PlaceAt(room.Socket(step));
                // 台面只摆两排，额外的工件向上叠放，防止延伸到走道。
                int column = (index / 2) % 2;
                float x = (index % 2 == 0 ? -1 : 1) * (.73f + column * .68f);
                job.piece.transform.position += new Vector3(x, -.39f * ((index / 4) % 2) + .07f * Mathf.Min(4, index / 8), 0);
                index++;
            }
        }
    }

    // 同一台面同时只加工一件。学徒搬运前先预留目的地，玩家可在其他工位并行操作。
    private bool Occupied(HuishanCraftStep step, Job except = null)
    {
        foreach (var j in jobs)
            if (j != except && j.Next == step && (j.helper || j.remaining > 0 || j.carrying)) return true;
        return false;
    }

    private Job WaitingAt(HuishanCraftStep step)
    {
        foreach (var j in jobs)
            if (j.Source == step && j.remaining <= 0 && !j.carrying && !Occupied(j.Next, j)) return j;
        return null;
    }

    internal bool CanPrepare(Vector2 point, float radiusSquared) =>
        room && playerJob == null && !Occupied(HuishanCraftStep.PrepareClay) &&
        room.StepInReach(point, radiusSquared) == HuishanCraftStep.PrepareClay;

    internal bool Use(Vector2 position, float radiusSquared)
    {
        if (PlayerBusy) return false;
        var near = room.StepInReach(position, radiusSquared);
        if (playerJob != null)
        {
            if (near == playerJob.Next) Process(playerJob);
            return false;
        }
        var job = WaitingAt(near);
        if (job == null) return CanPrepare(position, radiusSquared);
        // 学徒还没取走时，玩家可主动接手。已经在手上的工件不会被抢走。
        Release(job);
        playerJob = job;
        if (job.Source == job.Next) Process(job);
        else
        {
            job.carrying = true;
            job.piece.PlaceAt(playerHands);
            Arrange();
        }
        return false;
    }

    internal void SelectRecipe(FigurineKind kind, Vector2 position, float radiusSquared)
    {
        if (!CanPrepare(position, radiusSquared) || (uint)kind >= HuishanWarehouse.CraftKindCount) return;
        playerJob = new Job
        {
            data = new HuishanWorkRecord { next = HuishanCraftStep.PrepareClay, kind = kind },
            piece = room.CreateWorkpiece()
        };
        jobs.Add(playerJob);
        playerJob.piece.Show(kind, playerJob.Next);
        Process(playerJob);
    }

    internal string InteractionHint(Vector2 position, float radiusSquared, out Transform target)
    {
        target = null;
        var near = room.StepInReach(position, radiusSquared);
        if (near == HuishanCraftStep.None || PlayerBusy) return null;
        if (playerJob != null)
        {
            if (near != playerJob.Next) return null;
            target = room.FocusTarget(near);
            return near == HuishanCraftStep.Store ? "入库成品" : "放下并" + HuishanWorkshopRoom.StepName(near);
        }
        var job = WaitingAt(near);
        bool prepare = CanPrepare(position, radiusSquared);
        if (job == null && !prepare) return null;
        target = room.FocusTarget(near);
        if (job == null) return "选择泥人";
        string take = job.Source == job.Next ? "继续备泥" : "拿起" + HuishanWarehouse.NameOf(job.data.kind);
        return prepare ? take + "   R 另备一件" : take;
    }

    private void Process(Job job)
    {
        job.carrying = false;
        if (job.Next == HuishanCraftStep.Store)
        {
            var data = job.data;
            Release(job);
            jobs.Remove(job);
            RemovePiece(job);
            Arrange();
            HuishanSound.Cue("木扣");
            store(data.kind, data.quality, data.lastHelper);
            return;
        }
        // 多名学徒同时加工时，同类音效不叠加，主角手中的工件更清晰。
        string sound = job.Next switch
        {
            HuishanCraftStep.ShapeBlank => "捏坯",
            HuishanCraftStep.Paint => "落笔",
            _ => "拍泥"
        };
        HuishanSound.Cue(sound, job.helper ? .31f : .56f, .16f);
        job.piece.PlaceAt(room.Socket(job.Next));
        var skills = job.helper ? job.helper.Skills : business.PlayerSkills;
        job.duration = job.remaining = business.SkillSystem.StepSeconds(job.Next, skills) * supplies.TimeFactor;
        if (job.helper) job.helper.ShowTask(HuishanWorkshopRoom.StepName(job.Next));
    }

    internal void Tick(float delta)
    {
        // 倒序走动，入库可安全移除当前工件。每人只推进自己的计时和移动。
        for (int i = jobs.Count - 1; i >= 0; --i)
        {
            var job = jobs[i];
            if (job.remaining > 0)
            {
                job.remaining -= delta;
                if (job.remaining <= 0) FinishStep(job);
                else job.piece.AnimateWork(1 - job.remaining / job.duration);
            }
            else if (job.helper)
            {
                var point = room.HelperPoint(job.carrying ? job.Next : job.Source);
                if (!HuishanShopCrew.WalkAlongAisle(job.helper, point, room.AisleY, delta)) continue;
                if (!job.carrying && job.Source != job.Next)
                {
                    job.carrying = true;
                    job.helper.ShowTask("搬运工件");
                    job.piece.PlaceAt(job.helper.Hands);
                    Arrange();
                }
                else Process(job);
            }
            else job.delay -= delta;
        }

        foreach (var actor in crew) Assign(actor, delta);
        for (var step = HuishanCraftStep.PrepareClay; step <= HuishanCraftStep.Store; step++)
        {
            bool highlight = playerJob != null && playerJob.Next == step;
            float progress = 0;
            foreach (var job in jobs)
                if (job.Next == step && job.remaining > 0) progress = 1f - job.remaining / job.duration;
            room.ShowStation(step, highlight || progress > 0, progress);
        }
    }

    private void Assign(HuishanApprenticeActor actor, float delta)
    {
        Job best = null;
        foreach (var j in jobs)
        {
            if (j.helper == actor) return;
            if (j == playerJob || j.helper || j.delay > 0 || Occupied(j.Next)) continue;
            // 成品先入库，其次彩绘、制坯、备泥。同工序按先来先做。
            if (best == null || j.Next > best.Next) best = j;
        }
        if (best == null)
        {
            // 空闲时让开工位，避免已交货的学徒挡住下一位。
            if (((Vector2)actor.transform.position - actor.RestPoint).sqrMagnitude > .01f)
                HuishanShopCrew.WalkAlongAisle(actor,actor.RestPoint,room.AisleY,delta);
            return;
        }
        best.helper = actor;
        actor.ShowTask("去取" + HuishanWarehouse.NameOf(best.data.kind));
    }

    private void FinishStep(Job job)
    {
        var data = job.data;
        if (job.helper) data.lastHelper = job.helper.Profile.displayName;
        var skills = job.helper ? job.helper.Skills : business.PlayerSkills;
        var system = business.SkillSystem;
        if (job.Next == HuishanCraftStep.Paint)
            data.quality = system.RollQuality(UnityEngine.Random.value, skills, supplies.PaintBonus);
        if (system.RecordStep(skills, job.Next, supplies.StepExperience))
        {
            string who = job.helper ? job.helper.Profile.displayName : "你";
            levelUp($"{who}的技艺升到 {system.Level(skills, HuishanSkill.Craft)} 级");
        }
        // 主角完成后留出自己取件的时间。学徒完成后立刻续接，避免反复折返备泥台。
        bool assisted = job.helper != null;
        data.next++;
        Release(job);
        if (assisted) job.delay = 0;
        job.piece.Show(data.kind, data.next);
        Arrange();
    }
}
