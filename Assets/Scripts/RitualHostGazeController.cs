using UnityEngine;
using UnityEngine.XR;

// After Animator IK and bow pose. The head frame keeps eye rest axes independent
// of the FBX export convention. Never write the kneeling woman's crown pose.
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
    RitualGreetingPreview greeting;
    RitualWashPreview wash;
    RitualHostMealPreview meal;
    RitualDrinkPreview drink;
    RitualFinalConversationPreview finalTalk;
    bool male, bound;
    RitualHostBlink blink;
    public float BlinkAmount => blink?.Closure ?? 0;
    Quaternion previousHead;
    bool headAdjusted;
    float cueElapsed, nod, turn;
    Transform cue, sequenceFocus;
    float focusAge;
    [Range(0,22)] public float guidePitch = 15f;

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
        greeting=space.opening.GetComponent<RitualGreetingPreview>();
        wash=space.opening.GetComponent<RitualWashPreview>();
        meal=space.opening.GetComponent<RitualHostMealPreview>();
        drink=space.opening.GetComponent<RitualDrinkPreview>();
        finalTalk=space.opening.GetComponent<RitualFinalConversationPreview>();
        blink=new RitualHostBlink(rig,headBasis,male);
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
        return area.player.controlledCamera;
    }

    Transform OfferedObject()
    {
        if (male) return null;
        if (meal && meal.Stage=="AwaitFoodReceive") return meal.Focus;
        if (drink && (drink.Stage=="AwaitCupReceive" || drink.Stage=="PlayerOffering"))
            return area.Props.cup;
        return null;
    }

    void Update()
    {
        if (headAdjusted && head) head.localRotation=previousHead;
        headAdjusted=false;
    }

    void LateUpdate()
    {
        if (!bound || !area || !left || !right || !head || !origin) return;
        float dt=Time.unscaledDeltaTime;
        blink.Tick(dt);
        var focus = wash && wash.isActiveAndEnabled ? wash.FocusFor(male) : null;
        if (!focus && finalTalk) focus=finalTalk.FocusFor(male);
        if (!focus && male)
            foreach (var b in bows)
                if (b && b.Stage=="Preparing") { focus=area.Bow; break; }
        if (!focus && !male && drink && (drink.Stage=="DrinkPause" || drink.Stage=="AwaitDrinkResponse"))
            focus=area.player.controlledCamera;
        var target = focus ? focus : SelectTarget();
        if (focus != sequenceFocus) { sequenceFocus=focus; focusAge=0; }
        focusAge+=dt;
        bool tracked = !RitualWatchAgain.SuppressInput && RitualXRInput.IsTracked(XRNode.Head);
        var item=tracked ? OfferedObject() : null;
        if (item!=cue) { cue=item; cueElapsed=0; }
        float pitch=0, yaw=0;
        bool assisting=male && area.assist.Active;
        bool receiving = male && ((drink && (drink.Stage=="HostOffering" || drink.Stage=="HostDrinking")) ||
            (meal && (meal.Stage=="OfferingFood" || meal.Stage=="HostEating" || meal.Stage=="HostResponse")));
        bool approaching = male && greeting && greeting.Stage=="HostApproach" &&
            RitualSession.SelectedGender==Gender.Male && tracked && area.player.controlledCamera;
        if (approaching)
        {
            // Let the face lead the last turn towards the lower, seated guest.
            // Use the animated head frame so we never double the actor's yaw.
            target=area.player.controlledCamera;
            var local=Quaternion.Inverse(head.rotation*headBasis)*(target.position-origin.position);
            float horizontal=new Vector2(local.x,local.z).magnitude;
            yaw=Mathf.Clamp(Mathf.Atan2(local.x,local.z)*Mathf.Rad2Deg*.88f,-43f,43f);
            pitch=Mathf.Clamp(Mathf.Atan2(-local.y,horizontal)*Mathf.Rad2Deg*.79f,-8f,29f);
        }
        else if (receiving)
        {
            // Turn toward the server before her hand reaches the face. Keep
            // the yaw stable during contact instead of tracking the cup itself.
            target=area.femaleRig.Head;
            var across=Vector3.ProjectOnPlane(area.opening.female.position-area.opening.male.position,Vector3.up);
            yaw=Mathf.Clamp(Vector3.SignedAngle(area.opening.male.forward,across,Vector3.up),-46f,46f);
        }
        else if (assisting)
        {
            // The right hand and seated root stay independent of this neck turn.
            var toward=Quaternion.Inverse(head.rotation*headBasis)*(area.femaleRig.AssistCrown.position-origin.position);
            yaw=Mathf.Clamp(Mathf.Atan2(toward.x,toward.z)*Mathf.Rad2Deg,-32f,32f);
            pitch=Mathf.Clamp(Mathf.Atan2(-toward.y,Mathf.Sqrt(toward.x*toward.x+toward.z*toward.z))*Mathf.Rad2Deg,-5,24);
        }
        // The eyes acquire the new subject first. Never rotate the seated root.
        else if (focus && tracked)
        {
            if (focusAge < .15f) { yaw=turn; pitch=nod; }
            else
            {
                var toward = Quaternion.Inverse(head.rotation*headBasis)*(focus.position-origin.position);
                yaw=Mathf.Clamp(Mathf.Atan2(toward.x,toward.z)*Mathf.Rad2Deg,-32f,32f);
                pitch=Mathf.Clamp(Mathf.Atan2(-toward.y,Mathf.Sqrt(toward.x*toward.x+toward.z*toward.z))*Mathf.Rad2Deg,-12f,25f);
            }
        }
        // When the guest is seated, follow the downward sight line with
        // the neck. Do not disturb animated bows, prop alignment or head IK.
        bool standingLook = !male && tracked && !focus && !cue && target == area.player.controlledCamera
            && !(ik.enableHeadIK && ik.headTarget) && area.femaleRig.Body.GetCurrentAnimatorStateInfo(0).IsName("idle")
            && !area.femaleRig.Body.IsInTransition(0);
        if (standingLook)
        {
            var toward = Quaternion.Inverse(head.rotation*headBasis)*(target.position-origin.position);
            if (toward.z > .1f)
            {
                yaw = Mathf.Clamp(Mathf.Atan2(toward.x,toward.z)*Mathf.Rad2Deg*.68f,-24f,24f);
                pitch = Mathf.Clamp(Mathf.Atan2(-toward.y,new Vector2(toward.x,toward.z).magnitude)*Mathf.Rad2Deg*.8f,-8f,26f);
            }
        }
        if (cue)
        {
            // Make eye contact, glance down first, then follow with a small nod.
            // Leave a long pause before repeating if the player is still waiting.
            cueElapsed+=dt;
            float t=cueElapsed%5.8f;
            target=t>.48f && t<1.88f ? cue : area.player.controlledCamera;
            if (t>.64f && t<2.02f)
            {
                var local=Quaternion.Inverse(head.rotation*headBasis)*(cue.position-origin.position);
                float below=Mathf.Atan2(-local.y,Mathf.Sqrt(local.x*local.x+local.z*local.z))*Mathf.Rad2Deg;
                pitch=Mathf.Clamp(below-8,0,guidePitch);
            }
        }
        nod=Mathf.Lerp(nod,pitch,1-Mathf.Exp(-dt*8f));
        turn=Mathf.Lerp(turn,yaw,1-Mathf.Exp(-dt*(approaching ? 13f : 5f)));
        if ((Mathf.Abs(nod)>.05f || Mathf.Abs(turn)>.05f) && (male || standingLook || focus || cue || (meal && meal.participantTarget) || (drink && drink.CupHeld)))
        {
            previousHead=head.localRotation;
            headAdjusted=true;
            head.rotation=head.rotation*headBasis*Quaternion.Euler(nod,turn,0)*Quaternion.Inverse(headBasis);
        }
        if (male)
        {
            area.HostLip=area.maleRig.Mouth.position;
            area.HostFacing=Quaternion.AngleAxis(turn,Vector3.up)*area.opening.male.forward;
        }
        tracked=tracked && target;
        var basis = head.rotation*headBasis;
        var to = tracked ? target.position-origin.position : Vector3.zero;
        // Limit convergence on very close objects. Avoid staring sideways at targets behind the head.
        bool valid = to.sqrMagnitude>.0001f && Vector3.Dot(to.normalized,basis*Vector3.forward)>.22f;
        Vector3 point = origin.position + to.normalized*Mathf.Max(male && !approaching ? .42f : 1.15f,to.magnitude);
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
                -upLimit,male ? downLimit : Mathf.Min(8f,downLimit));
        }
        angles=Vector2.Lerp(angles,goal,1-Mathf.Exp(-Time.unscaledDeltaTime/Mathf.Max(.05f,responseSeconds)));
        var localFrame=Quaternion.Inverse(eye.parent.rotation)*basis;
        // Correct the iris offset in head space before adding tracking.
        var neutral = male ? Quaternion.identity : Quaternion.Euler(1f,eye == left ? -12f : 12f,0f);
        eye.localRotation=localFrame*Quaternion.Euler(angles.y,angles.x,0)*neutral*Quaternion.Inverse(localFrame)*rest;
    }

    void OnDestroy() => blink?.Dispose();

    void OnDisable()
    {
        if (!bound) return;
        if (headAdjusted && head) head.localRotation=previousHead;
        headAdjusted=false;
        cue=null;
        cueElapsed=nod=turn=0f;
        blink?.Hide();
        if (left) left.localRotation=restLeft;
        if (right) right.localRotation=restRight;
        leftAngles=rightAngles=Vector2.zero;
    }
}
