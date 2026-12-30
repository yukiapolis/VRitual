using UnityEngine;
using Unity.XR.CoreUtils;

// Corrects only rendered arm bones after IK. Controllers and interaction targets remain untouched.
public sealed class RitualHandContact : MonoBehaviour
{
    public float LastLeftCorrection {get;private set;}
    public float LastRightCorrection {get;private set;}
    readonly Collider[] overlaps=new Collider[64];readonly RaycastHit[] hits=new RaycastHit[64];
    static int syncedFrame=-1;Animator animator;Transform rig;Vector3 previousLeft,previousRight;bool haveLeft,haveRight;
    const float Radius=.035f,Skin=.003f;
    public void ResetHistory(bool left){if(left)haveLeft=false;else haveRight=false;}
    public void Configure(Animator a,Transform controller){animator=a;var origin=controller.GetComponentInParent<XROrigin>();rig=origin?origin.transform:null;}
    bool Solid(Collider c)=>c&&c.gameObject.scene==gameObject.scene&&(!c.isTrigger||c.GetComponentInParent<RitualFurnitureContact>())&&!c.transform.IsChildOf(transform)&&(!rig||!c.transform.IsChildOf(rig))&&!c.attachedRigidbody;
    static Vector3 BoxCorrection(BoxCollider box,Vector3 point)
    {
        var local=box.transform.InverseTransformPoint(point)-box.center;var half=box.size*.5f;
        if(Mathf.Abs(local.x)<=half.x&&Mathf.Abs(local.y)<=half.y&&Mathf.Abs(local.z)<=half.z)
        {
            var scale=box.transform.lossyScale;float x=(half.x-Mathf.Abs(local.x))*Mathf.Abs(scale.x),y=(half.y-Mathf.Abs(local.y))*Mathf.Abs(scale.y),z=(half.z-Mathf.Abs(local.z))*Mathf.Abs(scale.z);
            if(x<=y&&x<=z)return box.transform.right*(local.x>=0?1:-1)*(x+Radius+Skin);
            if(y<=z)return box.transform.up*(local.y>=0?1:-1)*(y+Radius+Skin);
            return box.transform.forward*(local.z>=0?1:-1)*(z+Radius+Skin);
        }
        var nearest=box.ClosestPoint(point);var difference=point-nearest;float distance=difference.magnitude;
        return distance>0.00001f&&distance<Radius?difference/distance*(Radius-distance+Skin):Vector3.zero;
    }
    // Only the wash segment supplies a hollow rim. Keep the tangential part of
    // motion when the palm brushes its wall, so a rising hand can clear the lip.
    public Transform WashBasin {get;set;}
    Vector3 ClearLip(Vector3 origin,Vector3 desired)
    {
        if (!WashBasin) return desired;
        var center=WashBasin.position;
        var from=Vector3.ProjectOnPlane(origin-center,Vector3.up);
        var dest=Vector3.ProjectOnPlane(desired-center,Vector3.up);
        // Keep the continuous cast from trapping a wet hand on the inside wall
        // when the controller moves directly out or down. Do not generate any
        // input: only the visible hand takes a short path over the rim.
        if (from.magnitude>=.202f || dest.magnitude<.202f || origin.y<center.y+.031f) return desired;
        float top=center.y+.148f;
        if (desired.y>=top) return desired;
        Vector3 guide=origin.y<top-.002f && from.magnitude<.118f
            ? center+from : center+dest.normalized*.215f;
        guide.y=top;
        return Vector3.MoveTowards(origin,guide,Mathf.Min(.08f,1.35f*Time.deltaTime));
    }

    Vector3 Sweep(Vector3 origin,Vector3 desired)
    {
        desired=ClearLip(origin,desired);
        for(int pass=0;pass<4;pass++)
        {
            var step=desired-origin;
            float distance=step.magnitude;
            if(distance<=.001f)return desired;
            var direction=step/distance;
            int n=Physics.SphereCastNonAlloc(origin,Radius,direction,hits,distance,~0,QueryTriggerInteraction.Collide);
            int hit=-1;
            for(int i=0;i<n;i++)
            {
                if(!Solid(hits[i].collider)||hits[i].distance>=distance)continue;
                hit=i;
                distance=hits[i].distance;
            }
            if(hit<0)return desired;
            origin+=direction*Mathf.Max(0,distance-Skin);
            if(!WashBasin || !hits[hit].collider.transform.IsChildOf(WashBasin))return origin;
            desired=origin+Vector3.ProjectOnPlane(desired-origin,hits[hit].normal);
        }
        return origin;
    }

