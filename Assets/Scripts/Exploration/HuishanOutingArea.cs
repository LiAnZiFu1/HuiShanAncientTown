using System;
using UnityEngine;

public sealed class HuishanOutingArea : MonoBehaviour
{
    [Serializable]
    private sealed class Landmark
    {
        public Transform sign;
        public string title;
        [TextArea] public string description;
    }

    [SerializeField] private string areaName = "惠山古镇 · 祠堂前街";
    [SerializeField] private Transform arrival;
    [SerializeField] private Transform cameraAnchor;
    [SerializeField] private BoxCollider2D westExit;
    [SerializeField] private Landmark[] landmarks;

    internal string AreaName => areaName;
    internal Vector2 Arrival => arrival.position;
    internal Vector3 CameraPosition => cameraAnchor.position;
    internal bool AtExit(Vector2 position) => westExit.OverlapPoint(position);

    internal Transform FindLandmark(Vector2 position, float radiusSquared, out string title, out string description)
    {
        foreach (Landmark landmark in landmarks)
        {
            if ((position - (Vector2)landmark.sign.position).sqrMagnitude > radiusSquared)
                continue;

            title = landmark.title;
            description = landmark.description;
            return landmark.sign;
        }

        title = null;
        description = null;
        return null;
    }
}
