using System.Collections;
using UnityEngine;
using UnityEngine.XR;
using TMPro;

// Activity gate, not speech/word recognition. No audio is saved or uploaded.
public class RitualMealResponse : MonoBehaviour
{
    public float minimumRms=.009f, requiredSeconds=.45f, hintDelay=RitualDelayedHint.DefaultDelaySeconds;
    public bool Waiting {get; private set;}
    public bool Accepted {get; private set;}
    public string Method {get; private set;}="";
    public string MicrophoneStatus {get; private set;}="Not requested";
    public float Held {get; private set;}
    public float Threshold {get; private set;}
    public int AcceptedCount {get; private set;}
    public bool HintVisible {get; private set;}
    public bool microphoneEnabled=true;
#if UNITY_EDITOR
    [System.NonSerialized] public bool editorSyntheticInput;
#endif
    AudioClip capture;string device;float elapsed,noise,gap,lastSampleTime;int previousPosition=-1;bool wasButton;TMP_Text prompt;RitualDelayedHint hint;Transform ui;PlayerController player;readonly float[] samples=new float[1024];
    void Awake(){player=FindFirstObjectByType<PlayerController>();var go=new GameObject("MealResponseInstructions");go.transform.SetParent(transform,false);var canvas=go.AddComponent<Canvas>();canvas.renderMode=RenderMode.WorldSpace;var rect=go.GetComponent<RectTransform>();rect.sizeDelta=new Vector2(700,160);rect.localScale=Vector3.one*.001f;ui=rect;var text=new GameObject("Text");text.transform.SetParent(rect,false);prompt=text.AddComponent<TextMeshProUGUI>();prompt.rectTransform.sizeDelta=rect.sizeDelta;prompt.fontSize=27;prompt.alignment=TextAlignmentOptions.Center;prompt.raycastTarget=false;hint=text.AddComponent<RitualDelayedHint>();hint.Bind(prompt);}
    bool allowNod, dipped;
    float? initialPitch;
    bool mealGuidance;
    float directHintAt, captureStartedAt, primedNoiseSeconds;
    int responseCursor = -1;
    public bool PreparingMicrophone { get; private set; }
    const float IndependentResponseTime = 4f;
    const float InitialNoiseSeconds = .8f;

    bool AudioAvailable
    {
        get
        {
#if UNITY_EDITOR
            if (editorSyntheticInput) return true;
#endif
            return capture && Microphone.IsRecording(device);
        }
    }

    bool AudioIsCalibrating => AudioAvailable && elapsed - captureStartedAt < InitialNoiseSeconds;
    public bool CanOfferMealReplay => Waiting && mealGuidance && elapsed >= IndependentResponseTime;
    public IEnumerator Begin(bool acceptNod = false, bool useMealGuidance = false)
    {
        allowNod = acceptNod;
        mealGuidance = useMealGuidance;
        directHintAt = -1f;
        dipped = false;
        initialPitch = null;
        ClearFeedback();
        bool usePrimedCapture = PreparingMicrophone && AudioAvailable;
        if (!usePrimedCapture)
        {
            EndCapture();
            ResetNoiseCalibration();
            StartCapture();
        }
        PreparingMicrophone = false;
        Waiting = true;
        Accepted = false;
        Method = "";
        Held = elapsed = gap = lastSampleTime = 0f;
        captureStartedAt = -primedNoiseSeconds;
        responseCursor = capture && Microphone.IsRecording(device) ? Microphone.GetPosition(device) : -1;
        previousPosition = responseCursor;
        yield break;
    }

    public void PrimeMicrophone()
    {
        if (Waiting || PreparingMicrophone) return;
        EndCapture();
        ResetNoiseCalibration();
        StartCapture();
        PreparingMicrophone = AudioAvailable;
    }

    void ResetNoiseCalibration()
    {
        noise = primedNoiseSeconds = lastSampleTime = 0f;
        Threshold = minimumRms;
        previousPosition = responseCursor = -1;
    }

