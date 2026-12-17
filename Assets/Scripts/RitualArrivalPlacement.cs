using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR;

// Floor-based entry. Tracked head and controller local poses remain owned by XR.
[DefaultExecutionOrder(-5)]
public sealed class RitualArrivalPlacement : MonoBehaviour
{
    public PlayerController player;
    public bool Ready {get; private set;}
    public string Failure {get; private set;}
    public string Stage {get; private set;}="Preparing";
    public float HorizontalError {get; private set;}
    public float EyeError {get; private set;}
    public float YawError {get; private set;}
    public int PlacementCount {get; private set;}
    public Transform Anchor {get; private set;}
    const float EyeAboveHead=.07f,EyeForward=.035f;
    RectTransform panel; bool confirmed;
    Vector3 calibratedBodyPosition,calibratedBodyScale;Quaternion calibratedBodyRotation;
    public bool BodyAnchorCaptured {get;private set;}
    Vector3 seatedHeadInRig;
    Vector3 standingViewOffset;
    public Vector3 CalibratedSeatedHeadPosition =>
        player.playerRigRoot.TransformPoint(seatedHeadInRig) - standingViewOffset;
    public void RestoreBodyAnchor()
    {
        if(!BodyAnchorCaptured||!player||!player.playerAnimator)return;
        var body=player.playerAnimator.transform;
        body.SetPositionAndRotation(calibratedBodyPosition,calibratedBodyRotation);
        body.localScale=calibratedBodyScale;
        if (RitualSession.SelectedGender != Gender.Woman
            || player.poseController.CurrentPose == PlayerPoseController.PlayerPose.Stand) return;

        // Leave the tracked seated eye in front of the rendered torso when looking down.
        var seatedEye = CalibratedSeatedHeadPosition - Anchor.forward * .08f;
        var offset = Vector3.ProjectOnPlane(seatedEye - Eye(player.playerAnimator, Anchor.forward), Vector3.up);
        body.position += Vector3.ClampMagnitude(offset, .30f);
    }
    public float CalibrationProgress {get;private set;}
    public bool StandingPlacementReady { get; private set; }
    internal bool WaitingForStandingCalibration => Stage == "AwaitStandingCalibration" && !RitualBodyCalibration.Calibrated;

