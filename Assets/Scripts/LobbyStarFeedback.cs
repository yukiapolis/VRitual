using UnityEngine;

// Pulse a dedicated visual child, leaving the target direction and shared materials intact.
public sealed class LobbyStarFeedback : MonoBehaviour
{
    public Transform glow;
    [Range(0, .5f)] public float strength = .18f;
    float elapsed;
    Vector3 original;
    Transform activeGlow;

    public void Pulse()
    {
        if (!isActiveAndEnabled || !glow || activeGlow) return;
        activeGlow = glow;
        original = glow.localScale;
        elapsed = 0;
    }
    void Update()
    {
        if (!activeGlow) return;
        elapsed += Time.deltaTime;
        activeGlow.localScale = original * (1 + strength * LobbySocialCues.Pulse(elapsed, .7f));
        if (elapsed >= .7f) Restore();
    }
    void OnDisable() => Restore();
    void Restore()
    {
        if (activeGlow) activeGlow.localScale = original;
        activeGlow = null;
    }
}
