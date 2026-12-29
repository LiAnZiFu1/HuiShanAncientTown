using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
internal sealed class HuishanStoryProgress
{
    public List<string> completed;
    public string activeId;
    public int count;
    public SummerProgress summer;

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

public sealed partial class HuishanStoryDirector : MonoBehaviour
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
    internal bool PausesWorld => view.PausesWorld || Performing;
    internal bool TeachingCraft => Step=="make-a-sample";
    internal bool WaitingForTrial => Step=="trial" && summer.trial==0;
    internal bool WantsCustomer => Step == "first-customer";

    private HuishanStoryConfig.Task Current => index < chapter.Tasks.Length ? chapter.Tasks[index] : null;

    internal bool IsComplete(int row) => completed.Contains(chapter.Tasks[row].id);


    private string Step => Current?.id;
    internal string Lesson(out Vector2 point) => shop.Lesson(Step,out point);
    internal void Frame(Camera camera) => play.Frame(camera);
    internal bool Performing => play != null && play.Playing;
    private SummerProgress summer = new SummerProgress();
    private HuishanScenePlay play;

    private void Awake()
    {
        play = gameObject.AddComponent<HuishanScenePlay>();
        play.Setup(view,shop);
    }

    internal void Restore(HuishanStoryProgress progress)
    {
        completed.Clear();
        if (progress?.completed != null)
            completed.UnionWith(progress.completed);

        // 沿用开店教学的任务编号。旧档只要已见过第一位顾客，就用一封来信补上陆遥的委托。
        summer = progress?.summer?.Copy() ?? new SummerProgress();
        index = 0;
        while (Current != null && completed.Contains(Step)) index++;
        if (completed.Count>0 || summer.met) summer.started=true;
        count = 0;
        Changed?.Invoke(false);
    }

    internal HuishanStoryProgress Capture() => new HuishanStoryProgress
    {
        completed = new List<string>(completed), activeId = Step, count = count, summer = summer.Copy()
    };

    internal void NotifyProgressChanged() => Changed?.Invoke(true);
    internal static int Target(HuishanStoryConfig.Task task) => Mathf.Max(1, task.target);

    private void Complete()
    {
        if (Current == null) return;
        completed.Add(Step);
        do { index++; } while (Current != null && completed.Contains(Step));
        count = 0;
        NotifyProgressChanged();
    }

    internal bool Converse(HuishanDialogueRole role, string name, Transform actor)
    {
        if (Performing) return false;
        if (role == HuishanDialogueRole.Customer && name == "陆遥" && WantsCustomer)
        {
            play.Meet(actor);
            play.Play("intro", choice => play.Play(choice == 0 ? "photo" : "seat", _ =>
            {
                summer.met = true;
                summer.askedPhoto = choice == 0;
                Complete();
                CheckStock();
            }), "让我看看照片", "怎么挑了个边座？");
            return true;
        }

        if (role == HuishanDialogueRole.Apprentice && PartnerStory(name,actor)) return true;
        var lines = chapter.Greeting(role);
        if (lines == null || lines.Length == 0) return false;
        view.ShowDialogue(name, lines, null);
        return true;
    }
}
