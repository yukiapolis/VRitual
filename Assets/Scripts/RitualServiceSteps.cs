using UnityEngine;
using UnityEngine.AI;
using System.Collections;

// Short, clear transfers with a prop. The stance ankle stays in world space
// through the pivot, the crossing and the final turn towards the guest.
internal sealed class RitualServiceSteps
{
    readonly Transform root, hips;
    readonly NavMeshAgent agent;
    readonly System.Action<bool> step;
    readonly Foot[] feet;
    int swing;
    float sway, phase, strideWeight;
    public int Support => 1-swing;

    sealed class Foot
    {
        readonly Transform thigh,ankle;
        readonly RitualPoseLimb leg;
        readonly Vector3 heel, toe;
        Vector3 offset;
        Quaternion rest;
        readonly float length;
        public Pose target;

        public Foot(Animator body, Transform root, bool left)
        {
            thigh=body.GetBoneTransform(left?HumanBodyBones.LeftUpperLeg:HumanBodyBones.RightUpperLeg);
            var knee=body.GetBoneTransform(left?HumanBodyBones.LeftLowerLeg:HumanBodyBones.RightLowerLeg);
            ankle=body.GetBoneTransform(left?HumanBodyBones.LeftFoot:HumanBodyBones.RightFoot);
            var toes=body.GetBoneTransform(left?HumanBodyBones.LeftToes:HumanBodyBones.RightToes);
            leg=new RitualPoseLimb(thigh,knee,ankle,root.forward);
            length=Vector3.Distance(thigh.position,knee.position)+Vector3.Distance(knee.position,ankle.position)-.002f;
            target=new Pose(ankle.position,ankle.rotation);
            offset=Quaternion.Inverse(root.rotation)*(ankle.position-root.position);
            rest=Quaternion.Inverse(root.rotation)*ankle.rotation;
            float sign=left?1:-1;
            heel=new Vector3(.024f*sign,.036f,-.076f);
            toe=toes ? Quaternion.Inverse(ankle.rotation)*(toes.position-ankle.position+
                toes.rotation*new Vector3(.040f*sign,-.009f,-.004f)) : heel;
        }

        // Read the animator before IK. The previous demonstration can leave
        // a lean and a displaced pelvis in the last rendered frame.
        public void SampleRest(Transform root)
        {
            offset=Quaternion.Inverse(root.rotation)*(ankle.position-root.position);
            rest=Quaternion.Inverse(root.rotation)*ankle.rotation;
        }

        public Pose Land(Vector3 center,Quaternion facing,float floor,bool closing)
        {
            var footOffset=offset;
            if(!closing) footOffset.x=Mathf.Sign(offset.x)*.094f;
            var p=center+facing*footOffset;
            var q=facing*rest;
            if(!closing)
            {
                var line=Vector3.ProjectOnPlane(q*(toe-heel),Vector3.up);
                float turn=Vector3.SignedAngle(line,facing*Vector3.forward,Vector3.up);
                q=Quaternion.AngleAxis(turn*.80f,Vector3.up)*q;
            }
            float Height(Vector3 pad) => floor+Mathf.SmoothStep(RitualSpaceBindings.RearTile,
                RitualSpaceBindings.FrontTile,Mathf.InverseLerp(11.329f,11.2655f,p.x+pad.x))+.006f-pad.y;
            p.y=Mathf.Max(Height(q*heel),Height(q*toe));
            return new Pose(p,q);
        }

        public float Lowering()
        {
            var d=thigh.position-target.position;
            return d.y-Mathf.Sqrt(Mathf.Max(0,length*length-d.x*d.x-d.z*d.z));
        }

        public void Solve(Vector3 forward)
        {
            leg.Capture();
            leg.Pole=forward;
            leg.Reach(target.position,target.rotation,1);
        }
    }

    public RitualServiceSteps(Animator body,NavMeshAgent nav,System.Action<bool> sound)
    {
        root=nav.transform;
        agent=nav;
        step=sound;
        hips=body.GetBoneTransform(HumanBodyBones.Hips);
        feet=new[]{new Foot(body,root,true),new Foot(body,root,false)};
    }

