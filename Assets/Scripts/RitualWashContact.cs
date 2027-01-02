using UnityEngine;
using UnityEngine.XR;
using System.Collections;
using TMPro;

public partial class RitualWashPreview
{
    readonly RitualWashGesture gesture=new RitualWashGesture();
    public bool PlayerWashStarted => gesture.Entered;
    public bool WashingStarted => gesture.Entered;
    public const float EntryHoldSeconds=RitualWashGesture.EntryDuration, ExitGraceSeconds=RitualWashGesture.ExitGrace;
    public float PlayerDrySeconds => gesture.DrySeconds;
    public float PlayerWashSeconds => gesture.WashSeconds;
    public float InteractionProgress => Stage=="PlayerWashing"
        ? (gesture.Entered ? gesture.WashSeconds/RitualWashGesture.WashDuration : PlayerHold/EntryHoldSeconds)
        : Stage=="PlayerDrying" ? PlayerDrySeconds/RitualWashGesture.DryDuration : 0f;
    public int HapticRequests { get; private set; }
    public int HapticSent { get; private set; }
    public int HelpLevel { get; private set; }
    public bool HintVisible => ui && ui.gameObject.activeSelf;
    public Vector3 WipePoint => wipePoint;
    Transform ui;
    TMP_Text prompt;
    bool leftArmed, rightArmed, hostContact, advanced;
    RitualHaptics.WashHand leftFeel,rightFeel;
    AudioSource washingAudio,dryingAudio;
    const float WashingVolume=.36f, DryingVolume=.33f;
    bool Invited => (Stage=="PlayerWashing" || Stage=="PlayerDrying") && !PlayerSkipped && !gesture.Dried;

    static bool NewDecline(XRNode side, ref bool armed)
    {
        if (!RitualXRInput.TryGreetingDecline(side, out bool down))
        {
            armed = false;
            return false;
        }
        bool edge = armed && down;
        armed = !down;
        return edge;
    }


    [ContextMenu("Phase 6.2/Skip current wash invitation")]
    public void SkipByFacilitator() => Decline("Facilitator");

    void Decline(string source)
    {
        if (!Invited) return;
        SkipSource=source;
        PlayerSkipped=true;
        gesture.Pause();
        ClearHelp();
        Debug.Log($"[WashPreview] source={source} stage={Stage} water={PlayerWashSeconds:F2} towel={PlayerDrySeconds:F2}",this);
    }

    void ClearHelp()
    {
        idle=0;
        HelpLevel=0;
        if (ui) ui.gameObject.SetActive(false);
    }

    void Help(float dt,bool active)
    {
        if (active) { ClearHelp(); return; }
        idle+=dt;
        int level=idle>=15 ? 3 : idle>=10 ? 2 : idle>=5 ? 1 : 0;
        if (level!=HelpLevel)
        {
            HelpLevel=level;
            Debug.Log($"[WashPreview] {Stage} help={level} idle={idle:F1}",this);
        }
        if (level>=2) advanced=true;
        if (level<3 || HintVisible) return;
        if (!ui) MakeUI();
        prompt.text=drying ? "Rub either hand on the towel." : "Move both hands in the water.";
        ui.gameObject.SetActive(true);
    }

    Material washText;
    void OnDestroy()
    {
        if(washText) Destroy(washText);
    }

    void MakeUI()
    {
        var go=new GameObject("WashInstructions");
        go.transform.SetParent(transform,false);
        var canvas=go.AddComponent<Canvas>();
        canvas.renderMode=RenderMode.WorldSpace;
        var rect=go.GetComponent<RectTransform>();
        rect.sizeDelta=new Vector2(490,64);
        canvas.sortingOrder=110;
        var back=go.AddComponent<UnityEngine.UI.Image>();
        back.raycastTarget=false;
        back.color=new Color(.025f,.035f,.07f,.86f);
        back.material=Resources.Load<Material>("UI/RitualProgressOverlay");
        rect.localScale=Vector3.one*.001f;
        ui=rect;
        var text=new GameObject("Text");
        text.transform.SetParent(rect,false);
        prompt=text.AddComponent<TextMeshProUGUI>();
        prompt.rectTransform.sizeDelta=rect.sizeDelta;
        prompt.fontSize=26;
        var overlay=Resources.Load<Material>("UI/WashTextOverlay");
        if(overlay && prompt.fontSharedMaterial)
        {
            washText=new Material(prompt.fontSharedMaterial);
            washText.shader=overlay.shader;
            washText.renderQueue=overlay.renderQueue;
            prompt.fontSharedMaterial=washText;
        }
        prompt.alignment=TextAlignmentOptions.Center;
        prompt.raycastTarget=false;
    }

