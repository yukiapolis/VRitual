using System;
using System.Collections;
using UnityEngine;
using UnityEngine.AI;

public static class RitualTableTransfer
{
    public static IEnumerator Blend(float seconds, Action<float> sample)
    {
        sample(0f);
        for (float elapsed = 0f; elapsed < seconds;)
        {
            yield return null;
            elapsed += Time.deltaTime;
            sample(Mathf.SmoothStep(0f, 1f, elapsed / seconds));
        }
        yield return null;
    }

    public static Vector3 ClearTable(Vector3 atTable, Vector3 inHand, float lift)
    {
        float travel = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.12f, .92f, lift));
        var point = Vector3.Lerp(atTable, inHand, travel);
        point.y = Mathf.Lerp(atTable.y, inHand.y, lift) + .13f * Mathf.Sin(Mathf.PI * lift);
        return point;
    }

    public static IEnumerator WaitForGrip(Func<float> error, float tolerance = .09f)
    {
        float deadline = Time.time + 1.4f;
        do { yield return null; }
        while (Time.time < deadline && error() > tolerance);
    }

    public static Vector3 PositionNear(RitualOpeningPreview opening, Vector3 prop)
    {
        return TryPositionNear(opening, prop, null, out var stand) ? stand : opening.tableApproach.position;
    }

    public static bool TryPositionNear(RitualOpeningPreview opening, Vector3 prop, Vector3? skip, out Vector3 stand)
    {
        var actor = opening.female;
        var agent = actor.GetComponent<NavMeshAgent>();
        var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
        var route = new NavMeshPath();
        var table = RitualNavigationClearance.Table(opening.gameObject);
        var fallback = opening.tableApproach.position;
        if (!table)
            return TryStand(actor.position, fallback, skip, filter, route, out stand);
        var bounds = table.bounds;
        var min = bounds.min;
        var max = bounds.max;
        float floor = actor.position.y;
        float offset = agent.radius + .09f;
        float x = Mathf.Clamp(prop.x, min.x, max.x);
        float z = Mathf.Clamp(prop.z, min.z, max.z);
        // The collider's local axes are rotated. Search all four sides of its world footprint.
        var candidates = new[]
        {
            new Vector3(min.x - offset, floor, z),
            new Vector3(max.x + offset, floor, z),
            new Vector3(x, floor, min.z - offset),
            new Vector3(x, floor, max.z + offset)
        };
        float best = float.PositiveInfinity;
        stand = default;
        foreach (var point in candidates)
        {
            if (!TryStand(actor.position, point, skip, filter, route, out var candidate)) continue;
            if (InsideTable(bounds, candidate)) continue;
            float cost = Vector3.ProjectOnPlane(candidate - prop, Vector3.up).sqrMagnitude;
            if (cost >= best) continue;
            stand = candidate;
            best = cost;
        }
        if (!float.IsPositiveInfinity(best)) return true;

        return TryStand(actor.position, fallback, skip, filter, route, out stand) && !InsideTable(bounds, stand);
    }

    static bool TryStand(Vector3 from, Vector3 point, Vector3? skip, NavMeshQueryFilter filter,
        NavMeshPath route, out Vector3 stand)
    {
        stand = default;
        if (!NavMesh.SamplePosition(point, out var hit, .24f, filter)) return false;
        if (skip.HasValue && Vector3.ProjectOnPlane(hit.position - skip.Value, Vector3.up).sqrMagnitude < .04f)
            return false;
        if (!NavMesh.CalculatePath(from, hit.position, filter, route) || route.status != NavMeshPathStatus.PathComplete)
            return false;
        stand = hit.position;
        return true;
    }

    public static bool MovedToAnotherStand(Vector3 position, Vector3? previous)
    {
        // Allow for the agent's stopping distance after the .20 m candidate exclusion.
        return !previous.HasValue
            || Vector3.ProjectOnPlane(position - previous.Value, Vector3.up).sqrMagnitude >= .12f * .12f;
    }

    static bool InsideTable(Bounds bounds, Vector3 point)
    {
        return point.x >= bounds.min.x && point.x <= bounds.max.x
            && point.z >= bounds.min.z && point.z <= bounds.max.z;
    }

    public struct Lean
    {
        readonly Quaternion inverse;
        readonly Vector3 pivot;

        public Lean(RitualOpeningPreview opening, float weight)
        {
            var spine = opening.femaleVisible.GetBoneTransform(HumanBodyBones.Spine);
            pivot = spine.position;
            var bend = Quaternion.AngleAxis(28f * weight, opening.female.right);
            spine.rotation = bend * spine.rotation;
            inverse = Quaternion.Inverse(bend);
        }

        public Vector3 BeforeLean(Vector3 point) => pivot + inverse * (point - pivot);
    }

    public static void SetPalm(Animator animator, UniversalIKController ik, Transform target,
        bool left, Vector3 position, Lean lean)
    {
        target.position = lean.BeforeLean(RitualPropGrip.WristForGrip(animator, left, position));
        ik.enableIK = true;
        ik.SetHandTarget(left, target, true, 0);
    }
}
