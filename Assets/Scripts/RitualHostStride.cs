using System.Collections.Generic;
using UnityEngine;

// World-space rotation deltas from the Blender rest pose, applied to each
// imported bind frame before prop solvers run. Navigation owns the root.
internal sealed class RitualHostStride
{
    [System.Serializable] sealed class Take
    {
        public string[] names;
        public float[] walk, turn;
    }

    readonly Take take;
    readonly Transform[] bones;
    readonly Quaternion[] bind;
    readonly UniversalIKController ik;
    readonly int stride;
    readonly bool male;
    readonly Transform actor;
    readonly Quaternion[] lastPose, blendPose, targetPose;
    readonly int[] parents;
    Vector3 lastHip, blendHip;
    bool previousTurn, sampled;
    float blendTime;
    const float BlendDuration = .22f;

    // Mirroring swaps the planted foot by half a cycle.
    public float ExitPhase(float angle) =>
        (male ? .65f : .14f) + (((angle > 0) != male) ? .5f : 0f);

    public void ResetBlend() { sampled=false; blendTime=BlendDuration; }
    public float Cycle => male ? 1.21f : 1.124f;
    public float TurnStart => male ? 27f : 0f;
    public float TurnEnd => male ? 126f : 85f;

    public static RitualHostStride Load(Transform actor, Animator host, bool male)
    {
        var asset = Resources.Load<TextAsset>("HostWalk/Host" + (male ? "M" : "F"));
        if (!asset) return null;
        var data = JsonUtility.FromJson<Take>(asset.text);
        var map = new Dictionary<string,Transform>();
        var basis = new Dictionary<string,Quaternion>();
        foreach (var skin in host.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            // Some spine joints have weights only on clothing.
            if (!skin.sharedMesh || skin.rootBone == null || !skin.rootBone.IsChildOf(host.transform)) continue;
            bool body = skin.name == (male ? "Body" : "bod");
            var joints = skin.bones;
            var rest = skin.sharedMesh.bindposes;
            var mesh = actor.worldToLocalMatrix * skin.transform.localToWorldMatrix;
            for (int i=0; i<joints.Length; ++i)
            {
                if (!joints[i]) continue;
                string key = joints[i].name.Replace("mixamorig:", "");
                if (!body && map.ContainsKey(key)) continue;
                map[key] = joints[i];
                basis[key] = (mesh * rest[i].inverse).rotation;
            }
        }
        foreach (string key in data.names)
            if (!map.ContainsKey(key))
            {
                Debug.LogWarning("Host walk missing bind joint " + key, host);
                return null;
            }
        return new RitualHostStride(actor, host, male, data, map, basis);
    }

    RitualHostStride(Transform root, Animator host, bool isMale, Take data,
        Dictionary<string,Transform> map, Dictionary<string,Quaternion> basis)
    {
        actor=root;
        male=isMale;
        ik=host.GetComponent<UniversalIKController>();
        take=data;
        stride=3+4*data.names.Length;
        bones=System.Array.ConvertAll(data.names,n=>map[n]);
        lastPose=new Quaternion[bones.Length];
        blendPose=new Quaternion[bones.Length];
        targetPose=new Quaternion[bones.Length];
        parents=System.Array.ConvertAll(bones,b=>System.Array.IndexOf(bones,b.parent));
        ResetBlend();
        bind=System.Array.ConvertAll(data.names,n=>basis[n]);
    }

    static Quaternion Read(float[] buffer,int offset) =>
        new Quaternion(buffer[offset],buffer[offset+1],buffer[offset+2],buffer[offset+3]);

    static Vector3 Hip(float[] buffer,int offset) =>
        new Vector3(buffer[offset],buffer[offset+1],buffer[offset+2]);

    public float Yaw(float frame)
    {
        int i=Mathf.FloorToInt(frame);
        var q=Quaternion.Slerp(Read(take.turn,i*stride+3),Read(take.turn,(i+1)*stride+3),frame-i);
        return Mathf.Abs(Mathf.DeltaAngle(0,q.eulerAngles.y));
    }

    public void Pose(float phase,float weight,bool turn,float frame,float angle)
    {
        // Interpolate in joint space so a turn never pulls the root
        // back towards a stale world-space position.
        if (sampled && previousTurn!=turn)
        {
            System.Array.Copy(lastPose,blendPose,bones.Length);
            blendHip=lastHip;
            blendTime=0;
        }
        sampled=true;
        previousTurn=turn;
        blendTime=Mathf.Min(BlendDuration,blendTime+Time.deltaTime);
        float blend=Mathf.SmoothStep(0,1,blendTime/BlendDuration);
        bool mirror=turn && (angle>0)!=male;
        var buffer=turn ? take.turn : take.walk;
        float sample=turn ? frame : Mathf.Repeat(phase,1f)*56f;
        int i=Mathf.FloorToInt(sample);
        float t=sample-i;
        int a=i*stride, b=(i+1)*stride%buffer.Length;
        var heading=actor.rotation;
        var origin=actor.position;
        var p=Vector3.Lerp(Hip(buffer,a),Hip(buffer,b),t);
        if (turn)
        {
            // Remove the authored heading once. Apply only weight transfer
            // inside the navigation radius, leaving route clearance intact.
            float yaw=Yaw(frame);
            heading*=Quaternion.Euler(0,-Mathf.Sign(angle)*yaw,0);
            float side=male ? 1f : -1f;
            p.x-=buffer[0]+side*.335f*Mathf.SmoothStep(0,1,yaw/145f);
            p.z=Mathf.Clamp(p.z-buffer[2],-.065f,.065f);
            if(mirror) p.x=-p.x;
        }
        else p.z=0;
        var offset=Quaternion.Inverse(actor.rotation)*heading*p;
        lastHip=blendTime<BlendDuration ? Vector3.Lerp(blendHip,offset,blend) : offset;
        bones[0].position=Vector3.Lerp(bones[0].position,origin+actor.rotation*lastHip,weight);
        for(int j=0;j<bones.Length;j++)
        {
            targetPose[j]=bones[j].rotation;
            lastPose[j]=bones[j].localRotation;
            if(ik && ik.enableIK)
            {
                if(j>=4 && j<=5 && ik.enableHeadIK && ik.headTarget) continue;
                if(j>=10 && j<=13 && ik.enableLeftHandIK && ik.leftHandTarget) continue;
                if(j>=18 && ik.enableRightHandIK && ik.rightHandTarget) continue;
            }
            int source=mirror && j>=6 ? (j<14 ? j+8 : j-8) : j;
            int k=3+4*source;
            Quaternion q=Quaternion.Slerp(Read(buffer,a+k),Read(buffer,b+k),t);
            if(mirror){q.y=-q.y;q.z=-q.z;}
            var bone=bones[j];
            targetPose[j]=heading*q*bind[j];
            var parent=parents[j]>=0 ? targetPose[parents[j]] : bone.parent.rotation;
            var local=Quaternion.Inverse(parent)*targetPose[j];
            if (blendTime<BlendDuration) local=Quaternion.Slerp(blendPose[j],local,blend);
            bone.localRotation=Quaternion.Slerp(bone.localRotation,local,weight);
            lastPose[j]=bone.localRotation;
        }
    }
}
