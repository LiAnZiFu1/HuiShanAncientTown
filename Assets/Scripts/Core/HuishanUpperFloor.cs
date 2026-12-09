using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class HuishanUpperFloor : MonoBehaviour
{
    internal const string SceneName = "惠山泥人铺二楼";
    internal const string WorkshopSceneName = "惠山泥人铺后台作坊";

    private const int AfuSupplyPrice = 4;
    private const int CatSupplyPrice = 6;

    [SerializeField] private HuishanStreetDay day;
    [SerializeField] private Camera worldCamera;
    [SerializeField] private Vector2 salesCameraOffset = new Vector2(0f, 1.22f);
    [SerializeField, Min(1f)] private float salesCameraSize = 5.5f;
    [SerializeField] private Vector3 upperCameraPosition = new Vector3(40f, .32f, -10f);
    [SerializeField] private Vector3 workshopCameraPosition = new Vector3(80f, .32f, -10f);
    [SerializeField] private TMP_Text locationTitle;
    [SerializeField] private GameObject dayCard;
    [SerializeField] private Button shoppingButton;
    [SerializeField] private Button readingButton;
    [SerializeField] private GameObject activityCard;
    [SerializeField] private TMP_Text activityTitle;
    [SerializeField] private TMP_Text activityBody;
    [SerializeField] private TMP_Text activityNotice;
    [SerializeField] private Button buyAfuButton;
    [SerializeField] private TMP_Text buyAfuCaption;
    [SerializeField] private Button buyCatButton;
    [SerializeField] private TMP_Text buyCatCaption;
    [SerializeField] private HuishanModalMotion activityMotion;

    private Vector3 streetCameraPosition;
    private float streetCameraSize;
    private string streetTitle;
    private HuishanWorkshopRoom workshop;

    private void Awake()
    {
        streetCameraPosition = worldCamera.transform.position;
        streetCameraSize = worldCamera.orthographicSize;
        streetTitle = locationTitle.text;

        // 二楼是独立场景。加法加载保留一楼的经营规则、库存和存档实例。
        if (!SceneManager.GetSceneByName(SceneName).isLoaded)
            SceneManager.LoadSceneAsync(SceneName, LoadSceneMode.Additive);
        if (!SceneManager.GetSceneByName(WorkshopSceneName).isLoaded)
            SceneManager.LoadSceneAsync(WorkshopSceneName, LoadSceneMode.Additive);

        shoppingButton.onClick.AddListener(ShowShop);
        readingButton.onClick.AddListener(ShowReading);
        buyAfuButton.onClick.AddListener(() => Buy(FigurineKind.Afu, AfuSupplyPrice));
        buyCatButton.onClick.AddListener(() => Buy(FigurineKind.SilkwormCat, CatSupplyPrice));
        activityMotion.DismissRequested += CloseActivity;

        buyAfuCaption.text = $"普通大阿福 · {AfuSupplyPrice} 文";
        buyCatCaption.text = $"普通蚕猫 · {CatSupplyPrice} 文";
    }

    public void ShowUpstairs(bool activities)
    {
        worldCamera.transform.position = upperCameraPosition;
        worldCamera.orthographicSize = streetCameraSize;
        locationTitle.text = "泥人铺 · 二楼";
        shoppingButton.gameObject.SetActive(activities);
        readingButton.gameObject.SetActive(activities);
        ShowHome();
    }

    public void ShowStreet()
    {
        // 营业时镜头稍微拉近卖场，保留店门口的街道。离店探索和作坊仍使用原比例。
        ShowWorkspace(streetCameraPosition + (Vector3)salesCameraOffset, streetTitle);
        worldCamera.orthographicSize = salesCameraSize;
    }

    internal void ShowOutingStreet() => ShowWorkspace(streetCameraPosition, "惠山古镇 · 泥人铺前街");

    internal void ShowOutingArea(HuishanOutingArea area) => ShowWorkspace(area.CameraPosition, area.AreaName);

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

    internal void ShowWorkshop()
    {
        ShowWorkspace(workshopCameraPosition, "泥人铺 · 后台作坊");
    }

    private void ShowWorkspace(Vector3 cameraPosition, string title)
    {
        worldCamera.transform.position = cameraPosition;
        worldCamera.orthographicSize = streetCameraSize;
        locationTitle.text = title;
        activityMotion.CloseImmediately();
    }

    private void CloseActivity()
    {
        activityMotion.Close();
        if (!day.FinishMorningActivity())
            ShowHome();
    }

    private void ShowHome() => dayCard.SetActive(true);

    private void ShowShop()
    {
        ShowActivity("购物进货", "买来的泥人会直接放进仓库。价格按件计算。", true);
        activityNotice.text = $"手上现钱  {day.AvailableCash} 文";
    }

    private void ShowReading()
    {
        ShowActivity("泥人小志", "大阿福常取吉祥寓意。手捏戏文多以戏曲人物、神话传说和民间故事为题材，是惠山泥人里的细货。", false);
        activityNotice.text = "资料：中国非物质文化遗产网";
    }

    private void ShowActivity(string title, string body, bool shopping)
    {
        dayCard.SetActive(false);
        activityTitle.text = title;
        activityBody.text = body;
        buyAfuButton.gameObject.SetActive(shopping);
        buyCatButton.gameObject.SetActive(shopping);
        activityMotion.Show(activityCard);
    }

    private void Buy(FigurineKind kind, int price)
    {
        string result = day.PurchaseStock(kind, price);
        activityNotice.text = $"{result}\n手上现钱  {day.AvailableCash} 文";
    }
}
