using System;
using UnityEngine;

// One instance per invitation. Contact flags include per-hand tracking and
// overlap. Sample tracked palms in metres in a stable frame, never relative
// to the moving basin or the offered towel.
public sealed class RitualWashGesture
{
    public const float EntryDuration = .5f, ExitGrace = .25f;
    public const float WashDuration = 3f, DryDuration = 1.9f;
    public float EntrySeconds { get; private set; }
    public float WashSeconds { get; private set; }
    public float DrySeconds { get; private set; }
    public bool Entered => EntrySeconds >= EntryDuration;
    public bool Washed => WashSeconds >= WashDuration;
    public bool Dried => DrySeconds >= DryDuration;
    public bool LeftMoving { get; private set; }
    public bool RightMoving { get; private set; }
    public bool Progressed => LeftMoving || RightMoving;

    float outside;
    Stroke leftStroke, rightStroke;

    public void Reset()
    {
        EntrySeconds = WashSeconds = DrySeconds = outside = 0f;
        Pause();
    }

    // Drop movement history on suspension or tracking loss. The first
    // valid sample after resuming only establishes a new hand position.
    public void Pause()
    {
        leftStroke = rightStroke = default;
        LeftMoving = RightMoving = false;
    }

    public void Sample(float dt, bool drying, bool leftContact, bool rightContact,
        Vector3 left, Vector3 right)
    {
        if (!(dt > 0f && dt <= .25f) || (drying ? !Washed || Dried : Washed))
        {
            Pause();
            return;
        }

        leftContact &= Finite(left);
        rightContact &= Finite(right);
        if (!drying && !(leftContact && rightContact))
        {
            Pause();
            if (!Entered && (outside += dt) > ExitGrace) EntrySeconds = 0f;
            return;
        }
        if (!Entered)
        {
            outside = 0f;
            EntrySeconds = Math.Min(EntryDuration, EntrySeconds + dt);
            return;
        }

        // Separate histories prevent hand switches and tool changes
        // from generating a stroke. Two moving hands still share a clock.
        LeftMoving = leftStroke.Sample(dt, leftContact, left);
        RightMoving = rightStroke.Sample(dt, rightContact, right);
        if (!Progressed) return;
        if (drying) DrySeconds = Math.Min(DryDuration, DrySeconds + dt);
        else WashSeconds = Math.Min(WashDuration, WashSeconds + dt);
        if (drying ? Dried : Washed) leftStroke = rightStroke = default;
    }

    static bool Finite(Vector3 v) =>
        float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z);

    struct Stroke
    {
        // Net travel rejects sub-centimetre jitter. The short active window
        // lets a player reverse direction without restarting a stroke.
        const float Travel = .008f, Window = .28f;
        Vector3 origin, previous;
        float elapsed, remaining;
        bool seeded;

        public bool Sample(float dt, bool touching, Vector3 point)
        {
            if (!touching) { this = default; return false; }
            float jump = Math.Min(.085f, .022f + 1.5f * dt);
            if (!seeded || (point - previous).sqrMagnitude > jump * jump)
            {
                origin = previous = point;
                elapsed = remaining = 0f;
                seeded = true;
                return false;
            }
            previous = point;
            elapsed += dt;
            remaining -= dt;
            bool moved = (point - origin).sqrMagnitude >= Travel * Travel;
            if (moved || elapsed >= Window)
            {
                origin = point;
                elapsed = 0f;
                if (moved) remaining = Window;
            }
            return remaining > 0f;
        }
    }
}
