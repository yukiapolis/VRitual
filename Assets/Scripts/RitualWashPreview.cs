using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.XR;
using TMPro;

[DefaultExecutionOrder(100)]
public class RitualWashPreview : MonoBehaviour
{
    public RitualOpeningPreview opening;
    public RitualGreetingPreview greeting;
    public string Stage { get; private set; }="WaitingForGreeting";
    public string Failure { get; private set; }
    public float GazeSeconds { get; private set; }
    public float PlayerHold { get; private set; }
    public float HostWashSeconds { get; private set; }
    public float HostDrySeconds { get; private set; }
    public float HostHandError { get; private set; }
    public bool PlayerWashed { get; private set; }
    public bool PlayerSkipped { get; private set; }
    public int ReminderCount { get; private set; }
    public int CompletionCount { get; private set; }
    public Transform GazeTarget { get; private set; }
    public Transform LeftGoal { get; private set; }
    public Transform RightGoal { get; private set; }
#if UNITY_EDITOR
    [System.NonSerialized] public bool editorHandInput;
#endif
    PlayerController player;FemaleHandTrackingPreview hands;Animator activeHost;UniversalIKController activeIK,maleIK,femaleIK;
    Transform lookTarget,hostL,hostR,towelTarget,cloth,clothParent;Vector3 clothPos,clothScale;Quaternion clothRot;TMP_Text prompt;RitualDelayedHint hint;Transform ui;AudioSource hiss;bool maleMode;RitualConversationAttention attention;bool hostHands,drying,ringVisible;LineRenderer ring;float contactTimer;float outsideSeconds,dryStarted;bool washCommitted,stowing,drySmoothCaptured;float dryPreviousSmooth;Vector3 towelPickup,towelDisplayCenter,dryClothInitialScale,dryClothTargetScale;
    public bool PlayerWashStarted => washCommitted;
    const float PlayerWashDuration = 3f, TowelApproachDuration = .9f, PlayerDryContactDuration = 1.9f;
    const float MaxDryAttemptTime = 6f;
    bool ownsBasin;
    AudioSource washingAudio, dryingAudio;
    const float WashingVolume = .36f, DryingVolume = .33f;
    float playerWashElapsed, playerDryElapsed, playerDryContact, playerDryOutOfReach;
    bool playerWashReady, playerHandsPaused;
    public float InteractionProgress => Stage == "PlayerWashing"
        ? (washCommitted ? Mathf.Clamp01(playerWashElapsed / PlayerWashDuration) : Mathf.Clamp01(PlayerHold / EntryHoldSeconds))
        : Stage == "PlayerDrying" ? Mathf.Clamp01(playerDryContact / PlayerDryContactDuration) : 0f;
    public bool WashingStarted=>washCommitted;
    public const float EntryHoldSeconds=.5f,ExitGraceSeconds=.25f;
    void SetStage(string s){if(hint)hint.Clear();Stage=s;Debug.Log("[WashPreview] "+s,this);}
    void Block(string s)
    {
        Failure = s;
        StopContactAudio();
        SetStage("Blocked");
        hostHands = ringVisible = false;
        if (cloth && clothParent && (drying || stowing)) EndDry();
        stowing = false;
        Release(maleIK);
        if (ownsBasin)
        {
            opening.SetBasinCarried(false);
            ownsBasin = false;
        }
        if (opening && opening.female)
        {
            var agent = opening.female.GetComponent<NavMeshAgent>();
            if (agent && agent.isOnNavMesh)
            {
                agent.isStopped = true;
                agent.ResetPath();
            }
            Bool("Walk", false);
        }
        Debug.LogError("[WashPreview] " + s, this);
    }
    IEnumerator Start(){if(!opening || !opening.Space) yield break;player=FindFirstObjectByType<PlayerController>();if(!player){Block("Missing player");yield break;}maleMode=RitualSession.SelectedGender==Gender.Male;hands=player.playerAnimator.GetComponent<FemaleHandTrackingPreview>();maleIK=opening.maleVisible.GetComponent<UniversalIKController>();femaleIK=opening.femaleVisible.GetComponent<UniversalIKController>();activeHost=maleMode?opening.maleVisible:opening.femaleVisible;activeIK=activeHost.GetComponent<UniversalIKController>();lookTarget=Target("Conversation2HostLook");hostL=Target("HostWashLeft");hostR=Target("HostWashRight");LeftGoal=Target("PlayerWashLeft");RightGoal=Target("PlayerWashRight");towelTarget=Target("TowelWipeTarget");cloth=opening.Space.Props.towel;if(!cloth||!hands||!opening.reminderClip){Block("Missing existing towel, hand tracking or reminder audio");yield break;}MakeUI();
        washingAudio = CreateContactLoop("BasinHandWash", opening.Space.Props.basin);
        dryingAudio = CreateContactLoop("TowelHandDry", cloth);
        while(greeting.Stage!="Complete"){if(greeting.Failure!=null){Block("Greeting failed");yield break;}yield return null;}
        GazeTarget=activeHost.GetBoneTransform(HumanBodyBones.Head);if(!GazeTarget){Block("Missing visible host gaze target");yield break;}attention=gameObject.AddComponent<RitualConversationAttention>();if(!attention.Begin(opening,player)){Block("Missing conversation host setup");yield break;}hiss=attention.Reminder;SetStage("Conversation2");while(GazeSeconds<RitualAttentionState.RequiredSeconds)yield return null;attention.End();attention=null;Show("");
        SetStage("CollectBasin");
        Seat(opening.female, false);
        if (maleMode) yield return new WaitForSeconds(1.2f);
        yield return Move(opening.BasinTablePosition);
        if (Failure != null) yield break;
        yield return opening.TransferBasin(true);
        if (!opening.BasinPickupSucceeded)
        {
            Block("Female host could not grip the basin at the table");
            yield break;
        }
        ownsBasin = true;
        var hostForward=Vector3.ProjectOnPlane(opening.male.forward,Vector3.up).normalized;var hostBasinPoint=opening.male.position+hostForward*.38f;yield return Move(opening.Space.Anchor("ServeHost").position);if(Failure!=null)yield break;yield return Face(hostBasinPoint);SetStage("HostWashing");hostHands=true;float limit=Time.time+12;while(HostWashSeconds<3){if(Time.time>limit){Block("Male host hands cannot reach basin: "+HostHandError);yield break;}yield return null;}
        SetStage("HostDrying");BeginDry();limit=Time.time+10;while(HostDrySeconds<2){if(Time.time>limit){Block("Host towel contact cannot complete: "+contactTimer);yield break;}yield return null;}yield return StowTowel();hostHands=false;Release(maleIK);
        if(maleMode){SetStage("PlayerApproach");var p=RitualArrivalPlacement.SeatPosition(player);var dir=Vector3.ProjectOnPlane((opening.maleSeat.position+opening.femaleSeat.position)*.5f-p,Vector3.up).normalized;var playerBasinPoint=p+dir*.40f;yield return Move(opening.Space.ServePlayer.position);if(Failure!=null)yield break;yield return Face(playerBasinPoint);yield return PlayerWashAndDry();if(Failure!=null)yield break;}
        else{PlayerSkipped=true;Debug.Log("[WashPreview] Female participant skips own washing");}
        SetStage("ReturnBasin");
        yield return Move(opening.BasinTablePosition);
        if (Failure != null) yield break;
        yield return opening.TransferBasin(false);
        ownsBasin = false;
        CompletionCount++;
        SetStage("Complete");
    }
    IEnumerator PlayerWashAndDry()
    {
        PlayerHold = outsideSeconds = playerWashElapsed = playerDryElapsed = playerDryContact = playerDryOutOfReach = 0f;
        ringVisible = true;
        SetStage("PlayerWashing");
        Show("Should I hold both hands over the basin?");
        while (PlayerHold < EntryHoldSeconds) yield return null;

        washCommitted = true;
        ringVisible = false;
        Show("");
        while (playerWashElapsed < PlayerWashDuration) yield return null;

        for (int attempt = 0; attempt < 2; attempt++)
        {
            SetStage("PlayerDrying");
            playerHandsPaused = playerWashReady = false;
            playerDryElapsed = playerDryOutOfReach = outsideSeconds = 0f;
            ringVisible = false;
            BeginDry();
            while (playerDryContact < PlayerDryContactDuration && playerDryElapsed < MaxDryAttemptTime)
                yield return null;

            float lastHandError = contactTimer;
            yield return StowTowel();
            if (playerDryContact >= PlayerDryContactDuration)
            {
                PlayerWashed = true;
                ringVisible = false;
                Show("");
                yield break;
            }
            if (attempt > 0)
            {
                Block("Host could not finish drying the participant's hands: " + lastHandError);
                yield break;
            }
            SetStage("RepositionForPlayerDrying");
            if (hint) hint.ShowImmediate("Stay seated while the host adjusts her position.");
            yield return RepositionForDrying();
            if (Failure != null) yield break;
        }
    }

