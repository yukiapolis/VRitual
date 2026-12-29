using UnityEngine;

/// <summary>
/// Full-scene physical collision guard for the Starry Courtyard waiting room.
/// Uses Physics.OverlapCapsule + Physics.ComputePenetration against ALL solid non-floor
/// colliders (pillars, walls, fountain, staircase sides, NPCs, and the Jade Mirror)
/// so neither VR headset locomotion nor desktop XR Device Simulator can walk through anything!
/// </summary>
[DefaultExecutionOrder(500)]
public sealed class LobbyPlayerCollisionGuard : MonoBehaviour
{
    public float playerRadius = 0.28f;
    public float playerHeight = 1.65f;
    public float stepClearance = 0.34f; // Ignore floor & low walkable stair treads below knee height

    private CharacterController cc;
    private CapsuleCollider proxyCollider;
    private readonly Collider[] overlapBuffer = new Collider[64];

    private void Start()
    {
        cc = GetComponent<CharacterController>();
        if (cc) cc.enabled = true;

        // Lightweight hidden proxy capsule used exclusively for Physics.ComputePenetration queries
        var proxyGo = new GameObject("__PlayerCollisionProxy");
        proxyGo.hideFlags = HideFlags.HideAndDontSave;
        proxyGo.layer = 2; // Ignore Raycast
        proxyCollider = proxyGo.AddComponent<CapsuleCollider>();
        proxyCollider.radius = playerRadius;
        proxyCollider.height = playerHeight - stepClearance;
        proxyCollider.isTrigger = true;
    }

    private void LateUpdate()
    {
        Camera cam = Camera.main;
        if (!cam || !proxyCollider) return;

        float floorY = transform.position.y;
        // Resolve up to 4 iterations so corners between two walls/pillars never leak
        for (int iter = 0; iter < 4; iter++)
        {
            Vector3 camPos = cam.transform.position;
            float bodyMidY = floorY + stepClearance + (playerHeight - stepClearance) * 0.5f;
            Vector3 proxyPos = new Vector3(camPos.x, bodyMidY, camPos.z);
            proxyCollider.transform.position = proxyPos;
            proxyCollider.transform.rotation = Quaternion.identity;

            Vector3 p0 = new Vector3(camPos.x, floorY + stepClearance + playerRadius, camPos.z);
            Vector3 p1 = new Vector3(camPos.x, floorY + playerHeight - playerRadius, camPos.z);
            int count = Physics.OverlapCapsuleNonAlloc(p0, p1, playerRadius, overlapBuffer, ~0, QueryTriggerInteraction.Ignore);

            bool moved = false;
            for (int i = 0; i < count; i++)
            {
                var other = overlapBuffer[i];
                if (!other || other == proxyCollider || other == cc) continue;
                if (other.transform.IsChildOf(transform)) continue;
                if (other.GetComponentInParent<LobbyPlayerBody>() != null) continue;
                // Ignore flat ground floor & low stair steps
                if (other.bounds.max.y <= floorY + stepClearance) continue;

                if (Physics.ComputePenetration(
                    proxyCollider, proxyPos, Quaternion.identity,
                    other, other.transform.position, other.transform.rotation,
                    out Vector3 dir, out float dist))
                {
                    // If penetration resolves mostly upward, it's a walkable step/slope — don't bounce sideways!
                    if (dir.y > 0.55f) continue;
                    // Push out horizontally only (never launch the player vertically!)
                    dir.y = 0f;
                    if (dir.sqrMagnitude < 0.0001f) continue;
                    dir.Normalize();
                    Vector3 push = dir * (dist + 0.005f);
                    transform.position += push;
                    proxyPos += push;
                    moved = true;
                }
            }
            if (!moved) break;
        }

        // Smoothly follow stone steps & courtyard floor elevation when walking from colonnade terrace down into courtyard
        Vector3 rayOrigin = new Vector3(cam.transform.position.x, transform.position.y + 0.75f, cam.transform.position.z);
        var hits = Physics.RaycastAll(rayOrigin, Vector3.down, 1.5f, ~0, QueryTriggerInteraction.Ignore);
        float bestY = transform.position.y;
        float bestDist = float.PositiveInfinity;
        for (int i = 0; i < hits.Length; i++)
        {
            var h = hits[i];
            if (!h.collider || h.collider == proxyCollider || h.collider == cc) continue;
            if (h.collider.transform.IsChildOf(transform)) continue;
            if (h.collider.GetComponentInParent<LobbyPlayerBody>() != null) continue;
            if (h.normal.y > 0.65f && h.distance < bestDist)
            {
                bestDist = h.distance;
                bestY = h.point.y;
            }
        }
        if (bestDist < float.PositiveInfinity && Mathf.Abs(bestY - transform.position.y) < 0.65f)
        {
            var p = transform.position;
            p.y = Mathf.MoveTowards(p.y, bestY, Time.deltaTime * 4.5f);
            transform.position = p;
        }
    }

    private void OnDestroy()
    {
        if (proxyCollider) Destroy(proxyCollider.gameObject);
    }
}
