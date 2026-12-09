using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public sealed class HuishanStoryUI : MonoBehaviour
{
    [SerializeField] private HuishanStoryDirector story;
    [SerializeField] private HuishanFigurineMenu menu;

    [Header("任务日志")]
    [SerializeField] private Button journalButton;
    [SerializeField] private TMP_Text journalBadge;
    [SerializeField] private GameObject journal;
    [SerializeField] private GameObject journalUpdate;
    [SerializeField] private TMP_Text chapterTitle;
    [SerializeField] private TMP_Text taskTitle;
    [SerializeField] private TMP_Text taskStatus;
    [SerializeField] private TMP_Text taskDescription;
    [SerializeField] private TMP_Text taskObjective;
    [SerializeField] private RectTransform rowsParent;
    [SerializeField] private HuishanQuestLogRow rowTemplate;

    [Header("对话")]
    [SerializeField] private GameObject dialogue;
    [SerializeField] private Button continueDialogue;
    [SerializeField] private TMP_Text speaker;
    [SerializeField] private TMP_Text dialogueText;
    [SerializeField] private TMP_Text lineCount;
    [SerializeField] private TMP_Text continueCaption;

    private readonly List<HuishanQuestLogRow> rows = new List<HuishanQuestLogRow>();
    private HuishanStoryConfig.Line[] lines;
    private Action onConversationFinished;
    private string speakerName;
    private int line;
    private int lastInputFrame;
    private int selected;

    internal bool PausesWorld => journal.activeInHierarchy || dialogue.activeInHierarchy;

    private void Awake()
    {
        journalButton.onClick.AddListener(ToggleJournal);
        continueDialogue.onClick.AddListener(AdvanceDialogue);
        journalUpdate.SetActive(false);
        story.Changed += OnStoryChanged;
    }

    private void Start()
    {
        PrepareStoryGlyphs();
        chapterTitle.text = story.ChapterTitle;
        for (int index = 0; index < story.Tasks.Count; index++)
        {
            int task = index;
            var row = Instantiate(rowTemplate, rowsParent);
            row.gameObject.name = story.Tasks[index].title;
            row.Button.onClick.AddListener(() => SelectTask(task));
            row.gameObject.SetActive(true);
            rows.Add(row);
        }
        RefreshJournal();
    }

    private void PrepareStoryGlyphs()
    {
        TMP_FontAsset font = chapterTitle.font;
        if (font.atlasPopulationMode == AtlasPopulationMode.Static)
            return;

        // 趁首次转场的黑幕还在加载章节文字，避免首次打开日志时动态字形尚未准备好。
        var glyphs = new StringBuilder("任务日志顾客学徒你进行中已完成未解锁目标关闭结束对话继续");
        glyphs.Append(story.ChapterTitle);
        foreach (var task in story.Tasks)
        {
            glyphs.Append(task.title).Append(task.description).Append(task.objective);
            AppendDialogue(glyphs, task.dialogue);
        }

        AppendDialogue(glyphs, story.Greeting(HuishanDialogueRole.Customer));
        AppendDialogue(glyphs, story.Greeting(HuishanDialogueRole.Apprentice));
        font.TryAddCharacters(glyphs.ToString());
    }

    private static void AppendDialogue(StringBuilder glyphs, HuishanStoryConfig.Line[] conversation)
    {
        if (conversation == null)
            return;

        foreach (var entry in conversation)
            glyphs.Append(entry.text);
    }

    private void OnDestroy() => story.Changed -= OnStoryChanged;

    private void Update()
    {
        if (menu.IsPanelReady(journal))
            journalUpdate.SetActive(false);

        if (!menu.IsShowing(dialogue))
        {
            onConversationFinished = null;
            return;
        }

        var keyboard = Keyboard.current;
        if (menu.IsPanelReady(dialogue) && keyboard != null && !keyboard.escapeKey.wasPressedThisFrame &&
            (keyboard.eKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame))
            AdvanceDialogue();
    }

    private void ToggleJournal()
    {
        menu.TogglePanel(journal);
        if (!menu.IsShowing(journal))
            return;

        selected = Mathf.Max(0, Mathf.Min(story.ActiveIndex, rows.Count - 1));
        RefreshJournal();
    }

    private void SelectTask(int task)
    {
        selected = task;
        RefreshJournal();
    }

    private void OnStoryChanged(bool updated)
    {
        // 任务更新时亮起标记。日志实际滑入并可阅读后再清掉，快速取消不会漏读。
        if (updated && !menu.IsPanelReady(journal))
            journalUpdate.SetActive(true);

        RefreshJournal();
    }

    private void RefreshJournal()
    {
        int finished = 0;
        for (int index = 0; index < story.Tasks.Count; index++)
        {
            if (story.IsComplete(index))
                finished++;
        }
        journalBadge.text = $"{finished}/{story.Tasks.Count}";
        if (!menu.IsShowing(journal) || rows.Count == 0)
            return;

        for (int index = 0; index < rows.Count; index++)
        {
            Color color = index == selected ? new Color32(225, 190, 130, 255)
                : index == story.ActiveIndex ? new Color32(231, 217, 171, 255)
                : new Color32(244, 228, 196, 255);
            string state = story.IsComplete(index) ? "完成" : index == story.ActiveIndex ? "进行中" : "未解锁";
            rows[index].Show(story.Tasks[index].title, state, color);
        }

        var task = story.Tasks[selected];
        bool complete = story.IsComplete(selected);
        bool active = selected == story.ActiveIndex;
        taskTitle.text = task.title;
        taskStatus.text = complete ? "已完成" : active ? $"进行中  {story.ActiveCount}/{HuishanStoryDirector.Target(task)}" : "未解锁";
        taskDescription.text = complete || active ? task.description : "完成前面的任务后解锁。";
        taskObjective.text = complete || active ? task.objective : string.Empty;
    }

    internal void ShowDialogue(string name, HuishanStoryConfig.Line[] conversation, Action finished)
    {
        lines = conversation;
        speakerName = name;
        line = 0;
        onConversationFinished = finished;
        lastInputFrame = Time.frameCount;
        menu.TogglePanel(dialogue);
        DrawLine();
    }

    private void AdvanceDialogue()
    {
        // E 打开对话和同一帧的按键监听不能跳过第一句。
        if (!menu.IsPanelReady(dialogue) || lastInputFrame == Time.frameCount)
            return;

        lastInputFrame = Time.frameCount;
        if (++line < lines.Length)
        {
            DrawLine();
            return;
        }

        var finished = onConversationFinished;
        onConversationFinished = null;
        menu.Close();
        finished?.Invoke();
    }

    private void DrawLine()
    {
        var current = lines[line];
        speaker.text = current.playerSpeaks ? "你" : speakerName;
        dialogueText.text = current.text;
        lineCount.text = $"{line + 1} / {lines.Length}";
        continueCaption.text = line + 1 == lines.Length ? "结束对话" : "继续";
    }
}
