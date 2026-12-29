using System;

// One trial starts only after LobbyEncounter has confirmed mutual attention.
public sealed class LobbyStarSequence
{
    public enum Step { Idle, Contact, Raise, CheckBack, Point, Share, Thank, Finished }
    public Step Stage { get; private set; }
    public float Elapsed { get; private set; }
    public float Held { get; private set; }
    public int Retries { get; private set; }
    public bool Active => Stage != Step.Idle && Stage != Step.Finished;
    public bool LookingBack => Stage == Step.Contact || Stage == Step.CheckBack || Stage == Step.Thank;
    public float Arm => Stage == Step.Point && Held <= 0 ? Math.Min(1, Elapsed / 1.2f) : 0;
    float away;
    bool sawOutside;

    void Enter(Step step)
    {
        Stage = step;
        Elapsed = 0;
    }

    public void Start()
    {
        Held = away = 0;
        Retries = 0;
        sawOutside = false;
        Enter(Step.Contact);
    }

    public void Cancel()
    {
        Held = away = 0;
        Enter(Step.Idle);
    }

    // True only once, on the transition into joint attention.
    public bool Advance(float dt, bool visible, bool aligned, bool turnedAway)
    {
        if (!Active) return false;
        away = turnedAway ? away + dt : 0;
        if (!visible || away >= .65f) { Cancel(); return false; }
        if (Stage == Step.Contact && !aligned) sawOutside = true;
        Elapsed += dt;
        if (Stage == Step.Contact && Elapsed >= .7f) Enter(Step.Raise);
        else if (Stage == Step.Raise && Elapsed >= 1.2f) Enter(Step.CheckBack);
        else if (Stage == Step.CheckBack && Elapsed >= .8f) Enter(Step.Point);
        else if (Stage == Step.Share && Elapsed >= 2.5f) Enter(Step.Thank);
        else if (Stage == Step.Thank && Elapsed >= 1f) Enter(Step.Finished);

        if (Stage == Step.Raise || Stage == Step.CheckBack || Stage == Step.Point)
        {
            if (!aligned) sawOutside = true;
            // Keep looking at the star while a new shared gaze is settling.
            if (Stage == Step.CheckBack && aligned && sawOutside) Enter(Step.Point);
            bool following = sawOutside && aligned;
            Held = following ? Held + dt : 0;
            if (Held >= 1.2f)
            {
                Enter(Step.Share);
                return true;
            }
            if (Stage == Step.Point && Elapsed >= 3.2f && (Held <= 0 || Elapsed >= 4.5f))
            {
                Enter(Step.Finished);
            }
        }
        return false;
    }
}
