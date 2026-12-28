using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

public sealed class HuishanDaylight : MonoBehaviour
{
    [SerializeField] private Light2D ambient;
    [SerializeField] private Camera worldCamera;
    [SerializeField] private Gradient sky;
    [SerializeField] private AnimationCurve intensity = AnimationCurve.Linear(0f, 1f, 1f, .6f);
    [SerializeField] private AnimationCurve lampCurve = AnimationCurve.EaseInOut(.64f, 0f, .86f, 1f);
    [SerializeField] private Image clockMark;
    [SerializeField] private Sprite[] clockIcons;

    private float hourPosition;
    private bool inside;
    internal static float LanternStrength { get; private set; }

    private void Awake() => SetMinute(8 * 60);

    internal void SetMinute(int minute)
    {
        HuishanSummerView.Clock(minute);
        hourPosition = Mathf.InverseLerp(8 * 60, 22 * 60, minute);
        int icon = minute < 13 * 60 ? 0 : minute < 18 * 60 ? 1 : 2;
        if (clockMark != null && icon < clockIcons.Length)
            clockMark.sprite = clockIcons[icon];

        LanternStrength = Mathf.Max(Mathf.Clamp01(lampCurve.Evaluate(hourPosition)), Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(985,1110,minute)));
        Apply();
    }

    internal void SetInterior(bool value)
    {
        inside = value;
        Apply();
    }

    private void Apply()
    {
        // UI 用独立画布。时间只改变场景光色与亮度，室内保留较暖的反光。
        Color light = sky.Evaluate(hourPosition);
        float strength = intensity.Evaluate(hourPosition);
        if (inside)
        {
            light = Color.Lerp(light, new Color32(255, 208, 157, 255), .35f);
            strength = Mathf.Lerp(strength, .83f, .34f);
        }

        // 午后偏暖，夜间保留冷色环境光，让未受环境光影响的窗格和灯笼显现。
        float sunset=Mathf.Clamp01(1-Mathf.Abs(HuishanSummerView.Minute-1005)/265f);
        light=Color.Lerp(light,new Color32(255,195,149,255),sunset*.6f);
        light=Color.Lerp(light,inside ? new Color32(221,191,180,255) : new Color32(76,108,190,255),LanternStrength*.95f);
        strength=Mathf.Max(strength,inside ? .76f:.68f);
        ambient.color = light;
        ambient.intensity = strength;
        worldCamera.backgroundColor = Color.Lerp(new Color32(35, 60, 66, 255),
            new Color32(26, 37, 65, 255), LanternStrength);
    }

    private void OnDestroy() => LanternStrength = 0f;
}
