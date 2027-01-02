using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Perspective-accurate real-time planar mirror for the Starry Courtyard waiting room.
/// Uses the true world-space mesh normal (projected horizontally) so standing mirrors always
/// reflect vertically regardless of FBX child rotations, and temporarily unhides the player's
/// head renderers ONLY during the mirror camera pass so the player sees their full self!
/// </summary>
[DefaultExecutionOrder(50)]
public sealed class LobbyPlanarMirror : MonoBehaviour
{
    public Renderer mirrorSurface;
    public int textureSize = 1024;
    public float maxRenderDistance = 18.0f;
    public float clipPlaneOffset = 0.04f;

    private Camera mirrorCam;
    private RenderTexture reflectionRT;
    private Material mirrorMat;
    private MeshFilter mirrorMeshFilter;
    private bool insideRendering;
    private Transform playerHeadBone;
    private readonly List<SkinnedMeshRenderer> hiddenPlayerHeads = new List<SkinnedMeshRenderer>();
    private float nextHeadScanTime;

    public Renderer frame;
    public Texture portalTexture;
    public bool flipU, flipV;
    [Range(.2f, 1f)] public float entranceDepth = .55f;
    public Vector3 Front { get; private set; }
    public Vector3 Center => mirrorSurface.bounds.center;
    public Vector3 Side => Vector3.Cross(Front, Vector3.up);
    public float Width => Vector3.Dot(mirrorSurface.bounds.size,
        new Vector3(Mathf.Abs(Side.x), 0, Mathf.Abs(Side.z)));
    public Vector3 DemoPoint => Center + Side * Width * .4f + Vector3.up * .20f;
    MaterialPropertyBlock block;
    ParticleSystem goldMotes;

    void Awake()
    {
        block = new MaterialPropertyBlock();
        var motes = transform.Find("MirrorPortalGoldMotes");
        if (motes) goldMotes = motes.GetComponent<ParticleSystem>();
    }
    RitualHaptics.MirrorHand leftFeedback, rightFeedback;
    float leftDepth,rightDepth;
    Vector2 leftUV, rightUV, rippleUV;
    float rippleAge = 10, peak, blend;

    Vector2 UV(Vector3 world)
    {
        var offset = world - Center;
        float x = Vector3.Dot(offset, Side) / Mathf.Max(.01f, Width);
        float y = offset.y / Mathf.Max(.01f, mirrorSurface.bounds.size.y);
        return new Vector2(.5f + (flipU ? -x : x), .5f + (flipV ? -y : y));
    }

    void Hand(Animator avatar, Transform palm, UnityEngine.XR.XRNode node, out bool clear, out bool near, out bool touch, out Vector2 uv, out float depth)
    {
        clear = near = touch = false;
        uv = default;
        depth = float.NaN;
        if (!palm || !palm.gameObject.activeInHierarchy || !RitualXRInput.IsTracked(node)) return;
        // Use the same anatomical contact point as RitualHandContact on the tracked avatar.
        var position = avatar && avatar.isHuman && palm.IsChildOf(avatar.transform)
            ? RitualPropGrip.Center(avatar, node == UnityEngine.XR.XRNode.LeftHand) : palm.position;
        depth = Vector3.Dot(position - Center, Front);
        uv = UV(position);
        clear = depth > .12f;
        near = depth > .065f && depth <= .12f;
        touch = depth >= -.09f && depth <= .065f && uv.x > .03f && uv.x < .97f &&
                uv.y > .03f && uv.y < .97f && ((flipV ? 1 - uv.y : uv.y) < .8f || Mathf.Abs(uv.x - .5f) < .29f);
    }

    static bool MoveAxis(out Vector2 axis)
    {
        axis = default;
        if (!RitualXRInput.IsTracked(UnityEngine.XR.XRNode.LeftHand)) return false;
#if ENABLE_INPUT_SYSTEM
        var device = UnityEngine.InputSystem.XR.XRController.leftHand;
        if (device != null)
        {
            var stick = device.TryGetChildControl<UnityEngine.InputSystem.Controls.Vector2Control>("primary2DAxis")
                     ?? device.TryGetChildControl<UnityEngine.InputSystem.Controls.Vector2Control>("thumbstick");
            if (stick == null) return false;
            axis = stick.ReadValue();
            return true;
        }
#endif
        return UnityEngine.XR.InputDevices.GetDeviceAtXRNode(UnityEngine.XR.XRNode.LeftHand)
            .TryGetFeatureValue(UnityEngine.XR.CommonUsages.primary2DAxis, out axis);
    }

