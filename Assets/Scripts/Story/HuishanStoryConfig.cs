using System;
using UnityEngine;

internal enum HuishanStorySignal
{
    CustomerConversation,
    FinishedFigurine,
    Sale,
    Hire,
    ApprenticeConversation,
    TownVisit
}

internal enum HuishanDialogueRole
{
    Customer,
    Apprentice
}

[CreateAssetMenu(menuName = "惠山古镇/章节与对话", fileName = "泥人铺开张记")]
public sealed class HuishanStoryConfig : ScriptableObject
{
    [Serializable]
    internal struct Line
    {
        public bool playerSpeaks;
        [TextArea] public string text;
    }

    [Serializable]
    internal sealed class Task
    {
        [Tooltip("存档按编号匹配任务，发布后保留现有编号。")]
        public string id;
        public string title;
        [TextArea] public string description;
        [TextArea] public string objective;
        public HuishanStorySignal signal;
        [Min(1)] public int target = 1;
        public Line[] dialogue;
    }

    [SerializeField] private string chapterTitle = "泥人铺开张记";
    [SerializeField] private Task[] tasks = Array.Empty<Task>();
    [SerializeField] private Line[] customerGreetings = Array.Empty<Line>();
    [SerializeField] private Line[] apprenticeGreetings = Array.Empty<Line>();

    internal string ChapterTitle => chapterTitle;
    internal Task[] Tasks => tasks;
    internal Line[] Greeting(HuishanDialogueRole role) =>
        role == HuishanDialogueRole.Customer ? customerGreetings : apprenticeGreetings;
}
