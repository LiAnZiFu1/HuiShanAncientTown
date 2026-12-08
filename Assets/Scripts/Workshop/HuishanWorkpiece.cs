using UnityEngine;

public sealed class HuishanWorkpiece : MonoBehaviour
{
    [SerializeField] private SpriteRenderer pieceArt;
    [SerializeField] private Sprite rawClay;
    [SerializeField] private Sprite preparedClay;
    [SerializeField] private Sprite[] blanks;
    [SerializeField] private Sprite[] finished;
    [SerializeField, Min(.1f)] private float displaySize = .76f;

    internal void Show(FigurineKind kind, HuishanCraftStep next)
    {
        // 四种外观共用一个场景对象，搬运和加工时不会重新生成工件。
        gameObject.name = next switch
        {
            HuishanCraftStep.PrepareClay => "未备泥料",
            HuishanCraftStep.ShapeBlank => "备好的泥团",
            HuishanCraftStep.Paint => $"泥坯 · {HuishanWarehouse.NameOf(kind)}",
            _ => $"成品 · {HuishanWarehouse.NameOf(kind)}"
        };
        pieceArt.sprite = next switch
        {
            HuishanCraftStep.PrepareClay => rawClay,
            HuishanCraftStep.ShapeBlank => preparedClay,
            HuishanCraftStep.Paint => blanks[(int)kind],
            _ => finished[(int)kind]
        };

        Vector3 size = pieceArt.sprite.bounds.size;
        pieceArt.transform.localScale = Vector3.one * (displaySize / Mathf.Max(size.x, size.y));
        pieceArt.transform.localPosition = Vector3.zero;
    }

    internal void AnimateWork(float progress)
    {
        // 几帧轻微起伏让工作台上的工件在计时期间也有可见反馈。
        pieceArt.transform.localPosition = Vector3.up * (Mathf.Abs(Mathf.Sin(progress * 22f)) * .09f);
    }

    internal void PlaceAt(Transform socket)
    {
        transform.SetParent(socket, false);
        transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
    }
}
