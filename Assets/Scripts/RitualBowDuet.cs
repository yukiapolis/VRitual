using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

// The paired FBX is sampled in one coordinate system. Never retarget either
// half to a Humanoid avatar: it would also lose the animated hair shapes.
internal sealed class RitualBowDuet : IDisposable
{
    readonly GameObject pair;
    readonly AnimationClip clip;
    readonly Dictionary<Renderer,bool> hidden = new();
    readonly List<(Transform source,Transform target)> joints = new();
    readonly Transform man, woman, arm, elbow, wrist, head, left, right;
    readonly Transform manHip, womanHip, leftKnee, rightKnee;
    readonly Vector3 manScale, womanScale;
    readonly List<(Transform source,Transform target)> seatedLegs = new();
    readonly Transform otherHand;
    readonly Vector3 wristScale, otherScale, wristRest;
    readonly Animator male, female;
    readonly B37SeatedWardrobe wardrobe;
    readonly RitualPoseLimb leftLeg, rightLeg;
    readonly Transform leftBoot, rightBoot;
    readonly Vector3 palmLocal, hairLocal, leftPad, rightPad, sleeveLocal, sideLocal;
    readonly Quaternion rotation;
    readonly Vector3 origin;
    readonly float floor;
    public const float MaxReach = .95f; // 0.9452 measured in the approved clip
    public Vector3 Target => head.TransformPoint(hairLocal);
    public float Gap => Vector3.Distance(wrist.TransformPoint(palmLocal), Target);
    public float HeadHeight => head.position.y - floor;
    public float KneeHeight => Mathf.Min(leftKnee.position.y,rightKnee.position.y)-floor;
    public float Reach => Vector3.Distance(arm.position,wrist.position) /
        (Vector3.Distance(arm.position,elbow.position)+Vector3.Distance(elbow.position,wrist.position));
    public bool Grounded => Mathf.Abs(left.TransformPoint(leftPad).y-floor)<.02f &&
                            Mathf.Abs(right.TransformPoint(rightPad).y-floor)<.02f;
    public float ForearmGap => Vector3.Distance(elbow.TransformPoint(sleeveLocal),head.TransformPoint(sideLocal));

