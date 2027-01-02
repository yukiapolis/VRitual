using System.Collections.Generic;
using UnityEngine;

// The two seated FBXs are pose and skin references only. Reuse the live skeleton,
// including the original IK targets and face, with no second Animator.
[DefaultExecutionOrder(90)]
public sealed class B37SeatedWardrobe : MonoBehaviour
{
    readonly struct Joint
    {
        public readonly Transform bone;
        public readonly Quaternion rotation;
        public readonly int group;
        public Joint(Transform bone, Quaternion rotation, int group)
        { this.bone = bone; this.rotation = rotation; this.group = group; }
    }

    readonly List<Joint> joints = new();
    // Keep the original renderer and its visibility flags. The paired bow
    // reads those flags when it takes over both hosts.
    sealed class Garment
    {
        public SkinnedMeshRenderer renderer;
        public Mesh original, fitted;
        public Transform[] originalBones, fittedBones;
        public Bounds bounds;
        public void Wear(bool active)
        {
            if (!renderer) return;
            renderer.bones = active ? fittedBones : originalBones;
            renderer.sharedMesh = active ? fitted : original;
            renderer.localBounds = bounds;
        }
    }

    readonly List<Garment> garmentsToFit = new();
    readonly List<SkinnedMeshRenderer> additions = new();
    MaterialPropertyBlock contact;
    static readonly int Rest = Shader.PropertyToID("_Rest");
    SkinnedMeshRenderer lapPanel;
    SpriteRenderer groundContact;
    Sprite contactSprite;
    Transform spine, neck, hips, support;
    float hipClearance;

    public void SetSupport(Transform surface, float clearance)
    {
        support = surface;
        hipClearance = clearance;
    }

    Animator actor;
    RitualSeatedHostHands hands;
    static readonly int Down = Animator.StringToHash("CrossSeat_Down");
    static readonly int Up = Animator.StringToHash("CrossSeat_Up");
    int sitting, pose;
    bool floorSeat;
    float blend, left, right;
    bool dressed, pairedLastFrame;
    internal bool PairedBow { get; set; }
    readonly List<Joint> idleArms = new();
    readonly float[] idleWeight = new float[2];
    UniversalIKController ik;
    static readonly int Idle = Animator.StringToHash("idle");
    internal const float HandRatio = .92f;

    // Use the Blender rest pose only for free arms. Never blend an active
    // prop, a greeting or a seated target back towards the idle pose.
    void RestArms(AnimatorStateInfo state)
    {
        if (idleArms.Count == 0) return;
        bool idle = state.shortNameHash == Idle && !actor.IsInTransition(0)
            && !actor.GetBool(sitting) && !actor.GetBool("Walk") && !actor.GetBool("DunXia");
        for (int i = 0; i < 2; i++)
        {
            bool busy = ik && ik.isActiveAndEnabled && ik.enableIK &&
                (i == 0 ? ik.enableLeftHandIK && ik.leftHandTarget : ik.enableRightHandIK && ik.rightHandTarget);
            idleWeight[i] = busy ? 0f : Mathf.MoveTowards(idleWeight[i], idle ? 1f : 0f, Time.deltaTime / .18f);
        }
        foreach (var j in idleArms)
            if (idleWeight[j.group] > 0f)
                j.bone.localRotation = Quaternion.Slerp(j.bone.localRotation,j.rotation,idleWeight[j.group]);
    }
    public bool Seated => dressed;

    public static void Install(Animator actor, bool floor)
    {
        if (actor.TryGetComponent<B37SeatedWardrobe>(out _)) return;
        var source = Resources.Load<GameObject>("Art37/Seated/" + (floor ? "Woman" : "Man"));
        var linen = Resources.Load<Material>("Art37/Seated/Linen");
        if (!source || !linen) { Debug.LogWarning("Missing seated wardrobe", actor); return; }
        var component = actor.gameObject.AddComponent<B37SeatedWardrobe>();
        component.Bind(actor, source, floor, linen);
    }

