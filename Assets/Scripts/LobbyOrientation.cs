using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Comfort;
using Step = LobbyMirrorFlow.Step;

public sealed class LobbyOrientation : MonoBehaviour
{
    public Camera viewer;
    public Transform rig, guide;
    public LobbyRolePanelProximity rolePanel;
    public LobbyPlayerBody playerBody;
    [Tooltip("Optional tracked palm anchors. Defaults to courtyard controllers.")]
    public Transform leftPalm, rightPalm;
    public bool IsComplete { get; private set; }
    public bool Started { get; private set; }
    public bool CanChoose => Started && !chosen && rolePanel && rolePanel.IsVisible &&
                             RitualXRInput.IsTracked(XRNode.Head);
    public readonly LobbyMirrorFlow Flow = new LobbyMirrorFlow();
    RectTransform panel;
    TMP_Text title, body, nextLabel;
    Button next;
    SelectPanel select;
    LobbyGuideBehavior host;
    LobbySocialCoordinator social;
    LobbyPlanarMirror mirror;
    Transform Eye => viewer.transform;
    bool chosen, wasButton, confirmed, retry, hintShown, trackedBefore;
    bool insideTouchArea;
    float touchWait;
    float stable, stableHeight, outside, idle;
    Vector3 idleOrigin, previousEye, previousRig, approachOrigin, approachTarget, lookOrigin;
    bool measuringApproach;

    void Start()
    {
        // Keep peripheral vision during courtyard movement. The entry fade
        // has its own canvas and the ritual uses a separate rig.
        var vignette = viewer.GetComponentInChildren<TunnelingVignetteController>(true);
        if (vignette && vignette.transform != viewer.transform)
            vignette.gameObject.SetActive(false);

        RitualBodyCalibration.RequestFloor(rig);
        panel = LobbyOrientationPanel.Create(transform, viewer, out title, out body, out next, out nextLabel);
        next.onClick.AddListener(Advance);
        var badge = panel.Find("SpeakerBadge");
        if (badge) badge.gameObject.SetActive(false);
        panel.localScale = Vector3.one * .001f;
        panel.gameObject.SetActive(false);
        var patrol = guide.GetComponent<LobbyShortPatrol>();
        if (patrol) patrol.enabled = false;
        host = guide.GetComponent<LobbyGuideBehavior>();
        social = FindFirstObjectByType<LobbySocialCoordinator>();
        if (social)
        {
            if (!leftPalm) leftPalm = social.leftController;
            if (!rightPalm) rightPalm = social.rightController;
        }
        mirror = FindFirstObjectByType<LobbyPlanarMirror>();
        select = rolePanel.GetComponentInChildren<SelectPanel>(true);
        LobbyOrientationPanel.StyleRolePanel(select);
        rolePanel.SetAvailable(false, false);
        if (host) host.viewer = Eye;
    }

    void Place()
    {
        var flat = Vector3.ProjectOnPlane(Eye.forward, Vector3.up).normalized;
        if (flat.sqrMagnitude < .01f) flat = Vector3.ProjectOnPlane(rig.forward, Vector3.up).normalized;
        if (flat.sqrMagnitude < .01f) flat = Vector3.forward;
        Transform target = chosen ? panel : rolePanel.transform;
        float range = 1.15f;
        if (IsComplete && mirror && Flow.Stage >= Step.AwaitTouch)
            range = Mathf.Clamp(Vector3.Dot(Eye.position - mirror.Center, mirror.Front) - .08f, .22f, 1.15f);
        if (chosen) panel.localScale = Vector3.one * (.001f * range / 1.15f);
        float drop = IsComplete ? .46f * range / 1.15f : chosen ? .32f : .14f;
        target.SetPositionAndRotation(Eye.position + flat * range - Vector3.up * drop, Quaternion.LookRotation(flat));
        outside = 0;
    }

    void Show(string heading, string message, string action = null)
    {
        title.text = heading;
        body.text = message;
        nextLabel.text = action ?? "";
        next.gameObject.SetActive(action != null);
        panel.gameObject.SetActive(true);
        Place();
    }

