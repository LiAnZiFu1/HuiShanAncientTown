using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
internal sealed class HuishanStoryProgress
{
    public List<string> completed;
    public string activeId;
    public int count;

    internal static bool IsValid(HuishanStoryProgress progress)
    {
        if (progress == null)
            return true;
        if (progress.count < 0)
            return false;
        if (progress.completed == null)
            return progress.count == 0;

        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (string id in progress.completed)
        {
            if (string.IsNullOrEmpty(id) || !ids.Add(id))
                return false;
        }
        return true;
    }
}

public sealed class HuishanStoryDirector : MonoBehaviour
{
    [SerializeField] private HuishanStoryConfig chapter;
    [SerializeField] private HuishanStreetShop shop;
    [SerializeField] private HuishanStoryUI view;

    private readonly HashSet<string> completed = new HashSet<string>(StringComparer.Ordinal);
    private int index;
    private int count;

    internal event Action<bool> Changed;

    internal IReadOnlyList<HuishanStoryConfig.Task> Tasks => chapter.Tasks;
    internal string ChapterTitle => chapter.ChapterTitle;
    internal HuishanStoryConfig.Line[] Greeting(HuishanDialogueRole role) => chapter.Greeting(role);
    internal int ActiveIndex => index;
    internal int ActiveCount => count;
    internal bool PausesWorld => view.PausesWorld;
    internal bool WantsCustomer => Current?.signal == HuishanStorySignal.CustomerConversation;

    private HuishanStoryConfig.Task Current => index < chapter.Tasks.Length ? chapter.Tasks[index] : null;

    internal bool IsComplete(int row) => completed.Contains(chapter.Tasks[row].id);

    internal void Restore(HuishanStoryProgress progress)
    {
        completed.Clear();
        if (progress?.completed != null)
            completed.UnionWith(progress.completed);

        index = 0;
        SkipCompleted();
        count = Current != null && progress != null && progress.activeId == Current.id
            ? Mathf.Clamp(progress.count, 0, Target(Current) - 1)
            : 0;
        ReconcileRoster();
        // 存档恢复只同步视图，加载已有进度不会显示成刚刚发生的更新。
        Changed?.Invoke(false);
    }

    internal HuishanStoryProgress Capture()
    {
        var history = new List<string>();
        // 写入顺序与日志一致，便于查看存档及排查进度。
        foreach (var task in chapter.Tasks)
        {
            if (completed.Contains(task.id))
                history.Add(task.id);
        }

        return new HuishanStoryProgress { completed = history, activeId = Current?.id, count = count };
    }

    internal void Observe(HuishanStorySignal signal)
    {
        if (Current == null || Current.signal != signal)
            return;

        count++;
        if (count >= Target(Current))
        {
            CompleteCurrent();
            ReconcileRoster();
        }

        NotifyProgressChanged();
    }

    internal void NotifyProgressChanged() => Changed?.Invoke(true);

    internal bool Converse(HuishanDialogueRole role, string name)
    {
        var signal = role == HuishanDialogueRole.Customer
            ? HuishanStorySignal.CustomerConversation : HuishanStorySignal.ApprenticeConversation;
        var lines = Current?.signal == signal && Current.dialogue?.Length > 0
            ? Current.dialogue : chapter.Greeting(role);
        if (lines == null || lines.Length == 0)
            return false;

        // 关闭中途的对话不计任务，读完最后一句才发送交谈完成事件。
        var activeTask = Current;
        view.ShowDialogue(name, lines, () =>
        {
            if (ReferenceEquals(Current, activeTask))
                Observe(signal);
        });
        return true;
    }

    internal static int Target(HuishanStoryConfig.Task task) => Mathf.Max(1, task.target);

    internal bool ReconcileRoster()
    {
        // 老存档可能已经雇过学徒。进到招募目标时直接认领现有名单。
        bool changed = false;
        while (Current?.signal == HuishanStorySignal.Hire && shop.Business.Hired.Count >= Target(Current))
        {
            CompleteCurrent();
            changed = true;
        }
        return changed;
    }

    private void CompleteCurrent()
    {
        completed.Add(Current.id);
        index++;
        count = 0;
        SkipCompleted();
    }

    private void SkipCompleted()
    {
        while (Current != null && completed.Contains(Current.id))
            index++;
    }
}