    void StartCapture()
    {
        MicrophoneStatus = "Unavailable";
#if UNITY_EDITOR
        if (editorSyntheticInput) { MicrophoneStatus = "Synthetic editor test (no microphone)"; return; }
#endif
        if (!microphoneEnabled) { MicrophoneStatus = "Disabled"; return; }
        device = RitualSession.MealMicrophone;
        if (string.IsNullOrEmpty(device))
        {
            MicrophoneStatus = "Using button fallback";
            return;
        }
        try
        {
            capture = Microphone.Start(device, true, 2, 48000);
            MicrophoneStatus = capture ? "Listening" : "Start failed";
        }
        catch (System.Exception) { MicrophoneStatus = "Start failed"; }
    }

    public static IEnumerator PrepareMicrophone()
    {
        RitualSession.MealMicrophone = null;
#if UNITY_IOS && !UNITY_EDITOR
        if (!Application.HasUserAuthorization(UserAuthorization.Microphone))
            yield return Application.RequestUserAuthorization(UserAuthorization.Microphone);
        if (!Application.HasUserAuthorization(UserAuthorization.Microphone)) yield break;
#endif
        var devices = Microphone.devices;
        if (devices.Length == 0) yield break;
        string candidate = devices[0];
        AudioClip probe = null;
        try { probe = Microphone.Start(candidate, true, 1, 48000); }
        catch (System.Exception) { }
        if (!probe) yield break;
        try
        {
            float deadline = Time.realtimeSinceStartup + 2.5f;
            while (Time.realtimeSinceStartup < deadline)
            {
                if (Microphone.GetPosition(candidate) > 0)
                {
                    RitualSession.MealMicrophone = candidate;
                    break;
                }
                yield return null;
            }
        }
        finally
        {
            Microphone.End(candidate);
            Destroy(probe);
        }
    }

    void UpdateResponseHint()
    {
        bool voiceReady = AudioAvailable && !AudioIsCalibrating;
        HintVisible = elapsed >= hintDelay
            && (!mealGuidance || !AudioIsCalibrating);
        if (!HintVisible) { prompt.text = ""; return; }
        if (directHintAt < 0f) directHintAt = elapsed;

        if (!mealGuidance)
        {
            prompt.text = voiceReady ? "Should I respond with a quiet \"mmm\"?" : "";
            return;
        }
        string confirmHint = RitualXRInput.UsesViveControllers
            ? "Should I press either controller trigger to respond?"
            : "Could I use the confirm button instead? (Desktop: Space)";
        if (!voiceReady)
        {
            prompt.text = confirmHint;
            return;
        }
        prompt.text = "Should I respond with a quiet \"mmm\"?";
        if (ButtonFallbackAvailable)
            prompt.text += "\n" + confirmHint;
    }