    public void ChooseRole(Gender gender)
    {
        if (!CanChoose) return;
        RitualSession.SelectRole(gender);
        chosen = true;
        rolePanel.SetAvailable(false, false);
        wasButton = RitualXRInput.AnyPrimaryPressed();
        Show("Standing height", "Stand upright and look ahead. Hold still, then confirm.", "Confirm standing height");
        next.interactable = false;
    }

    public void Advance()
    {
        if (!chosen || !panel.gameObject.activeInHierarchy || !RitualXRInput.IsTracked(XRNode.Head)) return;
        if (IsComplete)
        {
            if (Flow.CanConfirm && next.isActiveAndEnabled && next.interactable) confirmed = true;
            return;
        }
        if (stable < .6f || Mathf.Abs(RitualBodyCalibration.Height(Eye, rig) - stableHeight) > .025f ||
            !RitualBodyCalibration.CaptureStanding(Eye, rig)) return;
        IsComplete = true;
        panel.gameObject.SetActive(false);
        idleOrigin = previousEye = Eye.position;
    }

    void Update()
    {
        bool tracked = RitualXRInput.IsTracked(XRNode.Head);
        if (IsComplete)
        {
            UpdateMirror(tracked);
            return;
        }
        if (!Started && tracked)
        {
            Started = true;
            rolePanel.SetAvailable(true, false);
            Place();
        }
        if (!Started) return;
        if (chosen)
        {
            float h = RitualBodyCalibration.Height(Eye, rig);
            bool valid = tracked && RitualBodyCalibration.CanMeasure(Eye, rig);
            if (!valid || Time.deltaTime > .25f || Mathf.Abs(h - stableHeight) > .025f)
            { stable = 0; stableHeight = h; }
            else stable += Time.deltaTime;
            next.interactable = stable >= .6f;
            body.text = !tracked ? "Head tracking lost. Check your headset and try again." :
                !valid ? "Check floor tracking and stand upright to try again." :
                next.interactable ? $"Standing eye height: {h * 100f:F0} cm. Confirm when ready." :
                $"Standing eye height: {h * 100f:F0} cm. Hold still.";
            bool down = RitualXRInput.AnyPrimaryPressed();
            if (down && !wasButton) Advance();
            wasButton = down;
        }
        var offset = (chosen ? panel.position : rolePanel.transform.position) - Eye.position;
        bool hidden = Vector3.Angle(Eye.forward, offset) > 65 || offset.magnitude > 2 || offset.magnitude < .45f;
        outside = hidden ? outside + Time.deltaTime : 0;
        if (tracked && outside > .85f && Mathf.Abs(Eye.forward.y) < .75f) Place();
    }

    // Compare the player's travel to a fixed guide position. Guide motion alone never qualifies.
    bool Approached(bool eligible)
    {
        if (!eligible) { measuringApproach = false; return false; }
        if (!measuringApproach)
        {
            approachOrigin = Eye.position;
            approachTarget = guide.position;
            measuringApproach = true;
        }
        float before = Vector3.ProjectOnPlane(approachTarget - approachOrigin, Vector3.up).magnitude;
        float now = Vector3.ProjectOnPlane(approachTarget - Eye.position, Vector3.up).magnitude;
        float mirrorBefore = Vector3.ProjectOnPlane(mirror.Center - approachOrigin, Vector3.up).magnitude;
        float mirrorNow = Vector3.ProjectOnPlane(mirror.Center - Eye.position, Vector3.up).magnitude;
        // Following the guide to the glass often shortens both distances.
        if (now > before || mirrorBefore - mirrorNow > before - now)
        {
            approachOrigin = Eye.position;
            return false;
        }
        return LobbyMirrorFlow.IsApproach(before, now, mirrorBefore - mirrorNow);
    }