    public Vector3 Project(Vector3 desired,Vector3 previous,bool havePrevious)
    {
        if(syncedFrame!=Time.frameCount){Physics.SyncTransforms();syncedFrame=Time.frameCount;}var safe=havePrevious ? Sweep(previous,desired) : desired;
        for(int pass=0;pass<5;pass++){bool changed=false;int n=Physics.OverlapSphereNonAlloc(safe,Radius,overlaps,~0,QueryTriggerInteraction.Collide);for(int i=0;i<n;i++){var c=overlaps[i];if(!Solid(c))continue;var box=c as BoxCollider;if(box){var correction=BoxCorrection(box,safe);if(correction.sqrMagnitude>.00000001f){safe+=correction;changed=true;}}}if(!changed)break;}
        return safe;
    }
    public void Resolve(bool left,Quaternion desiredRotation)
    {
        if(!animator)return;var hand=animator.GetBoneTransform(left?HumanBodyBones.LeftHand:HumanBodyBones.RightHand);var upper=animator.GetBoneTransform(left?HumanBodyBones.LeftUpperArm:HumanBodyBones.RightUpperArm);var lower=animator.GetBoneTransform(left?HumanBodyBones.LeftLowerArm:HumanBodyBones.RightLowerArm);if(!hand||!upper||!lower)return;
        var palm=RitualPropGrip.Center(animator,left);var safe=Project(palm,left?previousLeft:previousRight,left?haveLeft:haveRight);var correction=safe-palm;
        if(correction.sqrMagnitude>.000001f)
        {
            var target=hand.position+correction;var shoulder=upper.position;
            float reach=Vector3.Distance(shoulder,lower.position)+Vector3.Distance(lower.position,hand.position)-.003f;
            if(Vector3.Distance(shoulder,target)>reach)
            {
                // Slide along the contacted surface to the reachable circle instead of shortening
                // the depenetration and leaving the palm inside the table.
                var normal=correction.normalized;float depth=Vector3.Dot(target-shoulder,normal);
                if(Mathf.Abs(depth)<reach){var planeCenter=shoulder+normal*depth;float radius=Mathf.Sqrt(reach*reach-depth*depth);target=planeCenter+Vector3.ClampMagnitude(Vector3.ProjectOnPlane(target-planeCenter,normal),radius);}
            }
            Solve(upper,lower,hand,target);
        }
        hand.rotation=desiredRotation;
        if(left){LastLeftCorrection=correction.magnitude;previousLeft=RitualPropGrip.Center(animator,left);haveLeft=true;}else{LastRightCorrection=correction.magnitude;previousRight=RitualPropGrip.Center(animator,left);haveRight=true;}
    }
    static void Solve(Transform upper,Transform lower,Transform hand,Vector3 target)
    {
        var start=upper.position;float a=Vector3.Distance(start,lower.position),b=Vector3.Distance(lower.position,hand.position);var delta=target-start;float distance=Mathf.Clamp(delta.magnitude,.02f,a+b-.001f);var axis=delta.normalized;var bend=Vector3.ProjectOnPlane(lower.position-start,axis).normalized;if(bend.sqrMagnitude<.01f)bend=Vector3.Cross(axis,Vector3.up).normalized;if(bend.sqrMagnitude<.01f)bend=Vector3.right;
        float along=(a*a-b*b+distance*distance)/(2*distance);var elbow=start+axis*along+bend*Mathf.Sqrt(Mathf.Max(0,a*a-along*along));upper.rotation=Quaternion.FromToRotation(lower.position-upper.position,elbow-upper.position)*upper.rotation;lower.rotation=Quaternion.FromToRotation(hand.position-lower.position,start+axis*distance-lower.position)*lower.rotation;
    }
}
