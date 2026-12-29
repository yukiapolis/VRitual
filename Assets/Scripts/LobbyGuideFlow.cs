// Pure decision rules shared with offline replay.
public static class LobbyGuideFlow
{
    public static bool LeftTarget(float localX) => localX < -.15f;
    public static bool UseLeftArm(bool left, bool hasLeft, bool hasRight)
        => hasLeft && (left || !hasRight);

    public static bool CanStart(bool social, bool confirmed, bool visible, bool tracked, float distance)
        => tracked && visible && distance <= (social ? 3.9f : 2.8f) && (!social || confirmed);

    public static bool CanAdvance(bool started, bool shown, bool complete, float elapsed)
        => started && shown && !complete && elapsed >= .3f;

    public static bool Imitated(bool mirror, bool down, bool left, bool right, float seconds)
        => seconds >= 1.5f && (mirror || down) && left && right;

    public static int Assistance(float seconds)
        => seconds >= 15 ? 3 : seconds >= 10 ? 2 : seconds >= 5 ? 1 : 0;
}