    void Bind(Animator host, GameObject source, bool floor, Material linen)
    {
        actor = host;
        floorSeat = floor;
        contact = new MaterialPropertyBlock();
        hips = actor.GetBoneTransform(HumanBodyBones.Hips);
        spine = actor.GetBoneTransform(HumanBodyBones.Spine);
        neck = actor.GetBoneTransform(HumanBodyBones.Neck);
        sitting = Animator.StringToHash(floor ? "SitDown" : "Sit");
        pose = Animator.StringToHash(floor ? "SitDown" : "sit");
        var bones = new Dictionary<string, Transform>();
        var garments = new Dictionary<string, SkinnedMeshRenderer>();
        foreach (var t in actor.GetComponentsInChildren<Transform>(true)) bones[t.name] = t;
        foreach (var r in actor.GetComponentsInChildren<SkinnedMeshRenderer>(true)) garments[r.name] = r;
        var parts = source.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        var wrap = floor ? "Drape Woman" : "Drape Man";
        if (!garments.ContainsKey("clothePadme") || !garments.ContainsKey(wrap) ||
            (floor && !garments.ContainsKey("Object_29"))) { enabled = false; return; }
        if (floor)
        {
            ik = host.GetComponent<UniversalIKController>();
            var idle = Resources.Load<GameObject>("Art37/Seated/WomanIdle");
            if (idle)
            {
                foreach (var t in idle.GetComponentsInChildren<Transform>(true))
                {
                    if (!t.name.StartsWith("mixamorig:") || !bones.TryGetValue(t.name, out var joint)) continue;
                    var name = t.name.Substring("mixamorig:".Length);
                    if (name.Contains("Arm") || name.Contains("Hand") || name.Contains("Shoulder"))
                        idleArms.Add(new Joint(joint, t.localRotation, name.StartsWith("Left") ? 0 : 1));
                }
                foreach (var part in idle.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    var name = part.name == "Top" ? "clothePadme" : part.name == "Bangle" ? "Object_67" : "Object_29";
                    if (!garments.TryGetValue(name, out var current)) continue;
                    var map = part.bones;
                    for (int i = 0; i < map.Length; i++) map[i] = bones[map[i].name];
                    var bounds = current.localBounds;
                    current.bones = map;
                    current.sharedMesh = part.sharedMesh;
                    current.localBounds = bounds;
                }
            }
        }
        else
        {
            // Keep the forearms, root and tracked guest at their existing scale.
            bones["mixamorig:LeftHand"].localScale *= HandRatio;
            bones["mixamorig:RightHand"].localScale *= HandRatio;
        }
        foreach (var t in source.GetComponentsInChildren<Transform>(true))
        {
            if (!t.name.StartsWith("mixamorig:")) continue;
            if (!bones.TryGetValue(t.name, out var bone))
            {
                Debug.LogWarning("Missing seat bone " + t.name, host);
                enabled = false; return;
            }
            var key = t.name.Substring("mixamorig:".Length);
            if (key.Contains("Neck") || key.Contains("Head") || key.Contains("Eye")) continue;
            bool arm = key.Contains("Shoulder") || key.Contains("Arm") || key.Contains("Hand");
            int group = arm ? (key.StartsWith("Left") ? 1 : 2) : key.StartsWith("Spine") ? 3 : 0;
            var rotation = t.localRotation;
            if (!floor && (key == "LeftFoot" || key == "RightFoot"))
            {
                // In the seated FBX the boots rest on their heels. Pitch each
                // sole around its own transverse axis, leaving the knees alone.
                bool leftFoot = key == "LeftFoot";
                var toe = t.Find(leftFoot ? "mixamorig:LeftToeBase" : "mixamorig:RightToeBase");
                if (toe)
                {
                    var axis = Quaternion.Inverse(t.rotation) * Vector3.Cross(Vector3.up, toe.position - t.position);
                    rotation *= Quaternion.AngleAxis(leftFoot ? 3.5f : 4.5f, axis);
                }
            }
            joints.Add(new Joint(bone, rotation, group));
        }

        foreach (var part in parts)
        {
            bool lap = part.name == "Lap", cuff = part.name == "Cuff";
            string original = part.name == "Wrap" ? wrap : cuff || part.name == "Pants" ? (floor ? "Object_29" : "pants.001") : "clothePadme";
            // The fitted bracelet follows the existing wrist and restores with the sleeves.
            if (floor && part.name == "Bangle")
            {
                if (!garments.ContainsKey("Object_67")) continue;
                original = "Object_67";
            }
            var prior = garments[original];
            var mapping = part.bones;
            for (int i = 0; i < mapping.Length; ++i) mapping[i] = bones[mapping[i].name];
            if (!lap && !cuff)
            {
                garmentsToFit.Add(new Garment { renderer = prior, original = prior.sharedMesh,
                    originalBones = prior.bones, bounds = prior.localBounds,
                    fitted = part.sharedMesh, fittedBones = mapping });
                continue;
            }
            var go = new GameObject("Seated " + part.name) { layer = prior.gameObject.layer };
            go.transform.SetParent(actor.transform, false);
            var skin = go.AddComponent<SkinnedMeshRenderer>();
            skin.enabled = false;
            skin.sharedMesh = part.sharedMesh;
            skin.rootBone = prior.rootBone;
            skin.bones = mapping;
            skin.localBounds = prior.localBounds;
            skin.sharedMaterial = lap ? linen : prior.sharedMaterial;
            skin.quality = SkinQuality.Bone4;
            if (lap) lapPanel = skin;
            additions.Add(skin);
        }
        if (floor)
        {
            var mask = Resources.Load<Texture2D>("Art37/Seated/WomanContact");
            if (!mask) return;
            var go = new GameObject("Seated contact") { layer = lapPanel.gameObject.layer };
            go.transform.SetParent(actor.transform, false);
            groundContact = go.AddComponent<SpriteRenderer>();
            groundContact.enabled = false;
            contactSprite = Sprite.Create(mask, new Rect(0,0,mask.width,mask.height),
                new Vector2(.5f,.5f), mask.width / 1.28f, 0, SpriteMeshType.FullRect);
            groundContact.sprite = contactSprite;
        }
    }