    public LobbyMirrorFlow.Sample ReadPlayer(Transform eye, Transform left, Transform right, Animator avatar)
    {
        var s = new LobbyMirrorFlow.Sample();
        var offset = eye.position - Center;
        float depth = Vector3.Dot(offset, Front);
        float lateral = Mathf.Abs(Vector3.Dot(offset, Side));
        s.nearby = depth > 0 && depth < 3.2f && lateral < 2.4f;
        float toward = Vector3.Dot(eye.forward, -Front);
        if (!s.nearby) return s;
        if (toward > .4f && lateral < Width * .65f)
        {
            var gaze = UV(eye.position + eye.forward * (depth / toward));
            s.seesMirror = gaze.x >= 0 && gaze.x <= 1 && gaze.y >= 0 && gaze.y <= 1;
        }
        Hand(avatar, left, UnityEngine.XR.XRNode.LeftHand, out s.leftClear, out s.leftNear, out s.leftTouch, out leftUV, out leftDepth);
        Hand(avatar, right, UnityEngine.XR.XRNode.RightHand, out s.rightClear, out s.rightNear, out s.rightTouch, out rightUV, out rightDepth);
        bool hasAxis = MoveAxis(out Vector2 axis);
        s.stickNeutral = hasAxis && axis.magnitude < .18f;
        s.forward = hasAxis && axis.y > .55f && toward > .7f && lateral < Width * .5f;
        s.inside = depth <= entranceDepth;
        return s;
    }

    public void TouchFeedback(LobbyMirrorFlow flow,bool valid)
    {
        void Read(ref RitualHaptics.MirrorHand hand,bool left,float depth,Vector2 uv)
        {
            if (flipV) uv.y=1-uv.y;
            var cue=hand.Sample(valid && float.IsFinite(depth),depth,uv,
                flow.Stage==LobbyMirrorFlow.Step.Explore || flow.Stage==LobbyMirrorFlow.Step.Observe,
                flow.TouchHand==(left?1:2),flow.Stage==LobbyMirrorFlow.Step.Opening,
                flow.Stage==LobbyMirrorFlow.Step.Open || flow.Stage==LobbyMirrorFlow.Step.Loading,
                Time.unscaledTime,out float strength);
            RitualHaptics.Pulse(left,cue,strength);
        }
        Read(ref leftFeedback,true,leftDepth,leftUV);
        Read(ref rightFeedback,false,rightDepth,rightUV);
    }

    public void Present(LobbyMirrorFlow flow, float dt)
    {
        rippleAge += dt;
        if (flow.DemoRipple || flow.TouchHand != 0)
        {
            rippleAge = 0;
            peak = flow.DemoRipple ? .24f : 1;
            rippleUV = flow.DemoRipple ? UV(DemoPoint) : flow.TouchHand == 1 ? leftUV : rightUV;
        }
        if (flow.Stage < LobbyMirrorFlow.Step.Opening && !flow.DemoRipple &&
            flow.Stage != LobbyMirrorFlow.Step.Demonstrate) peak = 0;
        float target = flow.Stage >= LobbyMirrorFlow.Step.Opening ? 1 : 0;
        blend = Mathf.MoveTowards(blend, target, dt / (target > 0 ? 1.6f : .65f));
        if (goldMotes)
        {
            bool emit = target > 0 && blend > .25f;
            if (emit && !goldMotes.isPlaying) goldMotes.Play();
            if (!emit && goldMotes.isPlaying) goldMotes.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }
        float glow = Mathf.SmoothStep(0, 1, blend * 1.6f);
        mirrorSurface.GetPropertyBlock(block);
        block.SetVector("_RippleCenter", new Vector4(rippleUV.x, rippleUV.y, 0, 0));
        block.SetFloat("_RippleStrength", peak * Mathf.Clamp01(1 - rippleAge / 1.2f));
        block.SetFloat("_RippleAge", Mathf.Min(10, rippleAge));
        block.SetFloat("_FrameGlow", glow);
        block.SetFloat("_PortalBlend", Mathf.SmoothStep(0, 1, (blend - .18f) / .82f));
        if (portalTexture) block.SetTexture("_PortalTex", portalTexture);
        mirrorSurface.SetPropertyBlock(block);
        if (!frame) return;
        frame.GetPropertyBlock(block);
        block.SetFloat("_FrameGlow", glow);
        frame.SetPropertyBlock(block);
    }

