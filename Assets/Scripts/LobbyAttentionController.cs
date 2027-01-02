using UnityEngine;

// Optional. Enable only when the actor's existing look driver has relinquished these bones.
[RequireComponent(typeof(LobbySocialPerception)), DisallowMultipleComponent]
public sealed class LobbyAttentionController : MonoBehaviour
{
    public bool turnBody;
    LobbySocialPerception actor;
    Quaternion rest, applied, original;
    Transform driven;
    float yawOffset, pitchOffset;

    void Awake() => actor = GetComponent<LobbySocialPerception>();
    void OnEnable() => rest = transform.rotation;
    void Update() => RemoveOffset();
    void RemoveOffset()
    {
        if (driven && driven.localRotation == applied) driven.localRotation = original;
        driven = null;
    }
    void OnDisable()
    {
        RemoveOffset();
        if (turnBody) transform.rotation = rest;
        yawOffset = pitchOffset = 0;
    }
    void LateUpdate()
    {
        var state = actor.Encounter.State;
        bool look = actor.Viewer && state != LobbySocialState.Idle && state != LobbySocialState.Resume;
        float dt = Time.deltaTime;
        var target = look ? actor.Viewer.position : transform.position + rest * Vector3.forward;
        if (turnBody)
        {
            Vector3 flat = Vector3.ProjectOnPlane(target - transform.position, Vector3.up);
            var rotation = !look ? rest : state == LobbySocialState.Notice || flat.sqrMagnitude < .01f
                ? transform.rotation : Quaternion.LookRotation(flat);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, rotation, 75f * dt);
        }
        if (!actor.face || actor.face == transform) return;
        driven = actor.face;
        original = driven.localRotation;
        var local = transform.InverseTransformDirection(target - driven.position);
        float yaw = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, -50, 50);
        float pitch = Mathf.Clamp(-Mathf.Atan2(local.y, new Vector2(local.x, local.z).magnitude) * Mathf.Rad2Deg, -22, 22);
        yawOffset = Mathf.MoveTowards(yawOffset, look ? yaw : 0, 130 * dt);
        pitchOffset = Mathf.MoveTowards(pitchOffset, look ? pitch : 0, 90 * dt);
        driven.rotation = Quaternion.AngleAxis(yawOffset, transform.up)
                        * Quaternion.AngleAxis(pitchOffset, transform.right) * driven.rotation;
        applied = driven.localRotation;
    }
}
