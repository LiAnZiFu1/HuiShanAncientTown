using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class HuishanOutingRoute : MonoBehaviour
{
    [SerializeField] private string startingScene = "惠山古镇泥人铺与宝善桥";

    private readonly HashSet<string> releasing = new HashSet<string>();
    private AsyncOperation loading;
    private string requestedScene;
    private string entranceId;
    private HuishanOutingArea destination;

    internal HuishanOutingArea Area { get; private set; }

    internal bool RequestStart() => RequestScene(startingScene, null);

    internal bool RequestPassage(HuishanOutingArea.Passage passage)
        => RequestScene(passage.DestinationScene, passage.Id);

    private bool RequestScene(string sceneName, string passageId)
    {
        if (string.IsNullOrEmpty(sceneName) || requestedScene != null || releasing.Contains(sceneName) ||
            (Area != null && Area.gameObject.scene.name == sceneName) || !Application.CanStreamedLevelBeLoaded(sceneName))
            return false;

        requestedScene = sceneName;
        entranceId = passageId;
        return true;
    }

    internal bool DestinationReady()
    {
        if (requestedScene == null)
            return false;

        if (destination == null)
        {
            Scene scene = SceneManager.GetSceneByName(requestedScene);
            if (!scene.isLoaded)
            {
                // 转场协程在全黑后才查询就绪状态，避免两段地形在渐黑前同时显示。
                if (loading == null)
                    loading = SceneManager.LoadSceneAsync(requestedScene, LoadSceneMode.Additive);
                return false;
            }

            foreach (GameObject root in scene.GetRootGameObjects())
            {
                destination = root.GetComponentInChildren<HuishanOutingArea>();
                if (destination != null)
                    break;
            }
        }

        return destination != null && destination.TryGetArrival(entranceId, out _);
    }

    // 只在黑屏阶段调用。玩家和全局界面仍由主场景持有。
    internal Vector2 Arrive()
    {
        destination.TryGetArrival(entranceId, out Vector2 point);
        HuishanOutingArea previous = Area;
        Area = destination;
        ClearRequest();
        if (previous != null)
            Release(previous.gameObject.scene.name);
        return point;
    }

    internal void CancelPending()
    {
        if (requestedScene == null)
            return;

        string sceneName = requestedScene;
        AsyncOperation operation = loading;
        ClearRequest();
        if (operation == null || operation.isDone)
        {
            Release(sceneName);
            return;
        }

        // 加法加载开始后 Unity 无法取消它。超时后等加载回调清理，避免迟到场景覆盖当前场景。
        releasing.Add(sceneName);
        operation.completed += _ => Release(sceneName);
    }

    internal void End()
    {
        CancelPending();
        if (Area == null)
            return;

        string previous = Area.gameObject.scene.name;
        Area = null;
        Release(previous);
    }

    private void ClearRequest()
    {
        requestedScene = entranceId = null;
        loading = null;
        destination = null;
    }

    private void Release(string sceneName)
    {
        Scene scene = SceneManager.GetSceneByName(sceneName);
        if (!scene.isLoaded)
        {
            releasing.Remove(sceneName);
            return;
        }

        // 卸载会跨帧完成。先停用上一段的地形和碰撞，避免与新段的边界重叠。
        foreach (GameObject root in scene.GetRootGameObjects())
            root.SetActive(false);
        releasing.Add(sceneName);
        AsyncOperation unload = SceneManager.UnloadSceneAsync(scene);
        if (unload != null)
            unload.completed += _ => releasing.Remove(sceneName);
        else
            releasing.Remove(sceneName);
    }
}
