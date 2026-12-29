using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.EventSystems;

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

    private readonly List<HuishanQuestLogRow> rows = new List<HuishanQuestLogRow>();
    private HuishanStoryConfig.Line[] lines;
    private Action onConversationFinished;
    private string speakerName;
    private int line;
    private int lastInputFrame;
    private int selected;
    private Button replay;

    // 复用标题的中文字体。按钮放在日志页眉，避免挤占可滚动的章节列表。
    private void BuildReplayButton()
    {
        var go = new GameObject("翻看对话", typeof(RectTransform), typeof(Image), typeof(Button));
        var rect = (RectTransform)go.transform;
        rect.SetParent(journal.transform, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
        rect.anchoredPosition = new Vector2(-28, -20);
        rect.sizeDelta = new Vector2(130, 43);
        replay = go.GetComponent<Button>();
        replay.targetGraphic = go.GetComponent<Image>();
        replay.targetGraphic.color = new Color32(47, 88, 91, 255);
        var label = Instantiate(chapterTitle, rect, false);
        label.rectTransform.anchorMin = Vector2.zero;
        label.rectTransform.anchorMax = Vector2.one;
        label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
        label.alignment = TextAlignmentOptions.Center;
        label.fontSize = 18;
        label.color = new Color32(255, 242, 208, 255);
        label.text = "翻看对话";
        label.raycastTarget = false;
        replay.onClick.AddListener(() =>
        {
            menu.CloseImmediately();
            story.Replay(story.Tasks[selected].id);
        });
        go.SetActive(false);
    }

    internal Canvas StoryCanvas => journalButton.GetComponentInParent<Canvas>(true).rootCanvas;
    internal TMP_FontAsset StoryFont => chapterTitle.font;
    private HuishanVisits visits;
    internal HuishanVisits Visits => visits ??= new HuishanVisits(menu,dialogue.transform.parent,StoryFont);
    internal bool PausesWorld => journal.activeInHierarchy || dialogue.activeInHierarchy || visits?.Visible == true;

    private void Awake()
    {
        journalButton.onClick.AddListener(ToggleJournal);
        SetupDialogueCard();
        journalUpdate.SetActive(false);
        story.Changed += OnStoryChanged;
    }

    private void Start()
    {
        // 预留四位数字的进度宽度，避免 12/12 与“任务日志”重叠。
        journalBadge.enableAutoSizing = true;
        journalBadge.fontSizeMin = 11;
        journalBadge.fontSizeMax = 15;
        journalBadge.alignment = TextAlignmentOptions.Center;
        foreach (var text in journalButton.GetComponentsInChildren<TMP_Text>(true))
            if (text.text == "任务日志") text.fontSize = 18;
        BuildReplayButton();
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

    private void OnDestroy()
    {
        visits?.Dispose();
        story.Changed -= OnStoryChanged;
    }

    private void Update()
    {
        visits?.Tick();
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

    private RectTransform lesson;
    private TMP_Text lessonText;
    private Camera worldCamera;

    // 小笺跟随实际工位、顾客或收银位，窗体打开即隐藏，不占用鼠标事件。
    private void LateUpdate()
    {
        var hint = story.Lesson(out Vector2 target);
        if (hint==null)
        {
            if (lesson && lesson.gameObject.activeSelf) lesson.gameObject.SetActive(false);
            return;
        }
        if (!lesson)
        {
            var ui = new HuishanShopWidgets(StoryFont);
            lesson=ui.Box(StoryCanvas.transform,"初次开店 · 引导",0,0,320,43,HuishanShopWidgets.Ink).rectTransform;
            lesson.anchorMin=lesson.anchorMax=new Vector2(.5f,.5f);
            lesson.pivot=new Vector2(.5f,0);
            lessonText=ui.Label(lesson,"",0,0,320,43,20,HuishanShopWidgets.Rice,true);
            ui.Box(lesson,"落点",155,43,10,8,HuishanShopWidgets.Amber);
        }
        if (!worldCamera) worldCamera=Camera.main;
        if (!worldCamera) return;
        Vector3 screen=worldCamera.WorldToViewportPoint(target);
        var size=((RectTransform)lesson.parent).rect.size;
        float x=Mathf.Clamp((screen.x-.5f)*size.x,164-size.x/2,size.x/2-164);
        float y=Mathf.Clamp((screen.y-.5f)*size.y+26,80-size.y/2,size.y/2-116);
        lesson.anchoredPosition=new Vector2(x,y);
        if (lessonText.text!=hint) lessonText.text=hint;
        if (!lesson.gameObject.activeSelf) lesson.gameObject.SetActive(true);
    }

    private void ToggleJournal()
    {
        menu.TogglePanel(journal);
        if (!menu.IsShowing(journal))
            return;

        selected = Mathf.Max(0, Mathf.Min(story.ActiveIndex, rows.Count - 1));
        RefreshJournal();
        // 日志打开时让当前章节滚到可见区域，兼容旧版只有六行的窗口。
        Canvas.ForceUpdateCanvases();
        var scroll = rowsParent.GetComponentInParent<ScrollRect>();
        if (scroll != null && rows.Count > 1) scroll.verticalNormalizedPosition = 1f - (float)selected / (rows.Count - 1);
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
        replay.gameObject.SetActive(complete && story.CanReplay(task.id));
        taskTitle.text = task.title;
        taskStatus.text = complete ? "已完成" : active ? "进行中" : "未解锁";
        taskDescription.text = complete || active ? task.description : "完成前面的任务后解锁。";
        taskObjective.text = active ? story.Objective : complete ? story.Keepsake(task.id) ?? task.objective : string.Empty;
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

    private void SetupDialogueCard()
    {
        // 复用原场景中的纸面和边框，收掉操作区，让正文下方只留一行内边距。
        var card = (RectTransform)dialogue.transform;
        var footer = (RectTransform)card.Find("底部操作分隔线");
        continueDialogue.gameObject.SetActive(false);
        lineCount.gameObject.SetActive(false);
        card.Find("对话按键提示").gameObject.SetActive(false);
        footer.gameObject.SetActive(false);
        float trim = card.rect.height + footer.anchoredPosition.y - 5f;
        foreach (var part in new[] { "窗框落影", "深色外框", "木色内框", "窗口纸面" })
        {
            var rect = (RectTransform)card.Find(part);
            rect.sizeDelta -= Vector2.up * trim;
        }
        card.sizeDelta -= Vector2.up * trim;

        // 文字与空白处均可轻触翻页，键盘仍走同一套防连按判定。
        if (!dialogue.TryGetComponent<Image>(out var hit))
        {
            hit = dialogue.AddComponent<Image>();
            hit.color = Color.clear;
        }
        hit.raycastTarget = true;
        var clicks = dialogue.AddComponent<EventTrigger>();
        var entry = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
        entry.callback.AddListener(data =>
        {
            if (data is PointerEventData pointer && pointer.button == PointerEventData.InputButton.Left)
                AdvanceDialogue();
        });
        clicks.triggers.Add(entry);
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
    }
}