    // A soft contact mask baked from the posed trousers and feet. The front
    // floor is static, so keep the mask horizontal even when the torso turns.
    void UpdateGroundContact(float weight)
    {
        if (!support || !groundContact) return;
        float surface = support.position.y + RitualSpaceBindings.FrontTile;
        float lift = hips.position.y - (support.position.y + hipClearance);
        float opacity = weight * (1f - Mathf.InverseLerp(.002f, .075f, Mathf.Abs(lift)));
        groundContact.enabled = opacity > .001f && lapPanel.enabled && !lapPanel.forceRenderingOff;
        if (!groundContact.enabled) return;
        var forward = Vector3.ProjectOnPlane(actor.transform.forward, Vector3.up).normalized;
        var center = hips.position + forward * .24f;
        center.y = surface + .001f;
        groundContact.transform.SetPositionAndRotation(center, Quaternion.LookRotation(Vector3.up, forward));
        groundContact.color = new Color(1f, 1f, 1f, opacity);
    }

    void OnDestroy()
    {
        if (contactSprite) Destroy(contactSprite);
        if (groundContact) Destroy(groundContact.gameObject);
    }

    void Dress(bool value)
    {
        if (value == dressed) return;
        dressed = value;
        foreach (var garment in garmentsToFit) garment.Wear(value);
        foreach (var r in additions) if (r) r.enabled = value;
    }

    void LateUpdate()
    {
        if (!hands) hands = GetComponent<RitualSeatedHostHands>();
        if (!actor.isActiveAndEnabled) { ResetPose(); return; }
        var state = actor.GetCurrentAnimatorStateInfo(0);
        if (floorSeat) RestArms(state);
        bool inPose = state.shortNameHash == pose;
        bool settled = inPose && actor.GetBool(sitting) && !actor.IsInTransition(0);
        // Keep the draped panel through the low portion of the floor transition.
        // The unmodified animation takes over as the knees unfold.
        if (floorSeat)
        {
            settled = inPose || (state.shortNameHash == Down && state.normalizedTime > .78f)
                || (state.shortNameHash == Up && state.normalizedTime < .21f);
        }
        float step = Time.deltaTime / (floorSeat ? .17f : .24f);
        blend = Mathf.MoveTowards(blend, settled ? 1f : 0f, step);
        // The lap is hip-bound. Exchange the leg skins only once the shins fit underneath it.
        Dress(floorSeat ? blend >= .99f : blend >= (dressed ? .53f : .76f));
        if (blend <= 0f)
        {
            if (groundContact) groundContact.enabled = false;
            left = right = 0f;
            return;
        }
        // Drop ownership immediately for a prop. The serving/meal/bow solvers
        // run later in LateUpdate and must always have the final word.
        bool landing = floorSeat && settled && actor.GetBool(sitting);
        bool restLeft = hands && (hands.Resting(true) || (landing && hands.FreeForLanding(true)));
        bool restRight = hands && (hands.Resting(false) || (landing && hands.FreeForLanding(false)));
        // Keep the hidden seated source ready for the paired bow's crossfade.
        // On release the hand targets are reacquired in the next Update.
        bool paired = PairedBow;
        if (paired || (pairedLastFrame && restRight))
            restLeft = restRight = true;
        pairedLastFrame = paired;
        left = restLeft ? Mathf.Min(blend, left + step) : 0f;
        right = restRight ? Mathf.Min(blend, right + step) : 0f;
        float legs = Mathf.SmoothStep(0f, 1f, blend);
        // Follow the physical support with the whole seated pose. Bending the
        // knees alone pushes the thighs through the fitted lap panel.
        if (support)
        {
            var p = hips.position;
            p.y = Mathf.Lerp(p.y, support.position.y + hipClearance, legs);
            hips.position = p;
        }
        float l = Mathf.SmoothStep(0f, 1f, left), r = Mathf.SmoothStep(0f, 1f, right);
        var chestBase = spine.rotation;
        var neckAim = neck.rotation;
        float torso = Mathf.Min(l, r);
        foreach (var j in joints)
        {
            float weight = j.group == 0 ? legs : j.group == 1 ? l : j.group == 2 ? r : Mathf.Min(l,r);
            if (j.bone == spine)
                spine.rotation = Quaternion.Slerp(chestBase, spine.parent.rotation * j.rotation, torso);
            else if (weight > 0)
                j.bone.localRotation = Quaternion.Slerp(j.bone.localRotation, j.rotation, weight);
        }
        if (!floorSeat) neck.rotation = neckAim;
        else UpdateGroundContact(legs);
        if (dressed)
        {
            contact.SetVector(Rest, new Vector4(l, r, 0, 0));
            lapPanel.SetPropertyBlock(contact);
        }
    }

    void OnDisable() => ResetPose();

    void ResetPose()
    {
        if (groundContact) groundContact.enabled = false;
        Dress(false);
        pairedLastFrame = false;
        blend = left = right = 0f;
    }
}
