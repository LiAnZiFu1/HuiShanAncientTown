using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class HuishanQuestLogRow : MonoBehaviour
{
    [SerializeField] private Button button;
    [SerializeField] private TMP_Text title;
    [SerializeField] private TMP_Text status;

    internal Button Button => button;

    internal void Show(string name, string state, Color fill)
    {
        title.text = name;
        status.text = state;
        button.targetGraphic.color = fill;
    }
}