    IEnumerator RepositionForDrying()
    {
        var actor = opening.female;
        var agent = actor.GetComponent<NavMeshAgent>();
        if (!agent || !agent.isOnNavMesh) yield break;
        var left = RitualPropGrip.Center(player.playerAnimator, true);
        var right = RitualPropGrip.Center(player.playerAnimator, false);
        var midpoint = (left + right) * .5f;
        var step = Vector3.ClampMagnitude(Vector3.ProjectOnPlane(midpoint - actor.position, Vector3.up), .16f);
        var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
        var path = new NavMeshPath();
        if (NavMesh.SamplePosition(actor.position + step, out var hit, .10f, filter)
            && Vector3.Distance(actor.position, hit.position) >= .06f
            && NavMesh.CalculatePath(actor.position, hit.position, filter, path)
            && path.status == NavMeshPathStatus.PathComplete)
        {
            yield return Move(hit.position);
            if (Failure != null) yield break;
        }
        if (Vector3.ProjectOnPlane(midpoint - actor.position, Vector3.up).sqrMagnitude > .0001f)
            yield return Face(midpoint);
    }
    IEnumerator Move(Vector3 p){var agent=opening.female.GetComponent<NavMeshAgent>();NavMeshHit h;var path=new NavMeshPath();if(!NavMesh.SamplePosition(p,out h,.35f,NavMesh.AllAreas)||!NavMesh.CalculatePath(opening.female.position,h.position,NavMesh.AllAreas,path)||path.status!=NavMeshPathStatus.PathComplete){Block("Female host has no washing route");yield break;}agent.enabled=true;agent.isStopped=false;agent.SetPath(path);Bool("Walk",true);float deadline=Time.time+25;while(agent.pathPending||agent.remainingDistance>.08f){if(Time.time>deadline){Block("Female washing route timed out");yield break;}yield return null;}agent.isStopped=true;agent.ResetPath();Bool("Walk",false);}
    IEnumerator Face(Vector3 p) => RitualHostMotion.TurnTowards(opening.female, p - opening.female.position);
    void Bool(string name,bool v){foreach(var a in opening.female.GetComponentsInChildren<Animator>(true))foreach(var p in a.parameters)if(p.name==name&&p.type==AnimatorControllerParameterType.Bool){a.SetBool(name,v);break;}}
    void Seat(Transform host,bool sit){Bool("SitDown",sit);if(!sit){Bool("DunXia",false);Bool("Sit",false);}}
    Vector3 BasinCenter() => opening.Space.Props.WashCenter.position;
    void BeginDry(){
        clothParent=cloth.parent;clothPos=cloth.localPosition;clothRot=cloth.localRotation;clothScale=cloth.localScale;
        dryPreviousSmooth=femaleIK.ikSmoothDuration;drySmoothCaptured=true;femaleIK.SetSmoothDuration(Mathf.Min(dryPreviousSmooth,.08f));opening.BasinRightHandFree=true;drying=true;dryStarted=Time.time;contactTimer=0;towelPickup=cloth.Find("Grip").position;towelDisplayCenter=towelPickup;cloth.SetParent(opening.femaleVisible.GetBoneTransform(HumanBodyBones.RightHand),true);dryClothInitialScale=cloth.localScale;dryClothTargetScale=dryClothInitialScale;var rs=cloth.GetComponentsInChildren<Renderer>();if(rs.Length>0){var b=rs.FirstBounds();var max=Mathf.Max(b.size.x,Mathf.Max(b.size.y,b.size.z));if(max>.23f)dryClothTargetScale*=.23f/max;}cloth.gameObject.SetActive(true);}
    void EndDry(){if(drySmoothCaptured){femaleIK.SetSmoothDuration(dryPreviousSmooth);drySmoothCaptured=false;}drying=false;opening.BasinRightHandFree=false;femaleIK.SetHandTarget(false,null,false,0);cloth.SetParent(clothParent,false);cloth.localPosition=clothPos;cloth.localRotation=clothRot;cloth.localScale=clothScale;}
    Bounds BasinBounds()
    {
        // Geometry, ring and hand tests all follow the same live basin. Exclude towel,
        // effects and renderer bounds, which can extend well beyond the water surface.
        var basin = opening.Space.Props.basin;
        var top = BasinCenter();
        float bottom = basin.Find("BaseContact").position.y;
        float diameter = Vector3.Distance(basin.Find("GripLeft").position,basin.Find("GripRight").position);
        float height = Mathf.Max(.001f,top.y-bottom);
        return new Bounds(top-Vector3.up*(height*.5f),new Vector3(diameter,height,diameter));
    }
    // Broad elliptical volume above the actual bowl rim, in metres, independent of two precise markers.
    public static bool InBasinVolume(Bounds basin,Vector3 point)
    {
        float x=Mathf.Clamp(basin.extents.x+.06f,.20f,.34f),z=Mathf.Clamp(basin.extents.z+.06f,.20f,.34f);
        var d=point-basin.center;
        return d.x*d.x/(x*x)+d.z*d.z/(z*z)<=1f&&point.y>=basin.max.y-.10f&&point.y<=basin.max.y+.24f;
    }
    public bool ContainsPlayerHand(Vector3 point)=>InBasinVolume(BasinBounds(),point);
    public void EvaluatePlayerHands(float dt,bool tracked,Vector3 trackedLeft,Vector3 trackedRight,Vector3 visibleLeft,Vector3 visibleRight)
    {
        bool washing = Stage == "PlayerWashing";
        bool dryingHands = Stage == "PlayerDrying";
        if (!washing && !dryingHands) return;
        var bounds = BasinBounds();
        // The wrist targets remain valid even if seated arm IK clips the visible reach.
        // Do not count a parked visual hand when the controller has moved away.
        bool OverWater(Vector3 physical,Vector3 visible) => InBasinVolume(bounds,physical) ||
            ((physical-visible).sqrMagnitude <= .01f && InBasinVolume(bounds,visible));
        playerWashReady = tracked && OverWater(trackedLeft,visibleLeft) && OverWater(trackedRight,visibleRight);
        dt = Mathf.Max(0, dt);
        outsideSeconds = playerWashReady ? 0f : outsideSeconds + dt;
        if (!washCommitted)
        {
            if (playerWashReady) PlayerHold += dt;
            else if (outsideSeconds > ExitGraceSeconds) PlayerHold = 0f;
            return;
        }

        bool paused = outsideSeconds > ExitGraceSeconds;
        if (paused != playerHandsPaused)
        {
            playerHandsPaused = paused;
            playerDryOutOfReach = 0f;
            ringVisible = paused;
            if (hint) hint.Request(paused ? "Should I bring my hands back over the basin?" : "");
        }

        if (washing && playerWashReady) playerWashElapsed += dt;
    }
    IEnumerator StowTowel()
    {
        drying=false;stowing=true;var from=cloth.position;var rotation=cloth.rotation;float t=0;
        while(t<.5f){t+=Time.deltaTime;float a=Mathf.SmoothStep(0,1,t/.5f);var destination=clothParent.TransformPoint(clothPos);cloth.position=Vector3.Lerp(from,destination,a);cloth.rotation=Quaternion.Slerp(rotation,clothParent.rotation*clothRot,a);towelTarget.position=cloth.position;femaleIK.SetHandTarget(false,towelTarget,true,0);yield return null;}
        EndDry();stowing=false;
    }
    Vector3 ComfortableDryPoint(Vector3 point)
    {
        var center=BasinCenter();var flat=Vector3.ClampMagnitude(Vector3.ProjectOnPlane(point-center,Vector3.up),.27f);
        return center+flat+Vector3.up*Mathf.Clamp(point.y-center.y,.015f,.24f);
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
    void LateUpdate(){if(!player)return;if(ui){ui.position=player.controlledCamera.position+player.controlledCamera.forward*.65f-player.controlledCamera.up*.03f;ui.rotation=player.controlledCamera.rotation;}
        if(Stage=="Conversation2"){attention.Tick(Tracked(XRNode.Head),player.controlledCamera.position,player.controlledCamera.forward);GazeSeconds=attention.State.GazeSeconds;ReminderCount=attention.ReminderCount;}
        var center=BasinCenter();
        var playerRight=RitualArrivalPlacement.SeatRight(player);float height=.015f;LeftGoal.position=center-playerRight*.075f+Vector3.up*height;RightGoal.position=center+playerRight*.075f+Vector3.up*height;
        if(hostHands){var right=opening.male.right;float y=Stage=="HostDrying"?.13f:.015f;var wave=Stage=="HostWashing"?Mathf.Sin(Time.time*3)*.018f:0;hostL.position=center-right*.07f+Vector3.up*(y+wave);hostR.position=center+right*.07f+Vector3.up*(y-wave);maleIK.enableIK=true;maleIK.SetHandTarget(true,hostL,true,0);maleIK.SetHandTarget(false,hostR,true,0);HostHandError=Mathf.Max(Vector3.Distance(opening.maleVisible.GetBoneTransform(HumanBodyBones.LeftHand).position,hostL.position),Vector3.Distance(opening.maleVisible.GetBoneTransform(HumanBodyBones.RightHand).position,hostR.position));if(Stage=="HostWashing")HostWashSeconds=HostHandError<.14f?HostWashSeconds+Time.deltaTime:0;}
        if ((Stage == "PlayerWashing" || Stage == "PlayerDrying") && !RitualWatchAgain.SuppressInput)
        {
#if UNITY_EDITOR
            if (!editorHandInput)
#endif
            EvaluatePlayerHands(Time.deltaTime, Tracked(XRNode.LeftHand) && Tracked(XRNode.RightHand)
                && hands.TracksLeftWrist && hands.TracksRightWrist,
                hands.LeftTarget ? hands.LeftTarget.position + RitualPropGrip.TrackedPalmOffset(player.playerAnimator,true,hands.LeftTarget) : Vector3.zero,
                hands.RightTarget ? hands.RightTarget.position + RitualPropGrip.TrackedPalmOffset(player.playerAnimator,false,hands.RightTarget) : Vector3.zero,
                RitualPropGrip.Center(player.playerAnimator, true), RitualPropGrip.Center(player.playerAnimator, false));
        }
        bool washingHost = Stage == "HostWashing" && hostHands && HostWashSeconds > 0f;
        bool washingPlayer = Stage == "PlayerWashing" && washCommitted && playerWashReady
            && !RitualWatchAgain.SuppressInput;
        UpdateContactLoop(washingAudio, washingHost || washingPlayer, WashingVolume);

        bool towelContact = false;
        bool dryingHost = Stage == "HostDrying";
        bool dryingPlayer = Stage == "PlayerDrying" && playerWashReady && !RitualWatchAgain.SuppressInput;
        if(drying && (dryingHost || dryingPlayer)){var recipient=dryingHost?opening.maleVisible:player.playerAnimator;
            float elapsed=dryingHost ? Time.time-dryStarted : (playerDryElapsed += Time.deltaTime);
            var leftPalm=RitualPropGrip.Center(recipient,true);var rightPalm=RitualPropGrip.Center(recipient,false);
            var midpoint=(leftPalm+rightPalm)*.5f;
            var presentation=midpoint+Vector3.up*.10f;
            var wipe=Vector3.Lerp(leftPalm,rightPalm,.5f+.4f*Mathf.Sin((elapsed-.9f)*3))+Vector3.up*.025f;
            towelTarget.position=elapsed<.45f?Vector3.Lerp(towelPickup,presentation,Mathf.SmoothStep(0,1,elapsed/.45f)):elapsed<.9f?Vector3.Lerp(presentation,wipe,Mathf.SmoothStep(0,1,(elapsed-.45f)/.45f)):wipe;towelTarget.position=RitualPropGrip.WristForGrip(opening.femaleVisible,false,towelTarget.position);femaleIK.SetHandTarget(false,towelTarget,true,0);var wrist=opening.femaleVisible.GetBoneTransform(HumanBodyBones.RightHand);cloth.localScale=Vector3.Lerp(dryClothInitialScale,dryClothTargetScale,Mathf.SmoothStep(0,1,elapsed/.65f));var desiredCloth=RitualPropGrip.Center(opening.femaleVisible,false)+Vector3.down*.025f;
            towelDisplayCenter=Vector3.Lerp(towelPickup,desiredCloth,Mathf.SmoothStep(0,1,elapsed/.65f));
            cloth.position+=towelDisplayCenter-cloth.Find("DryContact").position;
            float error = Vector3.Distance(wrist.position, towelTarget.position);
            towelContact = elapsed >= TowelApproachDuration && error < .16f && (!dryingHost || HostHandError < .14f);
            if (dryingHost) HostDrySeconds = towelContact ? HostDrySeconds + Time.deltaTime : 0f;
            else if (elapsed >= TowelApproachDuration)
            {
                if (towelContact)
                {
                    playerDryContact += Time.deltaTime;
                    if (playerDryOutOfReach >= 2f && hint)
                        hint.Clear();
                    playerDryOutOfReach = 0f;
                }
                else
                {
                    bool needsCue = playerDryOutOfReach < 2f;
                    playerDryOutOfReach += Time.deltaTime;
                    if (needsCue && playerDryOutOfReach >= 2f && hint)
                        hint.ShowImmediate("Should I move my hands closer together over the middle of the basin?");
                }
            }
            contactTimer=error;
        }
        UpdateContactLoop(dryingAudio, towelContact, DryingVolume);
        if(ring){ring.gameObject.SetActive(ringVisible);if(ringVisible){var basinBounds=BasinBounds();ring.transform.position=new Vector3(basinBounds.center.x,basinBounds.max.y+.04f,basinBounds.center.z);for(int i=0;i<48;i++){float a=i*Mathf.PI*2/48;ring.SetPosition(i,new Vector3(Mathf.Cos(a)*Mathf.Clamp(basinBounds.extents.x+.06f,.20f,.34f),0,Mathf.Sin(a)*Mathf.Clamp(basinBounds.extents.z+.06f,.20f,.34f)));}}}}
    void MakeUI(){var go=new GameObject("WashInstructions");go.transform.SetParent(transform,false);var canvas=go.AddComponent<Canvas>();canvas.renderMode=RenderMode.WorldSpace;var rect=go.GetComponent<RectTransform>();rect.sizeDelta=new Vector2(650,140);rect.localScale=Vector3.one*.001f;ui=rect;var text=new GameObject("Text");text.transform.SetParent(rect,false);prompt=text.AddComponent<TextMeshProUGUI>();prompt.rectTransform.sizeDelta=new Vector2(650,140);prompt.fontSize=28;prompt.alignment=TextAlignmentOptions.Center;prompt.raycastTarget=false;hint=text.AddComponent<RitualDelayedHint>();hint.Bind(prompt);Show("");var ringGO=new GameObject("BasinHandCue");ringGO.transform.SetParent(transform,false);ring=ringGO.AddComponent<LineRenderer>();ring.useWorldSpace=false;ring.positionCount=48;ring.loop=true;ring.widthMultiplier=.008f;ring.material=new Material(Shader.Find("Unlit/Color"));ring.material.color=Color.cyan;ringGO.SetActive(false);}
    void Show(string text){if(hint)hint.Request(text);}
    Transform Target(string name){var t=new GameObject(name).transform;t.SetParent(transform,false);return t;}
    static void Release(UniversalIKController c){if(c){c.SetHandTarget(true,null,false,0);c.SetHandTarget(false,null,false,0);}}
    void OnDisable(){StopContactAudio();if(cloth&&clothParent&&(drying||stowing)){EndDry();stowing=false;}if(attention)attention.End();if(maleIK)Release(maleIK);if(hiss)hiss.Stop();if(ui)ui.gameObject.SetActive(false);if(ring)ring.gameObject.SetActive(false);}
}
