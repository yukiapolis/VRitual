using System;

// Timing is independent of audio duration, frame rate and Animator state names.
public static class LobbySocialCues
{
    public static bool PartnerFirst(bool a, bool fa, bool ma, float da, bool b, bool fb, bool mb, float db)
    {
        if (!b) return false;
        if (!a) return true;
        if (ma != mb) return mb;
        if (fa != fb) return fb;
        return db < da;
    }

    public static float Pulse(float seconds, float duration)
        => seconds <= 0 || seconds >= duration ? 0 : (float)Math.Sin(Math.PI * seconds / duration);

    public static bool Explicit(LobbyResponse response)
        => response == LobbyResponse.Wave || response == LobbyResponse.Nod;

    public static float ElderNod(LobbySocialState state, LobbyResponse response, float elapsed)
    {
        if (state == LobbySocialState.WaitForResponse) return 5 * Pulse(elapsed, .7f);
        if (state == LobbySocialState.Acknowledge && response == LobbyResponse.Nod)
            return 12 * Pulse(elapsed - .22f, .8f);
        return 0;
    }
}
