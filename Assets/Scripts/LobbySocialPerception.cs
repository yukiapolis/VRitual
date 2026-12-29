using UnityEngine;

[DisallowMultipleComponent]
public sealed class LobbySocialPerception : MonoBehaviour
{
    [Tooltip("Face or head bone. Put this component on the actor root.")]
    public Transform face;
    public bool guide;
    public bool acceptPassive = true;
    [Min(.1f)] public float noticeRadius = 5f, interactionRadius = 2.8f;
    [Min(0)] public float cooldown = 20f;
    [Min(.5f)] public float responseWindow = 4f;
    [Range(1,90)] public float attentionAngle = 25f;
    [Range(1,180)] public float fieldHalfAngle = 80f;
    public readonly LobbyEncounter Encounter = new LobbyEncounter();
    public bool IsOccupied => coordinator && coordinator.Owner && coordinator.Owner != this;
    LobbySocialCoordinator coordinator;
    void Start() => coordinator = FindFirstObjectByType<LobbySocialCoordinator>();
    public bool Mutual { get; private set; }
    public bool Visible { get; private set; }
    public float Distance { get; private set; }
    public Transform Viewer { get; private set; }
    readonly RaycastHit[] hits = new RaycastHit[24];

    public bool Phase4 { get; internal set; }
    public bool HoldInvitations { get; set; }
    public bool PartnerLeads { get; private set; }
    Transform partner, partnerFace;
    internal void PairWith(Transform other, Transform head)
    {
        partner = other;
        partnerFace = head;
    }

    void OnDisable() => Clear();
    internal void Clear()
    {
        Viewer = null;
        Mutual = false;
        Visible = false;
        Encounter.Reset();
    }

    internal void Observe(float dt, Transform viewer, Transform rig, LayerMask blockers)
    {
        Viewer = viewer;
        bool paired = partner && partner.gameObject.activeInHierarchy;
        bool a = CheckActor(transform, face, viewer, rig, blockers, paired, out float da, out bool fa, out bool ma);
        float db = float.PositiveInfinity;
        bool fb = false, mb = false;
        bool b = paired && CheckActor(partner, partnerFace, viewer, rig, blockers, true, out db, out fb, out mb);
        PartnerLeads = LobbySocialCues.PartnerFirst(a, fa, ma, da, b, fb, mb, db);
        Distance = PartnerLeads ? db : da;
        Visible = a || b;
        Mutual = ma || mb;
        Encounter.Observe(dt, Visible, (a && fa) || (b && fb), Mutual, Distance, interactionRadius, cooldown, guide);
    }

    bool CheckActor(Transform root, Transform head, Transform viewer, Transform rig, LayerMask blockers,
                    bool paired, out float distance, out bool facing, out bool mutual)
    {
        Vector3 eye = head ? head.position : root.position + Vector3.up * 1.55f;
        Vector3 offset = viewer.position - eye;
        Vector3 flat = Vector3.ProjectOnPlane(offset, Vector3.up);
        distance = flat.magnitude;
        bool visible = distance <= Mathf.Max(noticeRadius, interactionRadius + 1.2f)
                       && offset.sqrMagnitude > .001f && ClearPath(eye, offset, rig, blockers);
        // A face-to-face pair needs peripheral vision at the open sides of the conversation.
        float angle = paired ? Mathf.Max(115, fieldHalfAngle) : fieldHalfAngle;
        facing = Vector3.Angle(Vector3.ProjectOnPlane(root.forward, Vector3.up), flat) <= angle;
        mutual = visible && facing && Vector3.Angle(viewer.forward, -offset) <= attentionAngle;
        return visible;
    }

    bool ClearPath(Vector3 eye, Vector3 offset, Transform rig, LayerMask blockers)
    {
        int count = Physics.RaycastNonAlloc(eye, offset.normalized, hits, offset.magnitude,
                                            blockers, QueryTriggerInteraction.Ignore);
        if (count == hits.Length) return false;
        for (int i = 0; i < count; i++)
        {
            var hit = hits[i].collider.transform;
            if (partner && hit.IsChildOf(partner)) continue;
            if (!hit.IsChildOf(transform) && !hit.IsChildOf(rig)) return false;
        }
        return true;
    }
}
