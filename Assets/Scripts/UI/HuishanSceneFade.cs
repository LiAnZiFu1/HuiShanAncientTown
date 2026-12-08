using System.Collections;
using TMPro;
using UnityEngine;

public sealed class HuishanSceneFade : MonoBehaviour
{
    [SerializeField] private CanvasGroup curtain;
    [SerializeField] private TMP_Text loadingText;
    [SerializeField, Min(.01f)] private float fadeSeconds = .30f;

    private bool fastMode;

    internal void SetFastMode(bool fast)
    {
        fastMode = fast;
    }

    internal IEnumerator Cover(bool alreadyBlack)
    {
        curtain.alpha = alreadyBlack ? 1f : 0f;
        curtain.blocksRaycasts = true;
        loadingText.gameObject.SetActive(false);
        curtain.gameObject.SetActive(true);
        if (!alreadyBlack)
            yield return FadeTo(1f);

        loadingText.gameObject.SetActive(true);
    }

    internal IEnumerator Reveal()
    {
        loadingText.gameObject.SetActive(false);
        yield return FadeTo(0f);
        curtain.blocksRaycasts = false;
        curtain.gameObject.SetActive(false);
    }

    private IEnumerator FadeTo(float destination)
    {
        // 转场用真实时间，游戏时钟停下时黑幕也可以正常渐变。
        float origin = curtain.alpha;
        float duration = fastMode ? fadeSeconds * .5f : fadeSeconds;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float progress = Mathf.SmoothStep(0f, 1f, elapsed / duration);
            curtain.alpha = Mathf.Lerp(origin, destination, progress);
            yield return null;
        }

        curtain.alpha = destination;
    }
}
