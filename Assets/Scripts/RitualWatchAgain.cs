using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Short scene-only NPC demonstrations. Nothing is written to disk.
[DefaultExecutionOrder(320)]
public sealed class RitualWatchAgain : MonoBehaviour
{
    const int Width=320, Height=180, Fps=6, Limit=64;
    enum Shot { None, Seat, Look, Invite, Shoulder, Basin, Dry, Food, SelfFeed, Offer, Sip, Lower, CupHandoff }
    sealed class Clip
    {
        public readonly List<RenderTexture> frames=new List<RenderTexture>();
        public int voiceFrame=-1;
        public void Clear()
        {
            foreach(var frame in frames){frame.Release();Object.Destroy(frame);}
            frames.Clear();voiceFrame=-1;
        }
    }
    readonly Dictionary<Shot,Clip> clips=new Dictionary<Shot,Clip>();
    static RitualWatchAgain owner;
    public static bool Playing => owner && owner.playing;
    public static bool SuppressInput => Playing || (owner && Time.unscaledTime<owner.resumeAt);
    RitualOpeningPreview opening;
    RitualGreetingPreview greeting;
    RitualFarewellPreview farewell;
    RitualWashPreview wash;
    RitualHostMealPreview meal;
    RitualDrinkPreview drink;
    RitualFinalConversationPreview finalTalk;
    Camera viewer, recorder;
    RectTransform panel;
    Button button;
    TMP_Text label, caption;
    RawImage picture;
    AudioSource sound;
    Shot cue,lastCapture;
    string gate="", instruction="", lastGateCaptured=null;
    float entered, nextFrame, began, resumeAt;
    bool playing, playedVoice;