    // The imported solid box encloses the raised frame. Its front otherwise stops
    // the tracked palm before it reaches the recessed glass.
    void AlignContactPlane()
    {
        if (!TryGetComponent<BoxCollider>(out var box) || box.isTrigger) return;
        var normal = transform.InverseTransformDirection(Front);
        int axis = Mathf.Abs(normal.x) > .999f ? 0 : Mathf.Abs(normal.y) > .999f ? 1 :
                   Mathf.Abs(normal.z) > .999f ? 2 : -1;
        if (axis < 0) return;
        var center = box.center;
        var size = box.size;
        float sign = Mathf.Sign(normal[axis]);
        float glass = transform.InverseTransformPoint(Center)[axis];
        float inset = size[axis] * .5f - sign * (glass - center[axis]);
        if (inset <= 0 || inset >= size[axis]) return;
        center[axis] -= sign * inset * .5f;
        size[axis] -= inset;
        box.center = center;
        box.size = size;
    }

    private void Start()
    {
        if (!mirrorSurface)
        {
            var t = transform.Find("MirrorSurface");
            if (t) mirrorSurface = t.GetComponent<Renderer>();
        }
        if (!mirrorSurface) return;
        mirrorMeshFilter = mirrorSurface.GetComponent<MeshFilter>();

        Front = GetTrueMirrorNormal(Center, Camera.main ? Camera.main.transform.position : Center + Vector3.right);
        AlignContactPlane();
        if (!frame && transform.Find("Mirror_JadeCrystalFrame") is Transform stone)
            frame = stone.GetComponent<Renderer>();
        var shader = Shader.Find("VRitual/LobbyPlanarMirror");
        if (!shader) shader = Shader.Find("Unlit/Texture");
        var authored = mirrorSurface.sharedMaterial;
        mirrorMat = authored && authored.HasProperty("_ReflectionTex")
            ? new Material(authored) : new Material(shader);
        mirrorSurface.sharedMaterial = mirrorMat;

        reflectionRT = new RenderTexture(textureSize, textureSize, 24, RenderTextureFormat.ARGB32)
        {
            name = "LobbyMirrorRT",
            antiAliasing = 2
        };
        reflectionRT.Create();
        mirrorMat.SetTexture("_ReflectionTex", reflectionRT);

        var camGo = new GameObject("LobbyMirrorReflectionCamera");
        camGo.hideFlags = HideFlags.HideAndDontSave;
        mirrorCam = camGo.AddComponent<Camera>();
        mirrorCam.enabled = false;
        mirrorCam.targetTexture = reflectionRT;
        var camData = camGo.GetComponent<UniversalAdditionalCameraData>() ?? camGo.AddComponent<UniversalAdditionalCameraData>();
        camData.renderPostProcessing = false;
        camData.renderShadows = true;
        camData.requiresDepthOption = CameraOverrideOption.Off;
        camData.requiresColorOption = CameraOverrideOption.Off;
    }

    private void RefreshHiddenPlayerHeads()
    {
        if (Time.time < nextHeadScanTime && (playerHeadBone != null || hiddenPlayerHeads.Count > 0)) return;
        nextHeadScanTime = Time.time + 2.0f;

        var body = FindFirstObjectByType<LobbyPlayerBody>();
        if (!body) return;
        if (body.animator)
            playerHeadBone = body.animator.GetBoneTransform(HumanBodyBones.Head);
        hiddenPlayerHeads.Clear();
        foreach (var smr in body.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (smr && !smr.enabled)
                hiddenPlayerHeads.Add(smr);
        }
    }

    private Vector3 GetTrueMirrorNormal(Vector3 planePos, Vector3 camPos)
    {
        Vector3 normal = Vector3.zero;
        if (mirrorMeshFilter && mirrorMeshFilter.sharedMesh)
        {
            // sharedMesh.bounds is ALWAYS readable (does NOT require Read/Write enabled!)
            // Pick the thinnest local axis of the flat mirror plane mesh as its true normal.
            Vector3 sz = mirrorMeshFilter.sharedMesh.bounds.size;
            Vector3 localNormal = (sz.x <= sz.y && sz.x <= sz.z) ? Vector3.right
                : (sz.y <= sz.z ? Vector3.up : Vector3.forward);
            normal = mirrorSurface.transform.TransformDirection(localNormal);
        }
        else
        {
            Vector3 wsz = mirrorSurface.bounds.size;
            normal = (wsz.x <= wsz.z) ? Vector3.right : Vector3.forward;
        }
        // Standing mirror normal is always horizontal (XZ plane)
        normal = Vector3.ProjectOnPlane(normal, Vector3.up);
        if (normal.sqrMagnitude < 0.001f)
        {
            Vector3 wsz = mirrorSurface.bounds.size;
            normal = (wsz.x <= wsz.z) ? Vector3.right : Vector3.forward;
        }
        normal.Normalize();

        if (Vector3.Dot(normal, camPos - planePos) < 0f)
            normal = -normal;
        return normal;
    }