    public void Apply(RitualHostStride stride)
    {
        foreach(var foot in feet) foot.SampleRest(root);
        if(strideWeight>0) stride.Pose(phase,strideWeight,false,0,0);
        hips.position+=root.right*(sway*(1-strideWeight));
        float drop=Mathf.Max(feet[0].Lowering(),feet[1].Lowering());
        hips.position-=Vector3.up*Mathf.Clamp(drop,0,.115f);
        foreach(var foot in feet) foot.Solve(root.forward);
    }

    public IEnumerator Walk(Vector3 destination,Vector3 focus,float floor,System.Func<bool> abort)
    {
        var start=root.position;
        var travel=Vector3.ProjectOnPlane(destination-start,Vector3.up);
        var heading=Quaternion.LookRotation(travel);
        var finish=Quaternion.LookRotation(Vector3.ProjectOnPlane(focus-destination,Vector3.up));
        var initial=root.rotation;
        float angle=Vector3.SignedAngle(root.forward,travel,Vector3.up);
        swing=angle<0?0:1;
        int depart=TurnSteps(angle);
        int strides=Mathf.CeilToInt(travel.magnitude/.39f);
        int arrive=TurnSteps(Quaternion.Angle(heading,finish));
        int count=depart+strides+1+arrive;
        for(int i=0;i<count;i++,swing=1-swing)
        {
            int j=i-depart;
            bool walking=j>=0 && j<=strides;
            int k=j<0?i:j-strides-1;
            int turns=j<0?depart:arrive;
            var a=j<0?initial:heading;
            var b=j<0?heading:finish;
            var pivot=j<0?start:destination;
            var landing=walking ? start+travel*Mathf.Min(1,(j+1f)/strides) : pivot;
            var yaw=walking ? heading : Quaternion.Slerp(a,b,(k+1f)/(turns-1));
            var foot=feet[swing];
            var from=foot.target;
            var to=foot.Land(landing,yaw,floor,i>=count-2);
            float duration=walking ? .365f : .31f;
            for(float t=0;;t+=Time.deltaTime)
            {
                if(!agent || !agent.isOnNavMesh || (abort?.Invoke()??false)) yield break;
                float u=Mathf.Clamp01(t/duration);
                float blend=Mathf.SmoothStep(0,1,u);
                float lift=Mathf.Sin(Mathf.PI*u);
                if(walking)
                {
                    // Accelerate for half a stride and brake on the closing step.
                    float distance=j==0?.5f*u*u:j==strides?strides-.5f*(1-u)*(1-u):j-.5f+u;
                    // Blender take: left mid-stance at 0, right at half a cycle.
                    phase=(swing==0 ? .25f : .75f)+u*.5f;
                    strideWeight=Mathf.SmoothStep(0,.92f,Mathf.Min(j+u,strides-j+1-u));
                    agent.Move(Vector3.ProjectOnPlane(start+travel*(distance/strides)-agent.nextPosition,Vector3.up));
                    root.rotation=heading;
                }
                else root.rotation=Quaternion.Slerp(a,b,Mathf.SmoothStep(0,1,(k+u)/turns));
                sway=(swing==0?1:-1)*.025f*lift;
                var arc=Vector3.up*(walking?.065f:.049f)-root.right*(swing==0?.026f:-.026f);
                foot.target=new Pose(Vector3.Lerp(from.position,to.position,blend)+arc*(lift*lift),
                    Quaternion.AngleAxis(walking ? 10f*lift*(1-2*u) : 0f,root.right) *
                    Quaternion.Slerp(from.rotation,to.rotation,blend));
                if(u>=1) break;
                yield return null;
            }
            step(swing==0);
        }
        yield return null;
    }

    static int TurnSteps(float degrees) => Mathf.Abs(degrees)<1 ? 0 : 1+Mathf.CeilToInt(Mathf.Abs(degrees)/70f);
}
