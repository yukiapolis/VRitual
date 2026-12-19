using UnityEngine;
using UnityEngine.XR;

// Animator IK and bow code finish first. Rotate only the two NPC eye bones, in the
// calibrated head frame, so the two Mixamo +90 degree eye rests are never assumed.
[DefaultExecutionOrder(280), DisallowMultipleComponent]
public sealed class RitualHostGazeController : MonoBehaviour
{
    [Range(0,30)] public float yawLimit = 22;
    [Range(0,22)] public float upLimit = 12;
    [Range(0,26)] public float downLimit = 18;
    [Min(.05f)] public float responseSeconds = .12f;
    RitualSpaceBindings area;
    Transform head, origin, left, right;
    Quaternion restLeft, restRight, headBasis;
    Vector2 leftAngles, rightAngles;
    UniversalIKController ik;
    RitualFirstBowPreview[] bows;
    RitualWashPreview wash;
    RitualHostMealPreview meal;
    RitualDrinkPreview drink;
    bool male, bound;

    public static void Bind(RitualSpaceBindings space,RitualHostRigBindings rig)
    {
        if (rig.IsPlayer || rig.Body == space.player.playerAnimator) return;
        if (!rig.TryGetComponent<RitualHostGazeController>(out var gaze))
            gaze = rig.gameObject.AddComponent<RitualHostGazeController>();
        gaze.Initialize(space,rig);
    }

    void Initialize(RitualSpaceBindings space,RitualHostRigBindings rig)
    {
        area=space;
        male=rig==space.maleRig;
        head=rig.Head;
        origin=rig.GazeOrigin;
        left=rig.LeftEye;
        right=rig.RightEye;
        restLeft=left.localRotation;
        restRight=right.localRotation;
        var actor=male ? space.opening.male : space.opening.female;
        headBasis=Quaternion.Inverse(head.rotation)*actor.rotation;
        ik=rig.GetComponent<UniversalIKController>();
        bows=space.opening.GetComponentsInChildren<RitualFirstBowPreview>(true);
        wash=space.opening.GetComponent<RitualWashPreview>();
        meal=space.opening.GetComponent<RitualHostMealPreview>();
        drink=space.opening.GetComponent<RitualDrinkPreview>();
        bound=true;
    }

    Transform SelectTarget()
    {
        foreach (var bow in bows)
        {
            if (!bow || bow.PoseRestored) continue;
            if (bow.Stage=="Kneeling" || bow.Stage=="StandingUp" || bow.Stage.StartsWith("Bow") || bow.Stage.StartsWith("Recover"))
            {
                if (male) return area.femaleRig.AssistCrown;
                if (bow.BowProgress > .2f) return null;
                return area.player.controlledCamera;
            }
        }
        if (meal && meal.FoodHeld)
        {
            if (meal.Stage=="PlayerChewing" || meal.Stage=="AwaitPlayerResponse" || meal.Stage=="PlayerAcknowledged" || meal.Stage=="AwaitPieceAtMouth")
                return area.player.controlledCamera;
            if (meal.Stage=="HostResponse" || meal.Stage=="HostEating")
                return male ? area.player.controlledCamera : area.maleRig.Mouth;
            return meal.Focus;
        }
        if (ik.enableHeadIK && ik.headTarget) return ik.headTarget;
        if (drink && drink.CupHeld) return area.Props.cup;
        if (wash && (wash.Stage=="HostWashing" || wash.Stage=="PlayerWashing")) return area.Props.WashCenter;
        if (wash && (wash.Stage=="HostDrying" || wash.Stage=="PlayerDrying")) return area.Props.towel;
        return area.player.controlledCamera;
    }

    void LateUpdate()
    {
        if (!bound || !area || !left || !right || !head || !origin) return;
        var target = SelectTarget();
        bool tracked = target && !RitualWatchAgain.SuppressInput && RitualXRInput.IsTracked(XRNode.Head);
        var basis = head.rotation*headBasis;
        var to = tracked ? target.position-origin.position : Vector3.zero;
        // Limit convergence on very close objects. Avoid staring sideways at targets behind the head.
        bool valid = to.sqrMagnitude>.0001f && Vector3.Dot(to.normalized,basis*Vector3.forward)>.22f;
        Vector3 point = origin.position + to.normalized*Mathf.Max(.42f,to.magnitude);
        Aim(left,restLeft,ref leftAngles,point,basis,valid);
        Aim(right,restRight,ref rightAngles,point,basis,valid);
    }

    void Aim(Transform eye,Quaternion rest,ref Vector2 angles,Vector3 point,Quaternion basis,bool valid)
    {
        var local=Quaternion.Inverse(basis)*(point-eye.position);
        var goal=Vector2.zero;
        if (valid)
        {
            goal.x=Mathf.Clamp(Mathf.Atan2(local.x,local.z)*Mathf.Rad2Deg,-yawLimit,yawLimit);
            goal.y=Mathf.Clamp(-Mathf.Atan2(local.y,Mathf.Sqrt(local.x*local.x+local.z*local.z))*Mathf.Rad2Deg,
                -upLimit,downLimit);
        }
        angles=Vector2.Lerp(angles,goal,1-Mathf.Exp(-Time.unscaledDeltaTime/Mathf.Max(.05f,responseSeconds)));
        var localFrame=Quaternion.Inverse(eye.parent.rotation)*basis;
        eye.localRotation=localFrame*Quaternion.Euler(angles.y,angles.x,0)*Quaternion.Inverse(localFrame)*rest;
    }

    void OnDisable()
    {
        if (!bound) return;
        if (left) left.localRotation=restLeft;
        if (right) right.localRotation=restRight;
        leftAngles=rightAngles=Vector2.zero;
    }
}
