using UnityEngine;

public sealed class HuishanShopShelf : MonoBehaviour
{
    [SerializeField] private FigurineKind kind;
    [SerializeField] private Transform browsePoint;
    [SerializeField] private SpriteRenderer[] displaySlots;

    private readonly int[] byQuality = new int[HuishanWarehouse.QualityCount];

    internal FigurineKind Kind => kind;
    internal Vector2 BrowsePoint => browsePoint.position;
    // 横架前左右并排，侧架前沿过道上下错开。导购不站到货柜内，也不会挡住顾客。
    internal Vector2 GuidePoint
    {
        get
        {
            Vector2 outward = BrowsePoint - (Vector2)transform.position;
            Vector2 along = Mathf.Abs(outward.x) > Mathf.Abs(outward.y) ? Vector2.down : Vector2.left;
            return BrowsePoint + along * .96f;
        }
    }

    internal int Capacity => displaySlots.Length;
    internal int Displayed { get; private set; }

    internal void ClearDisplay()
    {
        System.Array.Clear(byQuality, 0, byQuality.Length);
        Displayed = 0;
    }

    internal void AddDisplay(FigurineQuality quality)
    {
        // 一个格位就是一件可取的现货。价格与颜色仍按该件的实际品质计算。
        displaySlots[Displayed].color = Color.Lerp(Color.white, StockColor(quality), .34f);
        Displayed++;
        byQuality[(int)quality]++;
    }

    internal void RefreshDisplay()
    {
        for (int index = 0; index < Capacity; index++)
            displaySlots[index].gameObject.SetActive(index < Displayed);
    }

    internal bool TryPickDisplayed(out FigurineQuality quality)
    {
        int index = Random.Range(0, Displayed);
        for (int current = 0; current < byQuality.Length; current++)
        {
            index -= byQuality[current];
            if (index >= 0)
                continue;

            quality = (FigurineQuality)current;
            return true;
        }

        quality = FigurineQuality.Common;
        return false;
    }

    internal static Color32 StockColor(FigurineQuality quality)
    {
        switch (quality)
        {
            case FigurineQuality.Fine:
                return new Color32(98, 123, 100, 255);
            case FigurineQuality.Treasured:
                return new Color32(224, 168, 77, 255);
            default:
                return new Color32(177, 101, 75, 255);
        }
    }
}
