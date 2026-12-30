using System.Collections;
using UnityEngine;
using UnityEngine.XR;
using TMPro;

// Runs after the meal's decline check. Only the current response window may
// consume a fresh edge or microphone samples. No speech recognition or files.
[DefaultExecutionOrder(130)]
public class RitualMealResponse : MonoBehaviour
{
    const float CalibrationSeconds = .8f;
    const float StalledSeconds = 2.5f;
    public float minimumRms=.009f, requiredSeconds=.45f, hintDelay=15f;
    public bool Waiting { get; private set; }
    public bool Accepted { get; private set; }
    public string Method { get; private set; } = "";
    public string MicrophoneStatus { get; private set; } = "Disabled";
    public bool PreparingMicrophone { get; private set; }
    public bool MicrophoneReady { get; private set; }
    public bool MicrophoneConsented { get; private set; }
    public float Held { get; private set; }
    public float Threshold { get; private set; }
    public float ResponseSeconds { get; private set; }
    public int AcceptedCount { get; private set; }
    public bool HintVisible => prompt && prompt.enabled && !string.IsNullOrEmpty(prompt.text);
    public bool CanOfferMealReplay => false;
    public bool ButtonFallbackAvailable => Waiting && !RitualWatchAgain.SuppressInput &&
        (leftArmed || rightArmed || desktopArmed);

    // Ignore the old scene's serialized "true". Permission and participant
    // consent are independent. Neither one transfers to the next session.
    [System.NonSerialized] public bool microphoneEnabled;
#if UNITY_EDITOR
    [System.NonSerialized] public bool editorSyntheticInput;
#endif
    TMP_Text prompt;
    RitualDelayedHint hint;
    Transform ui;
    PlayerController player;
    bool liveMeal, leftArmed, rightArmed, desktopArmed, guidance;
    float elapsed, noise, gap, calibrated, lastProgress, quieterTime, quieterPeak;
    int cursor, framesPerBlock, captureRun;
    AudioClip capture;
    string device;
    float[] samples;

    void Awake()
    {
        player = FindFirstObjectByType<PlayerController>();
        liveMeal = GetComponent<RitualHostMealPreview>();
        var go = new GameObject("MealResponseInstructions");
        go.transform.SetParent(transform,false);
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        var rect = go.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(700,160);
        rect.localScale = Vector3.one*.001f;
        ui = rect;
        var text = new GameObject("Text");
        text.transform.SetParent(rect,false);
        prompt = text.AddComponent<TextMeshProUGUI>();
        prompt.rectTransform.sizeDelta = rect.sizeDelta;
        prompt.fontSize = 27;
        prompt.alignment = TextAlignmentOptions.Center;
        prompt.raycastTarget = false;
        hint = text.AddComponent<RitualDelayedHint>();
        hintDelay = Mathf.Max(15f,hintDelay);
        hint.delaySeconds = hintDelay;
        hint.Bind(prompt);
    }

    public IEnumerator Begin(bool useMealGuidance=true)
    {
        if (Waiting) yield break;
        ClearFeedback();
        Waiting = true;
        Accepted = false;
        guidance = useMealGuidance;
        Method = "";
        elapsed = ResponseSeconds = 0f;
        ResetButtons();
        StartResponseCapture();
        yield break;
    }

    void ResetButtons() => leftArmed = rightArmed = desktopArmed = false;

    static bool Press(bool valid,bool down,ref bool armed)
    {
        bool pressed = valid && armed && down;
        armed = valid && !down;
        return pressed;
    }

    bool ButtonEdge()
    {
        bool left = Press(RitualXRInput.IsTracked(XRNode.LeftHand),
            RitualXRInput.PrimaryPressed(XRNode.LeftHand),ref leftArmed);
        bool right = Press(RitualXRInput.IsTracked(XRNode.RightHand),
            RitualXRInput.PrimaryPressed(XRNode.RightHand),ref rightArmed);
#if ENABLE_INPUT_SYSTEM
        var keyboard = UnityEngine.InputSystem.Keyboard.current;
        bool desktop = Press(keyboard != null,keyboard?.spaceKey.isPressed == true,ref desktopArmed);
        return left || right || desktop;
#else
        return left || right;
#endif
    }