    void Update(){bool down=RitualXRInput.AnyPrimaryPressed();
#if ENABLE_INPUT_SYSTEM
        if(UnityEngine.InputSystem.Keyboard.current!=null&&UnityEngine.InputSystem.Keyboard.current.spaceKey.isPressed)down=true;
#endif
        if(prompt) prompt.enabled = !RitualWatchAgain.Playing;
        if (Waiting) elapsed += Time.unscaledDeltaTime;
        if(Waiting && RitualWatchAgain.SuppressInput){
            wasButton=down;
            Held=0;gap=0;dipped=false;
            initialPitch = null;
            return;
        }
        if (Waiting)
        {
            UpdateResponseHint();
            ReadNod();
            if (down && !wasButton) SubmitButton();
        }
        if ((Waiting || PreparingMicrophone) && !RitualWatchAgain.SuppressInput) ReadMicrophone();
        wasButton=down;
        if(ui&&player){ui.position=player.controlledCamera.position+player.controlledCamera.forward*.65f-player.controlledCamera.up*.03f;ui.rotation=player.controlledCamera.rotation;}}
    float Pitch() => Mathf.Asin(Mathf.Clamp(player.controlledCamera.forward.y, -1, 1)) * Mathf.Rad2Deg;
    void ReadNod()
    {
        if (!allowNod || !player) return;
        if (!RitualXRInput.IsTracked(XRNode.Head))
        {
            initialPitch = null;
            dipped = false;
            return;
        }

        float pitch = Pitch();
        if (!initialPitch.HasValue)
        {
            initialPitch = pitch;
            return;
        }

        float drop = initialPitch.Value - pitch;
        if (drop > 12f) dipped = true;
        if (dipped && drop < 5f) Accept("Nod");
    }
    void ReadMicrophone()
    {
        if (!capture || !Microphone.IsRecording(device)) return;
        int position = Microphone.GetPosition(device);
        if (position < 0 || position == previousPosition) return;
        // A sample window at the start of a response must contain only post-contact audio.
        if (responseCursor >= 0)
        {
            int newFrames = (position - responseCursor + capture.samples) % capture.samples;
            if (newFrames < samples.Length) return;
            responseCursor = -1;
        }
        if (position < samples.Length) return;
        previousPosition = position;
        if (!capture.GetData(samples, position - samples.Length)) return;
        double sum = 0;
        foreach (float sample in samples) sum += sample * sample;
        float now = Time.realtimeSinceStartup;
        float dt = lastSampleTime > 0f ? Mathf.Min(now - lastSampleTime, .06f) : 0f;
        lastSampleTime = now;
        EvaluateLevel(Mathf.Sqrt((float)(sum / samples.Length)), dt);
    }

    public void EvaluateLevel(float rms,float dt)
    {
        if (!float.IsFinite(rms) || dt <= 0f) return;
        if (PreparingMicrophone)
        {
            if (primedNoiseSeconds < InitialNoiseSeconds)
            {
                UpdateNoiseFloor(rms);
                primedNoiseSeconds = Mathf.Min(InitialNoiseSeconds, primedNoiseSeconds + dt);
            }
            return;
        }
        if (!Waiting || Accepted) return;
        if (elapsed - captureStartedAt < InitialNoiseSeconds)
        {
            UpdateNoiseFloor(rms);
            return;
        }
        if(rms<Threshold/3.5f){noise=Mathf.Min(noise,rms);Threshold=Mathf.Max(minimumRms,noise*3.5f);}
        if(rms>=Threshold){Held+=Mathf.Min(dt,.06f);gap=0;}else{gap+=dt;if(gap>.10f)Held=0;}
        if(Held>=requiredSeconds)Accept("Voice activity");}
    void UpdateNoiseFloor(float rms)
    {
        noise = Mathf.Max(noise, rms);
        Threshold = Mathf.Max(minimumRms, noise * 3.5f);
        Held = 0f;
    }

    public bool ButtonFallbackAvailable => Waiting && mealGuidance && directHintAt >= 0f
        && (!AudioAvailable || elapsed - directHintAt >= 4f);
    public void SubmitButton(){if(ButtonFallbackAvailable)Accept("Button fallback");}
    void Accept(string method){if(!Waiting||Accepted)return;Accepted=true;Waiting=false;Method=method;AcceptedCount++;EndCapture();ClearFeedback();}
    public void ShowInstruction(string text, bool immediate = false)
    {
        if(hint) hint.Request(text, immediate: immediate);
    }
    public void ClearFeedback(){if(hint)hint.Clear();else if(prompt)prompt.text="";HintVisible=false;}
    public void Cancel(){Waiting=false;EndCapture();ClearFeedback();}
    void EndCapture(){PreparingMicrophone=false;if(device!=null&&Microphone.IsRecording(device))Microphone.End(device);device=null;if(capture)Destroy(capture);capture=null;}
    void OnDisable(){Cancel();}
}
