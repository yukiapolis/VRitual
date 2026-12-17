using System.Collections.Generic;
using UnityEngine;
using Unity.XR.CoreUtils;

[DefaultExecutionOrder(-100)]
public class PlayerLocomotionLock : MonoBehaviour
{
    [SerializeField] private Transform rigRoot;
    [SerializeField] private Transform locomotionRoot;
    [SerializeField] private bool lockOnStart = true;
    [SerializeField] private List<Behaviour> lockedBehaviours = new List<Behaviour>();
    private readonly Dictionary<Behaviour, bool> previousStates = new Dictionary<Behaviour, bool>();
    private Vector3 lockedPosition;
    private bool lockMovement;
    private bool suspendPositionLock;
    public bool IsMovementLocked => lockMovement;

    private void Awake()
    {
        if (rigRoot == null)
        {
            var origin = GetComponentInChildren<XROrigin>(true);
            if (origin != null) rigRoot = origin.transform;
        }
        if (locomotionRoot == null && rigRoot != null)
            locomotionRoot = rigRoot.Find("Locomotion");
        CacheProviders();
    }
    private void Start() { if (lockOnStart) SetMovementLocked(true); }
    private void LateUpdate()
    {
        if (!lockMovement) return;
        // Input-mode managers may re-enable a provider; keep the ritual lock in force.
        foreach (var provider in lockedBehaviours) if (provider != null) provider.enabled = false;
        if (!suspendPositionLock && rigRoot != null)
        {
            var current = rigRoot.position;
            rigRoot.position = new Vector3(lockedPosition.x, current.y, lockedPosition.z);
        }
        // Camera and controller transforms remain owned by XR tracking.
    }
    public void SetMovementLocked(bool locked)
    {
        CacheProviders();
        if (locked)
        {
            if (!lockMovement && rigRoot != null) lockedPosition = rigRoot.position;
            foreach (var provider in lockedBehaviours)
            {
                if (!previousStates.ContainsKey(provider)) previousStates.Add(provider, provider.enabled);
                provider.enabled = false;
            }
        }
        else
        {
            foreach (var item in previousStates) if (item.Key != null) item.Key.enabled = item.Value;
            previousStates.Clear();
        }
        lockMovement = locked;
    }
    public void SuspendPositionLock(bool suspend)
    {
        suspendPositionLock = suspend;
        if (!suspend && rigRoot != null && lockMovement) lockedPosition = rigRoot.position;
    }
    private void CacheProviders()
    {
        lockedBehaviours.Clear();
        if (rigRoot == null) return;
        foreach (var component in rigRoot.GetComponentsInChildren<Behaviour>(true))
        {
            if (component == null || component == this) continue;
            string name = component.GetType().Name;
            if (name.Contains("MoveProvider") || name.Contains("TurnProvider") ||
                name.Contains("TeleportationProvider") || name.Contains("ClimbProvider") ||
                name.Contains("JumpProvider") || name.Contains("GravityProvider"))
                lockedBehaviours.Add(component);
        }
    }
}
