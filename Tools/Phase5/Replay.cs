using System;
using Step = LobbyMirrorFlow.Step;
using Sample = LobbyMirrorFlow.Sample;

static class Replay
{
    static int checks;
    static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception(name);
        checks++;
    }

    static void Run(int hz, bool approach)
    {
        var flow = new LobbyMirrorFlow();
        var input = new Sample { valid = true, nearby = true, facingGuide = true, leftTouch = true };
        int ripples = 0, touches = 0, loads = 0;
        void Frames(int count)
        {
            while (count-- > 0)
            {
                var old = flow.Stage;
                flow.Tick(1f / hz, input);
                if (flow.DemoRipple) ripples++;
                if (flow.TouchHand != 0) touches++;
                if (old != Step.Loading && flow.Stage == Step.Loading) loads++;
            }
        }
        Frames(hz * 2);
        Check(flow.Stage == Step.Explore, "already facing");
        input.seesMirror = true;
        Frames(hz * 4);
        Check(flow.Stage == Step.Observe, "no automatic invitation");
        input.facingGuide = false;
        input.awayFromGuide = true;
        Frames(hz * 60);
        Check(flow.Stage == Step.Observe && touches == 0, "free observation");
        input.seesMirror = input.awayFromGuide = false;
        input.facingGuide = !approach;
        input.approached = approach;
        Frames(hz);
        Check(flow.Stage == Step.Observe, "wait for guide to move aside");
        input.approached = input.facingGuide = false;
        input.guideReady = true;
        Frames(1);
        Check(flow.Stage == Step.Demonstrate, "new approach or facing");
        input.forward = true;
        Frames(hz * 3);
        Check(ripples == 1 && touches == 0 && flow.Stage == Step.AwaitTouch, "demo only");
        input.leftTouch = false;
        input.leftClear = true;
        Frames(2);
        input.leftClear = false;
        Frames(1); // untracked left hand
        input.leftTouch = true;
        Frames(hz);
        Check(touches == 0, "tracking restored already touching");
        input.leftTouch = false;
        input.rightClear = approach;
        input.leftClear = !approach;
        Frames(3);
        input.rightClear = input.leftClear = false;
        input.leftNear = input.rightNear = true;
        Frames(3);
        input.leftNear = input.rightNear = false;
        input.leftTouch = input.rightTouch = true;
        Frames(1);
        Check(flow.TouchHand == (approach ? 2 : 1), "fresh contact");
        input.confirm = true;
        Frames(hz);
        input.confirm = false;
        input.inside = true;
        Frames(hz * 4);
        Check(touches == 1 && loads == 0 && flow.Stage == Step.Open, "held stick and early confirm");
        input.nearby = false;
        Frames(1);
        input.nearby = true;
        Frames(hz);
        Check(flow.Stage == Step.AwaitTouch && touches == 1, "leave and return");
        input.leftTouch = false;
        input.leftClear = true;
        Frames(1);
        input.valid = false;
        Frames(1);
        input.leftClear = false;
        input.leftTouch = input.valid = true;
        Frames(2);
        Check(flow.Stage == Step.AwaitTouch, "head tracking loss");
        input.leftTouch = false;
        input.leftClear = true;
        Frames(2);
        input.leftClear = false;
        input.leftTouch = true;
        Frames(hz * 3);
        input.stickNeutral = true;
        input.forward = input.inside = false;
        Frames(hz);
        input.stickNeutral = false;
        input.forward = true;
        Frames(3);
        Check(loads == 0, "must cross");
        input.inside = true;
        Frames(2);
        Check(loads == 0, "physical head motion alone cannot enter");
        input.inside = false;
        input.rigAdvance = .04f;
        Frames(2);
        input.inside = true;
        Frames(hz);
        Check(loads == 1, "one load");
        flow.Retry();
        Frames(hz);
        Check(loads == 1 && flow.CanConfirm, "retry waits");
        input.confirm = true;
        Frames(hz);
        Check(loads == 2, "explicit retry only once");

        var star = new LobbyStarSequence();
        star.Start();
        int shared = 0;
        for (int i = 0; i < hz * 6; i++)
        {
            if (star.Advance(1f / hz, true, i > hz, false)) shared++;
            if (star.Arm > 0) throw new Exception("unnecessary gesture");
        }
        Check(shared == 1 && !star.Active, "gaze alone");
        star.Start();
        bool arm = false;
        for (int i = 0; i < hz * 8; i++)
        {
            star.Advance(1f / hz, true, false, false);
            arm |= star.Arm > 0;
        }
        Check(arm && !star.Active && star.Retries == 0, "one hint then release");
    }

    static void Attention(int hz)
    {
        float dt = 1f / hz;
        var pair = new LobbyEncounter();
        void Look(int frames)
        {
            for (int i = 0; i < frames; i++) pair.Observe(dt, true, true, true, 2, 3, 10, false);
        }
        Look(hz * 2);
        Check(pair.Ready, "sustained mutual attention");
        pair.ReleaseAttention();
        Look(hz / 3);
        Check(!pair.Ready, "no queued invitation");
        Look(hz);
        pair.Invite(2);
        Check(pair.Engaged, "fresh invitation");
        pair.Observe(dt, false, false, false, 5, 3, 10, false);
        Check(!pair.Engaged && !pair.Ready, "release on departure");

        var stars = new LobbyStarSequence();
        stars.Start();
        for (int i = 0; i < 2 * hz; i++) stars.Advance(dt, true, i >= hz, false);
        Check(!stars.LookingBack && stars.Held > .9f && stars.Arm == 0, "follow gaze without redirect");
        for (int i = 0; i < hz; i++) stars.Advance(dt, true, false, true);
        Check(!stars.Active && stars.Arm == 0, "withdraw when player turns away");
    }

    static void Main()
    {
        Check(LobbyMirrorFlow.IsApproach(.81f, .65f, -.01f), "approach before guide collision");
        Check(!LobbyMirrorFlow.IsApproach(.81f, .76f, 0), "tracking jitter");
        Check(!LobbyMirrorFlow.IsApproach(.81f, .65f, .15f), "walking to glass");
        Check(!LobbyMirrorFlow.IsApproach(1.7f, 1.5f, 0), "short step at distance");
        Check(LobbyMirrorFlow.IsApproach(1.7f, 1.35f, .05f), "clear approach at distance");
        foreach (int hz in new[] { 30, 72, 90, 120 })
        {
            Attention(hz);
            Run(hz, true);
            Run(hz, false);
        }
        Console.WriteLine("PASS " + checks + " checks at 30/72/90/120 Hz");
    }
}
