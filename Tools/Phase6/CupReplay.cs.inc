    static int checks;
    static void Check(bool success,string what)
    {
        if(!success)throw new InvalidOperationException(what);
        checks++;
    }
    static void Main()
    {
        foreach(int hz in new[]{24,30,45,72,80,90,120})
        {
            Time.unscaledDeltaTime=1f/hz;
            foreach(bool male in new[]{true,false})
            {
                Reach r=default;
                Vector3 target=new Vector3(.1f,1f,.32f), lap=target-Vector3.up*.34f, near=target+Vector3.right*.06f;
                bool Act(Vector3 point,bool button=false,bool tracked=true) => r.Sample(tracked,button,male,point,target);
                for(int i=0;i<hz*2;++i)Check(!Act(near),"preposition");
                for(int i=0;i<hz*2;++i)Check(!Act(lap),"static lap");
                for(int i=0;i<hz/5;++i)Check(!Act(near),"fleeting pass");
                Check(!Act(near,false,false),"lost hand");
                for(int i=0;i<hz*2;++i)Check(!Act(near),"stale reacquisition");
                Check(!Act(lap),"reset");
                bool accepted=false;
                for(int i=0;i<hz;++i) accepted |= Act(Vector3.Lerp(lap,near,Math.Min(1f,2f*i/hz)));
                Check(accepted,"settled new reach");
                r=default;
                Check(!Act(near,true),"held on entry");
                Check(!Act(near,true),"held continuously");
                Check(!Act(near,false),"release");
                Check(Act(near,true),"new press");
                r=default;
                Check(!Act(lap,false),"new invitation far");
                Check(Act(lap,true)==male,"distance for press");
                r=default;
                for(int i=0;i<hz;++i)Check(!r.Sample(true,false,male,lap,Vector3.Lerp(target,lap,2f*i/hz)),"cup moved on static hand");
                r=default;
                Check(!Act(near+Vector3.right*.21f),"lateral");
                for(int i=0;i<hz;++i)accepted=Act(near);
                Check(accepted!=male,"male requires raised hand");
            }
            var p=new Probe();
            p.Stage="AwaitCupAtMouth";
            var mouth=Vector3.up*.9f;
            void Pose(float height,bool tracked=true) => p.EvaluateDrinkingPose(1f/hz,tracked,Vector3.up*height,mouth);
            for(int i=0;i<hz;++i) Pose(.6f);
            Check(p.SipHold==0,"low idle");
            for(int i=0;i<hz/2;++i) Pose(.9f);
            Check(p.SipHold<.6f,"sip too early");
            Pose(.9f,false);
            Check(p.SipHold==0,"sip lost");
            for(int i=0;i<hz;++i) Pose(.9f);
            Check(p.SipHold>=.6f,"sip held");
            p.Stage="AwaitCupLowered";
            for(int i=0;i<hz/4;++i) Pose(.6f);
            Check(p.LowerHold<.35f,"lowered too early");
            for(int i=0;i<hz/3;++i) Pose(.6f);
            Check(p.LowerHold>=.35f,"lowered");
        }
        Console.WriteLine("PASS "+checks+" directed samples (24/30/45/72/80/90/120 Hz)");
    }
}