    private void LateUpdate()
    {
        if (insideRendering || !mirrorSurface || !mirrorCam || !reflectionRT) return;
        Camera mainCam = Camera.main;
        if (!mainCam) return;

        Vector3 planePos = mirrorSurface.bounds.center;
        if (Vector3.SqrMagnitude(mainCam.transform.position - planePos) > maxRenderDistance * maxRenderDistance)
            return;

        Vector3 normal = GetTrueMirrorNormal(planePos, mainCam.transform.position);
        RefreshHiddenPlayerHeads();

        insideRendering = true;
        try
        {
            mirrorCam.CopyFrom(mainCam);
            mirrorCam.enabled = false;
            mirrorCam.targetTexture = reflectionRT;
            mirrorCam.stereoTargetEye = StereoTargetEyeMask.None;
            // Exclude UI layer (5) to avoid recursive Canvas rebuild warnings during LateUpdate,
            // and re-include VRitualFirstPersonEyes so the player sees their own full head in the mirror!
            mirrorCam.cullingMask = mainCam.cullingMask & ~(1 << 5);
            int fpEyesLayer = LayerMask.NameToLayer("VRitualFirstPersonEyes");
            if (fpEyesLayer >= 0) mirrorCam.cullingMask |= (1 << fpEyesLayer);

            float d = -Vector3.Dot(normal, planePos) - clipPlaneOffset;
            Vector4 reflectionPlane = new Vector4(normal.x, normal.y, normal.z, d);
            Matrix4x4 reflection = CalculateReflectionMatrix(reflectionPlane);

            mirrorCam.worldToCameraMatrix = mainCam.worldToCameraMatrix * reflection;

            Vector4 clipPlane = CameraSpacePlane(mirrorCam, planePos, normal, 1.0f);
            mirrorCam.projectionMatrix = mainCam.CalculateObliqueMatrix(clipPlane);

            // Unhide player's own head (LobbyPlayerBody shrinks headBone to 0.001 in LateUpdate)
            // ONLY for this mirror camera pass so they see their complete full-body self!
            Vector3 savedHeadScale = Vector3.one;
            if (playerHeadBone)
            {
                savedHeadScale = playerHeadBone.localScale;
                playerHeadBone.localScale = Vector3.one;
            }
            for (int i = 0; i < hiddenPlayerHeads.Count; i++)
                if (hiddenPlayerHeads[i]) hiddenPlayerHeads[i].enabled = true;

            // URP automatically inverts culling for negative-determinant reflection matrices;
            // only invert manually when running without an active ScriptableRenderPipeline.
            bool isSrp = GraphicsSettings.currentRenderPipeline != null;
            bool oldInvert = GL.invertCulling;
            if (!isSrp) GL.invertCulling = true;
            mirrorCam.Render();
            if (!isSrp) GL.invertCulling = oldInvert;

            if (playerHeadBone)
                playerHeadBone.localScale = savedHeadScale;
            for (int i = 0; i < hiddenPlayerHeads.Count; i++)
                if (hiddenPlayerHeads[i]) hiddenPlayerHeads[i].enabled = false;
        }
        finally
        {
            insideRendering = false;
        }
    }

    private Vector4 CameraSpacePlane(Camera cam, Vector3 pos, Vector3 normal, float sideSign)
    {
        Vector3 offsetPos = pos + normal * clipPlaneOffset;
        Matrix4x4 m = cam.worldToCameraMatrix;
        Vector3 cpos = m.MultiplyPoint(offsetPos);
        Vector3 cnormal = m.MultiplyVector(normal).normalized * sideSign;
        return new Vector4(cnormal.x, cnormal.y, cnormal.z, -Vector3.Dot(cpos, cnormal));
    }

    private static Matrix4x4 CalculateReflectionMatrix(Vector4 plane)
    {
        Matrix4x4 r = Matrix4x4.identity;
        r.m00 = 1f - 2f * plane.x * plane.x;
        r.m01 = -2f * plane.x * plane.y;
        r.m02 = -2f * plane.x * plane.z;
        r.m03 = -2f * plane.w * plane.x;

        r.m10 = -2f * plane.y * plane.x;
        r.m11 = 1f - 2f * plane.y * plane.y;
        r.m12 = -2f * plane.y * plane.z;
        r.m13 = -2f * plane.w * plane.y;

        r.m20 = -2f * plane.z * plane.x;
        r.m21 = -2f * plane.z * plane.y;
        r.m22 = 1f - 2f * plane.z * plane.z;
        r.m23 = -2f * plane.w * plane.z;
        return r;
    }

    private void OnDestroy()
    {
        if (reflectionRT)
        {
            reflectionRT.Release();
            Destroy(reflectionRT);
        }
        if (mirrorCam) Destroy(mirrorCam.gameObject);
        if (mirrorMat) Destroy(mirrorMat);
    }
}
