using UnityEngine;

// Place on a distant visible point, with no solid collider, in the intended sky direction.
[DisallowMultipleComponent]
public sealed class LobbyStarTarget : MonoBehaviour
{
    public LobbyStarFeedback feedback;
    readonly RaycastHit[] hits = new RaycastHit[24];

    public bool Visible(Vector3 from, Transform actor, Transform rig, LayerMask mask)
    {
        Vector3 delta = transform.position - from;
        if (!isActiveAndEnabled || delta.y <= 0 || delta.sqrMagnitude < 1) return false;
        int n = Physics.RaycastNonAlloc(from, delta.normalized, hits, delta.magnitude, mask,
                                        QueryTriggerInteraction.Ignore);
        if (n == hits.Length) return false;
        for (int i = 0; i < n; ++i)
        {
            var hit = hits[i].collider.transform;
            if (!hit.IsChildOf(actor) && !hit.IsChildOf(rig) && !hit.IsChildOf(transform)) return false;
        }
        return true;
    }
}
