using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class HuishanShopNavigation : MonoBehaviour
{
    [SerializeField] private Transform[] corners;
    [SerializeField] private BoxCollider2D[] fixtures;
    [SerializeField, Min(0f)] private float clearance = .22f;

    internal Vector3[] BuildPath(Vector2 start, Vector2 target)
    {
        if (PathClear(start, target))
            return new Vector3[] { target };

        // 只在场景里标好的通道拐点中找路。货架、隔墙和柜台的碰撞体共同决定哪段可走。
        int destination = corners.Length + 1;
        var points = new Vector2[destination + 1];
        var best = new float[points.Length];
        var previous = new int[points.Length];
        var seen = new bool[points.Length];
        points[0] = start;
        points[destination] = target;
        for (int i = 0; i < corners.Length; i++)
            points[i + 1] = corners[i].position;

        Array.Fill(best, float.PositiveInfinity);
        best[0] = 0f;
        for (int step = 0; step < points.Length; step++)
        {
            int next = -1;
            float distance = float.PositiveInfinity;
            for (int i = 0; i < points.Length; i++)
            {
                if (!seen[i] && best[i] < distance)
                {
                    distance = best[i];
                    next = i;
                }
            }

            if (next < 0 || next == destination)
                break;

            seen[next] = true;
            for (int i = 1; i < points.Length; i++)
            {
                float candidate = distance + Vector2.Distance(points[next], points[i]);
                if (seen[i] || candidate >= best[i] || !PathClear(points[next], points[i]))
                    continue;
                best[i] = candidate;
                previous[i] = next;
            }
        }

        if (float.IsPositiveInfinity(best[destination]))
            return Array.Empty<Vector3>();

        var route = new List<Vector3>();
        for (int i = destination; i != 0; i = previous[i])
            route.Add(points[i]);
        route.Reverse();
        return route.ToArray();
    }

    internal bool PathClear(Vector2 from, Vector2 to)
    {
        foreach (BoxCollider2D fixture in fixtures)
        {
            Bounds edge = fixture.bounds;
            edge.Expand(new Vector3(2f * clearance, 2f * clearance, .1f));
            // 先给家具扩一圈行走余量，再查线段和边界有没有相交。
            if (edge.Contains(from) || edge.Contains(to))
                return false;

            Vector2 direction = to - from;
            if (direction.sqrMagnitude > .000001f &&
                edge.IntersectRay(new Ray(from, direction.normalized), out float distance) &&
                distance <= direction.magnitude)
                return false;
        }

        return true;
    }
}
