using UnityEngine;

// Low-priority resting pose for seated hosts (chair Sit for male, floor SitDown for female).
// Existing interaction targets always win.
[DefaultExecutionOrder(235)]
public sealed class RitualSeatedHostHands : MonoBehaviour
{
    Animator animator;UniversalIKController ik;
    readonly Transform[] targets=new Transform[2];
    readonly Transform[] elbowHints=new Transform[2];
    readonly Vector3[] palmLocal=new Vector3[2];
    readonly Quaternion[] anatomy=new Quaternion[2];
    readonly float[] oldRotationWeight=new float[2];
    readonly bool[] owned=new bool[2];readonly Quaternion[] restingRotation=new Quaternion[2];
    float stable;
    bool assisting;
    bool floorSeated;
    RitualChairHandRest chairRest;
    public void SetAssisting(bool value)
    {
        assisting = value;
        if (value) Release(0);
    }
    public bool LeftResting=>owned[0];public bool RightResting=>owned[1];
    B37SeatedWardrobe wardrobe;
    public bool Resting(bool left) => isActiveAndEnabled && ik && ik.enabled && ik.enableIK &&
        owned[left ? 0 : 1] && (left ? ik.leftHandTarget : ik.rightHandTarget) == targets[left ? 0 : 1];

    // During the final descent the rest targets are intentionally paused.
    // The fitted pose can lower idle hands without taking ownership of IK.
    internal bool FreeForLanding(bool left)
    {
        if (!floorSeated || !ik || !ik.enabled || !ik.enableIK || stable >= .3f) return false;
        if (left && assisting) return false;
        return left ? !ik.enableLeftHandIK : !ik.enableRightHandIK;
    }

