using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class HuishanOutingRoute : MonoBehaviour
{
    [SerializeField] private string townScene = "惠山古镇祠堂前街";
    [SerializeField] private Transform streetStart;
    [SerializeField] private Transform streetReturn;
    [SerializeField] private BoxCollider2D streetExit;
    [SerializeField] private GameObject outingSigns;

    private AsyncOperation loading;
    private HuishanOutingArea area;
    private bool gateArmed;
    internal bool InTown { get; private set; }
    internal Vector2 StartPoint => streetStart.position;
    internal HuishanOutingArea Area => area;
    internal string Directions => InTown ? "向西走到界碑，可回泥人铺前街。" : "沿街往东走到界碑，可进入祠堂前街。";

    internal void Begin()
    {
        InTown = false;
        gateArmed = false;
        outingSigns.SetActive(true);
    }

    internal void End()
    {
        InTown = false;
        gateArmed = false;
        outingSigns.SetActive(false);
    }

    internal bool EnteredGate(Vector2 position)
    {
        // 离开触发区后才重新允许触发。切换或载入失败时站在界碑上不会反复闪黑。
        bool overlaps = InTown ? area.AtExit(position) : streetExit.OverlapPoint(position);
        if (!overlaps)
        {
            gateArmed = true;
            return false;
        }

        if (!gateArmed)
            return false;

        gateArmed = false;
        return true;
    }

    internal bool RequestTown()
    {
        if (TownReady() || (loading != null && !loading.isDone))
            return true;

        if (SceneManager.GetSceneByName(townScene).isLoaded || !Application.CanStreamedLevelBeLoaded(townScene))
            return false;

        loading = SceneManager.LoadSceneAsync(townScene, LoadSceneMode.Additive);
        return loading != null;
    }

    internal bool TownReady()
    {
        if (area != null)
            return true;

        Scene scene = SceneManager.GetSceneByName(townScene);
        if (!scene.isLoaded)
            return false;

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            area = root.GetComponentInChildren<HuishanOutingArea>();
            if (area != null)
                return true;
        }

        return false;
    }

    internal Vector2 SwitchMap(bool toTown)
    {
        InTown = toTown;
        gateArmed = false;
        // 两张地图的落点都在界碑内侧，远离返回触发区。
        return toTown ? area.Arrival : (Vector2)streetReturn.position;
    }

    internal bool TryRead(Vector2 position, float radiusSquared, out string title, out string description)
    {
        if (InTown)
            return area.TryRead(position, radiusSquared, out title, out description);

        title = null;
        description = null;
        return false;
    }
}
