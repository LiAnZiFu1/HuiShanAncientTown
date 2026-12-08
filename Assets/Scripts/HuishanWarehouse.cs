using System;
using System.Collections.Generic;

internal enum FigurineKind
{
    Afu,
    SilkwormCat,
    Opera,
    GoldenAfu
}

internal enum FigurineQuality
{
    Common,
    Fine,
    Treasured
}

[Serializable]
internal sealed class HuishanFigurineStack
{
    public FigurineKind kind;
    public FigurineQuality quality;
    public int count;
}

internal sealed class HuishanWarehouse
{
    public const int CraftKindCount = 3;
    public const int KindCount = 4;
    public const int QualityCount = 3;
    public const int CraftsPerSpecial = 5;

    private static readonly string[] KindNames = { "大阿福", "蚕猫", "手捏戏文", "金彩阿福" };
    private static readonly string[] QualityNames = { "普通", "精良", "珍品" };
    private static readonly int[] KindPriceBonus = { 0, 2, 4, 18 };
    private static readonly int[] QualityPriceBonus = { 0, 3, 6 };

    // 同种同品质叠放。用连续的枚举值定位仓格，存档里只写实际有货的格子。
    private readonly int[,] counts = new int[KindCount, QualityCount];

    public int Total { get; private set; }

    public static string NameOf(FigurineKind kind) => KindNames[(int)kind];
    public static string QualityName(FigurineQuality quality) => QualityNames[(int)quality];

    public static bool IsStockKind(FigurineKind kind, FigurineQuality quality)
    {
        return (uint)kind < KindCount && (uint)quality < QualityCount
            && (kind != FigurineKind.GoldenAfu || quality == FigurineQuality.Treasured);
    }

    public static int Price(FigurineKind kind, FigurineQuality quality, int basicPrice)
    {
        return basicPrice + KindPriceBonus[(int)kind] + QualityPriceBonus[(int)quality];
    }

    public int Count(FigurineKind kind, FigurineQuality quality) => counts[(int)kind, (int)quality];

    public void Add(FigurineKind kind, FigurineQuality quality)
    {
        counts[(int)kind, (int)quality]++;
        Total++;
    }

    public bool TryTake(FigurineKind kind, FigurineQuality quality)
    {
        if (Count(kind, quality) == 0)
            return false;

        counts[(int)kind, (int)quality]--;
        Total--;
        return true;
    }

    public List<HuishanFigurineStack> Snapshot()
    {
        var stacks = new List<HuishanFigurineStack>();
        for (int kind = 0; kind < KindCount; kind++)
        {
            for (int quality = 0; quality < QualityCount; quality++)
            {
                int count = counts[kind, quality];
                if (count > 0)
                    stacks.Add(new HuishanFigurineStack { kind = (FigurineKind)kind, quality = (FigurineQuality)quality, count = count });
            }
        }

        return stacks;
    }

    public void Restore(IReadOnlyList<HuishanFigurineStack> stacks)
    {
        Array.Clear(counts, 0, counts.Length);
        Total = 0;
        foreach (HuishanFigurineStack stack in stacks)
        {
            counts[(int)stack.kind, (int)stack.quality] = stack.count;
            Total += stack.count;
        }
    }

    public static bool IsValidSnapshot(IReadOnlyList<HuishanFigurineStack> stacks, int expectedTotal)
    {
        if (stacks == null || stacks.Count > KindCount * QualityCount)
            return false;

        var seen = new bool[KindCount, QualityCount];
        long total = 0;
        foreach (HuishanFigurineStack stack in stacks)
        {
            if (stack == null || !IsStockKind(stack.kind, stack.quality) || stack.count <= 0)
                return false;

            int kind = (int)stack.kind;
            int quality = (int)stack.quality;
            if (seen[kind, quality])
                return false;

            seen[kind, quality] = true;
            total += stack.count;
        }

        return total == expectedTotal;
    }
}
