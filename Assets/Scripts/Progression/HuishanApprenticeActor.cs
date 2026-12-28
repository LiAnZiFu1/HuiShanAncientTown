using TMPro;
using UnityEngine;

public sealed class HuishanApprenticeActor : MonoBehaviour
{
    [SerializeField] private TMP_Text nameplate;
    [SerializeField] private SpriteRenderer uniform;
    [SerializeField] private Transform visual;
    [SerializeField] private Transform hands;
    [SerializeField, Min(.1f)] private float walkSpeed = 3.6f;

    internal HuishanGameConfig.ApprenticeProfile Profile { get; private set; }
    internal Vector2 RestPoint { get; private set; }
    internal Transform Hands => hands;
    internal HuishanCharacterSkills Skills { get; private set; }
    private HuishanSkillSystem progression;
    private string task;
    private float walkTime;

    internal void Setup(HuishanGameConfig.ApprenticeProfile profile, HuishanCharacterSkills skills,
        HuishanSkillSystem skillSystem, Color tint)
    {
        RestPoint = transform.position;
        Profile = profile;
        Skills = skills;
        progression = skillSystem;
        gameObject.name = $"学徒 · {profile.displayName}";
        uniform.color = tint;
        HuishanWalker.Dress(transform,HuishanWalker.Portrait(profile.displayName));
    }

    internal bool WalkTo(Vector2 target, float delta)
    {
        Vector2 current = transform.position;
        float speed = walkSpeed * (1f + progression.MovementBonus(Skills));
        Vector2 next = Vector2.MoveTowards(current, target, speed * delta);
        transform.position = new Vector3(next.x, next.y, transform.position.z);
        progression.RecordWalk(Skills, Vector2.Distance(current, next));
        bool arrived = (next - target).sqrMagnitude < .0016f;
        if (arrived)
        {
            visual.localPosition = Vector3.zero;
        }
        else
        {
            walkTime += delta;
            visual.localPosition = Vector3.up * (Mathf.Sin(walkTime * 17f) * .06f);
        }
        return arrived;
    }

    internal void ShowTask(string text)
    {
        if (task == text)
            return;
        task = text;
        nameplate.text = $"{Profile.displayName}\n{text}";
    }
}