    internal void FailPlacement(string message)
    {
        if (Failure != null) return;
        Failure = message;
        Stage = "Blocked";
        StopAllCoroutines();
        if (panel) Destroy(panel.gameObject);
        if (player && player.locomotionLock) player.locomotionLock.SuspendPositionLock(false);
        Debug.LogError("[ArrivalPlacement] " + message, this);
    }
    public float SittingProgress {get;private set;}
    IEnumerator Start()
    {
        if(!GetComponent<RitualInteractionProgress>())gameObject.AddComponent<RitualInteractionProgress>();
        if(!player)player=FindFirstObjectByType<PlayerController>();
        if (!player || !player.playerRigRoot || !player.controlledCamera || !RitualSession.HasSelection)
        { FailPlacement("Missing player, tracking rig or selected role."); yield break; }
        bool male=RitualSession.SelectedGender==Gender.Male;
        Anchor=male?player.playerMaleSeatPoint:player.playerFemaleFloorPoint;
        if (!Anchor || !player.playerAnimator || !player.playerAnimator.isHuman || !player.poseController)
        { FailPlacement("Missing participant seat, humanoid body or pose controller."); yield break; }
        var rig=player.playerRigRoot;var camera=player.controlledCamera;var body=player.playerAnimator.transform;
        var locomotion=player.locomotionLock;
        if(locomotion){locomotion.SetMovementLocked(true);locomotion.SuspendPositionLock(true);}
        RitualBodyCalibration.RequestFloor(rig);
        var legacy=player.transform.Find("PlayerVisual");
        if(legacy&&!body.IsChildOf(legacy))foreach(var r in legacy.GetComponentsInChildren<Renderer>(true))r.enabled=false;
        player.playerAnimator.applyRootMotion=false;
        player.poseController.ApplyPose(PlayerPoseController.PlayerPose.Stand);
        // Remove any legacy sitting state before measuring the standing skeleton.
        foreach(var parameter in player.playerAnimator.parameters)
            if(parameter.type==AnimatorControllerParameterType.Bool&&(parameter.name=="Sit"||parameter.name=="SitDown"||parameter.name=="DunXia"))player.playerAnimator.SetBool(parameter.name,false);
        int idle=Animator.StringToHash("Base Layer.idle");
        if(player.playerAnimator.HasState(0,idle))player.playerAnimator.CrossFadeInFixedTime(idle,.1f);
        yield return new WaitForSeconds(.8f);
        TMP_Text title,text,label;Button next;
        panel=RitualOrientationPanel.Create(transform,camera.GetComponent<Camera>(),out title,out text,out next,out label);
        next.onClick.AddListener(()=>confirmed=true);
        if(!RitualBodyCalibration.Calibrated)
        {
            Stage="AwaitStandingCalibration";title.text="Calibrate your standing height";
            text.text="Stand upright and look ahead.\nHold still, then confirm.\nSteamVR must have a calibrated floor.";label.text="Confirm standing height";
            PositionPanel(camera);float stable=0,last=0;bool wasDown=RitualXRInput.AnyPrimaryPressed();
            while(!RitualBodyCalibration.Calibrated)
            {
                float h=RitualBodyCalibration.Height(camera,rig);
                if(RitualBodyCalibration.CanMeasure(camera,rig)&&Mathf.Abs(h-last)<.025f)stable+=Time.unscaledDeltaTime;else stable=0;
                CalibrationProgress=Mathf.Clamp01(stable/.6f);
                last=h;bool down=RitualXRInput.AnyPrimaryPressed();
                if((confirmed||(down&&!wasDown))&&stable>=.6f)RitualBodyCalibration.CaptureStanding(camera,rig);
                confirmed=false;wasDown=down;yield return null;
            }
        }
        // Fit the standing body to the calibrated eye height, with its feet on the floor.
        var head=player.playerAnimator.GetBoneTransform(HumanBodyBones.Head);
        var left=player.playerAnimator.GetBoneTransform(HumanBodyBones.LeftFoot);
        var right=player.playerAnimator.GetBoneTransform(HumanBodyBones.RightFoot);
        if (!head || !left || !right)
        { FailPlacement("Missing head or foot bones for standing alignment."); yield break; }
        float sole=Mathf.Min(left.position.y,right.position.y)-.06f;
        float modelHeight=head.position.y+EyeAboveHead-sole;
        float scale=Mathf.Clamp(RitualBodyCalibration.StandingHeight/Mathf.Max(.5f,modelHeight),.5f,1.6f);
        body.localScale*=scale;
        yield return null;
        sole=Mathf.Min(left.position.y,right.position.y)-.06f*scale;
        body.position+=Vector3.up*(Anchor.position.y-sole);
        var bodyPosition=new Vector3(Anchor.position.x,body.position.y,Anchor.position.z);
        var bodyRotation=Quaternion.Euler(0,Anchor.eulerAngles.y,0);
        Stage = "AligningStandingPose";
        float alignmentDeadline = Time.realtimeSinceStartup + 8f;
        int trackedFrames = 0;
        while (trackedFrames < 3)
        {
            yield return null;
            if (Time.realtimeSinceStartup >= alignmentDeadline)
            {
                FailPlacement("Headset tracking did not stabilize for standing alignment.");
                yield break;
            }
            if (!RitualXRInput.IsTracked(XRNode.Head))
            {
                trackedFrames = 0;
                continue;
            }

            if (trackedFrames == 0)
            {
                var heading = Vector3.ProjectOnPlane(camera.forward, Vector3.up);
                float turn = Vector3.SignedAngle(heading, Anchor.forward, Vector3.up);
                rig.RotateAround(camera.position, Vector3.up, turn);
                // Adjust the origin without overriding the tracked headset height.
                rig.position += Vector3.up * (Anchor.position.y - rig.position.y);
                body.SetPositionAndRotation(bodyPosition, bodyRotation);
            }
            var delta = Vector3.ProjectOnPlane(Eye(player.playerAnimator, Anchor.forward) - camera.position, Vector3.up);
            rig.position += delta;
            body.SetPositionAndRotation(bodyPosition, bodyRotation);
            trackedFrames++;
        }
        calibratedBodyPosition=body.position;calibratedBodyRotation=body.rotation;calibratedBodyScale=body.localScale;BodyAnchorCaptured=true;
        if (!male)
        {
            var opening = GetComponent<RitualOpeningPreview>();
            var chair = opening ? opening.playerChair : null;
            var visuals = chair ? chair.GetComponentsInChildren<Renderer>(true) : null;
            if (visuals == null || visuals.Length == 0)
            { FailPlacement("Missing chair visual for the participant's floor seat."); yield break; }
            chair.SetActive(true);
            var bounds = visuals.FirstBounds();
            chair.transform.position += Vector3.ProjectOnPlane(Anchor.position - bounds.center, Vector3.up);
        }
        StandingPlacementReady = true;
        if (male)
        {
            var opening = GetComponent<RitualOpeningPreview>();
            if (!opening) { Failure = "Missing seat demonstration"; yield break; }
            Stage = "AwaitHostSeat";
            panel.gameObject.SetActive(false);
            while (!opening.MaleSeated)
            {
                if (opening.Failure != null) { Failure = opening.Failure; yield break; }
                yield return null;
            }
            panel.gameObject.SetActive(true);
        }
        Stage="AwaitInitialSitting";confirmed=false;
        title.text="Please take your seat";
        text.text=male?"Sit on your real chair after the host has seated himself.\nOnce seated, select I am seated.\nThe ritual will begin after confirmation.":"Sit on the real chair prepared for you. Keep it in place throughout the ceremony.\nOnce seated, select I am seated.";
        label.text="I am seated";PositionPanel(camera);
        float hold=0;bool loweredPanel=false;bool previousButton=RitualXRInput.AnyPrimaryPressed();
        while(true)
        {
            float h=RitualBodyCalibration.Height(camera,rig);
            bool low=RitualXRInput.IsTracked(XRNode.Head)&&RitualBodyCalibration.Sitting(h,RitualBodyCalibration.StandingHeight);
            hold=low?hold+Time.unscaledDeltaTime:0;
            SittingProgress=Mathf.Clamp01(hold/.6f);
            if(low&&!loweredPanel){PositionPanel(camera);loweredPanel=true;}
            bool down=RitualXRInput.AnyPrimaryPressed();
            if (confirmed || (down && !previousButton))
            {
                if (hold >= .6f)
                {
                    seatedHeadInRig = rig.InverseTransformPoint(camera.position);
                    RitualBodyCalibration.CaptureSeated(h);
                    break;
                }
                text.text = low
                    ? "Sit still for a moment, then confirm again."
                    : "Sit on your chair and make sure your headset is tracking, then confirm.";
            }
            confirmed=false;previousButton=down;yield return null;
        }
        player.poseController.ApplyPose(PlayerPoseController.PlayerPose.Sit);
        Destroy(panel.gameObject);panel=null;
        yield return new WaitForSeconds(.8f);
        RestoreBodyAnchor();
        if (!male) yield return AlignSeatedView();
        var targetEye=Eye(player.playerAnimator,Anchor.forward);
        EyeError=Vector3.Distance(camera.position,targetEye);
        HorizontalError=Vector3.ProjectOnPlane(camera.position-Anchor.position,Vector3.up).magnitude;
        YawError=Vector3.Angle(Vector3.ProjectOnPlane(camera.forward,Vector3.up),Anchor.forward);
        PlacementCount=1;
        if(locomotion)locomotion.SuspendPositionLock(false);
        Stage="Ready";Ready=true;
        Debug.Log("[ArrivalPlacement] calibrated standing="+RitualBodyCalibration.StandingHeight+" seated="+RitualBodyCalibration.SeatedHeight+" eye error="+EyeError,this);
    }
    public IEnumerator AlignSeatedView()
    {
        const float standingEyeClearance = .12f;
        var rig = player.playerRigRoot;
        var body = player.playerAnimator.transform;
        var bodyPosition = body.position;
        var startPosition = rig.position;
        var startOffset = standingViewOffset;
        bool standing = player.poseController.CurrentPose == PlayerPoseController.PlayerPose.Stand;
        var targetOffset = standing
            ? Vector3.ProjectOnPlane(Anchor.forward, Vector3.up).normalized * standingEyeClearance
            : Vector3.zero;
        var targetPosition = startPosition + targetOffset - startOffset;
        targetPosition.y = standing
            ? Anchor.position.y
            : Eye(player.playerAnimator, Anchor.forward).y - RitualBodyCalibration.SeatedHeight;
        var locomotion = player.locomotionLock;
        bool adjustingHorizontalPosition = locomotion && (targetOffset - startOffset).sqrMagnitude > .000001f;
        if (adjustingHorizontalPosition) locomotion.SuspendPositionLock(true);
        try
        {
            for (float t = 0f; t < 1f;)
            {
                t = Mathf.Min(1f, t + Time.deltaTime / .45f);
                float blend = Mathf.SmoothStep(0f, 1f, t);
                rig.position = Vector3.Lerp(startPosition, targetPosition, blend);
                standingViewOffset = Vector3.Lerp(startOffset, targetOffset, blend);
                body.position = bodyPosition;
                yield return null;
            }
        }
        finally
        {
            if (adjustingHorizontalPosition && locomotion) locomotion.SuspendPositionLock(false);
        }
    }

    void PositionPanel(Transform camera){var forward=Vector3.ProjectOnPlane(camera.forward,Vector3.up).normalized;panel.position=camera.position+forward*1.5f-Vector3.up*.3f;panel.rotation=Quaternion.LookRotation(forward);}
    public static Transform Seat(PlayerController p)=>RitualSession.SelectedGender==Gender.Male?p.playerMaleSeatPoint:p.playerFemaleFloorPoint;
    public static Vector3 SeatPosition(PlayerController p)=>Seat(p)?Seat(p).position:p.playerRigRoot.position;
    public static Vector3 SeatRight(PlayerController p)=>Seat(p)?Seat(p).right:p.playerRigRoot.right;
    public static Vector3 SeatForward(PlayerController p)=>Seat(p)?Seat(p).forward:p.playerRigRoot.forward;
    public static Vector3 Eye(Animator animator,Vector3 forward)=>animator.GetBoneTransform(HumanBodyBones.Head).position+Vector3.up*EyeAboveHead+Vector3.ProjectOnPlane(forward,Vector3.up).normalized*EyeForward;
    void OnDisable(){if(panel)Destroy(panel.gameObject);if(player&&player.locomotionLock)player.locomotionLock.SuspendPositionLock(false);}
}
