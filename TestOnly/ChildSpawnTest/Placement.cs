using RoR2;
using UnityEngine;

namespace ChildSpawnTest;

internal static class Placement
{
    // The stock ChildBody capsule is 2.54 m tall with a 0.5 m radius.
    private const float Height = 2.54f;
    private static readonly float[] Columns = { .5f, .63f, .37f };
    private static readonly float[] Rows = { .5f, .42f, .34f, .26f, .18f, .58f, .66f };

    internal static bool TryFind(Camera camera, Vector3 player, out Vector3 point)
    {
        point = default;
        int world = LayerIndex.world.mask;
        int obstacles = world | LayerIndex.playerBody.mask | LayerIndex.enemyBody.mask;
        float best = float.PositiveInfinity;
        foreach (float x in Columns)
        foreach (float y in Rows)
        {
            var ray = camera.ViewportPointToRay(new Vector3(x, y, 0));
            if (!Physics.Raycast(ray, out var hit, 35f, world, QueryTriggerInteraction.Ignore) ||
                hit.normal.y < .8f) continue;

            var feet = hit.point;
            float distance = Vector3.ProjectOnPlane(feet - player, Vector3.up).magnitude;
            if (distance < 4f) continue;
            var head = feet + Vector3.up * Height;
            var top = camera.WorldToViewportPoint(head);
            if (top.z <= 0 || top.y > .93f || top.y < .07f || top.x < .08f || top.x > .92f) continue;

            // Prefer a centered, medium-distance view with room for the full animation.
            float score = Mathf.Abs(x - .5f) * 2 + Mathf.Abs((y + top.y) * .5f - .5f)
                        + Mathf.Abs(distance - 10f) * .025f;
            if (score >= best || Physics.CheckCapsule(feet + Vector3.up * .75f, head - Vector3.up * .45f,
                .5f, obstacles, QueryTriggerInteraction.Ignore)) continue;
            var eye = camera.transform.position;
            if (Physics.Linecast(eye, head, world, QueryTriggerInteraction.Ignore) ||
                Physics.Linecast(eye, feet + Vector3.up * 1.27f, world, QueryTriggerInteraction.Ignore)) continue;
            point = feet;
            best = score;
        }
        return best < float.PositiveInfinity;
    }
}
