using System;

static class EncounterReplay
{
    static int checks;
    static void Check(bool good, string description)
    {
        if (!good) throw new Exception(description);
        ++checks;
    }

    static void Main()
    {
        var e = new LobbyEncounter();
        void Frame(bool visible = true, bool facing = true, bool mutual = true, float distance = 2,
                   LobbyResponse gesture = LobbyResponse.None, bool passive = true)
        {
            e.Observe(.1f, visible, facing, mutual, distance, 2.8f, 20, false);
            if (e.Engaged) e.TickOwner(gesture, mutual, distance, passive, 4);
        }
        void Invite()
        {
            e.Reset();
            for (int i = 0; i < 15; i++) Frame();
            Check(e.Ready, "must require sustained mutual attention");
            e.Invite(2);
        }
        for (int i = 0; i < 30; i++) Frame(false);
        Check(e.State == LobbySocialState.Idle, "occluded");
        for (int i = 0; i < 30; i++) Frame(facing:false, mutual:false);
        Check(!e.Ready, "behind actor");
        for (int i = 0; i < 30; i++) Frame(distance:3.5f);
        Check(!e.Ready, "too far");
        for (int i = 0; i < 6; i++) Frame();
        Frame(mutual:false);
        Check(!e.Ready, "glance");
        Invite();
        Frame(gesture:LobbyResponse.Wave);
        for (int i = 0; i < 5; i++) Frame();
        Check(e.Response == LobbyResponse.Wave, "early wave during invitation");
        Frame(gesture:LobbyResponse.Nod);
        Check(e.Response == LobbyResponse.Wave, "one acknowledgement");
        for (int i = 0; i < 30; i++) Frame();
        Check(e.State == LobbySocialState.Resume, "cooldown");
        for (int i = 0; i < 205; i++) Frame();
        Check(e.Ready, "return after cooldown");
        Invite();
        for (int i = 0; i < 25; i++) Frame();
        Check(e.Response == LobbyResponse.Attention, "no controllers");
        Invite();
        for (int i = 0; i < 7; i++) Frame(distance:1.5f);
        Check(e.Response == LobbyResponse.Approach, "approach");
        Invite();
        Frame(gesture:LobbyResponse.Nod);
        Frame(false);
        Check(!e.Engaged && e.Response == LobbyResponse.None, "lost visibility");
        Invite();
        Frame(distance:4.2f);
        Check(!e.Engaged, "walk away");
        Invite();
        for (int i = 0; i < 48; i++) Frame(passive:false);
        Check(e.State == LobbySocialState.Resume && e.Response == LobbyResponse.None, "optional timeout");
        Check(LobbyEncounter.Prefer(2,false,3,true), "nearest");
        Check(LobbyEncounter.Prefer(2,true,2,false), "guide tie");
        Check(!LobbyEncounter.Prefer(2,false,2,true), "stable tie");

        Check(!LobbyEncounter.ShouldSelect(true,true,1,true,2,false), "active invitation cannot be stolen");
        Check(!LobbyEncounter.ShouldSelect(false,false,1,true,2,false), "unready guide cannot preempt");
        Check(LobbyEncounter.ShouldSelect(false,true,1,false,float.PositiveInfinity,false), "free slot");
        var g = new LobbyPlayerGestureDetector();
        LobbyResponse Sample(float pitch = 0, float x = 0, bool left = false, bool raised = true)
            => g.Sample(.1f,pitch,left && raised,x,!left && raised,x);
        foreach (bool left in new[]{true,false})
        {
            Sample(left:left);
            Sample(x:.17f,left:left);
            Check(Sample(x:0,left:left) == LobbyResponse.Wave, "raised hand round trip");
        }
        Sample(); Sample(15);
        Check(Sample() == LobbyResponse.Nod, "nod and return");
        Sample(); Sample(42);
        Check(Sample() == LobbyResponse.None, "looking down");
        g.Reset();
        Sample(); Sample(x:.17f);
        g.Reset();
        Check(Sample() == LobbyResponse.None, "stale wave");
        Sample(x:.6f);
        Check(Sample() == LobbyResponse.None, "pose discontinuity");
        Sample(x:.18f,raised:false);
        Check(Sample(raised:false) == LobbyResponse.None, "arms down");
        Check(!LobbySocialCues.PartnerFirst(true,true,true,2,true,false,false,.9f), "east entry A welcomes");
        Check(LobbySocialCues.PartnerFirst(true,false,false,.9f,true,true,true,2), "west entry B welcomes");
        Check(LobbySocialCues.PartnerFirst(false,false,false,1,true,true,true,2), "only B visible");
        Check(!LobbySocialCues.PartnerFirst(true,true,true,2,false,false,false,.5f), "occluded B");
        Check(LobbySocialCues.PartnerFirst(true,true,true,2,true,true,true,1.8f), "nearer notices first");
        Check(!LobbySocialCues.PartnerFirst(true,true,true,2,true,true,false,1), "look preference");
        Check(!LobbySocialCues.PartnerFirst(false,false,false,2,false,false,false,1), "neither visible");
        Check(LobbySocialCues.Explicit(LobbyResponse.Wave) && LobbySocialCues.Explicit(LobbyResponse.Nod), "wave reply");
        Check(!LobbySocialCues.Explicit(LobbyResponse.Attention), "passive does not wave");
        Check(LobbySocialCues.ElderNod(LobbySocialState.Attend,LobbyResponse.None,.3f)==0, "passerby quiet");
        Check(LobbySocialCues.ElderNod(LobbySocialState.WaitForResponse,LobbyResponse.None,.35f)>4, "gentle invitation");
        Check(LobbySocialCues.ElderNod(LobbySocialState.Acknowledge,LobbyResponse.Nod,.1f)==0, "reply pause");
        Check(LobbySocialCues.ElderNod(LobbySocialState.Acknowledge,LobbyResponse.Nod,.62f)>10, "clear nod");
        Check(LobbySocialCues.ElderNod(LobbySocialState.Acknowledge,LobbyResponse.Wave,.62f)==0, "no wave from elder");
        Check(LobbySocialCues.ElderNod(LobbySocialState.Resume,LobbyResponse.Nod,.62f)==0, "no replay");
        Check(LobbySocialCues.Pulse(-1,1)==0 && LobbySocialCues.Pulse(1,1)==0, "bounded motion");
        var sky = new LobbyStarSequence();
        int pulses = 0;
        void Sky(float seconds, bool aligned = false, bool away = false)
        {
            for (int i=0; i<(int)Math.Round(seconds*100); i++)
                if (sky.Advance(.01f,true,aligned,away)) pulses++;
        }
        sky.Start();
        Sky(.5f);
        Check(sky.LookingBack && sky.Arm == 0, "contact before pointing");
        Sky(.8f);
        Check(sky.Stage == LobbyStarSequence.Step.Raise && sky.Arm > .4f && sky.Arm < .6f, "gradual raise");
        Sky(.9f);
        Check(sky.LookingBack && sky.Arm == 1, "keeps arm up during check");
        Sky(.9f,true);
        Sky(.1f);
        Check(sky.Held == 0 && pulses == 0, "glance reset");
        Sky(1.25f,true);
        Check(pulses == 1 && sky.Stage == LobbyStarSequence.Step.Share, "continuous alignment");
        Sky(2.6f,true);
        Check(pulses == 1 && sky.Stage == LobbyStarSequence.Step.Thank, "thank after shared time");
        Sky(1.1f,true);
        Check(!sky.Active && pulses == 1, "single feedback");
        sky.Start();
        Sky(12,true);
        Check(!sky.Active && sky.Retries == 1 && pulses == 1, "already looking up cannot auto-complete");
        sky.Start();
        Sky(6.4f);
        Check(sky.Retries == 1 && sky.LookingBack, "retry once");
        Sky(1.3f,true);
        Check(pulses == 2, "follow on retry");
        sky.Start();
        Sky(3);
        sky.Advance(.01f,false,false,false);
        Check(!sky.Active && sky.Arm == 0, "occluded sky releases");
        sky.Start();
        Sky(3);
        Sky(.8f,false,true);
        Check(!sky.Active && pulses == 2, "walk away");
        sky.Start();
        Sky(3);
        Sky(.9f,true);
        sky.Cancel();
        Check(sky.Held == 0 && !sky.Active, "tracking reset");
        Invite();
        for (int i=0;i<10;i++) { e.Observe(.1f,true,true,false,2,2.8f,25,false); e.TickOwner(LobbyResponse.None,false,2,false,20,4); }
        e.Respond(LobbyResponse.SharedStar);
        for (int i=0;i<36;i++) { e.Observe(.1f,true,true,false,2,2.8f,25,false); e.TickOwner(LobbyResponse.None,false,2,false,20,4); }
        Check(e.Engaged && e.Response == LobbyResponse.SharedStar, "keep slot through thanks");
        e.Finish();
        Check(e.State == LobbySocialState.Resume,"release star slot");
        Check(LobbyGuideFlow.LeftTarget(-.79f) && !LobbyGuideFlow.LeftTarget(.8f), "star side");
        Check(!LobbyGuideFlow.LeftTarget(-.04f), "arm center dead band");
        Check(LobbyGuideFlow.UseLeftArm(true,true,true), "left arm");
        Check(!LobbyGuideFlow.UseLeftArm(true,false,true), "missing left arm");
        Check(LobbyGuideFlow.UseLeftArm(false,true,false), "missing right arm");
        Check(!LobbyGuideFlow.CanStart(true,false,true,true,2), "no popup before response");
        Check(!LobbyGuideFlow.CanStart(true,true,false,true,2), "occluded guide");
        Check(!LobbyGuideFlow.CanStart(true,true,true,false,2), "lost headset");
        Check(!LobbyGuideFlow.CanStart(true,true,true,true,5), "walk away");
        Check(LobbyGuideFlow.CanStart(true,true,true,true,2), "confirmed greeting");
        Check(!LobbyGuideFlow.CanAdvance(false,true,false,10), "no spawn advance");
        Check(!LobbyGuideFlow.CanAdvance(true,false,false,5), "paused UI");
        Check(!LobbyGuideFlow.CanAdvance(true,true,false,.1f), "held button");
        Check(!LobbyGuideFlow.CanAdvance(true,true,true,3), "role selection terminal");
        Check(LobbyGuideFlow.Imitated(true,false,true,true,2), "mirror without looking down");
        Check(LobbyGuideFlow.Imitated(false,true,true,true,2), "look down alternative");
        Check(!LobbyGuideFlow.Imitated(true,false,true,false,2), "no false untracked hand");
        Check(LobbyGuideFlow.Assistance(4)==0 && LobbyGuideFlow.Assistance(5)==1 &&
              LobbyGuideFlow.Assistance(10)==2 && LobbyGuideFlow.Assistance(15)==3,"help timing");
        Invite();
        for (int i=0;i<38;i++)
        {
            e.Observe(.1f,true,true,true,2,2.8f,1.5f,true);
            e.TickOwner(LobbyResponse.None,true,2,true,4,passiveDelay:3);
            if(i==26) Check(e.State == LobbySocialState.WaitForResponse,"guide waits for participant");
        }
        Check(e.Response == LobbyResponse.Attention,"guide fallback without hands");
        Console.WriteLine("PASS: " + checks + " encounter and gesture checks");
    }
}