    void Update()
    {
#if ENABLE_INPUT_SYSTEM
        // Facilitator only, after disclosure and affirmative consent.
        if (liveMeal && UnityEngine.InputSystem.Keyboard.current?.f7Key.wasPressedThisFrame == true)
            SetMicrophoneConsent(!MicrophoneConsented);
#endif
        if (ui && player && player.controlledCamera)
        {
            var head = player.controlledCamera;
            ui.SetPositionAndRotation(head.position+head.forward*.65f-head.up*.03f,head.rotation);
        }
        if (prompt) prompt.enabled = !RitualWatchAgain.Playing;
        if (!Waiting) return;
        if (RitualWatchAgain.SuppressInput || (liveMeal && !RitualXRInput.IsTracked(XRNode.Head)))
        {
            ResetButtons();
            Held = gap = quieterTime = quieterPeak = 0f;
            // Do not process a backlog of samples when tracking resumes.
            cursor = -1;
            return;
        }
        elapsed += Time.unscaledDeltaTime;
        if (ButtonEdge()) { Accept("Button"); return; }
        if (capture) ReadMicrophone();
        if (Waiting && guidance && elapsed >= hintDelay)
        {
            string key = RitualXRInput.UsesViveControllers ? "the trigger" : "X or A";
            prompt.text = MicrophoneReady ? $"Hum softly or press {key} to respond."
                : $"Press {key} to respond.";
        }
    }

    // The facilitator discloses local sound-level detection, no saved audio
    // and the button alternative. F7 records consent or revokes it immediately.
    public void SetMicrophoneConsent(bool consent)
    {
        if (consent && (Accepted || !isActiveAndEnabled)) return;
        MicrophoneConsented = microphoneEnabled = consent;
        Debug.Log($"[Meal63] microphone consent={consent}",this);
        if (!consent)
        {
            EndCapture();
            MicrophoneStatus = "Disabled";
        }
        else if (Waiting) StartResponseCapture();
        else MicrophoneStatus = "Consented, idle";
    }

    void StartResponseCapture()
    {
        EndCapture();
        Threshold = minimumRms;
        noise = calibrated = Held = gap = quieterTime = quieterPeak = 0f;
#if UNITY_EDITOR
        if (editorSyntheticInput) { MicrophoneStatus = "Synthetic (no microphone)"; return; }
#endif
        if (!MicrophoneConsented || !microphoneEnabled) { MicrophoneStatus = "Disabled"; return; }
        PreparingMicrophone = true;
        MicrophoneStatus = "Checking permission";
        StartCoroutine(PrepareMicrophone(captureRun));
    }

    IEnumerator PrepareMicrophone(int run)
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        const string mic = UnityEngine.Android.Permission.Microphone;
        if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(mic))
        {
            bool answered = false;
            var callbacks = new UnityEngine.Android.PermissionCallbacks();
            callbacks.PermissionGranted += _ => answered = true;
            callbacks.PermissionDenied += _ => answered = true;
            UnityEngine.Android.Permission.RequestUserPermission(mic,callbacks);
            float timeout = Time.realtimeSinceStartup+30f;
            while (!answered && run == captureRun && Time.realtimeSinceStartup<timeout) yield return null;
            if (run != captureRun) yield break;
            if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(mic))
            { Unavailable("Permission denied"); yield break; }
        }
#elif UNITY_EDITOR_OSX || ((UNITY_IOS || UNITY_STANDALONE_OSX) && !UNITY_EDITOR)
        if (!Application.HasUserAuthorization(UserAuthorization.Microphone))
            yield return Application.RequestUserAuthorization(UserAuthorization.Microphone);
        if (run != captureRun) yield break;
        if (!Application.HasUserAuthorization(UserAuthorization.Microphone))
        { Unavailable("Permission denied"); yield break; }
