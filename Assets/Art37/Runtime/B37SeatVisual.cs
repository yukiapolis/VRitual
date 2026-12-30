using UnityEngine;

// Visual only. This component lives on the R2 host, never on a participant.
// Run before RitualSeatedHostHands (235) and the old leg overlay (270).
[DefaultExecutionOrder(230)]
public sealed class B37SeatVisual : MonoBehaviour
{
    static readonly int Sit = Animator.StringToHash("SitDown");
    static readonly int Down = Animator.StringToHash("CrossSeat_Down");
    Animator body;
    Behaviour prior;
    RitualSeatedHostHands paused;

    void Awake() => body = GetComponent<Animator>();

    void Update()
    {
        // The old descent was one transition. The new descent is a motion
        // between two short transitions. Do not start the resting-hand timer
        // in that gap. Prop IK and all animation parameters stay untouched.
        if (body && body.isActiveAndEnabled && body.GetBool(Sit)
            && body.GetCurrentAnimatorStateInfo(0).shortNameHash == Down)
        {
            if (!paused && TryGetComponent<RitualSeatedHostHands>(out var hands) && hands.enabled)
            {
                paused = hands;
                paused.enabled = false;
            }
        }
        else ResumeHands();
    }

    void ResumeHands()
    {
        if (paused) paused.enabled = true;
        paused = null;
    }

    void LateUpdate()
    {
        if (prior || !body || !body.GetBool(Sit)) return;
        // The older procedural leg pose is optional in earlier builds.
        var overlay = body.GetComponent("RitualFloorSeat") as Behaviour;
        if (!overlay || !overlay.enabled) return;
        prior = overlay;
        prior.enabled = false;
    }

    void OnDisable()
    {
        ResumeHands();
        if (prior) prior.enabled = true;
        prior = null;
    }
}
