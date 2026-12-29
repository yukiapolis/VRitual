// Inputs are sampled once per frame. Never infer a decision from elapsed observation time.
public sealed class LobbyMirrorFlow
{
    public enum Step { Explore, Observe, Demonstrate, AwaitTouch, Opening, Open, Loading }
    public Step Stage { get; private set; }
    public float Age { get; private set; }
    public int TouchHand { get; private set; } // 1 left, 2 right
    public bool DemoRipple { get; private set; }
    public bool CanConfirm => Stage == Step.Open && Age >= .35f;
    public enum Invitation { None, Facing, Approach }
    public Invitation InvitedBy { get; private set; }
    bool rippleSent, turnedAway, leftReady, rightReady, neutral, moving;
    float facingTime, travel;

    public struct Sample
    {
        public bool valid, nearby, guideReady, seesMirror, facingGuide, awayFromGuide, approached;
        public bool leftClear, rightClear, leftNear, rightNear, leftTouch, rightTouch;
        public bool stickNeutral, forward, inside, confirm;
        public float rigAdvance;
    }

    void Enter(Step step)
    {
        Stage = step;
        Age = facingTime = travel = 0;
        if (step == Step.Explore || step == Step.Observe) InvitedBy = Invitation.None;
        rippleSent = turnedAway = leftReady = rightReady = neutral = moving = false;
    }

    // At the glass, the guide and rig colliders keep their centers about 60 cm apart.
    // Leave room to stop before collision and require a clear preference for the guide.
    public static bool IsApproach(float before, float now, float towardMirror)
    {
        float required = System.Math.Max(.14f, System.Math.Min(.32f, before - .67f));
        float towardGuide = before - now;
        return now <= 2.2f && towardGuide >= required && towardGuide > towardMirror + .06f;
    }

    public void Retry()
    {
        if (Stage == Step.Loading) Enter(Step.Open);
    }

    public void Tick(float dt, Sample s)
    {
        TouchHand = 0;
        DemoRipple = false;
        if (Stage == Step.Loading) return;
        if (!s.valid || !s.nearby || dt > .25f)
        {
            Enter(Stage >= Step.AwaitTouch ? Step.AwaitTouch : Step.Explore);
            return;
        }
        if (dt <= 0) return;
        Age += dt;
        switch (Stage)
        {
            case Step.Explore:
                if (s.seesMirror)
                {
                    Enter(Step.Observe);
                    turnedAway = s.awayFromGuide;
                }
                break;
            case Step.Observe:
                turnedAway |= s.awayFromGuide;
                facingTime = turnedAway && s.facingGuide ? facingTime + dt : 0;
                if (InvitedBy == Invitation.None)
                {
                    if (s.approached) InvitedBy = Invitation.Approach;
                    else if (facingTime >= .35f) InvitedBy = Invitation.Facing;
                }
                if (InvitedBy != Invitation.None && s.guideReady) Enter(Step.Demonstrate);
                break;
            case Step.Demonstrate:
                if (!s.guideReady) { Enter(Step.Explore); break; }
                DemoRipple = !rippleSent && Age >= 1.2f;
                rippleSent |= DemoRipple;
                if (Age >= 2.4f) Enter(Step.AwaitTouch);
                break;
            case Step.AwaitTouch:
                if (leftReady && s.leftTouch) TouchHand = 1;
                else if (rightReady && s.rightTouch) TouchHand = 2;
                leftReady = s.leftClear || (leftReady && s.leftNear);
                rightReady = s.rightClear || (rightReady && s.rightNear);
                if (TouchHand != 0) Enter(Step.Opening);
                break;
            case Step.Opening:
                if (Age >= 1.6f) Enter(Step.Open);
                break;
            case Step.Open:
                if (s.stickNeutral) { neutral = true; moving = false; travel = 0; }
                else if (!s.forward) neutral = moving = false;
                else if (neutral) { moving = !s.inside; neutral = false; }
                if (moving) travel += s.rigAdvance;
                if ((CanConfirm && s.confirm) || (moving && s.forward && s.inside && travel >= .03f))
                    Enter(Step.Loading);
                break;
        }
    }
}