    public void Configure(Animator visible, bool isFloorSeated = false)
    {
        if(animator)return;animator=visible;ik=visible.GetComponent<UniversalIKController>();
        wardrobe = visible.GetComponent<B37SeatedWardrobe>();
        floorSeated = isFloorSeated;
        for(int i=0;i<2;i++)
        {
            bool left=i==0;var hand=visible.GetBoneTransform(left?HumanBodyBones.LeftHand:HumanBodyBones.RightHand);
            var index=visible.GetBoneTransform(left?HumanBodyBones.LeftIndexProximal:HumanBodyBones.RightIndexProximal);
            var little=visible.GetBoneTransform(left?HumanBodyBones.LeftLittleProximal:HumanBodyBones.RightLittleProximal);
            if(!hand||!index||!little){enabled=false;return;}
            palmLocal[i]=Quaternion.Inverse(hand.rotation)*((index.position+little.position)*.5f-hand.position);
            var normal=Vector3.Cross(index.position-hand.position,little.position-hand.position);if(left)normal=-normal;
            anatomy[i]=Quaternion.Inverse(Quaternion.LookRotation(palmLocal[i].normalized,hand.InverseTransformDirection(normal.normalized)));
            targets[i]=new GameObject(left?"SeatedRestLeft":"SeatedRestRight").transform;targets[i].SetParent(visible.transform,false);
            if (floorSeated)
            {
                elbowHints[i]=new GameObject(left?"SeatedRestElbowLeft":"SeatedRestElbowRight").transform;
                elbowHints[i].SetParent(visible.transform,false);
            }
        }
    }
    Vector3 Thigh(int i)
    {
        var hip=animator.GetBoneTransform(i==0?HumanBodyBones.LeftUpperLeg:HumanBodyBones.RightUpperLeg);
        var knee=animator.GetBoneTransform(i==0?HumanBodyBones.LeftLowerLeg:HumanBodyBones.RightLowerLeg);
        return Vector3.Lerp(hip.position,knee.position,.62f);
    }
    void ComputeFloorSeatedPose(int i, Vector3 forward, out Vector3 palm, out Quaternion rotation, out Vector3 elbow)
    {
        bool left = i == 0;
        float side = left ? -1f : 1f;
        var right = Vector3.Cross(Vector3.up, forward).normalized;
        var hip = animator.GetBoneTransform(left ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg);
        var knee = animator.GetBoneTransform(left ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg);
        var shoulder = animator.GetBoneTransform(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);

        // Rest palms softly atop the outer-front knee crest so forearms clear the raised thighs naturally.
        var thighAnchor = Vector3.Lerp(hip.position, knee.position, .94f);
        palm = thighAnchor + Vector3.up * .072f + forward * .060f + right * (side * .025f);
        var palmForward = (forward * .90f - Vector3.up * .43f - right * (side * .10f)).normalized;
        var palmUp = Vector3.Cross(right, palmForward).normalized;
        if (palmUp.y < 0f) palmUp = -palmUp;
        rotation = Quaternion.LookRotation(palmForward, palmUp) * anatomy[i];

        // Keep elbows relaxed beside ribs and outside the thighs so arms never intersect the legs.
        var mid = Vector3.Lerp(shoulder.position, knee.position, .42f);
        elbow = mid + right * (side * .19f) - Vector3.up * .15f - forward * .05f;
    }
    void ClearHint(int i)
    {
        if (!ik || !elbowHints[i]) return;
        bool left = i == 0;
        if ((left ? ik.leftElbowHint : ik.rightElbowHint) == elbowHints[i])
            ik.SetHandElbowHint(left, null);
    }
    void Update()
    {
        if(!animator||!ik)return;
        bool seated=animator.GetBool(floorSeated ? "SitDown" : "Sit")&&!animator.IsInTransition(0);
        if(!seated||!ik.enabled||!ik.enableIK){chairRest=null;stable=0;Release(0);Release(1);return;}
        stable+=Time.deltaTime;if(stable<.3f)return;
        for(int i=0;i<2;i++)
        {
            if (i == 0 && assisting) continue;
            bool left=i==0;var current=left?ik.leftHandTarget:ik.rightHandTarget;bool active=left?ik.enableLeftHandIK:ik.enableRightHandIK;
            if(active&&current!=targets[i]){owned[i]=false;ClearHint(i);continue;}
            var direction=Vector3.ProjectOnPlane(animator.transform.forward,Vector3.up).normalized;
            Vector3 palm;
            Quaternion rotation;
            if (floorSeated)
            {
                ComputeFloorSeatedPose(i, direction, out palm, out rotation, out var elbow);
                elbowHints[i].position = elbow;
                ik.SetHandElbowHint(left, elbowHints[i]);
            }
            else if ((chairRest ??= new RitualChairHandRest(animator)).TryPose(i, direction, anatomy[i],
                !owned[i], out palm, out rotation, out var chairElbow))
            {
                var currentHint = left ? ik.leftElbowHint : ik.rightElbowHint;
                if (!currentHint || currentHint == elbowHints[i])
                {
                    if (!elbowHints[i])
                    {
                        elbowHints[i]=new GameObject(left?"SeatedRestElbowLeft":"SeatedRestElbowRight").transform;
                        elbowHints[i].SetParent(animator.transform,false);
                    }
                    elbowHints[i].position = chairElbow;
                    ik.SetHandElbowHint(left, elbowHints[i]);
                }
            }
            else
            {
                rotation=Quaternion.LookRotation(direction,Vector3.up)*anatomy[i];
                palm=Thigh(i)+Vector3.up*.233f;
            }
            targets[i].SetPositionAndRotation(palm-rotation*palmLocal[i],rotation);
            if(!owned[i]){oldRotationWeight[i]=left?ik.leftHandRotationWeight:ik.rightHandRotationWeight;restingRotation[i]=animator.GetBoneTransform(left?HumanBodyBones.LeftHand:HumanBodyBones.RightHand).rotation;}
            ik.SetHandTarget(left,targets[i],true,0);owned[i]=true;
        }
    }
    void LateUpdate()
    {
        if (wardrobe && wardrobe.Seated) return;
        if(!animator||!ik||!ik.enabled||!ik.enableIK||!animator.GetBool(floorSeated ? "SitDown" : "Sit"))return;
        for(int i=0;i<2;i++)if(owned[i]&&(i==0?ik.leftHandTarget:ik.rightHandTarget)==targets[i])
        {
            restingRotation[i]=Quaternion.Slerp(restingRotation[i],targets[i].rotation,1-Mathf.Exp(-Time.deltaTime/.08f));
            animator.GetBoneTransform(i==0?HumanBodyBones.LeftHand:HumanBodyBones.RightHand).rotation=restingRotation[i];
            if (!floorSeated && chairRest != null && chairRest.Drape(i)) continue;
            // Level downward finger segments only while resting on lap/knees so fingers never dip into cloth/thigh.
            int first=(int)(i==0 ? HumanBodyBones.LeftThumbProximal : HumanBodyBones.RightThumbProximal);
            for (int finger=0;finger<5;finger++)
            for (int joint=0;joint<2;joint++)
            {
                int id=first+3*finger+joint;
                var a=animator.GetBoneTransform((HumanBodyBones)id);
                var b=animator.GetBoneTransform((HumanBodyBones)(id+1));
                if (!a || !b) continue;
                var d=b.position-a.position;
                if (floorSeated)
                {
                    // On curved knees, allow a gentle downward drape (-0.28) but prevent steep diving into the knee.
                    var dir = d.normalized;
                    if (dir.y < -.32f)
                    {
                        var clamped = new Vector3(dir.x, -.25f, dir.z);
                        if (clamped.sqrMagnitude > .000001f)
                            a.rotation = Quaternion.FromToRotation(d, clamped.normalized * d.magnitude) * a.rotation;
                    }
                }
                else
                {
                    var flat=Vector3.ProjectOnPlane(d,Vector3.up);
                    if (d.y<0 && flat.sqrMagnitude>.000001f)
                        a.rotation=Quaternion.FromToRotation(d,flat)*a.rotation;
                }
            }
        }
    }
    void Release(int i)
    {
        if(!ik)return;var current=i==0?ik.leftHandTarget:ik.rightHandTarget;
        if(current==targets[i])ik.SetHandTarget(i==0,null,false,oldRotationWeight[i]);
        ClearHint(i);
        owned[i]=false;
    }
    void OnDisable(){Release(0);Release(1);}
    void OnDestroy()
    {
        foreach(var target in targets)if(target)Destroy(target.gameObject);
        foreach(var hint in elbowHints)if(hint)Destroy(hint.gameObject);
    }
}