    static Transform Bone(Transform root,string name)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>())
            if (t.name=="mixamorig:"+name) return t;
        throw new InvalidOperationException("Missing paired bow bone "+name);
    }

    public RitualBowDuet(RitualOpeningPreview opening, float ground)
    {
        const string path="RitualBow/TripleBow";
        var prefab=Resources.Load<GameObject>(path);
        clip=Resources.Load<AnimationClip>(path);
        if (!prefab || !clip || Mathf.Abs(clip.length*24-395)>.01f)
            throw new InvalidOperationException("Missing or incompatible TripleBow FBX");
        male=opening.maleVisible;
        wardrobe=male.GetComponent<B37SeatedWardrobe>();
        female=opening.femaleVisible;
        floor=ground;
        var seat=opening.maleSeat;
        rotation=Quaternion.LookRotation(Vector3.ProjectOnPlane(seat.forward,Vector3.up));
        origin=new Vector3(seat.position.x,ground,seat.position.z)-rotation*Vector3.forward*.152f;
        pair=Object.Instantiate(prefab,origin,rotation);
        try
        {
            man=pair.transform.Find("Man");
            woman=pair.transform.Find("Woman");
            manScale=man.localScale; womanScale=woman.localScale;
            arm=Bone(man,"LeftArm"); elbow=Bone(man,"LeftForeArm"); wrist=Bone(man,"LeftHand");
            otherHand=Bone(man,"RightHand");
            wristScale=wrist.localScale;
            wristRest=wrist.localPosition;
            otherScale=otherHand.localScale;
            head=Bone(woman,"Head"); left=Bone(woman,"LeftHand"); right=Bone(woman,"RightHand");
            leftKnee=Bone(woman,"LeftLeg"); rightKnee=Bone(woman,"RightLeg");
            manHip=Bone(man,"Hips"); womanHip=Bone(woman,"Hips");
            leftBoot = Bone(man, "LeftFoot");
            rightBoot = Bone(man, "RightFoot");
            leftLeg = new RitualPoseLimb(Bone(man,"LeftUpLeg"), Bone(man,"LeftLeg"), leftBoot, seat.forward);
            rightLeg = new RitualPoseLimb(Bone(man,"RightUpLeg"), Bone(man,"RightLeg"), rightBoot, seat.forward);
            Bind(male,man);
            Bind(female,woman);
            // Contact witnesses on the imported skins at the three identical holds.
            // Compare each pair in world space at runtime, independent of stool yaw.
            Sample(80);
            var point=pair.transform.TransformPoint(new Vector3(-.553508f,.651318f,.516892f));
            sleeveLocal=elbow.InverseTransformPoint(pair.transform.TransformPoint(new Vector3(-.49099f,.66037f,.38568f)));
            sideLocal=head.InverseTransformPoint(pair.transform.TransformPoint(new Vector3(-.52958f,.61795f,.40628f)));
            palmLocal=wrist.InverseTransformPoint(point+Vector3.up*.00004f);
            hairLocal=head.InverseTransformPoint(point);
            leftPad=left.InverseTransformPoint(pair.transform.TransformPoint(new Vector3(-.72789f,.00148f,.51915f)));
            rightPad=right.InverseTransformPoint(pair.transform.TransformPoint(new Vector3(-.44228f,.00113f,.52021f)));
            Sample(1);
        }
        catch { Dispose(); throw; }
    }

    void Bind(Animator actor,Transform rig)
    {
        var originals=new Dictionary<string,Transform>();
        foreach(var t in actor.GetComponentsInChildren<Transform>(true)) originals[t.name]=t;
        foreach(var t in rig.GetComponentsInChildren<Transform>())
            if(t.name.StartsWith("mixamorig:",StringComparison.Ordinal) && originals.TryGetValue(t.name,out var src))
                joints.Add((src,t));
        var skins=new Dictionary<string,SkinnedMeshRenderer>();
        foreach(var skin in actor.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            skins[skin.name]=skin;
            hidden[skin]=skin.forceRenderingOff;
            skin.forceRenderingOff=true;
        }
        foreach(var part in pair.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            if(!part.name.StartsWith(rig.name+"_",StringComparison.Ordinal)) continue;
            var key=part.name.Substring(rig.name.Length+1);
            if(!skins.TryGetValue(key,out var source) && key.EndsWith(".001"))
                skins.TryGetValue(key.Substring(0,key.Length-4),out source);
            if(!source) { part.enabled=false; continue; }
            part.sharedMaterials=source.sharedMaterials;
            part.enabled=source.enabled && source.gameObject.activeInHierarchy && !hidden[source];
            part.gameObject.layer=source.gameObject.layer;
            part.updateWhenOffscreen=true;
            part.quality=SkinQuality.Bone4;
        }
        if (actor==male) DressPair(skins);
    }

    // The pair is authored in metres, the seated wardrobe in centimetres.
    // Reuse the fitted clothing on the moving skeleton without scaling the rig.
    void DressPair(Dictionary<string,SkinnedMeshRenderer> skins)
    {
        if (!skins.TryGetValue("Seated Lap",out var lap) || !lap.enabled) return;
        if (wardrobe) wardrobe.PairedBow=true;
        // The animated body also contains skin under the trousers. Keep
        // those joints on the same seat as the visible pants and boots.
        foreach (var j in joints)
            if (j.target.name.Contains("Leg") || j.target.name.Contains("Foot") || j.target.name.Contains("Toe"))
                seatedLegs.Add(j);
        // Unity imports a complete bind table, including non-Mixamo eye bones.
        var mapped = new Dictionary<string,Transform>();
        foreach (var t in man.GetComponentsInChildren<Transform>()) mapped[t.name] = t;
        // The leg IK in the pair can lift the knees above the seated hem.
        // Leave the fixed lap, trousers and boots on their actual seat rig.
        foreach (var key in new[] {"Seated Lap", "pants.001", "Object_11.124", "Object_11.126"})
        {
            if (!skins.TryGetValue(key,out var source)) continue;
            source.forceRenderingOff = hidden[source];
            foreach (var part in pair.GetComponentsInChildren<SkinnedMeshRenderer>())
                if (part.name=="Man_"+key) part.enabled=false;
        }
        var sockets = new Dictionary<Transform,Transform>();
        foreach (var key in new[] {"clothePadme", "Drape Man"})
        {
            if (!skins.TryGetValue(key,out var source)) continue;
            var bindings = source.bones;
            if (Array.Exists(bindings,b => !b || !mapped.ContainsKey(b.name)))
            {
                Debug.LogWarning("Paired wardrobe binding missing for " + key);
                continue;
            }
            for (int i=0; i<bindings.Length; ++i)
            {
                var original = bindings[i];
                if (!sockets.TryGetValue(original,out var socket))
                {
                    var joint = mapped[original.name];
                    socket = new GameObject("Garment binding").transform;
                    socket.SetParent(joint,false);
                    socket.localScale = Vector3.one * (original.lossyScale.x / joint.lossyScale.x);
                    sockets.Add(original,socket);
                }
                bindings[i]=socket;
            }
            foreach (var skin in pair.GetComponentsInChildren<SkinnedMeshRenderer>())
                if (skin.name=="Man_"+key) skin.enabled=false;
            var go = new GameObject("Fitted "+key) {layer=source.gameObject.layer};
            go.transform.SetParent(man,false);
            var fitted = go.AddComponent<SkinnedMeshRenderer>();
            fitted.sharedMesh=source.sharedMesh;
            fitted.bones=bindings;
            fitted.rootBone=manHip;
            fitted.sharedMaterials=source.sharedMaterials;
            fitted.updateWhenOffscreen=true;
            fitted.quality=SkinQuality.Bone4;
        }
    }

    void Sample(int frame)
    {
        man.localScale=manScale; woman.localScale=womanScale;
        wrist.localScale=wristScale;
        wrist.localPosition=wristRest;
        otherHand.localScale=otherScale;
        clip.SampleAnimation(pair,(frame-1)/24f);
        pair.transform.SetPositionAndRotation(origin,rotation);
    }

    // The pair is grounded at the woman's palms. Keep the boots at the
    // seated rig's level without displacing either partner's upper body.
    void MatchBoot(RitualPoseLimb leg, Transform boot, HumanBodyBones foot)
    {
        var seated = male.GetBoneTransform(foot);
        var target = boot.position;
        target.y = seated.position.y;
        leg.Capture();
        leg.Reach(target, seated.rotation, 1f);
    }

    public void Apply(int frame,float weight,float release)
    {
        Sample(frame);
        // This FBX replaces the visible hosts during the three bows. Resize
        // around the original palm contact without moving the scalp target.
        if (wardrobe)
        {
            var pad = wrist.TransformPoint(palmLocal);
            wrist.localScale *= B37SeatedWardrobe.HandRatio;
            otherHand.localScale *= B37SeatedWardrobe.HandRatio;
            wrist.position += pad - wrist.TransformPoint(palmLocal);
        }
        if (seatedLegs.Count == 0)
        {
            MatchBoot(leftLeg, leftBoot, HumanBodyBones.LeftFoot);
            MatchBoot(rightLeg, rightBoot, HumanBodyBones.RightFoot);
        }
        // Only after the last hold: lift away first, then clear her path to stand.
        if(release>0)
        {
            var lift=Quaternion.AngleAxis(-18f*Mathf.SmoothStep(0,1,release*2),pair.transform.forward);
            var away=Quaternion.AngleAxis(60f*Mathf.SmoothStep(0,1,(release-.22f)/.78f),Vector3.up);
            arm.rotation=away*lift*arm.rotation;
        }
        if (weight < 1f) BlendSource(weight);
        foreach (var j in seatedLegs)
            j.target.SetPositionAndRotation(j.source.position,j.source.rotation);
    }

    void BlendSource(float weight)
    {
        man.localScale*=Mathf.Lerp(male.transform.lossyScale.x,1,weight);
        woman.localScale*=Mathf.Lerp(female.transform.lossyScale.x,1,weight);
        foreach(var j in joints)
        {
            if(j.target==manHip || j.target==womanHip)
            {
                j.target.position=Vector3.Lerp(j.source.position,j.target.position,weight);
                j.target.rotation=Quaternion.Slerp(j.source.rotation,j.target.rotation,weight);
            }
            else j.target.localRotation=Quaternion.Slerp(j.source.localRotation,j.target.localRotation,weight);
        }
    }

    public void Dispose()
    {
        if (wardrobe) wardrobe.PairedBow=false;
        foreach(var entry in hidden) if(entry.Key) entry.Key.forceRenderingOff=entry.Value;
        if(pair) { pair.SetActive(false); Object.Destroy(pair); }
    }
}
