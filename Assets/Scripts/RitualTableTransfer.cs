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
        var space = opening.Space;
        var table = space.NavigationCollider;
        var candidates = new[] {
            space.Altar("ApproachFront").position, space.Altar("ApproachSide").position,
            opening.tableApproach.position
        };
        float best = float.PositiveInfinity;
        stand = default;
        foreach (var point in candidates)
        {
            if (!TryStand(actor.position, point, skip, filter, route, out var candidate)) continue;
            if (InsideTable(table, candidate)) continue;
            float cost = Vector3.ProjectOnPlane(candidate - prop, Vector3.up).sqrMagnitude;
            if (cost >= best) continue;
            stand = candidate;
            best = cost;
        }
        if (!float.IsPositiveInfinity(best)) return true;

        return false;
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

    static bool InsideTable(BoxCollider table, Vector3 point)
    {
        var local = table.transform.InverseTransformPoint(point) - table.center;
        return Mathf.Abs(local.x) < table.size.x * .5f && Mathf.Abs(local.z) < table.size.z * .5f;
    }

    public struct Lean
    {
        readonly Quaternion inverse;
        readonly Vector3 pivot;

        // At the waist-high ledge the wrists are already near the handles.
        // Keep the larger forward reach exclusive to serving the seated host.
        public Lean(RitualOpeningPreview opening, float weight, bool servingHost = false, bool atBasin = false)
        {
            var spine = opening.femaleVisible.GetBoneTransform(HumanBodyBones.Spine);
            pivot = spine.position;
            float degrees = (servingHost ? 28f : atBasin ? 19f : 5f) * Mathf.Clamp01(weight);
            var bend = Quaternion.AngleAxis(degrees, opening.female.right);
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
