using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

// The approved Blender take is Generic. Sampling it on its own rig preserves
// the authored knee arcs, bent elbows, finger pads and tucked hem.
internal sealed class RitualFootGreeting : IDisposable
{
    const string Path = "RitualBow/FootGreeting";
    readonly GameObject model;
    readonly AnimationClip clip;
    readonly Transform hip;
    readonly Vector3 forward, right;
    readonly Quaternion facing;
    readonly float floor;
    readonly List<(Transform source,Transform target)> joints=new();
    readonly Dictionary<Renderer,bool> hidden=new();
    readonly Arm left, rightArm;

    sealed class Arm
    {
        readonly Transform upper, elbow, hand;
        readonly RitualPoseLimb limb;
        public Arm(Func<string,Transform> bone,string side)
        {
            upper=bone(side+"Arm");
            elbow=bone(side+"ForeArm");
            hand=bone(side+"Hand");
            limb=new RitualPoseLimb(upper,elbow,hand,Vector3.zero);
        }
        public Vector3 Position => hand.position;
        public Vector3 authoredWrist, contactWrist;
        public Quaternion tilt;
        public bool ready;
        public float Adjust(Vector3 target,Quaternion offset,float weight)
        {
            if(weight<=0) return 0;
            limb.Pole=elbow.position-upper.position;
            limb.Capture();
            limb.Reach(target,offset*hand.rotation,weight);
            return Vector3.Distance(target,hand.position);
        }
    }

    public RitualFootGreeting(Animator host, Animator guest, Vector3 forward,float floor)
    {
        this.forward=forward;
        this.floor=floor;
        right=Vector3.Cross(Vector3.up,forward);
        facing=Quaternion.LookRotation(-forward);
        clip=Resources.Load<AnimationClip>(Path);
        var source=Resources.Load<GameObject>(Path);
        if (!source || !clip || Mathf.Abs(clip.length*24-119)>.01f)
            throw new InvalidOperationException("FootGreeting requires the 120-frame take.");
        model=Object.Instantiate(source);
        try
        {
            var bones=new Dictionary<string,Transform>();
            foreach(var t in model.GetComponentsInChildren<Transform>()) bones[t.name]=t;
            Transform Bone(string name)=>bones["mixamorig:"+name];
            hip=Bone("Hips");
            left=new Arm(Bone,"Left");
            rightArm=new Arm(Bone,"Right");
            foreach(var t in host.GetComponentsInChildren<Transform>(true))
                if(t.name.StartsWith("mixamorig:",StringComparison.Ordinal) && bones.TryGetValue(t.name,out var target))
                    joints.Add((t,target));
            guestSkin=Body(guest.gameObject);
            handSkin=Body(model);
            var originals=new Dictionary<string,SkinnedMeshRenderer>();
            foreach(var skin in host.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                originals[skin.name]=skin;
                hidden[skin]=skin.forceRenderingOff;
                skin.forceRenderingOff=true;
            }
            foreach(var part in model.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if(!originals.TryGetValue(part.name,out var skin)){part.enabled=false;continue;}
                part.sharedMaterials=skin.sharedMaterials;
                part.enabled=skin.enabled && skin.gameObject.activeInHierarchy && !hidden[skin];
                part.gameObject.layer=skin.gameObject.layer;
                part.updateWhenOffscreen=true;
                part.quality=SkinQuality.Bone4;
            }
        }
        catch {Dispose();throw;}
    }

    public void Apply(float frame,float weight,float reach,Transform footL,Transform footR,out float errorL,out float errorR)
    {
        var origin=(footL.position+footR.position)*.5f;
        origin.y=floor;
        if(!fitted)
        {
            plantedL=footL.rotation;
            plantedR=footR.rotation;
            Fit(origin,footL,footR);
        }
        // The leg solver restores the original pose next Update. Do not let
        // changes in the idle ankle roll move a planted foot under the palm.
        footL.rotation=plantedL;
        footR.rotation=plantedR;
        clip.SampleAnimation(model,(frame-1)/24f);
        model.transform.SetPositionAndRotation(origin,facing);
        if(weight<1)
        {
            foreach(var j in joints)
            {
                if(j.target==hip)
                {
                    hip.position=Vector3.Lerp(j.source.position,hip.position,weight);
                    hip.rotation=Quaternion.Slerp(j.source.rotation,hip.rotation,weight);
                }
                else j.target.localRotation=Quaternion.Slerp(j.source.localRotation,j.target.localRotation,weight);
            }
        }
        errorL=Place(left,footR,origin,reach);
        errorR=Place(rightArm,footL,origin,reach);
        if (!settled && frame>=62 && frame<=86)
        {
            // Validate the actual skinned contact after both arm solves.
            var pads=new Surface(handSkin,origin,Quaternion.LookRotation(forward),false);
            float Refine(Arm arm,int side)
            {
                float lift=insteps.Lift(pads,side);
                if(!arm.ready || Mathf.Abs(lift)>.02f) {arm.ready=false;return 1f;}
                var correction=Vector3.up*(lift+.00042f);
                arm.contactWrist+=correction;
                return arm.Adjust(arm.Position+correction,Quaternion.identity,1);
            }
            errorL=Refine(left,1);
            errorR=Refine(rightArm,-1);
            insteps=null;
            settled=true;
        }
    }