    void Feel(ref RitualHaptics.WashHand hand,bool left,bool tracked,Vector3 palm,Vector3 visible,bool hit,float dt)
    {
        if (!tracked) { hand=default; return; }
        // Match the lip's 150 mm radius and the rendered hand's 35 mm collision pad.
        var p=opening.Space.Props.basin.InverseTransformPoint(visible);
        float dr=Mathf.Abs(Mathf.Sqrt(p.x*p.x+p.z*p.z)-.15f);
        bool edge=!drying && lip && p.y>=.04f && p.y<=.142f &&
            Mathf.Pow(Mathf.Max(0,dr-.009f),2)+Mathf.Pow(Mathf.Max(0,p.y-.10f),2)<=.041f*.041f &&
            Vector3.Distance(palm,visible)<.095f;
        var cue=hand.Sample(Time.unscaledTime,dt,palm,!drying && hit,edge,drying && towelReady && hit,
            drying,left ? gesture.LeftMoving : gesture.RightMoving,out float strength);
        if (cue==RitualHaptics.Cue.None) return;
        HapticRequests++;
        if (RitualHaptics.Pulse(left,cue,strength)) HapticSent++;
    }

    static AudioSource CreateContactLoop(string resource, Transform emitter)
    {
        var clip = Resources.Load<AudioClip>("Interaction/" + resource);
        if (!clip) return null;
        var source = RitualHostMotion.CreateMovementAudio(emitter, resource + "Audio", 0f);
        source.clip = clip;
        source.loop = true;
        return source;
    }

    static void UpdateContactLoop(AudioSource source, bool inContact, float volume)
    {
        if (!source) return;
        if (inContact && !source.isPlaying)
        {
            source.volume = 0f;
            source.Play();
        }

        float fadeSeconds = inContact ? .075f : .11f;
        source.volume = Mathf.MoveTowards(source.volume, inContact ? volume : 0f,
            Time.unscaledDeltaTime * volume / fadeSeconds);
        if (!inContact && source.volume <= 0f && source.isPlaying) source.Stop();
    }

    void StopContactAudio()
    {
        if (washingAudio) washingAudio.Stop();
        if (dryingAudio) dryingAudio.Stop();
    }

    static bool Tracked(XRNode side)=>RitualXRInput.IsTracked(side);

    void LateUpdate()
    {
        if (!player || !LeftGoal || Stage=="WaitingForGreeting" || Stage=="Blocked" || Stage=="Complete") return;
        var eye=player.controlledCamera;
        bool valid=!RitualWatchAgain.SuppressInput && Tracked(XRNode.Head) && eye;
        if (Stage=="Conversation2" && valid)
        {
            var toward=GazeTarget.position + Vector3.up*.06f - eye.position;
            exchange.Sample(Mathf.Min(Time.deltaTime,.1f),true,Vector3.Angle(eye.forward,toward));
            GazeSeconds=exchange.GazeSeconds;
            AttentionObserved|=GazeSeconds>=.45f;
        }
        UpdateDrape();
        SetGoals();
        if (hostHands) UpdateDemonstration();
        if (Invited)
        {
            bool left=NewDecline(XRNode.LeftHand,ref leftArmed);
            bool right=NewDecline(XRNode.RightHand,ref rightArmed);
            if (left || right) Decline("Player");
#if ENABLE_INPUT_SYSTEM
            if (UnityEngine.InputSystem.Keyboard.current?.f8Key.wasPressedThisFrame==true) SkipByFacilitator();
#endif
            if (Invited)
            {
#if UNITY_EDITOR
                if (!editorHandInput)
#endif
                SampleControllers(valid);
            }
        }
        if (lip && !drying && valid)
        {
            KeepSleeveClear(true, ref guestL, ref posedL);
            KeepSleeveClear(false, ref guestR, ref posedR);
        }
        if (HintVisible && eye)
        {
            ui.position=eye.position+eye.forward*.92f+eye.up*.215f;
            ui.rotation=eye.rotation;
        }
        if (ownsBasin)
            opening.BasinAdvance=Mathf.MoveTowards(opening.BasinAdvance,Invited && advanced ? .032f : 0f,Time.deltaTime*.05f);
        bool moving=(hostHands && hostContact) || (Invited && gesture.Progressed && valid);
        UpdateContactLoop(washingAudio,moving && !drying,WashingVolume);
        UpdateContactLoop(dryingAudio,moving && drying && towelReady,DryingVolume);
    }

