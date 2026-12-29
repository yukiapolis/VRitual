using UnityEngine;
using UnityEngine.XR;

[DefaultExecutionOrder(-100), DisallowMultipleComponent]
public sealed class LobbySocialCoordinator : MonoBehaviour
{
    public Transform rig, viewer, leftController, rightController;
    public LayerMask blockers = Physics.DefaultRaycastLayers;
    [Tooltip("Opt in only after assigning the new actors. Prevents the legacy cast from taking over.")]
    public bool replaceLegacyCast;
    public LobbySocialPerception[] actors = new LobbySocialPerception[0];
    public LobbySocialPerception Owner { get; private set; }
    public bool Configured => rig && viewer && actors != null &&
        System.Array.Exists(actors, a => a && a.isActiveAndEnabled);
    LobbyOrientation orientation;
    Vector3 lastHead;
    bool tracking;
    float disengaged;

    // CourtyardCast is an optional local package. Its sceneLoaded hook instantiates a
    // prefab; all controller swaps, clones and coroutine starts happen in Start (order 0).
    // Only suppress it on a fresh scene load, never attempt to undo a running cast.
    void Start()
    {
        orientation = FindFirstObjectByType<LobbyOrientation>();
        if (!replaceLegacyCast || !Configured) return;
        foreach (var root in gameObject.scene.GetRootGameObjects())
        foreach (var component in root.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (!component || component.GetType().FullName != "CourtyardCast" || !component.enabled) continue;
            if (component.didStart)
            {
                Debug.LogError("[Phase4] Legacy cast already running. Reload with coordinator enabled.", this);
                enabled = false;
                return;
            }
            component.enabled = false;
            Debug.Log("[Phase4] Legacy CourtyardCast suppressed before Start.", this);
        }
        foreach (var actor in actors)
            if (actor) actor.Phase4 = true;
    }

    void OnDisable() => Clear();

    [ContextMenu("Log current social state")]
    void LogState()
    {
        if (actors == null) return;
        foreach (var actor in actors)
            if (actor) Debug.Log($"[Phase4] {actor.name} owner={Owner == actor} " +
                $"tracked={tracking} distance={actor.Distance:F2} mutual={actor.Mutual} " +
                $"state={actor.Encounter.State} response={actor.Encounter.Response}", actor);
    }
    void Clear()
    {
        if (actors != null) foreach (var actor in actors) if (actor) actor.Clear();
        if (Owner) Owner.Clear();
        Owner = null;
        tracking = false;
        disengaged = 0;
        LastClearFrame = Time.frameCount;
    }

    public int LastClearFrame { get; private set; } = -1;
    public int LastUpdateFrame { get; private set; } = -1;

    void Update()
    {
        LastUpdateFrame = Time.frameCount;
        float dt = Time.deltaTime;
        if ((orientation && !orientation.IsComplete) || !viewer || !rig || actors == null || !viewer.gameObject.activeInHierarchy ||
            !RitualXRInput.IsTracked(XRNode.Head) ||
            dt > .25f || (tracking && (viewer.position - lastHead).sqrMagnitude > .36f))
        {
            Clear();
            return;
        }
        if (dt <= 0) return;
        tracking = true;
        lastHead = viewer.position;
        LobbySocialPerception best = null;
        bool retained = false;
        foreach (var actor in actors)
        {
            if (!actor || !actor.isActiveAndEnabled) continue;
            actor.Observe(dt, viewer, rig, blockers);
            if (actor == Owner && actor.Encounter.Engaged) retained = true;
            if (actor.HoldInvitations) continue;
            if (actor.Encounter.Ready && actor.TryGetComponent<LobbyStargazerBehavior>(out var star)
                && !star.CanInvite(rig, blockers)) continue;
            if (LobbyEncounter.ShouldSelect(retained, actor.Encounter.Ready, actor.Distance, actor.guide,
                                              best ? best.Distance : float.PositiveInfinity, best && best.guide))
                best = actor;
        }
        if (!retained)
        {
            if (Owner && Owner.Encounter.Engaged) Owner.Clear();
            Owner = best;
            disengaged = 0;
            if (!Owner) return;
            Owner.Encounter.Invite(Owner.Distance);
        }
        // A second invitation requires fresh attention after the current exchange.
        foreach (var actor in actors)
            if (actor && actor != Owner) actor.Encounter.ReleaseAttention();
        var encounter = Owner.Encounter;
        if (Owner.TryGetComponent<LobbyStargazerBehavior>(out var gazer))
        {
            gazer.Drive(dt, rig, blockers);
            if (!encounter.Engaged) Owner = null;
            return;
        }
        // A stargazer expects the viewer to look away and has a separate cancellation rule.
        disengaged = Owner.Mutual ? 0 : disengaged + dt;
        if (disengaged > 1.1f && !Owner.guide)
        {
            encounter.Finish();
            Owner = null;
            return;
        }
        encounter.TickOwner(LobbyResponse.None, Owner.Mutual, Owner.Distance, Owner.acceptPassive, Owner.responseWindow,
                            passiveDelay: Owner.guide ? 3f : 1.6f);
        if (!encounter.Engaged) Owner = null;
    }

}
