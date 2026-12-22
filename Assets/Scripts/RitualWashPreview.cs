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
    Transform lookTarget,hostL,hostR,cloth,drape,elbow,wrist;Vector3 wipePoint;TMP_Text prompt;RitualDelayedHint hint;Transform ui;AudioSource hiss;bool maleMode;RitualConversationAttention attention;bool hostHands,drying,ringVisible;LineRenderer ring;float contactTimer;float outsideSeconds,dryStarted;bool washCommitted,stowing;
    public bool PlayerWashStarted => washCommitted;
    const float PlayerWashDuration = 3f, TowelApproachDuration = .9f, PlayerDryContactDuration = 1.9f;

    bool ownsBasin;
    AudioSource washingAudio, dryingAudio;
    const float WashingVolume = .36f, DryingVolume = .33f;
    float playerWashElapsed, playerDryContact, playerDryOutOfReach;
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
        if (opening && (drying || stowing)) EndDry();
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
    IEnumerator Start(){if(!opening || !opening.Space) yield break;player=FindFirstObjectByType<PlayerController>();if(!player){Block("Missing player");yield break;}maleMode=RitualSession.SelectedGender==Gender.Male;hands=player.playerAnimator.GetComponent<FemaleHandTrackingPreview>();maleIK=opening.maleVisible.GetComponent<UniversalIKController>();femaleIK=opening.femaleVisible.GetComponent<UniversalIKController>();activeHost=maleMode?opening.maleVisible:opening.femaleVisible;activeIK=activeHost.GetComponent<UniversalIKController>();lookTarget=Target("Conversation2HostLook");hostL=Target("HostWashLeft");hostR=Target("HostWashRight");LeftGoal=Target("PlayerWashLeft");RightGoal=Target("PlayerWashRight");cloth=opening.Space.Props.towel;if(!cloth||!hands||!opening.reminderClip){Block("Missing existing towel, hand tracking or reminder audio");yield break;}MakeUI();
        washingAudio = CreateContactLoop("BasinHandWash", opening.Space.Props.basin);
        var prefab = Resources.Load<GameObject>("Interaction/ForearmTowel");
        if (!prefab) { Block("Missing forearm towel"); yield break; }
        elbow = opening.femaleVisible.GetBoneTransform(HumanBodyBones.LeftLowerArm);
        wrist = opening.femaleVisible.GetBoneTransform(HumanBodyBones.LeftHand);
        drape = Instantiate(prefab).transform;
        drape.SetParent(elbow,true);
        drape.gameObject.SetActive(false);
        cloth.gameObject.SetActive(false);
        dryingAudio = CreateContactLoop("TowelHandDry", drape);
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
        UpdateDrape();
        var hostForward=Vector3.ProjectOnPlane(opening.male.forward,Vector3.up).normalized;var hostBasinPoint=opening.male.position+hostForward*.38f;yield return Move(opening.Space.HostServicePoint);if(Failure!=null)yield break;yield return Face(hostBasinPoint);SetStage("HostWashing");hostHands=true;float limit=Time.time+12;while(HostWashSeconds<3){if(Time.time>limit){Block("Male host hands cannot reach basin: "+HostHandError);yield break;}yield return null;}
        SetStage("HostDrying");BeginDry();limit=Time.time+10;while(HostDrySeconds<2){if(Time.time>limit){Block("Host towel contact cannot complete: "+contactTimer);yield break;}yield return null;}yield return StowTowel();hostHands=false;Release(maleIK);
        if(maleMode){SetStage("PlayerApproach");var p=RitualArrivalPlacement.SeatPosition(player);var dir=Vector3.ProjectOnPlane((opening.maleSeat.position+opening.femaleSeat.position)*.5f-p,Vector3.up).normalized;var playerBasinPoint=p+dir*.40f;yield return Move(opening.Space.ServePlayer.position);if(Failure!=null)yield break;yield return Face(playerBasinPoint);yield return PlayerWashAndDry();if(Failure!=null)yield break;}
        else{PlayerSkipped=true;Debug.Log("[WashPreview] Female participant skips own washing");}
        SetStage("ReturnBasin");
        yield return Move(opening.BasinTablePosition);
        if (Failure != null) yield break;
        yield return opening.TransferBasin(false);
        ownsBasin = false;
        drape.gameObject.SetActive(false);
        CompletionCount++;
        SetStage("Complete");
    }
    IEnumerator PlayerWashAndDry()
    {
        PlayerHold = outsideSeconds = playerWashElapsed = playerDryContact = playerDryOutOfReach = 0f;
        ringVisible = true;
        SetStage("PlayerWashing");
        Show("Should I hold both hands over the basin?");
        while (PlayerHold < EntryHoldSeconds) yield return null;

        washCommitted = true;
        ringVisible = false;
        Show("");
        while (playerWashElapsed < PlayerWashDuration) yield return null;

        SetStage("PlayerDrying");
        playerHandsPaused = playerWashReady = false;
        ringVisible = false;
        BeginDry();
        Show("Should I dry both hands on the towel hanging from her arm?");
        while (playerDryContact < PlayerDryContactDuration) yield return null;
        Show("");
        yield return StowTowel();
        PlayerWashed = true;
    }

    IEnumerator Move(Vector3 p) =>
        RitualNavigationClearance.MoveSafe(opening, opening.female, p, Block, () => Failure != null);
    IEnumerator Face(Vector3 p) => RitualHostMotion.TurnTowards(opening.female, p - opening.female.position);
    void Bool(string name,bool v){foreach(var a in opening.female.GetComponentsInChildren<Animator>(true))foreach(var p in a.parameters)if(p.name==name&&p.type==AnimatorControllerParameterType.Bool){a.SetBool(name,v);break;}}
    void Seat(Transform host,bool sit){Bool("SitDown",sit);if(!sit){Bool("DunXia",false);Bool("Sit",false);}RitualNavigationClearance.SetSeatedPriority(host,sit);}
    Vector3 BasinCenter() => opening.Space.Props.WashCenter.position;
    void BeginDry()
    {
        drying = true;
        dryStarted = Time.time;
        contactTimer = 0;
    }
    void EndDry()
    {
        drying = false;
        opening.TowelOffer = 0;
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
        drape.SetPositionAndRotation(elbow.position + axis * .52f,
            Quaternion.LookRotation(-facing) * Quaternion.Euler(pitch,0,0));
        wipePoint = drape.position - drape.right * .056f - drape.up * .215f;
        if (drying) cloth.position = wipePoint;
    }

    bool AtTowel(Vector3 palm)
    {
        var offset = Quaternion.Inverse(drape.rotation) * (palm - wipePoint);
        return Mathf.Abs(offset.x) < .105f && Mathf.Abs(offset.y) < .095f && Mathf.Abs(offset.z) < .12f;
    }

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
        if (dryingHands)
        {
            playerWashReady = tracked && drape && AtTowel(trackedLeft) && AtTowel(trackedRight);
            return;
        }
        if (!washing) return;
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
        drying = false;
        stowing = true;
        yield return RitualTableTransfer.Blend(.55f, weight => opening.TowelOffer = 1f - weight);
        EndDry();
        stowing = false;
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
        if (drying) opening.TowelOffer = Mathf.SmoothStep(0,1,(Time.time-dryStarted)/TowelApproachDuration);
        UpdateDrape();
        if (Stage == "PlayerDrying" && drape)
        {
            LeftGoal.position = wipePoint - playerRight * .045f;
            RightGoal.position = wipePoint + playerRight * .045f;
        }
        if(hostHands && Stage == "HostDrying" && drying)
        {
            var side = opening.male.right * .045f;
            var rub = Vector3.up * (.032f * Mathf.Sin((Time.time-dryStarted)*7f));
            hostL.position = RitualPropGrip.WristForGrip(opening.maleVisible,true,wipePoint-side+rub);
            hostR.position = RitualPropGrip.WristForGrip(opening.maleVisible,false,wipePoint+side-rub);
            maleIK.SetHandTarget(true,hostL,true,0);
            maleIK.SetHandTarget(false,hostR,true,0);
            HostHandError = Mathf.Max(Vector3.Distance(RitualPropGrip.Center(opening.maleVisible,true),wipePoint-side+rub),
                Vector3.Distance(RitualPropGrip.Center(opening.maleVisible,false),wipePoint+side-rub));
        }
        else if(hostHands){var right=opening.male.right;float y=.015f;var wave=Stage=="HostWashing"?Mathf.Sin(Time.time*3)*.018f:0;hostL.position=center-right*.07f+Vector3.up*(y+wave);hostR.position=center+right*.07f+Vector3.up*(y-wave);maleIK.enableIK=true;maleIK.SetHandTarget(true,hostL,true,0);maleIK.SetHandTarget(false,hostR,true,0);HostHandError=Mathf.Max(Vector3.Distance(opening.maleVisible.GetBoneTransform(HumanBodyBones.LeftHand).position,hostL.position),Vector3.Distance(opening.maleVisible.GetBoneTransform(HumanBodyBones.RightHand).position,hostR.position));if(Stage=="HostWashing")HostWashSeconds=HostHandError<.14f?HostWashSeconds+Time.deltaTime:0;}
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
        bool dryingPlayer = Stage == "PlayerDrying" && !RitualWatchAgain.SuppressInput;
        if (drying && (dryingHost || dryingPlayer))
        {
            float elapsed = Time.time - dryStarted;
            contactTimer = HostHandError;
            towelContact = elapsed >= TowelApproachDuration && (dryingHost
                ? AtTowel(RitualPropGrip.Center(opening.maleVisible,true)) && AtTowel(RitualPropGrip.Center(opening.maleVisible,false))
                : playerWashReady);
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
                        hint.ShowImmediate("Should I touch the hanging towel with both hands?");
                }
            }

        }
        UpdateContactLoop(dryingAudio, towelContact, DryingVolume);
        if(ring){ring.gameObject.SetActive(ringVisible);if(ringVisible){var basinBounds=BasinBounds();ring.transform.position=new Vector3(basinBounds.center.x,basinBounds.max.y+.04f,basinBounds.center.z);for(int i=0;i<48;i++){float a=i*Mathf.PI*2/48;ring.SetPosition(i,new Vector3(Mathf.Cos(a)*Mathf.Clamp(basinBounds.extents.x+.06f,.20f,.34f),0,Mathf.Sin(a)*Mathf.Clamp(basinBounds.extents.z+.06f,.20f,.34f)));}}}}
    void MakeUI(){var go=new GameObject("WashInstructions");go.transform.SetParent(transform,false);var canvas=go.AddComponent<Canvas>();canvas.renderMode=RenderMode.WorldSpace;var rect=go.GetComponent<RectTransform>();rect.sizeDelta=new Vector2(650,140);rect.localScale=Vector3.one*.001f;ui=rect;var text=new GameObject("Text");text.transform.SetParent(rect,false);prompt=text.AddComponent<TextMeshProUGUI>();prompt.rectTransform.sizeDelta=new Vector2(650,140);prompt.fontSize=28;prompt.alignment=TextAlignmentOptions.Center;prompt.raycastTarget=false;hint=text.AddComponent<RitualDelayedHint>();hint.Bind(prompt);Show("");var ringGO=new GameObject("BasinHandCue");ringGO.transform.SetParent(transform,false);ring=ringGO.AddComponent<LineRenderer>();ring.useWorldSpace=false;ring.positionCount=48;ring.loop=true;ring.widthMultiplier=.008f;ring.material=new Material(Shader.Find("Unlit/Color"));ring.material.color=Color.cyan;ringGO.SetActive(false);}
    void Show(string text){if(hint)hint.Request(text);}
    Transform Target(string name){var t=new GameObject(name).transform;t.SetParent(transform,false);return t;}
    static void Release(UniversalIKController c){if(c){c.SetHandTarget(true,null,false,0);c.SetHandTarget(false,null,false,0);}}
    void OnDisable(){if(drape)drape.gameObject.SetActive(false);StopContactAudio();if(opening&&(drying||stowing)){EndDry();stowing=false;}if(attention)attention.End();if(maleIK)Release(maleIK);if(hiss)hiss.Stop();if(ui)ui.gameObject.SetActive(false);if(ring)ring.gameObject.SetActive(false);}
}
