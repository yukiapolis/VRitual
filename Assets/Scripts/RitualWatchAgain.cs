using UnityEngine;

// Kept as a serialization bridge for older scenes. Phase 6 uses direct offers,
// so no extra camera, video buffers or replay panel are created.
public sealed class RitualWatchAgain : MonoBehaviour
{
    public static bool Playing => false;
    public static bool SuppressInput => false;
    void Awake() => enabled=false;
}
