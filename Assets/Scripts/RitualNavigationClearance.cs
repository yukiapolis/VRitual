using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public static class RitualNavigationClearance
{
    public const float HostAgentRadius = 0.28f;
    public const float HostClearance = 0.62f;
    public const float PlayerClearance = 0.58f;
    public const float StoolClearance = 0.44f;

    public static void Prepare(RitualOpeningPreview opening)
    {
        // The altar and step are already baked. Runtime carving would cut the dry approach.
        // Instead, configure proper humanoid avoidance radii/priorities and use dynamic
        // detour waypoints in MoveSafe so hosts never overlap each other, stools, or the player.
        foreach (var host in new[] { opening.male, opening.female })
        {
            if (!host) continue;
            var agent = host.GetComponent<NavMeshAgent>();
            if (agent)
            {
                agent.radius = HostAgentRadius;
                agent.obstacleAvoidanceType = ObstacleAvoidanceType.HighQualityObstacleAvoidance;
                agent.avoidancePriority = host == opening.male ? 45 : 55;
            }
            if (!host.TryGetComponent<RitualHostMotion>(out var motion))
                motion = host.gameObject.AddComponent<RitualHostMotion>();
            motion.Configure(agent, host == opening.male ? opening.maleVisible : opening.femaleVisible, host == opening.male);
            // Keep the agent from applying its last velocity heading again after ResetPath.
            if (agent && motion.HasStride) agent.updateRotation = false;
        }
    }

    public static void SetSeatedPriority(Transform host, bool seated)
    {
        if (!host) return;
        var agent = host.GetComponent<NavMeshAgent>();
        if (!agent) return;
        // Immovable seated hosts get highest priority (10) so walking hosts yield around them
        // and seated hosts are never nudged off their seat anchor.
        agent.avoidancePriority = seated ? 10 : 55;
    }

    public static IEnumerator MoveSafe(
        RitualOpeningPreview opening,
        Transform actor,
        Vector3 destination,
        Action<string> onFailure,
        Func<bool> shouldAbort = null,
        float sampleRadius = 0.35f,
        float timeoutSeconds = 28f,
        bool allowOwnStool = false, Vector3? serviceFocus = null)
    {
        if (!actor)
        {
            onFailure?.Invoke("Missing actor for navigation");
            yield break;
        }
        var agent = actor.GetComponent<NavMeshAgent>();
        if (!agent)
        {
            onFailure?.Invoke(actor.name + " is missing NavMeshAgent");
            yield break;
        }
        if (!agent.enabled) agent.enabled = true;
        if (!agent.isOnNavMesh)
        {
            onFailure?.Invoke(actor.name + " is not on NavMesh");
            yield break;
        }

        var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
        if (!NavMesh.SamplePosition(destination, out var destHit, sampleRadius, filter))
        {
            onFailure?.Invoke(actor.name + " destination is outside navigation: " + destination);
            yield break;
        }

        Vector3 targetPos = destHit.position;
        var waypoints = BuildSafeWaypoints(opening, actor, actor.position, targetPos, filter, allowOwnStool);

        // Verify final leg is reachable before starting walk animation.
        var checkPath = new NavMeshPath();
        Vector3 firstLegEnd = waypoints.Count > 0 ? waypoints[0] : targetPos;
        if (!NavMesh.CalculatePath(actor.position, firstLegEnd, filter, checkPath) ||
            checkPath.status != NavMeshPathStatus.PathComplete)
        {
            waypoints.Clear();
            if (!NavMesh.CalculatePath(actor.position, targetPos, filter, checkPath) ||
                checkPath.status != NavMeshPathStatus.PathComplete)
            {
                onFailure?.Invoke(actor.name + " has no complete path to " + destination);
                yield break;
            }
        }

        SetSeatedPriority(actor, false);
        var motion = actor.GetComponent<RitualHostMotion>();
        if (serviceFocus.HasValue && motion && motion.HasStride && waypoints.Count==0 &&
            Vector3.Distance(actor.position,targetPos)>.25f && Vector3.Distance(actor.position,targetPos)<2.50f &&
            !agent.Raycast(targetPos,out _))
        {
            yield return motion.Serve(targetPos,serviceFocus.Value,opening.femaleSeat.position.y,shouldAbort);
            if (!agent || !agent.isOnNavMesh || (shouldAbort?.Invoke() ?? false)) yield break;
            if (Vector3.ProjectOnPlane(actor.position-targetPos,Vector3.up).magnitude < .05f) yield break;
        }
        if (motion && motion.HasStride && checkPath.corners.Length > 1)
        {
            var direction = checkPath.corners[1] - actor.position;
            direction.y = 0;
            if (direction.magnitude > .2f && Vector3.Angle(actor.forward,direction) > 65f)
                yield return RitualHostMotion.TurnTowards(actor,direction);
            if (!actor || !agent || !agent.isOnNavMesh || (shouldAbort?.Invoke() ?? false)) yield break;
        }
        bool previousRotation = agent.updateRotation;
        agent.updateRotation = !motion || !motion.HasStride;
        agent.isStopped = false;
        SetWalk(actor, true);

        float deadline = Time.time + timeoutSeconds;
        try
        {
            for (int i = 0; i < waypoints.Count; i++)
            {
                var wp = waypoints[i];
                var wpPath = new NavMeshPath();
                if (!NavMesh.CalculatePath(actor.position, wp, filter, wpPath) ||
                    wpPath.status != NavMeshPathStatus.PathComplete ||
                    !agent.SetPath(wpPath))
                {
                    continue;
                }
                while (agent.pathPending || agent.remainingDistance > 0.22f)
                {
                    if (shouldAbort != null && shouldAbort()) yield break;
                    if (Time.time > deadline)
                    {
                        onFailure?.Invoke(actor.name + " movement timed out");
                        yield break;
                    }
                    yield return null;
                }
            }

            Transform otherHost = opening ? (actor == opening.male ? opening.female : opening.male) : null;
            bool closeDock = otherHost && otherHost.gameObject.activeInHierarchy
                && HorizontalDistance(targetPos, otherHost.position) < HostAgentRadius * 2f + 0.18f;
            if (closeDock)
            {
                agent.radius = 0.14f;
                agent.obstacleAvoidanceType = ObstacleAvoidanceType.NoObstacleAvoidance;
            }

            var finalPath = new NavMeshPath();
            if (!NavMesh.CalculatePath(actor.position, targetPos, filter, finalPath) ||
                finalPath.status != NavMeshPathStatus.PathComplete ||
                !agent.SetPath(finalPath))
            {
                onFailure?.Invoke(actor.name + " lost final path to " + destination);
                yield break;
            }

            float lastProgressDist = float.PositiveInfinity;
            float stallStart = Time.time;
            while (agent.pathPending || agent.remainingDistance > 0.08f)
            {
                if (shouldAbort != null && shouldAbort()) yield break;
                if (!agent.pathPending)
                {
                    if (agent.remainingDistance < lastProgressDist - 0.02f)
                    {
                        lastProgressDist = agent.remainingDistance;
                        stallStart = Time.time;
                    }
                    else if (Time.time - stallStart > 2.5f && agent.remainingDistance <= 0.40f)
                    {
                        agent.radius = 0.14f;
                        agent.obstacleAvoidanceType = ObstacleAvoidanceType.NoObstacleAvoidance;
                    }
                }
                if (Time.time > deadline)
                {
                    onFailure?.Invoke(actor.name + " movement timed out (rem=" + agent.remainingDistance.ToString("F2") + "m)");
                    yield break;
                }
                yield return null;
            }
        }
        finally
        {
            if (agent)
            {
                agent.updateRotation = previousRotation;
                agent.radius = HostAgentRadius;
                agent.obstacleAvoidanceType = ObstacleAvoidanceType.HighQualityObstacleAvoidance;
                if (agent.isOnNavMesh)
                {
                    agent.isStopped = true;
                    agent.ResetPath();
                }
            }
            SetWalk(actor, false);
        }
    }

    private struct SoftObstacle
    {
        public Vector3 Position;
        public float Clearance;
    }

    private static List<Vector3> BuildSafeWaypoints(
        RitualOpeningPreview opening,
        Transform actor,
        Vector3 start,
        Vector3 end,
        NavMeshQueryFilter filter,
        bool allowOwnStool)
    {
        var result = new List<Vector3>(2);
        if (!opening) return result;

        float totalDist = HorizontalDistance(start, end);
        if (totalDist < 0.30f) return result;

        var obstacles = new List<SoftObstacle>(4);

        // 1. The other host
        Transform other = actor == opening.male ? opening.female : opening.male;
        // The leader is already walking down the same lane. Keep live agent
        // avoidance, but do not detour around his original spawn point.
        bool following = opening.Stage == "Entering" && actor == opening.female
            && totalDist > 10f && other && Vector3.Dot(other.forward,(end-start).normalized) > .95f;
        if (!following && other && other.gameObject.activeInHierarchy)
        {
            obstacles.Add(new SoftObstacle { Position = other.position, Clearance = HostClearance });
        }

        // 2. Player seat / standing position
        if (opening.Space && opening.Space.player)
        {
            Vector3 playerPos = RitualArrivalPlacement.SeatPosition(opening.Space.player);
            obstacles.Add(new SoftObstacle { Position = playerPos, Clearance = PlayerClearance });
        }

        // 3. Wooden stools
        if (opening.Space)
        {
            var hostStool = opening.Space.HostStool;
            if (hostStool && hostStool.gameObject.activeInHierarchy && !(allowOwnStool && actor == opening.male))
            {
                var fc = hostStool.Find("FloorCenter");
                obstacles.Add(new SoftObstacle
                {
                    Position = fc ? fc.position : hostStool.position,
                    Clearance = StoolClearance
                });
            }

            var playerStool = opening.Space.PlayerStool;
            if (playerStool && playerStool.gameObject.activeInHierarchy)
            {
                var fc = playerStool.Find("FloorCenter");
                obstacles.Add(new SoftObstacle
                {
                    Position = fc ? fc.position : playerStool.position,
                    Clearance = StoolClearance
                });
            }
        }

        // Find the most intrusive obstacle along the straight 2D segment start -> end.
        SoftObstacle? blocker = null;
        float worstPenetration = 0f;
        for (int i = 0; i < obstacles.Count; i++)
        {
            var obs = obstacles[i];
            // If starting right on top of this obstacle (e.g., standing up from stool) or
            // ending directly at its front service point, only detour if segment crosses near its center.
            float startDist = HorizontalDistance(start, obs.Position);
            float endDist = HorizontalDistance(end, obs.Position);
            float effectiveClearance = (endDist < obs.Clearance || startDist < obs.Clearance)
                ? obs.Clearance * 0.72f
                : obs.Clearance;

            float segDist = PointToSegmentDistance2D(obs.Position, start, end, out float t);
            if (t <= 0.06f || t >= 0.94f) continue;

            float penetration = effectiveClearance - segDist;
            if (penetration > worstPenetration)
            {
                worstPenetration = penetration;
                blocker = obs;
            }
        }

        if (!blocker.HasValue) return result;

        Vector3 dir = Vector3.ProjectOnPlane(end - start, Vector3.up).normalized;
        if (dir.sqrMagnitude < 0.001f) return result;
        Vector3 right = Vector3.Cross(Vector3.up, dir);

        float offset = blocker.Value.Clearance + 0.18f;
        Vector3 candA = blocker.Value.Position + right * offset;
        Vector3 candB = blocker.Value.Position - right * offset;
        candA.y = start.y;
        candB.y = start.y;

        bool validA = TryValidDetour(start, candA, end, filter, obstacles, out Vector3 hitA, out float scoreA);
        bool validB = TryValidDetour(start, candB, end, filter, obstacles, out Vector3 hitB, out float scoreB);

        if (validA && (!validB || scoreA <= scoreB))
            result.Add(hitA);
        else if (validB)
            result.Add(hitB);

        return result;
    }

    private static bool TryValidDetour(
        Vector3 start,
        Vector3 candidate,
        Vector3 end,
        NavMeshQueryFilter filter,
        List<SoftObstacle> obstacles,
        out Vector3 sampled,
        out float score)
    {
        sampled = default;
        score = float.PositiveInfinity;
        if (!NavMesh.SamplePosition(candidate, out var hit, 0.35f, filter)) return false;

        var p1 = new NavMeshPath();
        var p2 = new NavMeshPath();
        if (!NavMesh.CalculatePath(start, hit.position, filter, p1) || p1.status != NavMeshPathStatus.PathComplete)
            return false;
        if (!NavMesh.CalculatePath(hit.position, end, filter, p2) || p2.status != NavMeshPathStatus.PathComplete)
            return false;

        float penalty = 0f;
        for (int i = 0; i < obstacles.Count; i++)
        {
            float d = HorizontalDistance(hit.position, obstacles[i].Position);
            if (d < obstacles[i].Clearance) penalty += (obstacles[i].Clearance - d) * 10f;
        }

        sampled = hit.position;
        score = HorizontalDistance(start, sampled) + HorizontalDistance(sampled, end) + penalty;
        return true;
    }

    private static float HorizontalDistance(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    private static float PointToSegmentDistance2D(Vector3 p, Vector3 a, Vector3 b, out float t)
    {
        float abx = b.x - a.x;
        float abz = b.z - a.z;
        float lenSq = abx * abx + abz * abz;
        if (lenSq < 0.00001f)
        {
            t = 0f;
            return HorizontalDistance(p, a);
        }
        t = Mathf.Clamp01(((p.x - a.x) * abx + (p.z - a.z) * abz) / lenSq);
        float cx = a.x + abx * t;
        float cz = a.z + abz * t;
        float dx = p.x - cx;
        float dz = p.z - cz;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    private static void SetWalk(Transform host, bool value)
    {
        foreach (var a in host.GetComponentsInChildren<Animator>(true))
        {
            foreach (var p in a.parameters)
            {
                if (p.name == "Walk" && p.type == AnimatorControllerParameterType.Bool)
                {
                    a.SetBool(p.nameHash, value);
                    break;
                }
            }
        }
    }
}
