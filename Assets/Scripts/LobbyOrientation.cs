using TMPro;using UnityEngine;using UnityEngine.UI;

public sealed class LobbyOrientation : MonoBehaviour
{
    public Camera viewer;public Transform rig,guide;public LobbyRolePanelProximity rolePanel;public LobbyPlayerBody playerBody;
    enum OrientationStep { Introduction, StandingCalibration, LookAround, VirtualBody, RoleSelection }
    OrientationStep step;
    public bool IsComplete => step == OrientationStep.RoleSelection;
    RectTransform panel;TMP_Text title,body,nextLabel;Button next;float began,stableSince,stableHeight;Quaternion startLook;Vector3 leftStart,rightStart,welcomeForward;FemaleHandTrackingPreview hands;bool wasButton;LobbyShortPatrol patrol;

    void Start()
    {
        RitualBodyCalibration.RequestFloor(rig);
        panel=RitualOrientationPanel.Create(transform,viewer,out title,out body,out next,out nextLabel);next.onClick.AddListener(Advance);panel.localScale=Vector3.one*.001f;
        hands=playerBody.GetComponent<FemaleHandTrackingPreview>();patrol=guide.GetComponent<LobbyShortPatrol>();if(patrol)patrol.enabled=false;
        var animator=guide.GetComponent<Animator>();if(animator)animator.SetBool("Walking",false);
        welcomeForward=Vector3.ProjectOnPlane(viewer.transform.forward,Vector3.up).normalized;if(welcomeForward.sqrMagnitude<.1f)welcomeForward=rig.forward;
        var location=viewer.transform.position+welcomeForward*1.65f+Vector3.Cross(Vector3.up,welcomeForward)*.85f;location.y=rig.position.y;
        var hits=Physics.RaycastAll(location+Vector3.up*2,Vector3.down,4,~0,QueryTriggerInteraction.Ignore);
        float closest=float.PositiveInfinity;
        foreach(var hit in hits)if(!hit.transform.IsChildOf(rig)&&!hit.transform.IsChildOf(guide)&&hit.normal.y>.65f&&Mathf.Abs(hit.point.y-rig.position.y)<.5f&&hit.distance<closest){closest=hit.distance;location.y=hit.point.y;}
        guide.position=location;guide.rotation=Quaternion.LookRotation(-welcomeForward);
        if(rolePanel)rolePanel.SetAvailable(false,false);
        Show();
    }
    void Show()
    {
        began=Time.unscaledTime;startLook=viewer.transform.rotation;
        if(hands){leftStart=hands.leftController.position;rightStart=hands.rightController.position;}
        switch (step)
        {
            case OrientationStep.Introduction:
                title.text = "Welcome to VRitual";
                body.text = "You are about to enter a tribe whose customs are unfamiliar to you.\n\nAs a guest, observe what the hosts do and take part in the ritual.";
                nextLabel.text = "Continue";
                break;
            case OrientationStep.StandingCalibration:title.text="Calibrate your standing height";body.text="Stand upright on the floor and look ahead.\nKeep still, then select Confirm standing height.\n\nYour headset and controllers must be tracking.";nextLabel.text="Confirm standing height";break;
            case OrientationStep.LookAround:title.text="Look around";body.text="Turn your head and explore your surroundings.\nTake your time.";nextLabel.text="Next";break;
            case OrientationStep.VirtualBody:title.text="Your virtual body";body.text="Look down to see your body.\nMove both hands and see them follow your controllers.";nextLabel.text="Next";break;
            case OrientationStep.RoleSelection:
                panel.gameObject.SetActive(false);
                if(rolePanel){rolePanel.transform.position=viewer.transform.position+welcomeForward*1.05f-Vector3.Cross(Vector3.up,welcomeForward)*.15f-Vector3.up*.15f;rolePanel.transform.rotation=Quaternion.LookRotation(welcomeForward);rolePanel.SetAvailable(true,false);}
                return;
        }
        var flat=Vector3.ProjectOnPlane(viewer.transform.forward,Vector3.up).normalized;if(flat.sqrMagnitude<.1f)flat=welcomeForward;
        panel.position=viewer.transform.position+flat*1.05f-Vector3.Cross(Vector3.up,flat)*.15f-Vector3.up*.10f;panel.rotation=Quaternion.LookRotation(flat);
    }
    public void Advance()
    {
        if (IsComplete || Time.unscaledTime - began < .3f) return;
        if(step==OrientationStep.StandingCalibration&& (Time.unscaledTime-stableSince<.6f||!RitualBodyCalibration.CaptureStanding(viewer.transform,rig)))
        {body.text="Stand upright and hold still.\nIf tracking is unavailable, check SteamVR floor calibration.\nThen select Confirm standing height.";return;}
        step++;
        Show();
    }

    void Update()
    {
        if(!panel)return;
        if(!RitualBodyCalibration.Calibrated){float h=RitualBodyCalibration.Height(viewer.transform,rig);if(!RitualBodyCalibration.CanMeasure(viewer.transform,rig)||Mathf.Abs(h-stableHeight)>.025f){stableSince=Time.unscaledTime;stableHeight=h;}}
        var direction=Vector3.ProjectOnPlane(viewer.transform.position-guide.position,Vector3.up);if(direction.sqrMagnitude>.01f)guide.rotation=Quaternion.RotateTowards(guide.rotation,Quaternion.LookRotation(direction),100*Time.deltaTime);
        if(IsComplete)return;
        bool down=RitualXRInput.AnyPrimaryPressed();if(down&&!wasButton)Advance();wasButton=down;
        if(!panel.gameObject.activeSelf)return;
        if(step==OrientationStep.LookAround&&Time.unscaledTime-began>1.5f&&Quaternion.Angle(startLook,viewer.transform.rotation)>20)Advance();
        if(step==OrientationStep.VirtualBody&&Time.unscaledTime-began>1.5f&&hands&&Vector3.Dot(viewer.transform.forward,Vector3.down)>.35f&&Vector3.Distance(hands.leftController.position,leftStart)>.08f&&Vector3.Distance(hands.rightController.position,rightStart)>.08f)Advance();
    }
}