    void UpdateMirror(bool tracked)
    {
        if (!mirror || !mirror.mirrorSurface || Flow.Stage == Step.Loading) return;
        float dt = Time.deltaTime;
        bool valid = tracked && trackedBefore && (Eye.position - previousEye).sqrMagnitude < .36f &&
                     (!social || social.LastClearFrame != Time.frameCount);
        previousEye = Eye.position;
        trackedBefore = tracked;
        bool busy = social && social.Owner && !social.Owner.guide;
        var s = mirror.ReadPlayer(Eye, leftPalm, rightPalm, playerBody ? playerBody.animator : null);
        s.valid = valid && !busy && RitualSession.HasSelection && RitualBodyCalibration.Calibrated;
        var face = host && host.Head ? host.Head.position : guide.position + Vector3.up * 1.5f;
        float angle = Vector3.Angle(Eye.forward, face - Eye.position);
        bool visible = !host || host.Unobstructed;
        if (angle <= 22 && visible) s.seesMirror = false;
        if (Flow.Stage != Step.Observe || angle >= 32) lookOrigin = Eye.forward;
        s.facingGuide = visible && angle <= 22 && !s.seesMirror && Vector3.Angle(lookOrigin, Eye.forward) >= 9;
        s.rigAdvance = Vector3.Dot(previousRig - rig.position, mirror.Front);
        previousRig = rig.position;
        s.awayFromGuide = angle >= 32;
        s.guideReady = host && host.isActiveAndEnabled && visible && host.ReadyToShow;
        s.approached = Approached(s.valid && visible && s.nearby && Flow.Stage == Step.Observe);
        s.confirm = confirmed;
        confirmed = false;
        var old = Flow.Stage;
        Flow.Tick(dt, s);
        if (host) host.Direct(mirror, Flow, s.valid && visible, angle <= 22, s.nearby);
        mirror.Present(Flow, dt);
        mirror.TouchFeedback(Flow,s.valid && s.nearby && dt>0f && dt<=.25f);
        if (Flow.Stage == Step.Loading)
        {
            panel.gameObject.SetActive(false);
            if (!RitualSession.HasSelection || !RitualBodyCalibration.Calibrated || !select ||
                !Application.CanStreamedLevelBeLoaded(select.DestinationScenePath)) LoadProblem(true);
            else RitualEntryFade.Load(select.DestinationScenePath, viewer, LoadProblem);
            return;
        }
        if (old != Flow.Stage || busy || !valid || Vector3.Distance(Eye.position, idleOrigin) > .35f)
        {
            idleOrigin = Eye.position;
            idle = 0;
            if (hintShown || Flow.Stage != Step.Open) panel.gameObject.SetActive(false);
            hintShown = false;
            if (Flow.Stage != Step.Open) retry = false;
        }
        if (Flow.Stage == Step.Open)
        {
            if (panel.gameObject.activeSelf)
            {
                var offset = panel.position - Eye.position;
                outside = Vector3.Angle(Eye.forward, offset) > 65 ? outside + dt : 0;
                if (outside > .85f || offset.magnitude < .20f || offset.magnitude > 1.65f ||
                    Vector3.Dot(panel.position - mirror.Center, mirror.Front) < .04f) Place();
            }
            if (Flow.CanConfirm && !panel.gameObject.activeSelf)
                Show(retry ? "Unable to load the ritual" : "The way is open",
                     "Move forward in VR or select below. Stay in your play area.", retry ? "Try again" : "Enter ritual");
            return;
        }
        if (s.valid && s.nearby && Flow.Stage == Step.AwaitTouch)
        {
            if (old != Flow.Stage || !insideTouchArea) touchWait = 0;
            insideTouchArea = true;
            touchWait += dt;
            if (touchWait >= 12 && touchWait < 18 && !hintShown)
            {
                Show("The jade mirror", "Reach out and touch the reflection with either hand when ready.");
                hintShown = true;
            }
            if (touchWait >= 18 && hintShown) panel.gameObject.SetActive(false);
            return;
        }
        insideTouchArea = false;
        if (!s.valid || s.nearby || (host && host.Teaching))
        {
            if (hintShown) panel.gameObject.SetActive(false);
            hintShown = false;
            idle = 0;
            return;
        }
        if (hintShown)
        {
            if ((idle += dt) > 21) panel.gameObject.SetActive(false);
            return;
        }
        idle += dt;
        if (idle >= 15)
        {
            Show("Explore the courtyard", "Use the move control to explore. Look for the guide beside the jade mirror.");
            hintShown = true;
        }
    }

    void LoadProblem(bool canRetry)
    {
        if (!this) return;
        if (canRetry) { retry = true; Flow.Retry(); }
        else Show("The ritual is still loading", "Please wait for the scene to open.");
    }
}
