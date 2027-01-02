using System;

// Samples are in metres relative to the HMD, projected onto the horizontal right axis at invitation.
public sealed class LobbyPlayerGestureDetector
{
    struct Hand
    {
        bool valid;
        float start, last, peak, elapsed;
        int direction;
        public bool Step(float dt, bool raised, float x)
        {
            if (!raised) { valid = false; return false; }
            if (!valid || Math.Abs(x - last) > .32f || elapsed > 1.35f)
            {
                valid = true;
                start = last = peak = x;
                elapsed = direction = 0;
                return false;
            }
            elapsed += dt;
            last = x;
            if (direction == 0 && Math.Abs(x - start) >= .12f) direction = Math.Sign(x - start);
            if ((x - peak) * direction > 0) peak = x;
            return elapsed >= .2f && (peak - x) * direction >= .12f;
        }
    }

    Hand left, right;
    float pitch, time;
    bool down, armed;
    public void Reset()
    {
        armed = down = false;
        left = right = default;
        time = 0;
    }

    public LobbyResponse Sample(float dt, float pitchDown, bool l, float lx, bool r, float rx)
    {
        if (!armed) { pitch = pitchDown; armed = true; }
        time += dt;
        float delta = pitchDown - pitch;
        if (delta > 32 || time > 1.25f || delta < -12)
        {
            down = false;
            pitch = pitchDown;
            time = 0;
        }
        else if (delta >= 11) down = true;
        else if (down && Math.Abs(delta) <= 5 && time >= .18f)
        {
            Reset();
            return LobbyResponse.Nod;
        }
        if (left.Step(dt, l, lx) || right.Step(dt, r, rx))
        {
            Reset();
            return LobbyResponse.Wave;
        }
        return LobbyResponse.None;
    }
}