#endif
        if (run != captureRun || !Waiting || !MicrophoneConsented) yield break;
        try
        {
            var devices = Microphone.devices;
            if (devices.Length == 0) { Unavailable("No device"); yield break; }
            var candidate = devices[0];
            if (Microphone.IsRecording(candidate)) { Unavailable("Device busy"); yield break; }
            capture = Microphone.Start(candidate,true,2,48000);
            if (!capture) { Unavailable("Start failed"); yield break; }
            device = candidate;
            framesPerBlock = Mathf.Max(1,capture.frequency/50);
            samples = new float[framesPerBlock*capture.channels];
            cursor = Microphone.GetPosition(device);
            lastProgress = Time.realtimeSinceStartup;
            MicrophoneStatus = "Starting";
        }
        catch (System.Exception) { Unavailable("Start failed"); }
        yield break;
    }

    void ReadMicrophone()
    {
        if (!MicrophoneConsented || !microphoneEnabled) { Unavailable("Disabled"); return; }
        try
        {
            float now = Time.realtimeSinceStartup;
            int position = Microphone.GetPosition(device);
            if (now-lastProgress > StalledSeconds) { Unavailable("Capture stalled"); return; }
            if (position < 0 || !Microphone.IsRecording(device))
            {
                if (!PreparingMicrophone) Unavailable("Disconnected");
                return;
            }
            if (cursor < 0)
            {
                cursor = position;
                lastProgress = now;
                return;
            }
            int available = (position-cursor+capture.samples)%capture.samples;
            if (available < framesPerBlock) return;
            // Do not mistake a stalled device, editor stall or lost focus for
            // sustained sound. Only integrate complete, non-overlapping blocks.
            if (now-lastProgress > .2f || available > capture.frequency/5)
            {
                Held = gap = quieterTime = quieterPeak = 0f;
                cursor = position;
                lastProgress = now;
                return;
            }
            lastProgress = now;
            if (PreparingMicrophone)
            {
                PreparingMicrophone = false;
                RitualSession.MealMicrophone = device;
                MicrophoneStatus = "Calibrating";
            }
            while (available >= framesPerBlock && Waiting && capture)
            {
                if (!capture.GetData(samples,cursor)) { Unavailable("Read failed"); return; }
                double sum = 0;
                foreach (float sample in samples) sum += sample*sample;
                cursor = (cursor+framesPerBlock)%capture.samples;
                available -= framesPerBlock;
                IntegrateLevel(Mathf.Sqrt((float)(sum/samples.Length)),framesPerBlock/(float)capture.frequency,false);
            }
        }
        catch (System.Exception) { Unavailable("Disconnected"); }
    }

    void IntegrateLevel(float rms,float dt,bool synthetic)
    {
        if (!Waiting || Accepted || !float.IsFinite(rms) || !float.IsFinite(dt) || rms<0 || dt<=0f) return;
        dt = Mathf.Min(.06f,dt);
        if (calibrated < CalibrationSeconds)
        {
            calibrated += dt;
            noise = Mathf.Max(noise,rms);
            Threshold = Mathf.Max(minimumRms,noise*3.5f);
            if (!synthetic && calibrated >= CalibrationSeconds)
            {
                MicrophoneReady = true;
                MicrophoneStatus = "Ready";
            }
            return;
        }
        // A dropped input block can look silent. Re-estimate a lower
        // background only after a quiet interval, never from one sample.
        if (rms < noise)
        {
            quieterTime += dt;
            quieterPeak = Mathf.Max(quieterPeak,rms);
            if (quieterTime >= .18f)
            {
                noise = quieterPeak;
                Threshold = Mathf.Max(minimumRms,noise*3.5f);
                quieterTime = quieterPeak = 0f;
            }
        }
        else quieterTime = quieterPeak = 0f;
        if (rms >= Threshold)
        {
            Held += dt;
            gap = 0f;
        }
        else
        {
            gap += dt;
            if (gap > .1f) Held = 0f;
        }
        if (Held >= requiredSeconds) Accept(synthetic ? "Synthetic" : "Microphone");
    }

#if UNITY_EDITOR
    public void EvaluateLevel(float rms,float dt)
    {
        if (editorSyntheticInput && !RitualWatchAgain.SuppressInput) IntegrateLevel(rms,dt,true);
    }

    // Isolated editor harness only. A live scene must use the tracked input path.
    public void SubmitButton()
    {
        if (!liveMeal && Waiting) Accept("Synthetic button");
    }
#endif

    void Accept(string method)
    {
        if (!Waiting || Accepted) return;
        Accepted = true;
        Waiting = false;
        Method = method;
        ResponseSeconds = elapsed;
        AcceptedCount++;
        Debug.Log($"[Meal63] response={method} time={ResponseSeconds:F2}s device={MicrophoneStatus}",this);
        EndCapture();
        MicrophoneConsented = microphoneEnabled = false;
        ClearFeedback();
    }

    public void ShowInstruction(string text,bool immediate=false)
    {
        if (hint) hint.Request(text,immediate:immediate);
    }

    public void ClearFeedback()
    {
        if (hint) hint.Clear();
        else if (prompt) prompt.text = "";
    }

    public void Cancel()
    {
        if (Waiting) MicrophoneConsented = microphoneEnabled = false;
        Waiting = false;
        EndCapture();
        ClearFeedback();
    }

    void Unavailable(string status)
    {
        MicrophoneStatus = status;
        EndCapture();
        Debug.Log($"[Meal63] microphone={status}, button response available",this);
    }

    void EndCapture()
    {
        captureRun++;
        PreparingMicrophone = MicrophoneReady = false;
        if (device != null)
        {
            try { Microphone.End(device); }
            catch (System.Exception) { /* Removed device. Release the clip below. */ }
            RitualSession.MealMicrophone = null;
            device = null;
        }
        if (capture) Destroy(capture);
        capture = null;
        if (samples != null) System.Array.Clear(samples,0,samples.Length);
        samples = null;
    }

    void OnApplicationPause(bool paused)
    {
        if (paused && capture) Unavailable("Paused");
    }

    void OnDisable()
    {
        Cancel();
        MicrophoneConsented = microphoneEnabled = false;
    }
}