    Vector3 TrackedPalm(bool left)
    {
        var t=left ? hands.LeftTarget : hands.RightTarget;
        return t.position+RitualPropGrip.TrackedPalmOffset(player.playerAnimator,left,t);
    }

    void SampleControllers(bool valid)
    {
        bool left=valid && hands.TracksLeftWrist && Tracked(XRNode.LeftHand);
        bool right=valid && hands.TracksRightWrist && Tracked(XRNode.RightHand);
        if ((drying ? !left && !right : !left || !right) || (drying && !towelReady))
        {
            gesture.Pause();
            leftFeel=rightFeel=default;
            if (ui) ui.gameObject.SetActive(false);
            return;
        }
        Vector3 l=left ? TrackedPalm(true) : default, r=right ? TrackedPalm(false) : default;
        guestHands.position=left && right ? (l+r)*.5f : left ? l : r;
        SamplePalms(Time.deltaTime,left,right,l,r,RitualPropGrip.Center(player.playerAnimator,true),
            RitualPropGrip.Center(player.playerAnimator,false));
    }

    public void EvaluatePlayerHands(float dt,bool tracked,Vector3 trackedLeft,Vector3 trackedRight,
        Vector3 visibleLeft,Vector3 visibleRight)
    {
        if (!Invited || !tracked) { gesture.Pause(); return; }
        SamplePalms(dt,true,true,trackedLeft,trackedRight,visibleLeft,visibleRight);
    }

    void SamplePalms(float dt,bool left,bool right,Vector3 l,Vector3 r,Vector3 visibleL,Vector3 visibleR)
    {
        bool Touch(Vector3 palm, Vector3 visible) => drying
            ? towelReady && AtTowel(palm) && AtTowel(visible)
            : ContainsPlayerHand(palm) && ContainsPlayerHand(visible);
        bool hitL=left && Touch(l,visibleL), hitR=right && Touch(r,visibleR);
        float entry=gesture.EntrySeconds;
        gesture.Sample(dt,drying,hitL,hitR,l,r);
        PlayerHold=gesture.EntrySeconds;
        Help(Mathf.Min(.1f,dt),gesture.Progressed || PlayerHold>entry);
        Feel(ref leftFeel,true,left,l,visibleL,hitL,dt);
        Feel(ref rightFeel,false,right,r,visibleR,hitR,dt);
    }

    // Basin base, water, wash anchor and lip are at 0, 72, 85 and 100 mm.
    // Include the palm pad, while rejecting hovering over the rim.
    public static bool InBasinVolume(Bounds basin, Vector3 point)
    {
        Vector3 d=point-basin.center;
        float radius=Mathf.Max(.01f,Mathf.Min(basin.extents.x,basin.extents.z)-.047f);
        return d.x*d.x+d.z*d.z<=radius*radius && point.y>=basin.max.y-.038f && point.y<=basin.max.y+.020f;
    }
    public bool ContainsPlayerHand(Vector3 p) =>
        InBasinVolume(new Bounds(BasinCenter()-Vector3.up*.0425f,new Vector3(.32f,.085f,.32f)),p);

    void SetGoals()
    {
        Vector3 center=drying ? wipePoint : BasinCenter();
        Vector3 side=drying ? drape.forward*.043f : RitualArrivalPlacement.SeatRight(player)*.064f;
        LeftGoal.position=center-side;
        RightGoal.position=center+side;
    }

    // Follow the elbow and wrist but keep the hem vertical under forearm twist.
    void UpdateDrape()
    {
        if (!drape) return;
        bool carrying = !opening.Space.Props.BasinDocked && opening.Space.Props.basin.gameObject.activeInHierarchy;
        drape.gameObject.SetActive(carrying);
        if (!carrying) return;
        var axis = wrist.position - elbow.position;
        var flat = Vector3.ProjectOnPlane(axis,Vector3.up);
        var facing = flat.sqrMagnitude > .001f ? flat.normalized : opening.female.forward;
        // A slight pitch seats the fold on a sloping sleeve without swinging the hem into the basin.
        float pitch = Mathf.Clamp(Mathf.Atan2(axis.y,flat.magnitude)*Mathf.Rad2Deg,-14f,14f);
        // Clear the cuff at the fold and let the hem fall outside the tunic.
        var fold=Quaternion.LookRotation(-facing)*Quaternion.Euler(pitch,0,0);
        drape.SetPositionAndRotation(elbow.position+axis*.52f+fold*new Vector3(.009f,.019f,0),
            fold*Quaternion.Euler(0,0,7f));
        wipePoint = drape.position + drape.right * .083f - drape.up * .157f;
        if (drying) cloth.position = wipePoint;
    }

