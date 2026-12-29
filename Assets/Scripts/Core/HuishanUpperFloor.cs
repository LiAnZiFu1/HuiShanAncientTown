using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class HuishanUpperFloor : MonoBehaviour
{
    internal const string SceneName = "惠山泥人铺二楼";
    internal const string WorkshopSceneName = "惠山泥人铺后台作坊";

    private HuishanComputerStore computer;

    [SerializeField] private HuishanStreetDay day;
    [SerializeField] private Camera worldCamera;
    [SerializeField] private HuishanDaylight daylight;
    [Header("户外探索镜头")]
    [Tooltip("首次外出时的水平可视宽度（世界单位）")]
    [SerializeField, Min(1f)] private float viewWidth = 12.5f;
    [Tooltip("滚轮拉近时的最小视宽")]
    [SerializeField, Min(1f)] private float minViewWidth = 8f;
    [Tooltip("滚轮拉远时的最大视宽，镜头还会受当前地图边界限制")]
    [SerializeField, Min(1f)] private float maxViewWidth = 18f;
    [Tooltip("滚轮每格改变的水平可视宽度")]
    [SerializeField, Min(.1f)] private float zoomStep = 1f;

    [Header("楼层界面")]
    [SerializeField] private TMP_Text locationTitle;
    [SerializeField] private GameObject dayCard;
    [SerializeField] private Button shoppingButton;
    [SerializeField] private Button readingButton;
    [SerializeField] private GameObject activityCard;
    [SerializeField] private TMP_Text activityTitle;
    [SerializeField] private TMP_Text activityBody;
    [SerializeField] private TMP_Text activityNotice;
    [SerializeField] private Button buyAfuButton;
    [SerializeField] private Button buyCatButton;
    [SerializeField] private HuishanModalMotion activityMotion;

    // 一楼、二楼和作坊同时加载。只有外出时镜头才读取玩家坐标。
    private HuishanRoomView currentRoom;
    internal HuishanRoomView StoryRoom => currentRoom;
    private HuishanStreetShop explorer;
    private HuishanOutingArea area;
    private SpriteRenderer plazaStatue;
    private float cameraZ;
    private float targetViewWidth;
    private float currentViewWidth;
    private string streetTitle;
    private HuishanWorkshopRoom workshop;

    private void Awake()
    {
        cameraZ = worldCamera.transform.position.z;
        // 室内取景不改动这两个值，跨街区或再次外出时沿用本次游戏的缩放。
        targetViewWidth = currentViewWidth = Mathf.Clamp(viewWidth, minViewWidth, Mathf.Max(minViewWidth, maxViewWidth));
        streetTitle = locationTitle.text;

        // 二楼是独立场景。加法加载保留一楼的经营规则、库存和存档实例。
        if (!SceneManager.GetSceneByName(SceneName).isLoaded)
            SceneManager.LoadSceneAsync(SceneName, LoadSceneMode.Additive);
        if (!SceneManager.GetSceneByName(WorkshopSceneName).isLoaded)
            SceneManager.LoadSceneAsync(WorkshopSceneName, LoadSceneMode.Additive);

        shoppingButton.onClick.AddListener(ShowShop);
        readingButton.onClick.AddListener(ShowReading);
        activityMotion.DismissRequested += CloseActivity;
        shoppingButton.GetComponentInChildren<TMP_Text>(true).text = "电脑商城";
        buyAfuButton.gameObject.SetActive(false);
        buyCatButton.gameObject.SetActive(false);
    }

    public void ShowUpstairs(bool activities)
    {
        ShowRoom(SceneName, "泥人铺 · 二楼", true);
        shoppingButton.gameObject.SetActive(activities);
        readingButton.gameObject.SetActive(activities);
        ShowHome();
    }

    internal void ShowStreet() => ShowRoom(gameObject.scene.name, streetTitle, true);

    internal void ShowWorkshop() => ShowRoom(WorkshopSceneName, "泥人铺 · 后台作坊", true);

    private void ShowRoom(string sceneName, string title, bool inside)
    {
        area = null;
        plazaStatue = null;
        explorer = null;
        SelectRoom(sceneName);
        daylight?.SetInterior(inside);
        locationTitle.text = title;
        activityMotion.CloseImmediately();
        UpdateCamera();
    }

    private void SelectRoom(string sceneName)
    {
        currentRoom = null;
        foreach (var room in FindObjectsByType<HuishanRoomView>())
        {
            bool visible = room.gameObject.scene.name == sceneName;
            room.SetVisible(visible);
            if (visible)
                currentRoom = room;
        }
    }

    internal void ShowOutingArea(HuishanOutingArea destination, HuishanStreetShop shop)
    {
        SelectRoom(null);
        area = destination;
        // 进入分区时缓存雕像，读实际边界，不依赖广场的世界坐标。
        plazaStatue = null;
        if (area.AreaName == "阿炳雕像")
        {
            foreach (var landmark in area.GetComponentsInChildren<SpriteRenderer>())
            {
                if (!landmark.sprite || landmark.sprite.name != "阿炳雕塑") continue;
                plazaStatue = landmark;
                break;
            }
        }
        explorer = shop;
        daylight?.SetInterior(false);
        locationTitle.text = area.AreaName;
        activityMotion.CloseImmediately();
        UpdateCamera();
    }

    private void LateUpdate()
    {
        // 切换场景时也会立即调用 UpdateCamera，滚轮只在这里读取一次。
        if (area != null && explorer != null && explorer.CanZoomOuting && worldCamera.aspect > 0f)
        {
            float scroll = Mouse.current?.scroll.ReadValue().y ?? 0f;
            UpdateOutingZoom(scroll, Time.unscaledDeltaTime);
        }

        UpdateCamera();
        day.FrameStory(worldCamera);
    }

    private float MapWidthLimit(float aspect)
    {
        // 窄屏下可能先看到地图的上下边缘，所以高度也要换算为可用视宽。
        Vector2 size = area.MapSize;
        return Mathf.Min(size.x, size.y * aspect);
    }

    private void UpdateOutingZoom(float scroll, float deltaTime)
    {
        if (scroll != 0f)
        {
            // 在小地图上从实际允许的最远视野起算，反向滚动时第一格就能拉近。
            float limit = Mathf.Min(Mathf.Max(minViewWidth, maxViewWidth), MapWidthLimit(worldCamera.aspect));
            if (limit <= minViewWidth)
                return;

            targetViewWidth = Mathf.Clamp(Mathf.Min(targetViewWidth, limit) - scroll * zoomStep, minViewWidth, limit);
            currentViewWidth = Mathf.Min(currentViewWidth, limit);
        }

        // 滚轮给出的是本帧累计位移，只有平滑过渡需要乘时间。
        currentViewWidth = Mathf.MoveTowards(currentViewWidth, targetViewWidth, 12f * deltaTime);
    }

    private void UpdateCamera()
    {
        float aspect = worldCamera.aspect;
        if (aspect <= 0f)
            return;

        if (currentRoom != null)
        {
            // 以房间完整边界取景。宽高分别适配，窗口缩放时也要容纳四个角。
            Bounds room = currentRoom.Frame;
            Rect usable = currentRoom.Viewport;
            float size = Mathf.Max(room.extents.x / (aspect * usable.width), room.extents.y / usable.height);
            Vector2 shift = Vector2.Scale(new Vector2(.5f, .5f) - usable.center, new Vector2(aspect, 1f)) * (2f * size);
            worldCamera.orthographicSize = size;
            worldCamera.transform.position = new Vector3(room.center.x + shift.x, room.center.y + shift.y, cameraZ);
            return;
        }

        if (area == null || explorer == null)
            return;

        // 先限制取景范围，再限制跟随位置。窗口改变大小时也不会露出地图外的区域。
        float halfWidth = Mathf.Min(currentViewWidth, MapWidthLimit(aspect)) * .5f;
        float halfHeight = halfWidth / aspect;
        worldCamera.orthographicSize = halfHeight;
        Vector2 center = area.CameraPosition;
        Vector2 reach = Vector2.Max(Vector2.zero, area.MapSize * .5f - new Vector2(halfWidth, halfHeight));
        Vector2 offset = explorer.VisualPosition - center;
        if (plazaStatue)
        {
            // 靠近池沿时向上看，给面部留出画面。两侧和远处平滑回到原构图。
            // 只改取景中心，不改变滚轮视宽。玩家脚下留出底栏和阅读提示的空间。
            Bounds statue = plazaStatue.bounds;
            Vector2 delta = explorer.VisualPosition - (Vector2)statue.center;
            float side = Mathf.InverseLerp(statue.extents.x + 1.6f, statue.extents.x - .5f, Mathf.Abs(delta.x));
            float front = Mathf.InverseLerp(statue.extents.y + 2.8f, statue.extents.y + .3f, -delta.y);
            float lift = Mathf.Clamp(-delta.y - .3f, 0f, halfHeight * .49f);
            offset.y += lift * Mathf.SmoothStep(0f, 1f, side * front);
        }
        worldCamera.transform.position = new Vector3(
            center.x + Mathf.Clamp(offset.x, -reach.x, reach.x),
            center.y + Mathf.Clamp(offset.y, -reach.y, reach.y),
            cameraZ);
    }

    internal bool IsUpstairsLoaded => SceneManager.GetSceneByName(SceneName).isLoaded;

    internal bool TryGetWorkshop(out HuishanWorkshopRoom room)
    {
        // 场景刚打开时可能仍在异步加载。作坊准备好之后才允许开始该时段。
        if (workshop == null)
        {
            var scene = SceneManager.GetSceneByName(WorkshopSceneName);
            if (scene.isLoaded)
            {
                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    workshop = root.GetComponentInChildren<HuishanWorkshopRoom>();
                    if (workshop != null)
                        break;
                }
            }
        }

        room = workshop;
        return room != null;
    }

    private void CloseActivity()
    {
        activityMotion.Close();
        if (!day.FinishRestActivity())
            ShowHome();
    }

    private void ShowHome() => dayCard.SetActive(true);

    private void ShowShop()
    {
        dayCard.SetActive(false);
        computer ??= new HuishanComputerStore(activityCard.transform.parent, activityTitle.font, day);
        computer.Open();
        activityMotion.Show(computer.Window);
    }

    private void ShowReading()
    {
        dayCard.SetActive(false);
        activityTitle.text = "泥人小志";
        activityBody.text = "大阿福常取吉祥寓意。手捏戏文多以戏曲人物、神话传说和民间故事为题材，是惠山泥人里的细货。";
        activityNotice.text = "资料：中国非物质文化遗产网";
        activityMotion.Show(activityCard);
    }
}