    readonly SkinnedMeshRenderer guestSkin, handSkin;
    bool fitted, settled;
    Quaternion plantedL, plantedR;
    Surface insteps;
    static SkinnedMeshRenderer Body(GameObject root)
    {
        foreach(var skin in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            if(skin.name=="bod") return skin;
        throw new InvalidOperationException("Foot greeting requires the visible body skin.");
    }

    void Fit(Vector3 origin,Transform footL,Transform footR)
    {
        // Sample on the hidden first frame, before the timed motion starts.
        clip.SampleAnimation(model,61f/24f);
        model.transform.SetPositionAndRotation(origin,facing);
        float scale=RitualBodyCalibration.StandingHeight/1.7f;
        // Match the slope of the new instep. Rotate the finger
        // pads down this slope while preserving the original elbow pole.
        void Align(Arm arm,Transform ankle,int side)
        {
            arm.authoredWrist=arm.Position-origin;
            arm.tilt=Quaternion.AngleAxis(4.7f,right);
            arm.contactWrist=forward*(.08f+.117f*scale)+right*(.011f+side*.003f)+Vector3.up*.03f;
            arm.Adjust(ankle.position+arm.contactWrist,arm.tilt,1);
        }
        Align(left,footR,1);
        Align(rightArm,footL,-1);
        var view=Quaternion.LookRotation(forward);
        insteps=new Surface(guestSkin,origin,view,true);
        var pads=new Surface(handSkin,origin,view,false);
        void SetHeight(Arm arm,int side)
        {
            var lift=insteps.Lift(pads,side);
            if(float.IsInfinity(lift) || Mathf.Abs(lift)>.12f) return;
            arm.contactWrist+=Vector3.up*(lift+.00065f);
            arm.ready=true;
        }
        SetHeight(left,1);
        SetHeight(rightArm,-1);
        fitted=true;
    }

    static float Place(Arm arm,Transform ankle,Vector3 origin,float weight)
    {
        if(!arm.ready) return 1f;
        // Apply only the calibration delta. Keep the take's lift and withdrawal arc.
        var offset=ankle.position+arm.contactWrist-(origin+arm.authoredWrist);
        return arm.Adjust(arm.Position+offset,arm.tilt,weight);
    }

    // Sample the two visible skins in one horizontal grid once per greeting.
    // Calibrate against the tracked guest's scale and planted stance.
    sealed class Surface
    {
        const int W=240,H=175;
        const float Cells=500; // 2 mm
        readonly float[] height = new float[W*H];
        public Surface(SkinnedMeshRenderer skin,Vector3 origin,Quaternion view,bool top)
        {
            Array.Fill(height,float.NegativeInfinity);
            var mesh=new Mesh();
            try
            {
                skin.BakeMesh(mesh,false);
                var tr=skin.transform;
                var m=Matrix4x4.TRS(origin,view,Vector3.one).inverse *
                      Matrix4x4.TRS(tr.position,tr.rotation,Vector3.one);
                var v=mesh.vertices;
                var indices=mesh.triangles;
                for(int i=0;i<v.Length;i++)
                {
                    var p=m.MultiplyPoint3x4(v[i]);
                    v[i]=new Vector3(p.x*Cells+W/2,top?p.y:-p.y,p.z*Cells);
                }
                for(int i=0;i<indices.Length;i+=3)
                {
                    var a=v[indices[i]];
                    if(Mathf.Abs(a.y)>.21f || a.z<0 || a.z>H)continue;
                    var b=v[indices[i+1]];
                    var c=v[indices[i+2]];
                    int l=Mathf.Max(0,Mathf.CeilToInt(Mathf.Min(a.x,Mathf.Min(b.x,c.x))));
                    int r=Mathf.Min(W-1,Mathf.FloorToInt(Mathf.Max(a.x,Mathf.Max(b.x,c.x))));
                    int start=Mathf.Max(0,Mathf.CeilToInt(Mathf.Min(a.z,Mathf.Min(b.z,c.z))));
                    int end=Mathf.Min(H-1,Mathf.FloorToInt(Mathf.Max(a.z,Mathf.Max(b.z,c.z))));
                    b-=a;c-=a;
                    float det=b.x*c.z-b.z*c.x;
                    if(Mathf.Abs(det)<1e-8f)continue;
                    for(int z=start;z<=end;z++)
                    for(int x=l;x<=r;x++)
                    {
                        float u=((x-a.x)*c.z-(z-a.z)*c.x)/det;
                        float t=((z-a.z)*b.x-(x-a.x)*b.z)/det;
                        if(u<0 || t<0 || u+t>1)continue;
                        int index=z*W+x;
                        height[index]=Mathf.Max(height[index],a.y+b.y*u+c.y*t);
                    }
                }
            }
            finally {Object.Destroy(mesh);}
        }

        public float Lift(Surface hands,int side)
        {
            float highest=float.NegativeInfinity;
            for(int z=15;z<H;z++)
            for(int x=side<0?0:W/2;x<(side<0?W/2:W);x++)
            {
                int i=z*W+x;
                highest=Mathf.Max(highest,height[i]+hands.height[i]);
            }
            return highest;
        }
    }

    public void Dispose()
    {
        foreach(var entry in hidden) if(entry.Key) entry.Key.forceRenderingOff=entry.Value;
        if(model){model.SetActive(false);Object.Destroy(model);}
    }
}
