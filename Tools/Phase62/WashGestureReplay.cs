using System;
using UnityEngine;

// Standalone replay. No Editor, scene or input-device state is mutated.
static class WashGestureReplay
{
    static int checks, hz;
    static float dt => 1f / hz;
    static readonly Vector3 RestL = new Vector3(-.06f, .8f, .39f);
    static readonly Vector3 RestR = new Vector3(.06f, .8f, .39f);

    static void Check(bool ok, string description)
    {
        if (!ok) throw new Exception(hz + " Hz: " + description);
        checks++;
    }

    static void Drive(RitualWashGesture g, float seconds, bool drying, int contact, int motion)
    {
        for (int n = 0; n < (int)Math.Round(seconds * hz); n++)
        {
            float stroke = .024f * (float)Math.Sin(2 * Math.PI * n * dt);
            var delta = drying ? new Vector3(0f, stroke, 0f) : new Vector3(0f, 0f, stroke);
            g.Sample(dt, drying, (contact & 1) != 0, (contact & 2) != 0,
                (motion & 1) != 0 ? RestL + delta : RestL,
                (motion & 2) != 0 ? RestR - delta : RestR);
        }
    }

    static RitualWashGesture Washed(int motion)
    {
        var g = new RitualWashGesture();
        Drive(g, .62f, false, 3, 0);
        Drive(g, 2.95f, false, 3, motion);
        Check(g.Entered && !g.Washed && g.WashSeconds > 2.5f, "wash cannot finish early");
        Drive(g, .65f, false, 3, motion);
        Check(g.Washed && g.WashSeconds == 3f && !g.Dried, "wash " + motion);
        return g;
    }

    static void Run()
    {
        var g = new RitualWashGesture();
        Drive(g, 5f, true, 3, 3);
        Check(!g.Entered && !g.Dried && g.DrySeconds == 0f, "stage order");
        Drive(g, 5f, false, 1, 1);
        Drive(g, 5f, false, 2, 2);
        Check(g.EntrySeconds == 0f && !g.Entered, "one hand cannot start washing");

        Drive(g, .38f, false, 3, 0);
        float hold = g.EntrySeconds;
        Drive(g, .12f, false, 1, 1);
        Check(hold > 0f && hold < .5f && g.EntrySeconds == hold, "brief loss pauses entry");
        Drive(g, .21f, false, 2, 2);
        Check(g.EntrySeconds == 0f, "long exit resets uncommitted entry");

        Drive(g, 6f, false, 3, 0);
        Check(g.Entered && !g.Progressed && g.WashSeconds == 0f, "motionless palms cannot wash");
        for (int n = 0; n < hz * 4; n++)
        {
            var jitter = new Vector3(.0025f * (n % 2 == 0 ? 1f : -1f), 0f, 0f);
            g.Sample(dt, false, true, true, RestL + jitter, RestR - jitter);
        }
        Check(g.WashSeconds == 0f, "small jitter");
        for (int n = 0; n < hz * 4; n++)
            g.Sample(dt, false, true, true, n % 2 == 0 ? RestR : RestL, RestR);
        Check(g.WashSeconds == 0f, "tracker jumps");
        g.Sample(1f, false, true, true, RestL, RestR);
        g.Sample(float.NaN, false, true, true, RestL, RestR);
        g.Sample(dt, false, true, true, new Vector3(float.NaN, 0f, 0f), RestR);
        Check(g.WashSeconds == 0f && !g.Progressed, "invalid samples");

        Drive(g, .75f, false, 3, 1);
        float partial = g.WashSeconds;
        Check(partial > 0f && g.LeftMoving && !g.RightMoving, "left stroke only");
        Drive(g, 2f, false, 2, 2);
        Check(g.WashSeconds == partial && !g.Progressed, "one hand left water");
        g.Sample(dt, false, true, true, RestL, RestR);
        Check(g.WashSeconds == partial, "tracking return cannot produce a stroke");
        Drive(g, 4f, false, 3, 2);
        Check(g.Washed, "alternate lead hand after interruption");
        g.Reset();
        Check(g.EntrySeconds == 0f && g.WashSeconds == 0f && !g.Progressed, "reset");

        for (int hand = 1; hand <= 3; hand++)
        {
            g = Washed(hand);
            Drive(g, 4f, true, 3, 0);
            Check(g.DrySeconds == 0f, "no passive drying");
            Drive(g, 1.8f, true, hand, hand);
            Check(!g.Dried && g.DrySeconds > 1.5f && g.DrySeconds <= 1.81f, "one shared towel clock");
            Drive(g, .65f, true, hand, hand);
            Check(g.Dried && g.DrySeconds == 1.9f, "drying hand mask " + hand);
            Drive(g, .25f, true, hand, hand);
            Check(!g.Progressed && g.DrySeconds == 1.9f, "no retrigger after completion");
        }

        g = Washed(3);
        for (int n = 0; n < hz * 3; n++)
            g.Sample(dt, true, n % 2 == 0, n % 2 != 0, RestL, RestR);
        Check(g.DrySeconds == 0f, "switching hands without rubbing");
        Drive(g, .93f, true, 1, 1);
        float dried = g.DrySeconds;
        Check(dried > .7f && g.LeftMoving && !g.RightMoving, "left hand towel feedback");
        g.Pause();
        g.Sample(dt, true, true, true, RestR, RestL);
        Check(!g.Progressed && g.DrySeconds == dried, "no teleport credit on resume");
        Drive(g, .53f, true, 2, 2);
        Check(g.DrySeconds > dried && g.RightMoving && !g.LeftMoving, "alternating towel feedback");
        Drive(g, 1f, true, 2, 2);
        Check(g.Dried && g.Washed, "successive hand strokes accumulate");
        g.Reset();
        Check(!g.Dried && !g.Washed && !g.Entered, "new invitation");
    }

    public static void Main()
    {
        foreach (int rate in new[] { 30, 72, 90, 120 }) { hz = rate; Run(); }
        Console.WriteLine("PASS " + checks + " wash and towel checks at 30/72/90/120 Hz");
    }
}
