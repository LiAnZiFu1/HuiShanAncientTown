using System;
using System.Collections.Generic;

internal enum ApprenticeRole { Idle, Sales, Workshop }
internal enum StaffAction { Refresh, Hire, Assign }

[Serializable]
internal sealed class HuishanApprenticeRecord
{
    public string id;
    public ApprenticeRole role;
    public HuishanCharacterSkills skills;

    internal HuishanApprenticeRecord Copy() => new HuishanApprenticeRecord { id = id, role = role, skills = skills?.Copy() };
}

[Serializable]
internal sealed class HuishanStaffState
{
    public bool initialized;
    public List<string> candidates;
    public List<HuishanApprenticeRecord> hired;
}

internal sealed class HuishanBusiness
{
    private readonly HuishanGameConfig config;
    private readonly List<string> candidates = new List<string>();
    private readonly List<HuishanApprenticeRecord> hired = new List<HuishanApprenticeRecord>();

    internal HuishanSkillSystem SkillSystem { get; }
    internal HuishanCharacterSkills PlayerSkills { get; private set; } = new HuishanCharacterSkills();
    internal IReadOnlyList<string> Candidates => candidates;
    internal IReadOnlyList<HuishanApprenticeRecord> Hired => hired;

    internal HuishanBusiness(HuishanGameConfig config)
    {
        this.config = config;
        SkillSystem = new HuishanSkillSystem(config);
        RollCandidates(false);
    }

    internal void Restore(HuishanCharacterSkills playerSkills, HuishanStaffState staff)
    {
        PlayerSkills = playerSkills.Copy();
        if (staff != null && staff.initialized)
            RestoreStaff(staff);
    }

    internal void RestoreStaff(HuishanStaffState state)
    {
        hired.Clear();
        candidates.Clear();
        foreach (HuishanApprenticeRecord record in state.hired)
        {
            var profile = Profile(record.id);
            if (profile == null)
                continue;

            var restored = record.Copy();
            restored.skills ??= SkillSystem.NewApprentice(profile);
            hired.Add(restored);
        }

        foreach (string id in state.candidates)
        {
            if (Profile(id) != null)
                candidates.Add(id);
        }
    }

    internal HuishanStaffState CaptureStaff()
    {
        // 快照深拷贝名单、岗位和经验，存档失败时可以整体回滚。
        return new HuishanStaffState
        {
            initialized = true,
            candidates = new List<string>(candidates),
            hired = hired.ConvertAll(row => row.Copy())
        };
    }

    internal static bool IsValidStaff(HuishanStaffState staff)
    {
        if (staff == null || !staff.initialized)
            return true;
        if (staff.hired == null || staff.candidates == null)
            return false;

        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (HuishanApprenticeRecord record in staff.hired)
        {
            if (record == null || string.IsNullOrEmpty(record.id) || !ids.Add(record.id)
                || (uint)record.role > (uint)ApprenticeRole.Workshop
                || (record.skills != null && !HuishanCharacterSkills.IsValid(record.skills)))
                return false;
        }

        foreach (string id in staff.candidates)
        {
            if (string.IsNullOrEmpty(id) || !ids.Add(id))
                return false;
        }

        return true;
    }

    internal HuishanGameConfig.ApprenticeProfile Profile(string id) =>
        Array.Find(config.ApprenticeProfiles, profile => profile != null && profile.id == id);

    internal bool CanRefresh => Array.Exists(config.ApprenticeProfiles, profile => profile != null &&
        !string.IsNullOrWhiteSpace(profile.id) && !candidates.Contains(profile.id) && !hired.Exists(row => row.id == profile.id));

    internal bool TryChange(StaffAction action, string id, ApprenticeRole role, int cash, out int cost, out string message)
    {
        cost = 0;
        switch (action)
        {
            case StaffAction.Refresh:
                if (!CanRefresh)
                {
                    message = "目前没有其他候选人。";
                    return false;
                }

                if (cash < config.RefreshPrice)
                {
                    message = "余额不足，无法刷新候选。";
                    return false;
                }

                cost = config.RefreshPrice;
                RollCandidates(true);
                message = "已换入新的候选学徒。";
                return true;
            case StaffAction.Hire:
                var profile = Profile(id);
                if (profile == null || !candidates.Contains(id) || hired.Count >= config.ApprenticeLimit)
                {
                    message = "候选已变动，或学徒名额已满。";
                    return false;
                }

                if (cash < profile.hirePrice)
                {
                    message = "余额不足，无法雇佣这名学徒。";
                    return false;
                }

                cost = profile.hirePrice;
                candidates.Remove(id);
                hired.Add(new HuishanApprenticeRecord { id = id, role = ApprenticeRole.Idle, skills = SkillSystem.NewApprentice(profile) });
                message = $"已雇佣{profile.displayName}，可以给学徒安排岗位。";
                return true;
            case StaffAction.Assign:
                var record = hired.Find(person => person.id == id);
                if (record == null || record.role == role || (uint)role > (uint)ApprenticeRole.Workshop)
                {
                    message = "请选择一个新的岗位。";
                    return false;
                }

                record.role = role;
                message = $"已为{Profile(id).displayName}更新岗位。";
                return true;
            default:
                message = "无法完成此操作。";
                return false;
        }
    }

    private void RollCandidates(bool replace)
    {
        var pool = new List<string>();
        var previous = new List<string>();
        // 优先抽进新面孔。池子不够大时再用原来的候选补齐，且学徒只会出现一次。
        foreach (var profile in config.ApprenticeProfiles)
        {
            if (profile == null || string.IsNullOrWhiteSpace(profile.id) || hired.Exists(row => row.id == profile.id))
                continue;

            var group = replace && candidates.Contains(profile.id) ? previous : pool;
            if (!group.Contains(profile.id))
                group.Add(profile.id);
        }

        candidates.Clear();
        Draw(pool);
        Draw(previous);
    }

    private void Draw(List<string> pool)
    {
        while (pool.Count > 0 && candidates.Count < config.CandidateCount)
        {
            int index = UnityEngine.Random.Range(0, pool.Count);
            candidates.Add(pool[index]);
            pool.RemoveAt(index);
        }
    }
}
