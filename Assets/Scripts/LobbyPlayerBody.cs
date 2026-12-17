using UnityEngine;

// A standing preview body for orientation, not full-body tracking.
[DefaultExecutionOrder(20)]
public sealed class LobbyPlayerBody : MonoBehaviour
{
    public Transform viewer,rig; public Animator animator;
    public bool Ready {get;private set;}
    Vector3 previous;float floor;bool calibrated;readonly RaycastHit[] groundHits=new RaycastHit[16];Transform headBone;
    void Start(){headBone=animator.GetBoneTransform(HumanBodyBones.Head);floor=rig.position.y;previous=viewer.position;foreach(var c in GetComponentsInChildren<Collider>(true))c.enabled=false;}
    void Update()
    {
        if(!viewer||!animator)return;
        var forward=Vector3.ProjectOnPlane(viewer.forward,Vector3.up);
        if(forward.sqrMagnitude>.1f)transform.rotation=Quaternion.Slerp(transform.rotation,Quaternion.LookRotation(forward),1-Mathf.Exp(-8*Time.deltaTime));
        int count=Physics.RaycastNonAlloc(viewer.position+Vector3.up*.2f,Vector3.down,groundHits,3,~0,QueryTriggerInteraction.Ignore);
        float best=float.PositiveInfinity;
        for(int i=0;i<count;i++){var hit=groundHits[i];if(!hit.transform.IsChildOf(rig)&&!hit.transform.IsChildOf(transform)&&hit.distance<best){best=hit.distance;floor=hit.point.y;}}
        transform.position=new Vector3(viewer.position.x,floor,viewer.position.z)-transform.forward*.09f;
        if(!calibrated&&RitualBodyCalibration.Calibrated){var head=animator.GetBoneTransform(HumanBodyBones.Head);if(head){var lf=animator.GetBoneTransform(HumanBodyBones.LeftFoot);var rf=animator.GetBoneTransform(HumanBodyBones.RightFoot);float sole=lf&&rf?Mathf.Min(lf.position.y,rf.position.y)-.06f:floor;float height=head.position.y+.07f-sole;float target=RitualBodyCalibration.StandingHeight;if(height>.3f&&target>.7f)transform.localScale*=Mathf.Clamp(target/height,.5f,1.6f);}calibrated=true;}
        var velocity=Vector3.ProjectOnPlane(viewer.position-previous,Vector3.up).magnitude/Mathf.Max(Time.deltaTime,.001f);previous=viewer.position;animator.SetBool("Walking",velocity>.12f);Ready=calibrated;
    }
    void LateUpdate(){if(headBone)headBone.localScale=Vector3.one*.001f;}
}
