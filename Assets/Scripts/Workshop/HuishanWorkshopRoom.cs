using System;
using UnityEngine;

internal enum HuishanCraftStep
{
    None,
    PrepareClay,
    ShapeBlank,
    Paint,
    Store
}

public sealed class HuishanWorkshopRoom : MonoBehaviour
{
    [Serializable]
    private sealed class Workstation
    {
        [SerializeField] private Transform interactionPoint;
        [SerializeField] private Transform worktop;
        [SerializeField] private GameObject highlight;
        [SerializeField] private GameObject progressTrack;
        [SerializeField] private Transform progressFill;

        public Vector2 Position => interactionPoint.position;
        public Transform Worktop => worktop;

        public void SetDisplay(bool isNext, float progress)
        {
            highlight.SetActive(isNext);
            // 入库位只显示高亮，交货不需要加工计时。
            if (progressTrack == null)
                return;

            progressTrack.SetActive(isNext && progress > 0f);
            if (progressTrack.activeSelf)
                progressFill.localScale = new Vector3(Mathf.Clamp01(progress), 1f, 1f);
        }
    }

    private static readonly string[] StepNames = { "", "备泥", "制坯", "彩绘", "入库" };

    [SerializeField] private Transform playerSpawn;
    [SerializeField] private Workstation[] workstations;
    [SerializeField] private HuishanWorkpiece workpiecePrefab;
    [SerializeField] private Transform aisleMarker;
    [SerializeField, Min(0f)] private float assistDelay = 1.4f;

    public Transform PlayerSpawn => playerSpawn;
    internal float AisleY => aisleMarker.position.y;
    internal float AssistDelay => assistDelay;

    internal Transform Socket(HuishanCraftStep step) => workstations[(int)step - 1].Worktop;
    internal Transform FocusTarget(HuishanCraftStep step) => Socket(step).parent;
    internal Vector2 InteractionPoint(HuishanCraftStep step) => workstations[(int)step - 1].Position;
    internal Vector2 HelperPoint(HuishanCraftStep step) => InteractionPoint(step) + new Vector2(.55f, -.19f);

    internal HuishanWorkpiece CreateWorkpiece() => Instantiate(workpiecePrefab, transform);

    internal static string StepName(HuishanCraftStep step) => StepNames[(int)step];

    internal HuishanCraftStep StepInReach(Vector2 point, float radiusSquared)
    {
        // 工位数组与制作顺序一致。距离从桌前的落脚点算起，桌面碰撞不会挡住交互。
        for (int index = 0; index < workstations.Length; index++)
        {
            if ((point - workstations[index].Position).sqrMagnitude <= radiusSquared)
                return (HuishanCraftStep)(index + 1);
        }

        return HuishanCraftStep.None;
    }

    // 分别更新每道工序，学徒和主角的进度条互不覆盖。
    internal void ShowStation(HuishanCraftStep step, bool active, float progress) =>
        workstations[(int)step - 1].SetDisplay(active, progress);

    internal void ShowProgress(HuishanCraftStep next, float progress = 0f)
    {
        for (int index = 0; index < workstations.Length; index++)
            workstations[index].SetDisplay(index + 1 == (int)next, progress);
    }
}
