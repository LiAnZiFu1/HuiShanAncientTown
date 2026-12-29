using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public sealed class HuishanTownMapPanel : MonoBehaviour
{
    [SerializeField] private HuishanStreetShop shop;
    [SerializeField] private HuishanFigurineMenu menu;
    [SerializeField] private Button mapButton;
    [SerializeField] private GameObject mapCard;
    [SerializeField] private TMP_Text markerLabel;
    [SerializeField] private RectTransform plan;
    [SerializeField] private RectTransform pin;
    [SerializeField] private Vector2 worldMinimum;
    [SerializeField] private Vector2 worldMaximum;
    [SerializeField] private Vector2 shopPoint;

    private void Awake()
    {
        mapCard.SetActive(false);
        mapButton.onClick.AddListener(Toggle);
    }

    private void Update()
    {
        if (shop.Performing || menu.AtTitle) return;
        if (Keyboard.current?.mKey.wasPressedThisFrame == true && (!menu.IsOpen || menu.IsShowing(mapCard)))
            Toggle();

        if (menu.IsShowing(mapCard))
            PositionPin();
    }

    private void Toggle()
    {
        menu.TogglePanel(mapCard);
        if (!menu.IsShowing(mapCard))
            return;

        PositionPin();
    }

    private void PositionPin()
    {
        HuishanOutingArea area = shop.OutingArea;
        Vector2 position = area == null ? shopPoint : shop.Position;
        markerLabel.text = area == null ? "泥人铺" : $"当前位置 · {area.AreaName}";
        if (area != null && area.TryProjectToOverview(position, out Vector2 projection))
        {
            pin.anchoredPosition = Vector2.Scale(projection, plan.rect.size);
            return;
        }

        Vector2 normalized = new Vector2(
            Mathf.InverseLerp(worldMinimum.x, worldMaximum.x, position.x),
            Mathf.InverseLerp(worldMinimum.y, worldMaximum.y, position.y));
        pin.anchoredPosition = Vector2.Scale(normalized, plan.rect.size);
    }
}
