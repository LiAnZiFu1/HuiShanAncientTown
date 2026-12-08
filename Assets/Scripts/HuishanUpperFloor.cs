using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class HuishanUpperFloor : MonoBehaviour
{
    internal const string SceneName = "惠山泥人铺二楼";

    private const int AfuSupplyPrice = 4;
    private const int CatSupplyPrice = 6;

    [SerializeField] private HuishanStreetDay day;
    [SerializeField] private Camera worldCamera;
    [SerializeField] private Vector3 upperCameraPosition = new Vector3(40f, .32f, -10f);
    [SerializeField] private TMP_Text locationTitle;
    [SerializeField] private GameObject workHud;
    [SerializeField] private GameObject controlsHud;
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
    [SerializeField] private Button backButton;

    private Vector3 streetCameraPosition;
    private string streetTitle;

    private void Awake()
    {
        streetCameraPosition = worldCamera.transform.position;
        streetTitle = locationTitle.text;

        // 二楼是独立场景。加法加载保留一楼的经营规则、库存和存档实例。
        if (!SceneManager.GetSceneByName(SceneName).isLoaded)
            SceneManager.LoadSceneAsync(SceneName, LoadSceneMode.Additive);

        shoppingButton.onClick.AddListener(ShowShop);
        readingButton.onClick.AddListener(ShowReading);
        buyAfuButton.onClick.AddListener(() => Buy(FigurineKind.Afu, AfuSupplyPrice));
        buyCatButton.onClick.AddListener(() => Buy(FigurineKind.SilkwormCat, CatSupplyPrice));
        backButton.onClick.AddListener(ShowHome);

        buyAfuCaption.text = $"普通大阿福 · {AfuSupplyPrice} 文";
        buyCatCaption.text = $"普通蚕猫 · {CatSupplyPrice} 文";
    }

    public void ShowUpstairs()
    {
        worldCamera.transform.position = upperCameraPosition;
        locationTitle.text = "泥人铺 · 二楼";
        workHud.SetActive(false);
        controlsHud.SetActive(false);
        ShowHome();
    }

    public void ShowStreet()
    {
        worldCamera.transform.position = streetCameraPosition;
        locationTitle.text = streetTitle;
        activityCard.SetActive(false);
        workHud.SetActive(true);
        controlsHud.SetActive(true);
    }

    private void ShowHome()
    {
        activityCard.SetActive(false);
        dayCard.SetActive(true);
    }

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
        activityCard.SetActive(true);
        activityTitle.text = title;
        activityBody.text = body;
        buyAfuButton.gameObject.SetActive(shopping);
        buyCatButton.gameObject.SetActive(shopping);
    }

    private void Buy(FigurineKind kind, int price)
    {
        string result = day.PurchaseStock(kind, price);
        activityNotice.text = $"{result}\n手上现钱  {day.AvailableCash} 文";
    }
}
