using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR;

// Diagnostic scene only. Observes tracked hands; never moves them or advances the ritual.
public sealed class ShoulderReachPreview : MonoBehaviour
{
    public FemaleHandTrackingPreview hands;
    public Animator playerAnimator;
    public Transform leftGoal, rightGoal;
    public Renderer leftMarker, rightMarker;
    public Material waitingMaterial, readyMaterial, completeMaterial;
    public TMP_Text status;
    public float radius = 0.13f;
    public float requiredHold = 1.0f;
    public UnityEvent onReached = new UnityEvent();
    public bool LeftReady { get; private set; }
    public bool RightReady { get; private set; }
    public bool Completed { get; private set; }
    public float HeldTime { get; private set; }
    private Transform leftWrist, rightWrist;
    private void Start()
    {
        if (!hands || !playerAnimator || !leftGoal || !rightGoal)
        { Debug.LogError("[ShoulderReach] Required references missing.",this); enabled=false; return; }
        leftWrist=playerAnimator.GetBoneTransform(HumanBodyBones.LeftHand);
        rightWrist=playerAnimator.GetBoneTransform(HumanBodyBones.RightHand);
        ResetAttempt();
    }
    private static bool Tracked(XRNode side)=>RitualXRInput.IsTracked(side);
    private void LateUpdate()
    {
        if(RitualWatchAgain.SuppressInput)return;
        bool valid=Tracked(XRNode.LeftHand) && Tracked(XRNode.RightHand) &&
            hands.TracksLeftWrist && hands.TracksRightWrist && hands.LeftTarget && hands.RightTarget;
        Evaluate(Time.deltaTime,valid,
            hands.LeftTarget?hands.LeftTarget.position:Vector3.zero,
            hands.RightTarget?hands.RightTarget.position:Vector3.zero,
            leftWrist?leftWrist.position:Vector3.zero,rightWrist?rightWrist.position:Vector3.zero);
    }
    public void Evaluate(float dt,bool tracked,Vector3 leftTracked,Vector3 rightTracked,Vector3 leftVisible,Vector3 rightVisible)
    {
        if (Completed) return;
        LeftReady=tracked && Vector3.Distance(leftTracked,leftGoal.position)<=radius && Vector3.Distance(leftVisible,leftGoal.position)<=radius;
        RightReady=tracked && Vector3.Distance(rightTracked,rightGoal.position)<=radius && Vector3.Distance(rightVisible,rightGoal.position)<=radius;
        HeldTime=LeftReady && RightReady?HeldTime+Mathf.Max(0,dt):0;
        if (HeldTime>=requiredHold)
        {
            Completed=true;
            Debug.Log("[ShoulderReach] Both hands held in place; diagnostic complete (ritual not advanced).");
            onReached.Invoke();
        }
        RenderFeedback();
    }
    public void ResetAttempt()
    {
        Completed=false;HeldTime=0;LeftReady=false;RightReady=false;RenderFeedback();
    }
    private void RenderFeedback()
    {
        if(leftMarker)leftMarker.sharedMaterial=Completed?completeMaterial:LeftReady?readyMaterial:waitingMaterial;
        if(rightMarker)rightMarker.sharedMaterial=Completed?completeMaterial:RightReady?readyMaterial:waitingMaterial;
        if(status)status.text=Completed?"Hands in place":LeftReady && RightReady?"Hold briefly...":"Place both hands\nnear the shoulder markers";
    }
}
