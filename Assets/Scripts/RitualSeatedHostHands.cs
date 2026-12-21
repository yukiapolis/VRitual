using UnityEngine;

// Low-priority resting pose for the male host. Existing interaction targets always win.
[DefaultExecutionOrder(235)]
public sealed class RitualSeatedHostHands : MonoBehaviour
{
    Animator animator;UniversalIKController ik;
    readonly Transform[] targets=new Transform[2];
    readonly Vector3[] palmLocal=new Vector3[2];
    readonly Quaternion[] anatomy=new Quaternion[2];
    readonly float[] oldRotationWeight=new float[2];
    readonly bool[] owned=new bool[2];readonly Quaternion[] restingRotation=new Quaternion[2];
    float stable;
    bool assisting;
    public void SetAssisting(bool value)
    {
        assisting = value;
        if (value) Release(0);
    }
    public bool LeftResting=>owned[0];public bool RightResting=>owned[1];
    public void Configure(Animator visible)
    {
        if(animator)return;animator=visible;ik=visible.GetComponent<UniversalIKController>();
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
        }
    }
    Vector3 Thigh(int i)
    {
        var hip=animator.GetBoneTransform(i==0?HumanBodyBones.LeftUpperLeg:HumanBodyBones.RightUpperLeg);
        var knee=animator.GetBoneTransform(i==0?HumanBodyBones.LeftLowerLeg:HumanBodyBones.RightLowerLeg);
        return Vector3.Lerp(hip.position,knee.position,.62f);
    }
    void Update()
    {
        if(!animator||!ik)return;
        bool seated=animator.GetBool("Sit")&&!animator.IsInTransition(0);
        if(!seated){stable=0;Release(0);Release(1);return;}
        stable+=Time.deltaTime;if(stable<.3f)return;
        for(int i=0;i<2;i++)
        {
            if (i == 0 && assisting) continue;
            bool left=i==0;var current=left?ik.leftHandTarget:ik.rightHandTarget;bool active=left?ik.enableLeftHandIK:ik.enableRightHandIK;
            if(active&&current!=targets[i]){owned[i]=false;continue;}
            if(!ik.enableIK){Release(i);continue;}
            var direction=Vector3.ProjectOnPlane(animator.transform.forward,Vector3.up).normalized;
            var rotation=Quaternion.LookRotation(direction,Vector3.up)*anatomy[i];
            var palm=Thigh(i)+Vector3.up*.233f;
            targets[i].SetPositionAndRotation(palm-rotation*palmLocal[i],rotation);
            if(!owned[i]){oldRotationWeight[i]=left?ik.leftHandRotationWeight:ik.rightHandRotationWeight;restingRotation[i]=animator.GetBoneTransform(left?HumanBodyBones.LeftHand:HumanBodyBones.RightHand).rotation;}
            ik.SetHandTarget(left,targets[i],true,0);owned[i]=true;
        }
    }
    void LateUpdate()
    {
        if(!animator||!ik||!animator.GetBool("Sit"))return;
        for(int i=0;i<2;i++)if(owned[i]&&(i==0?ik.leftHandTarget:ik.rightHandTarget)==targets[i])
        {
            restingRotation[i]=Quaternion.Slerp(restingRotation[i],targets[i].rotation,1-Mathf.Exp(-Time.deltaTime/.08f));
            animator.GetBoneTransform(i==0?HumanBodyBones.LeftHand:HumanBodyBones.RightHand).rotation=restingRotation[i];
            // The seated animation curls the distal joints through the tunic.
            // Level only downward segments, only while this hand is at rest.
            int first=(int)(i==0 ? HumanBodyBones.LeftThumbProximal : HumanBodyBones.RightThumbProximal);
            for (int finger=0;finger<5;finger++)
            for (int joint=0;joint<2;joint++)
            {
                int id=first+3*finger+joint;
                var a=animator.GetBoneTransform((HumanBodyBones)id);
                var b=animator.GetBoneTransform((HumanBodyBones)(id+1));
                if (!a || !b) continue;
                var d=b.position-a.position;
                var flat=Vector3.ProjectOnPlane(d,Vector3.up);
                if (d.y<0 && flat.sqrMagnitude>.000001f)
                    a.rotation=Quaternion.FromToRotation(d,flat)*a.rotation;
            }
        }
    }
    void Release(int i)
    {
        if(!ik)return;var current=i==0?ik.leftHandTarget:ik.rightHandTarget;
        if(current==targets[i])ik.SetHandTarget(i==0,null,false,oldRotationWeight[i]);owned[i]=false;
    }
    void OnDisable(){Release(0);Release(1);}
    void OnDestroy(){foreach(var target in targets)if(target)Destroy(target.gameObject);}
}