    bool AtTowel(Vector3 palm)
    {
        var offset = Quaternion.Inverse(drape.rotation) * (palm - wipePoint);
        return Mathf.Abs(offset.x) < .043f && Mathf.Abs(offset.y) < .084f && Mathf.Abs(offset.z) < .106f;
    }


    RitualPoseLimb guestL, guestR;
    bool posedL, posedR;

    // Bend the elbow out over the rim while preserving the tracked wrist pose.
    void KeepSleeveClear(bool left, ref RitualPoseLimb arm, ref bool posed)
    {
        if (!(left ? hands.TracksLeftWrist : hands.TracksRightWrist)) return;
        var body=player.playerAnimator;
        var hand=body.GetBoneTransform(left?HumanBodyBones.LeftHand:HumanBodyBones.RightHand);
        var delta=hand.position-BasinCenter();
        float near=1f-Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.15f,.29f,delta.magnitude));
        if (near<=0f) return;
        if (arm==null) arm=new RitualPoseLimb(body,
            left?HumanBodyBones.LeftUpperArm:HumanBodyBones.RightUpperArm,
            left?HumanBodyBones.LeftLowerArm:HumanBodyBones.RightLowerArm,
            left?HumanBodyBones.LeftHand:HumanBodyBones.RightHand,Vector3.down);
        arm.Pole=RitualArrivalPlacement.SeatRight(player)*(left?-1f:1f)-Vector3.up*.21f;
        arm.Capture();
        arm.Pin(near);
        posed=true;
    }

    RitualPoseLimb armL,armR;
    bool corrected;
    void Update()
    {
        if (posedL) guestL.Restore();
        if (posedR) guestR.Restore();
        posedL=posedR=false;
        if (!corrected) return;
        armL.Restore();
        armR.Restore();
        corrected=false;
    }

    Vector3 startL,startR,liftL,liftR;
    float phaseTime;
    IEnumerator Demonstrate()
    {
        SetStage("HostWashing");
        startL=RitualPropGrip.Center(opening.maleVisible,true);
        startR=RitualPropGrip.Center(opening.maleVisible,false);
        armL=new RitualPoseLimb(opening.maleVisible,HumanBodyBones.LeftUpperArm,HumanBodyBones.LeftLowerArm,
            HumanBodyBones.LeftHand,-opening.male.right-Vector3.up*.25f);
        armR=new RitualPoseLimb(opening.maleVisible,HumanBodyBones.RightUpperArm,HumanBodyBones.RightLowerArm,
            HumanBodyBones.RightHand,opening.male.right-Vector3.up*.25f);
        hostHands=true;
        maleIK.enableIK=true;
        phaseTime=Time.time;
        while (HostWashSeconds<3f)
        {
            if (Time.time-phaseTime>10f) { Block("Host water reach "+HostHandError); yield break; }
            yield return null;
        }
        SetStage("HostDrying");
        phaseTime=Time.time;
        startL=RitualPropGrip.Center(opening.maleVisible,true);
        startR=RitualPropGrip.Center(opening.maleVisible,false);
        liftL=startL+Vector3.up*.14f-opening.male.forward*.06f;
        liftR=startR+Vector3.up*.14f-opening.male.forward*.06f;
        yield return new WaitForSeconds(.45f);
        yield return PresentTowel();
        while (HostDrySeconds<2f)
        {
            if (Time.time-phaseTime>10f) { Block("Host towel reach "+HostHandError); yield break; }
            yield return null;
        }
        hostHands=hostContact=false;
        Release(maleIK);
        yield return new WaitForSeconds(.38f);
        yield return StowTowel();
    }

    void UpdateDemonstration()
    {
        float t=Time.time-phaseTime;
        var body=opening.maleVisible;
        bool washing=Stage=="HostWashing";
        Vector3 l,r;
        if (washing)
        {
            float amount=Mathf.SmoothStep(0,1,t/.85f);
            var lift=Vector3.up*(Mathf.Sin(Mathf.PI*amount)*.20f);
            var sweep=opening.male.forward*(.024f*Mathf.Sin(t*5f));
            var side=opening.male.right*.061f;
            l=Vector3.Lerp(startL,BasinCenter()-side+sweep,amount)+lift;
            r=Vector3.Lerp(startR,BasinCenter()+side-sweep,amount)+lift;
        }
        else
        {
            float u=Mathf.SmoothStep(0,1,t/.41f);
            float approach=Mathf.SmoothStep(0,1,(t-1.10f)/.92f);
            var rub=Vector3.up*(.028f*Mathf.Sin(t*7f));
            var side=drape.forward*.042f;
            l=Vector3.Lerp(Vector3.Lerp(startL,liftL,u),wipePoint-side+rub,approach);
            r=Vector3.Lerp(Vector3.Lerp(startR,liftR,u),wipePoint+side-rub,approach);
        }
        var direction=Vector3.ProjectOnPlane(BasinCenter()-opening.male.position,Vector3.up).normalized;
        void Pose(bool left, Transform target, Vector3 goal)
        {
            var hand=body.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            var index=body.GetBoneTransform(left ? HumanBodyBones.LeftIndexProximal : HumanBodyBones.RightIndexProximal);
            var little=body.GetBoneTransform(left ? HumanBodyBones.LeftLittleProximal : HumanBodyBones.RightLittleProximal);
            var norm=Vector3.Cross(index.position-hand.position,little.position-hand.position)*(left?1:-1);
            var finger=RitualPropGrip.Center(body,left)-hand.position;
            var basis=Quaternion.Inverse(Quaternion.LookRotation(finger,norm))*hand.rotation;
            var rotation=Quaternion.LookRotation(direction-Vector3.up*.78f, Vector3.down)*basis;
            if (!washing)
            {
                var outwards=drape.right;
                var dryFacing=Quaternion.LookRotation(Vector3.up*.7f+direction*.75f,-outwards)*basis;
                rotation=Quaternion.Slerp(rotation,dryFacing,Mathf.SmoothStep(0,1,(t-.78f)/1.20f));
            }
            target.SetPositionAndRotation(goal-rotation*(Quaternion.Inverse(hand.rotation)*finger),rotation);
            maleIK.SetHandTarget(left,target,true,0);
            var arm=left ? armL : armR;
            arm.Capture();
            arm.Reach(target.position,rotation,washing ? Mathf.SmoothStep(0,1,t/.5f) : 1f);
            corrected=true;
        }
        Pose(true,hostL,l);
        Pose(false,hostR,r);

        var a=RitualPropGrip.Center(body,true);
        var b=RitualPropGrip.Center(body,false);
        HostHandError=Mathf.Max(Vector3.Distance(a,l),Vector3.Distance(b,r));
        hostContact=washing ? t>=.85f && ContainsPlayerHand(a) && ContainsPlayerHand(b)
            : t>=2.02f && towelReady && AtTowel(a) && AtTowel(b);
        if (!hostContact) return;
        if (washing) HostWashSeconds+=Time.deltaTime;
        else HostDrySeconds+=Time.deltaTime;
    }

    // Only the rendered guest hands collide with this temporary hollow bowl.
    // Restore the authored broad collider as soon as the offer is withdrawn.
    BoxCollider basinBox;
    Vector3 boxSize, boxCenter;
    Transform lip;
    RitualHandContact guestContact;
    void BeginWaterContact()
    {
        var basin=opening.Space.Props.basin;
        basinBox=basin.GetComponent<BoxCollider>();
        if (!basinBox) return;
        guestContact=hands.GetComponent<RitualHandContact>();
        if (guestContact) guestContact.WashBasin=basin;
        boxSize=basinBox.size;
        boxCenter=basinBox.center;
        basinBox.center=Vector3.up*.0115f;
        basinBox.size=new Vector3(.32f,.023f,.32f);
        lip=new GameObject("BasinRimContact").transform;
        lip.SetParent(basin,false);
        for (int i=0;i<16;i++)
        {
            var edge=new GameObject("Rim");
            edge.layer=basin.gameObject.layer;
            edge.transform.SetParent(lip,false);
            var q=Quaternion.Euler(0,22.5f*i,0);
            edge.transform.localRotation=q;
            edge.transform.localPosition=q*new Vector3(0,.0615f,.15f);
            edge.AddComponent<BoxCollider>().size=new Vector3(.060f,.077f,.018f);
        }
    }

    void EndWaterContact()
    {
        if (guestContact) guestContact.WashBasin=null;
        guestContact=null;
        if (lip) { lip.gameObject.SetActive(false); Destroy(lip.gameObject); lip=null; }
        if (!basinBox) return;
        basinBox.center=boxCenter;
        basinBox.size=boxSize;
        basinBox=null;
    }
}
