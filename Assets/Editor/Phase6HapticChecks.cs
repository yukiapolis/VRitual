using System;
using UnityEditor;
using UnityEngine;
using Cue = RitualHaptics.Cue;

public static class Phase6HapticChecks
{
    [MenuItem("Tools/VRitual/Phase6/Segments/Haptic contact samples (Edit Mode)")]
    public static void Check() => Debug.Log(Run());

    [MenuItem("Tools/VRitual/Phase6/Segments/Drink - liquid motion and touch")]
    public static void CheckCup() => Phase62Acceptance.Segment(2,5,4,5);

    public static string Run()
    {
        int count=0;
        void Require(bool ok,string name)
        {
            if (!ok) throw new InvalidOperationException("Touch check failed: "+name);
            count++;
        }
        foreach (int hz in new[]{30,72,90,120})
        {
            float t=0,dt=1f/hz;
            var hand=new RitualHaptics.MirrorHand();
            var middle=new Vector2(.5f,.5f);
            Cue Read(float z,bool glass=false,bool activate=false,bool open=false,bool valid=true)
                => hand.Sample(valid,z,middle,glass,activate,!open && !glass,open,t+=dt,out _);
            Read(.14f,true);
            Require(Read(.025f,true)==Cue.Glass,"ordinary glass");
            Require(Read(.023f,true)==Cue.None,"held");
            Read(.23f,true);
            Require(Read(.03f,false)==Cue.None,"demo");
            Read(.21f);
            Require(Read(.05f,false,true)==Cue.Ripple,"ripple start");
            float last=1;
            int pulses=0;
            for (int i=0;i<hz;i++)
            {
                var c=hand.Sample(true,.01f,middle,false,false,true,false,t+=dt,out var amount);
                if (c==Cue.None) continue;
                Require(c==Cue.Ripple && amount<last && amount>0,"decay");
                last=amount;
                pulses++;
            }
            Require(pulses>=5 && pulses<=8,"ripple length");
            Read(.11f,open:true);
            Require(Read(-.03f,open:true)==Cue.Cross,"cross");
            Read(.08f,open:true);
            Require(Read(-.04f,open:true)==Cue.None,"once");
            hand=default;
            Read(.08f,open:true);
            Read(.05f,open:true,valid:false);
            Require(Read(-.04f,open:true)==Cue.None,"tracking loss");
            hand=default;
            hand.Sample(true,.1f,Vector2.zero,false,false,false,true,t+=dt,out _);
            Require(hand.Sample(true,-.1f,Vector2.zero,false,false,false,true,t+=dt,out _)==Cue.None,"frame");
            var wash=new RitualHaptics.WashHand();
            float x=0;
            Cue Sample(bool water=false,bool rim=false,bool dry=false,bool rub=false,float speed=0)
                => wash.Sample(t+=dt,dt,new Vector3(x+=speed*dt,0,0),water,rim,dry,dry,rub,out _);
            Sample();
            Require(Sample(rim:true)==Cue.Rim && Sample(rim:true)==Cue.None,"lip");
            Require(Sample(true)==Cue.WaterIn,"entry");
            bool still=true,stroke=false,exit=false;
            for (int i=0;i<hz;i++) still &= Sample(true)==Cue.None;
            Require(still,"stationary");
            for (int i=0;i<hz;i++) stroke |= Sample(true,speed:.16f)==Cue.WaterMove;
            Require(stroke,"moving");
            for (int i=0;i<hz;i++) exit |= Sample()==Cue.WaterOut;
            Require(exit && Sample()==Cue.None,"leave");
            Require(Sample(dry:true)==Cue.Cloth && Sample(dry:true)==Cue.None,"towel");
            bool friction=false;
            for (int i=0;i<hz;i++) friction |= Sample(dry:true,rub:true,speed:.2f)==Cue.Rub;
            Require(friction && Sample(dry:true)==Cue.None,"friction");
        }
        return "PASS "+count+" haptic contact checks at 30/72/90/120 Hz (no hardware)";
    }
}
