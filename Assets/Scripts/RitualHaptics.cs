using UnityEngine;
using UnityEngine.XR;

// Output only. Neither device support nor feedback state is an interaction gate.
public static class RitualHaptics
{
    public enum Cue
    {
        None, Role, Glass, Ripple, Cross, Shoulder, Forehead, Feet, WaterIn, WaterMove,
        Rim, WaterOut, Cloth, Rub, Walnut, CupGrip, Slosh, CupRelease
    }

    public static bool Pulse(bool left, Cue cue, float strength = 1f)
    {
        if (cue == Cue.None || Time.timeScale <= 0f || !Application.isPlaying) return false;
        var side = left ? XRNode.LeftHand : XRNode.RightHand;
        if (!RitualXRInput.IsTracked(side)) return false;
        (float amplitude,float duration) = Profile(cue,Mathf.Clamp01(strength));
#if UNITY_EDITOR
        if (RitualXRInput.IsSimulated)
        {
            Debug.Log($"[Touch] {side} {cue} {amplitude:F3} {duration:F3}");
            return false;
        }
#endif
        var device = InputDevices.GetDeviceAtXRNode(side);
        return device.isValid && device.TryGetHapticCapabilities(out var caps) &&
            caps.supportsImpulse && caps.numChannels > 0 &&
            device.SendHapticImpulse(0,amplitude,duration);
    }

    public static void Both(Cue cue)
    {
        Pulse(true,cue);
        Pulse(false,cue);
    }

    static (float,float) Profile(Cue cue,float amount) => cue switch
    {
        Cue.Role => (.08f,.025f),
        Cue.Glass => (.15f,.032f),
        Cue.Ripple => (.24f*amount,.085f),
        Cue.Cross => (.12f,.09f),
        Cue.Shoulder => (.14f,.08f),
        Cue.Forehead => (.085f,.10f),
        Cue.Feet => (.075f,.10f),
        Cue.WaterIn => (.08f,.045f),
        Cue.WaterMove => (.04f+.08f*amount,.036f),
        Cue.Rim => (.24f,.035f),
        Cue.WaterOut => (.055f,.032f),
        Cue.Cloth => (.09f,.055f),
        Cue.Rub => (.08f+.08f*amount,.045f),
        Cue.Walnut => (.18f,.035f),
        Cue.CupGrip => (.22f,.065f),
        Cue.Slosh => (.055f+.045f*amount,.06f),
        Cue.CupRelease => (.11f,.045f),
        _ => (0f,0f)
    };

    // Distinguish the gesture's generous reach tolerance from the physical hand surface.
    public static float HandDistance(Vector3 wrist,Vector3 palm,Vector3 point)
    {
        var axis=palm-wrist;
        float t=Mathf.Clamp01(Vector3.Dot(point-wrist,axis)/Mathf.Max(.000001f,axis.sqrMagnitude));
        return Vector3.Distance(wrist+t*axis,point);
    }

    public struct MirrorHand
    {
        bool clear, crossed, playing, previous;
        float lastDepth, start, next;
        Vector2 lastUV;

        static bool Inside(Vector2 p) => p.x>.03f && p.x<.97f && p.y>.03f && p.y<.97f &&
            (p.y<.8f || Mathf.Abs(p.x-.5f)<.29f);

        // Only a continuous front-to-back passage through the aperture counts.
        public Cue Sample(bool valid,float depth,Vector2 uv,bool ordinary,bool activated,
            bool opening,bool open,float now,out float strength)
        {
            strength=1f;
            if (!valid)
            {
                clear=previous=playing=false;
                return Cue.None;
            }
            if (!opening && !open) crossed=playing=false;
            bool through=open && previous && !crossed && lastDepth>0 && depth<=0 &&
                lastDepth-depth<.35f && Inside(Vector2.Lerp(lastUV,uv,lastDepth/(lastDepth-depth)));
            previous=true;
            lastDepth=depth;
            lastUV=uv;
            if (depth>.10f) clear=true;
            if (activated)
            {
                clear=false;
                playing=true;
                start=now;
                next=now+.10f;
                return Cue.Ripple;
            }
            if (through) { crossed=true; return Cue.Cross; }
            if (clear && depth<=.041f)
            {
                clear=false;
                if (ordinary && depth>=-.09f && Inside(uv)) return Cue.Glass;
            }
            if (playing && now-start>=.8f) playing=false;
            if (playing && now>=next)
            {
                strength=Mathf.Lerp(1f,.125f,(now-start)/.72f);
                next=now+.10f;
                return Cue.Ripple;
            }
            return Cue.None;
        }
    }

    public struct WashHand
    {
        bool initialized,wet,rim,cloth;
        Vector3 last;
        float next,speed,leaveAt,nextTap;
        public Cue Sample(float now,float dt,Vector3 palm,bool water,bool edge,bool towel,
            bool towelStage,bool rubbing,out float strength)
        {
            strength=0;
            if (!initialized || dt<=0 || dt>.15f || (palm-last).sqrMagnitude>.09f)
            {
                this=default;
                initialized=true;
                last=palm;
                wet=water; rim=edge; cloth=towel;
                return Cue.None;
            }
            float instant=Vector3.Distance(palm,last)/dt;
            last=palm;
            speed=Mathf.Lerp(speed,instant,1f-Mathf.Exp(-dt/.055f));
            strength=Mathf.InverseLerp(.035f,.46f,speed);
            bool tapped=edge && !rim && now>=nextTap;
            rim=edge;
            if (towelStage)
            {
                wet=false;
                if (!towel) { cloth=false; return Cue.None; }
                if (!cloth) { cloth=true; next=now+.10f; return Cue.Cloth; }
                if (!rubbing || now<next) return Cue.None;
                next=now+.115f;
                return Cue.Rub;
            }
            if (water) leaveAt=now+.045f;
            if (tapped) { nextTap=now+.17f; next=now+.09f; return Cue.Rim; }
            if (water && !wet)
            {
                wet=true;
                next=now+.11f;
                return Cue.WaterIn;
            }
            if (wet && !water && now>=leaveAt)
            {
                wet=false;
                return edge ? Cue.None : Cue.WaterOut;
            }
            if (!water || edge || instant<.025f || speed<.045f || now<next) return Cue.None;
            next=now+Mathf.Lerp(.16f,.095f,strength);
            return Cue.WaterMove;
        }
    }
}
