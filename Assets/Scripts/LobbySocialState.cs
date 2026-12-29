using System;

public enum LobbySocialState { Idle, Notice, Attend, Invite, WaitForResponse, Acknowledge, Resume }
public enum LobbyResponse { None, Nod, Wave, Attention, Approach, SharedStar }

// One clock per actor. No Unity dependencies: the same transitions run in the offline replay.
public sealed class LobbyEncounter
{
    public LobbySocialState State { get; private set; }
    public LobbyResponse Response { get; private set; }
    public float Elapsed { get; private set; }
    public bool Engaged => State == LobbySocialState.Invite || State == LobbySocialState.WaitForResponse ||
                           State == LobbySocialState.Acknowledge;
    public bool Ready => State == LobbySocialState.Attend && attention >= .8f;
    float attention, initialDistance;
    LobbyResponse pending;

    void Enter(LobbySocialState next)
    {
        State = next;
        Elapsed = attention = 0;
    }

    public void Reset()
    {
        pending = Response = LobbyResponse.None;
        Enter(LobbySocialState.Idle);
    }

    public void Finish()
    {
        if (Engaged) Enter(LobbySocialState.Resume);
    }

    public void Observe(float dt, bool visible, bool facing, bool mutual, float distance,
                        float radius, float cooldown, bool guide)
    {
        Elapsed += dt;
        if (State == LobbySocialState.Resume)
        {
            if (Elapsed >= cooldown || (guide && !visible)) Reset();
            return;
        }
        if (!visible || (Engaged && distance > radius + 1.2f))
        {
            Reset();
            return;
        }
        if (State == LobbySocialState.Idle) Enter(LobbySocialState.Notice);
        if (State == LobbySocialState.Notice && Elapsed >= .4f && facing)
            Enter(LobbySocialState.Attend);
        if (State == LobbySocialState.Attend || State == LobbySocialState.WaitForResponse)
            attention = mutual && distance <= radius ? attention + dt : 0;
    }

    public void ReleaseAttention()
    {
        if (!Engaged) attention = 0;
    }

    public void Invite(float distance)
    {
        if (!Ready) return;
        initialDistance = distance;
        Enter(LobbySocialState.Invite);
    }

    public void Respond(LobbyResponse response)
    {
        if (State != LobbySocialState.WaitForResponse || response == LobbyResponse.None) return;
        Response = response;
        Enter(LobbySocialState.Acknowledge);
    }

    public void TickOwner(LobbyResponse gesture, bool mutual, float distance, bool allowPassive, float wait, float ackDuration = 1.2f, float passiveDelay = 1.6f)
    {
        if (State == LobbySocialState.Invite)
        {
            if (mutual && gesture != LobbyResponse.None) pending = gesture;
            if (Elapsed < .45f) return;
            Enter(LobbySocialState.WaitForResponse);
            if (pending != LobbyResponse.None) Respond(pending);
        }
        if (State == LobbySocialState.WaitForResponse)
        {
            if (mutual && gesture != LobbyResponse.None) Respond(gesture);
            else if (allowPassive && mutual && initialDistance - distance >= .4f) Respond(LobbyResponse.Approach);
            else if (allowPassive && attention >= passiveDelay) Respond(LobbyResponse.Attention);
            else if (Elapsed >= wait) Finish();
        }
        else if (State == LobbySocialState.Acknowledge && Elapsed >= ackDuration) Finish();
    }

    public static bool ShouldSelect(bool retained, bool ready, float distance, bool guide,
                                    float bestDistance, bool bestGuide)
        => !retained && ready && Prefer(distance, guide, bestDistance, bestGuide);

    public static bool Prefer(float distance, bool guide, float bestDistance, bool bestGuide)
        => distance < bestDistance || (Math.Abs(distance - bestDistance) < .001f && guide && !bestGuide);
}