    void Start()
    {
        opening=GetComponent<RitualOpeningPreview>();
        greeting=GetComponent<RitualGreetingPreview>();
        farewell=GetComponentInChildren<RitualFarewellPreview>();
        wash=GetComponent<RitualWashPreview>();
        meal=GetComponent<RitualHostMealPreview>();
        drink=GetComponent<RitualDrinkPreview>();
        finalTalk=GetComponent<RitualFinalConversationPreview>();
        var player=FindFirstObjectByType<PlayerController>();
        if(!opening||!player||!player.controlledCamera){enabled=false;return;}
        viewer=player.controlledCamera.GetComponent<Camera>();
        if(!viewer){enabled=false;return;}
        owner=this;
        var go=new GameObject("NPC demonstration camera");
        go.transform.SetParent(transform,false);
        recorder=go.AddComponent<Camera>();recorder.enabled=false;
        recorder.stereoTargetEye=StereoTargetEyeMask.None;
        recorder.cullingMask=viewer.cullingMask & ~(1<<5);
        recorder.nearClipPlane=.06f;recorder.farClipPlane=25;
        recorder.fieldOfView=44;recorder.aspect=(float)Width/Height;
        recorder.allowHDR=false;recorder.allowMSAA=false;
        sound=go.AddComponent<AudioSource>();sound.playOnAwake=false;sound.spatialBlend=0;
        TMP_Text title;
        panel=RitualOrientationPanel.Create(transform,viewer,out title,out caption,out button,out label);
        panel.name="WatchAgain";panel.localScale=Vector3.one*.00065f;
        title.gameObject.SetActive(false);caption.raycastTarget=false;
        var screen=new GameObject("NPC demonstration",typeof(RectTransform),typeof(RawImage));
        screen.transform.SetParent(panel,false);picture=screen.GetComponent<RawImage>();picture.raycastTarget=false;
        picture.rectTransform.sizeDelta=new Vector2(640,360);
        picture.rectTransform.anchoredPosition=new Vector2(0,68);
        caption.fontSize=25;caption.rectTransform.sizeDelta=new Vector2(790,70);
        caption.rectTransform.anchoredPosition=new Vector2(0,-145);
        button.onClick.AddListener(Toggle);panel.gameObject.SetActive(false);
    }
    void LateUpdate()
    {
        if(!viewer)return;
        SelectGate(out string key,out Shot shot,out string hint);
        if(key!=gate)
        {
            Close();gate=key;cue=shot;instruction=hint;entered=Time.unscaledTime;
            panel.gameObject.SetActive(false);
        }
        if(!playing)Capture();
        if(gate=="" || !clips.TryGetValue(cue,out var clip) || clip.frames.Count==0)return;
        float delay=cue==Shot.Look?5f:0f;
        bool mealResponse = gate == "AwaitPlayerResponse";
        bool canShow = mealResponse ? meal.response && meal.response.CanOfferMealReplay
            : Time.unscaledTime - entered >= delay;
        if(!panel.gameObject.activeSelf && canShow)ShowButton();
        if(!playing)return;
        int index=(int)((Time.unscaledTime-began)*Fps);
        if(index>=clip.frames.Count){Close();ShowButton();return;}
        picture.texture=clip.frames[index];
        if(!playedVoice && clip.voiceFrame>=0 && index>=clip.voiceFrame && meal && meal.ResponsesEnabled)
        {
            playedVoice = true;
            var voice = cue == Shot.SelfFeed && meal.FemaleVoice ? meal.FemaleVoice.clip : meal.responseClip;
            if (voice) sound.PlayOneShot(voice);
        }
    }
    void SelectGate(out string key,out Shot shot,out string hint)
    {
        key="";shot=Shot.None;hint="";
        bool male=RitualSession.SelectedGender==Gender.Male;
        var g=farewell && farewell.Stage.StartsWith("Await")? (RitualGreetingPreview)farewell:greeting;
        if(g && (g.Stage=="AwaitStanding"||g.Stage=="AwaitSitting"||g.Stage=="AwaitShoulders"))
        {
            key=(g==farewell?"Farewell":"Greeting")+g.Stage;
            if(g.Stage=="AwaitStanding"){shot=Shot.Invite;hint="Should I stand up now?";}
            else if(g.Stage=="AwaitShoulders"){shot=Shot.Shoulder;hint="Should I put both hands on the marked spots on his shoulders?";}
            else {shot=Shot.Seat;hint="Should I sit back down now?";}
        }
        else if(opening.Stage=="Conversation" || (wash && wash.Stage=="Conversation2") || (finalTalk && finalTalk.Stage=="Conversation3"))
        {key=opening.Stage=="Conversation"?"Look1":wash && wash.Stage=="Conversation2"?"Look2":"Look3";shot=Shot.Look;hint=RitualConversationAttention.NeutralHint;}
        else if(wash && wash.Stage=="PlayerWashing" && !wash.PlayerWashStarted)
        {key="Wash";shot=Shot.Basin;hint="Should I hold both hands over the basin?";}
        else if(wash && wash.Stage=="PlayerDrying")
        {key="Dry";shot=Shot.Dry;hint="Should I keep my hands here while she dries them?";}
        else if(meal && (meal.Stage=="AwaitFoodReceive"||meal.Stage=="AwaitPieceAtMouth"||meal.Stage=="AwaitPlayerResponse"))
        {key=meal.Stage;shot=male?Shot.Food:Shot.SelfFeed;hint=key=="AwaitFoodReceive"?"Should I squeeze the trigger to take a walnut?":key=="AwaitPieceAtMouth"?"Should I bring it to my mouth?":"Should I respond with a quiet “mmm”?";}
        else if(male && drink && drink.Stage=="PlayerOffering")
        {key="OfferedDrink";shot=Shot.Offer;hint="Should I stay seated while she brings the cup to my lips?";}
        else if (!male && drink && drink.Stage == "AwaitCupReturnPose")
        {
            key = drink.Stage;
            shot = Shot.CupHandoff;
            hint = "Should I hold the cup at the marker so she can take it?";
        }
        else if(drink && (drink.Stage=="AwaitCupReceive"||drink.Stage=="AwaitCupAtMouth"||drink.Stage=="AwaitCupLowered"||drink.Stage=="WaitingToReoffer"))
        {key=drink.Stage;
         shot=key=="AwaitCupLowered"?Shot.Lower:
             key=="AwaitCupAtMouth"?Shot.Sip:Shot.Offer;
         switch(key){case "AwaitCupReceive":hint="Should I reach out and take the cup?";break;case "AwaitCupAtMouth":hint="Should I lift the cup to my lips?";break;case "AwaitCupLowered":hint="Should I lower the cup now?";break;case "WaitingToReoffer":hint="Should I sit back and wait for her to offer the cup again?";break;}}
    }
    void Capture()
    {
        if(Time.unscaledTime<nextFrame)return;
        nextFrame=Time.unscaledTime+1f/Fps;
        bool male=RitualSession.SelectedGender==Gender.Male;
        var host=male?opening.maleVisible:opening.femaleVisible;
        Shot shot=Shot.None;Vector3 at=Vector3.zero;float distance=1.6f;
        if(opening.Stage=="Entering" && !(male?opening.MaleSeated:opening.FemaleSeated) && Vector3.Distance((male?opening.male:opening.female).position,(male?opening.maleSeat:opening.femaleSeat).position)<.4f)
        {shot=Shot.Seat;at=(male?opening.male:opening.female).position+Vector3.up*.83f;distance=2.3f;}
        else if(cue==Shot.Look || cue==Shot.Invite || cue==Shot.Shoulder)
        {shot=cue;at=host.GetBoneTransform(HumanBodyBones.Head).position-Vector3.up*.24f;}
        else if(wash && (wash.Stage=="HostWashing"||wash.Stage=="HostDrying"))
        {shot=wash.Stage=="HostDrying"?Shot.Dry:Shot.Basin;at=opening.maleVisible.GetBoneTransform(HumanBodyBones.RightHand).position;distance=1.55f;}
        else if(meal && (meal.Stage=="OfferingFood"||meal.Stage=="HostEating"||meal.Stage=="HostResponse"||meal.Stage=="RetractingHand"))
        {shot=Shot.Food;at=opening.maleVisible.GetBoneTransform(HumanBodyBones.Head).position-Vector3.up*.18f;}
        else if(!male && meal && (meal.Stage=="HostessEating"||meal.Stage=="HostessChewing"||meal.Stage=="HostessResponse"||meal.Stage=="HostessRetracting"))
        {shot=Shot.SelfFeed;at=Vector3.Lerp(meal.FoodCenter,opening.femaleVisible.GetBoneTransform(HumanBodyBones.Head).position,.65f);}
        else if (!male && drink && (drink.Stage == "PresentPlayerCup" || drink.Stage == "AwaitCupReceive"))
        {
            shot = Shot.CupHandoff;
            var head = opening.femaleVisible.GetBoneTransform(HumanBodyBones.Head);
            at = Vector3.Lerp(drink.CupCenter, head.position, .35f);
        }
        else if(drink && (drink.Stage=="HostOffering"||drink.Stage=="HostDrinking"||drink.Stage=="HostRetracting"))
        {shot=drink.Stage=="HostRetracting"?Shot.Lower:drink.Stage=="HostOffering"?Shot.Offer:Shot.Sip;
         at=Vector3.Lerp(drink.CupCenter,opening.maleVisible.GetBoneTransform(HumanBodyBones.Head).position,.45f);}
        if(shot==Shot.None){lastCapture=Shot.None;return;}
        if(!clips.TryGetValue(shot,out var clip)){clip=new Clip();clips.Add(shot,clip);}
        if(lastCapture!=shot && gate!=lastGateCaptured)clip.Clear();
        lastGateCaptured=gate;
        lastCapture=shot;
        int cap=(shot==Shot.Look||shot==Shot.Invite||shot==Shot.Shoulder)?3*Fps:Limit;
        if(shot==Shot.CupHandoff)cap=2*Fps;
        if(clip.frames.Count>=cap)return;
        var toward=Vector3.ProjectOnPlane(viewer.transform.position-at,Vector3.up).normalized;
        recorder.transform.position=at+toward*distance+Vector3.up*.12f;
        recorder.transform.LookAt(at);
        var frame=new RenderTexture(Width,Height,16,RenderTextureFormat.RGB565);
        var previous=RenderTexture.active;
        try{recorder.targetTexture=frame;recorder.Render();clip.frames.Add(frame);}
        finally{recorder.targetTexture=null;RenderTexture.active=previous;}
        if(((shot==Shot.Food && meal.Stage=="HostResponse") || (shot==Shot.SelfFeed && meal.Stage=="HostessResponse")) && clip.voiceFrame<0)clip.voiceFrame=clip.frames.Count-1;
    }
    void ShowButton()
    {
        panel.gameObject.SetActive(true);panel.sizeDelta=new Vector2(370,88);
        picture.gameObject.SetActive(false);caption.gameObject.SetActive(false);
        button.GetComponent<RectTransform>().anchoredPosition=Vector2.zero;
        button.GetComponent<RectTransform>().sizeDelta=new Vector2(360,80);label.text="Watch Again";
        Place(-.18f);
    }
    void Place(float down)
    {
        var face=Vector3.ProjectOnPlane(viewer.transform.forward,Vector3.up).normalized;
        if(face.sqrMagnitude<.1f)face=viewer.transform.parent.forward;
        panel.position=viewer.transform.position+face*.82f+Vector3.up*down;
        panel.rotation=Quaternion.LookRotation(face,Vector3.up);
    }
    public void Toggle()
    {
        if(playing){Close();ShowButton();return;}
        if(gate=="" || !clips.TryGetValue(cue,out var clip) || clip.frames.Count==0)return;
        playing=true;playedVoice=false;began=Time.unscaledTime;
        panel.sizeDelta=new Vector2(680,550);picture.gameObject.SetActive(true);
        caption.rectTransform.anchoredPosition=new Vector2(0,-145);
        picture.texture=clip.frames[0];caption.gameObject.SetActive(true);caption.text=gate == "AwaitPlayerResponse" ? "" : instruction;
        button.GetComponent<RectTransform>().anchoredPosition=new Vector2(0,-220);label.text="Back";Place(-.04f);
    }
    void Close()
    {
        if(playing)resumeAt=Time.unscaledTime+.35f;
        playing=false;if(sound)sound.Stop();if(picture)picture.texture=null;
    }
    void OnDisable(){Close();if(panel)panel.gameObject.SetActive(false);}
    void OnDestroy(){if(owner==this)owner=null;foreach(var clip in clips.Values)clip.Clear();}
}
