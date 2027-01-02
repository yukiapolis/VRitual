using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
public static class CourtyardRedesignSetup
{
    private const string AutoSentinel = "/private/tmp/run_courtyard_redesign";
    private const string PendingKey = "CourtyardRedesign.Pending";
    private const string CourtyardScene = "Assets/Scenes/Diagnostics/OpeningCourtyardPreview.unity";
    private const string MirrorFbx = "Assets/Lobby/Assets/CeremonialMirror.fbx";
    private const string GuideFbx = "Assets/Lobby/Assets/UnisexGuide_Refined.fbx";
    private const string GuideEyeTex = "Assets/Lobby/Assets/unisex_guide_eye.png";
    private const string MatDir = "Assets/Lobby/Materials";

    static CourtyardRedesignSetup()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(PendingKey, false))
            {
                SessionState.SetBool(PendingKey, false);
                EditorApplication.delayCall += Install;
            }
        };

        if (!File.Exists(AutoSentinel)) return;
        File.Delete(AutoSentinel);
        EditorApplication.delayCall += () =>
        {
            if (Application.isPlaying)
            {
                SessionState.SetBool(PendingKey, true);
                EditorApplication.isPlaying = false;
                return;
            }
            Install();
        };
    }

    [MenuItem("Tools/VRitual/Lobby/Install Starry Courtyard Redesign")]
    public static void Install()
    {
        if (Application.isPlaying) throw new Exception("Stop Play Mode first.");

        EnsureFolder("Assets/Lobby/Materials");
        EnsureFolder("Assets/Lobby/Animators");
        ConfigureImports();

        // Built-in Standard materials
        var jadeDark = MakeStandardMat("Mirror_JadeSlate_Dark.mat", new Color(0.20f, 0.30f, 0.27f), 0.38f, 0.05f);
        var jadeMid = MakeStandardMat("Mirror_JadeSlate_Mid.mat", new Color(0.27f, 0.38f, 0.34f), 0.42f, 0.05f);
        var jadeLight = MakeStandardMat("Mirror_JadeSlate_Light.mat", new Color(0.35f, 0.46f, 0.41f), 0.46f, 0.05f);

        var guideSkin = MakeStandardMat("UnisexGuide_Skin.mat", new Color(0.62f, 0.60f, 0.78f), 0.14f, 0.0f);
        var guideLips = MakeStandardMat("UnisexGuide_Lips.mat", new Color(0.60f, 0.38f, 0.46f), 0.22f, 0.0f);
        var guideHair = MakeStandardMat("UnisexGuide_Hair.mat", new Color(0.08f, 0.07f, 0.09f), 0.20f, 0.0f);
        var guideSash = MakeStandardMat("Guide_Sash_Gold.mat", new Color(0.84f, 0.66f, 0.30f), 0.14f, 0.05f);
        var guideEyes = MakeStandardMat("UnisexGuide_Eyes.mat", Color.white, 0.78f, 0.0f,
            AssetDatabase.LoadAssetAtPath<Texture2D>(GuideEyeTex));
        var guideRobe = MakeStandardMat("UnisexGuide_Robe.mat", new Color(0.95f, 0.94f, 0.92f), 0.10f, 0.0f,
            AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/albatross/Refined/Textures/robe_diffuse.jpg"),
            AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/albatross/Refined/Textures/robe_normal.jpg"));
        var guidePants = MakeStandardMat("UnisexGuide_Pants.mat", new Color(0.10f, 0.095f, 0.095f), 0.08f, 0.0f);

        var elderHair = MakeStandardMat("Villager_ElderHair.mat", new Color(0.78f, 0.78f, 0.82f), 0.18f, 0.0f);
        var elderRobe = MakeStandardMat("Villager_ElderRobe.mat", new Color(0.56f, 0.42f, 0.32f), 0.10f, 0.0f,
            AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/albatross/Refined/Textures/robe_diffuse.jpg"));
        var maleChatRobe = MakeStandardMat("Villager_KeeperRobe.mat", new Color(0.46f, 0.54f, 0.64f), 0.10f, 0.0f,
            AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/albatross/Refined/Textures/robe_diffuse.jpg"));
        var femaleChatRobe = MakeStandardMat("Villager_StargazerRobe.mat", new Color(0.50f, 0.46f, 0.62f), 0.10f, 0.0f,
            AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/albatross/Refined/Textures/robe_diffuse.jpg"));

        AssetDatabase.SaveAssets();

        var scene = EditorSceneManager.OpenScene(CourtyardScene, OpenSceneMode.Single);
        var roots = scene.GetRootGameObjects();
        var rig = roots.First(g => g.name.StartsWith("XR Origin"));
        var cam = rig.GetComponentInChildren<Camera>(true);
        var orientation = roots.SelectMany(g => g.GetComponentsInChildren<LobbyOrientation>(true)).FirstOrDefault();

        Vector3 rigPos = rig.transform.position;
        Vector3 rigFwd = Vector3.ProjectOnPlane(rig.transform.forward, Vector3.up).normalized;
        if (rigFwd.sqrMagnitude < 0.01f) rigFwd = Vector3.forward;
        Vector3 rigRight = Vector3.Cross(Vector3.up, rigFwd);

        // 0. Remove old generated objects first so physics clearance checks only see real architecture!
        foreach (string killName in new[] { "Courtyard_CeremonialMirror", "Courtyard_TribalVillagers" })
        {
            var old = scene.GetRootGameObjects().FirstOrDefault(g => g.name == killName);
            if (old) UnityEngine.Object.DestroyImmediate(old);
        }

        // Hide the exact two foreground clay armchairs ("lod" and "lod (1)" inside 场景.prefab)
        int hiddenChairs = 0;
        foreach (var t in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)))
        {
            if (!t) continue;
            if (t.name == "lod" || t.name == "lod (1)")
            {
                t.gameObject.SetActive(false);
                hiddenChairs++;
            }
        }

        // Attach LobbyPlayerCollisionGuard & ensure CharacterController is enabled on XR Origin so player CANNOT walk through NPCs or Mirror!
        var cc = rig.GetComponent<CharacterController>();
        if (cc) { cc.enabled = true; cc.stepOffset = 0.45f; }
        if (!rig.GetComponent<LobbyPlayerCollisionGuard>())
            rig.AddComponent<LobbyPlayerCollisionGuard>();

        // 1. Move XR Origin (Player Spawn) to the red-circled center doorway of the +X pillared colonnade,
        //    looking straight along -X across the courtyard toward the Grand Central Staircase!
        var stairsObj = scene.GetRootGameObjects()
            .SelectMany(g => g.GetComponentsInChildren<Transform>(true))
            .FirstOrDefault(t => t.name == "KB3D_SOL_Reusable_Stairs_B");
        float axisZ = stairsObj ? stairsObj.position.z : 0.25f;
        float floorY = SampleFloorY(new Vector3(0f, 0.2f, axisZ), 0.21f);

        // Scan along +X axis (Z = axisZ) to find the EXACT raised pillared colonnade doorway floor!
        // Note: Do NOT clamp to courtyard floorY ±0.8m — the colonnade terrace is raised above the courtyard!
        Vector3 spawnPos = new Vector3(11.8f, floorY, axisZ);
        string scanLog = "";
        bool foundTerrace = false;
        for (float sx = 8.0f; sx <= 22.0f; sx += 0.5f)
        {
            var hits = Physics.RaycastAll(new Vector3(sx, 4.5f, axisZ), Vector3.down, 6.0f, ~0, QueryTriggerInteraction.Ignore);
            float topWalkY = float.NegativeInfinity;
            foreach (var h in hits)
            {
                if (h.normal.y > 0.72f && h.point.y <= 3.2f && h.point.y > topWalkY)
                    topWalkY = h.point.y;
            }
            if (topWalkY > float.NegativeInfinity)
            {
                bool clear = IsSpotClearOfWalls(new Vector3(sx, topWalkY, axisZ), 0.48f);
                if (Mathf.Abs(sx % 2.0f) < 0.01f || (topWalkY > floorY + 0.45f && !foundTerrace))
                    scanLog += $"[{sx:F1}:y={topWalkY:F2},{(clear ? "ok" : "hit")}] ";
                // First clear spot on the raised +X colonnade terrace (just inside/under the doorway pillars!)
                if (!foundTerrace && topWalkY > floorY + 0.45f && clear)
                {
                    // Step 1.5m further onto the terrace if still clear so player spawns right in the red-circled doorway center
                    float idealX = sx + 1.5f;
                    var hits2 = Physics.RaycastAll(new Vector3(idealX, 4.5f, axisZ), Vector3.down, 6.0f, ~0, QueryTriggerInteraction.Ignore);
                    float y2 = topWalkY;
                    foreach (var h in hits2)
                        if (h.normal.y > 0.72f && h.point.y <= 3.2f && h.point.y > y2 - 0.1f) y2 = h.point.y;
                    if (IsSpotClearOfWalls(new Vector3(idealX, y2, axisZ), 0.48f))
                        spawnPos = new Vector3(idealX, y2, axisZ);
                    else
                        spawnPos = new Vector3(sx, topWalkY, axisZ);
                    foundTerrace = true;
                }
            }
        }
        rig.transform.position = spawnPos;
        rig.transform.rotation = Quaternion.LookRotation(Vector3.left); // -X straight down the grand axis!
        EditorUtility.SetDirty(rig.transform);

        rigPos = rig.transform.position;
        rigFwd = Vector3.left;
        rigRight = Vector3.forward; // Cross(Up, Left) = Forward (+Z)

        // Rebuild LobbyPlayerBody cleanly from UnisexGuide_Refined.fbx (matching bone indices, clean wrists, no mesh corruption!)
        var guidePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(GuideFbx);
        RebuildCleanPlayerBody(scene, rig, cam, orientation, spawnPos, guidePrefab, guideSkin, guideLips, guideHair, guideEyes, guideRobe, guidePants);

        // 2. ZONE A (Grand Central Staircase Focal Point — upright 2.30m Jade Mirror right at the foot of the central staircase!)
        Vector3 stairsFront = new Vector3(-7.2f, floorY, axisZ);
        if (stairsObj)
        {
            var sRend = stairsObj.GetComponentsInChildren<Renderer>(true);
            if (sRend.Length > 0)
            {
                var sb = sRend[0].bounds;
                foreach (var sr in sRend) sb.Encapsulate(sr.bounds);
                stairsFront = new Vector3(sb.max.x + 0.75f, floorY, sb.center.z);
            }
        }
        Vector3 mirrorPos = FindClearSpot(stairsFront, floorY, 0.65f, rigPos);
        Vector3 mirrorFwd = Vector3.right; // +X facing straight back toward the player doorway!
        Vector3 mirrorRight = Vector3.back; // Cross(Up, Right) = Back (-Z)

        Vector3 verifiedMirrorSize = Vector3.zero;
        var mirrorPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MirrorFbx);
        if (mirrorPrefab)
        {
            var mirrorGo = (GameObject)PrefabUtility.InstantiatePrefab(mirrorPrefab, scene);
            mirrorGo.name = "Courtyard_CeremonialMirror";
            mirrorGo.transform.position = mirrorPos;
            mirrorGo.transform.localScale = Vector3.one; // Exact 1:1 2.30m height — NEVER scale by thickness!

            var stoneMesh = mirrorGo.transform.Find("Mirror_JadeCrystalFrame")?.GetComponent<MeshRenderer>();
            if (stoneMesh) stoneMesh.sharedMaterials = new[] { jadeDark, jadeMid, jadeLight };
            var surfRenderer = mirrorGo.transform.Find("MirrorSurface")?.GetComponent<Renderer>();

            // Stand the mirror cleanly UPRIGHT (pick the rotation where Y is the tallest ~2.3m axis and thickness Z < 0.4m!)
            Quaternion[] uprightTests = {
                Quaternion.identity,
                Quaternion.Euler(-90f, 0f, 0f),
                Quaternion.Euler(90f, 0f, 0f)
            };
            Quaternion bestUpright = Quaternion.identity;
            float bestHeight = 0f;
            if (stoneMesh)
            {
                foreach (var q in uprightTests)
                {
                    mirrorGo.transform.rotation = q;
                    var sz = stoneMesh.bounds.size;
                    if (sz.y > bestHeight)
                    {
                        bestHeight = sz.y;
                        bestUpright = q;
                    }
                }
            }
            // Apply upright pitch first, then yaw around World Y to face directly toward the player
            mirrorGo.transform.rotation = Quaternion.LookRotation(mirrorFwd) * bestUpright;

            // Only scale if FBX imported at cm (maxDim < 0.5m) — use maxDim, NEVER thickness!
            if (stoneMesh)
            {
                var sz = stoneMesh.bounds.size;
                float maxDim = Mathf.Max(sz.x, Mathf.Max(sz.y, sz.z));
                if (maxDim > 0.001f && maxDim < 0.5f)
                {
                    mirrorGo.transform.localScale = Vector3.one * (2.30f / maxDim);
                }
                // Snap bottom cleanly to floorY
                mirrorGo.transform.position += Vector3.up * (floorY - stoneMesh.bounds.min.y);
            }
            // Verify MirrorSurface faces toward player (flip 180° around World Y if facing away)
            if (stoneMesh && surfRenderer)
            {
                Vector3 surfOffset = Vector3.ProjectOnPlane(surfRenderer.bounds.center - stoneMesh.bounds.center, Vector3.up);
                Vector3 toPlayer = Vector3.ProjectOnPlane(rigPos - mirrorGo.transform.position, Vector3.up);
                if (surfOffset.sqrMagnitude > 0.00001f && Vector3.Dot(surfOffset, toPlayer) < 0f)
                {
                    mirrorGo.transform.Rotate(0f, 180f, 0f, Space.World);
                }
                verifiedMirrorSize = stoneMesh.bounds.size;
            }

            var mirrorComp = mirrorGo.AddComponent<LobbyPlanarMirror>();
            mirrorComp.mirrorSurface = surfRenderer;

            // Solid BoxCollider matching exact upright world bounds so player cannot walk through the mirror!
            var box = mirrorGo.AddComponent<BoxCollider>();
            if (stoneMesh)
            {
                var b = stoneMesh.bounds;
                box.center = mirrorGo.transform.InverseTransformPoint(b.center);
                Vector3 localSz = mirrorGo.transform.InverseTransformVector(b.size);
                box.size = new Vector3(
                    Mathf.Max(0.24f, Mathf.Abs(localSz.x)),
                    Mathf.Max(0.24f, Mathf.Abs(localSz.y)),
                    Mathf.Max(0.24f, Mathf.Abs(localSz.z)));
            }

            var ml = new GameObject("MirrorStarlightFill");
            ml.transform.SetParent(mirrorGo.transform, false);
            ml.transform.position = mirrorGo.transform.position + Vector3.up * 1.35f + mirrorFwd * 1.25f;
            var pt = ml.AddComponent<Light>();
            pt.type = LightType.Point;
            pt.color = new Color(0.84f, 0.94f, 0.96f);
            pt.intensity = 1.25f;
            pt.range = 4.5f;
        }

        // Refined Unisex Guide stands right beside the mirror at the staircase (solid CapsuleCollider, zero walking through!)
        var oldGuide = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "Lobby_Unisex_Test");
        Vector3 guideDesired = mirrorPos + Vector3.forward * 1.45f + Vector3.right * 0.55f;
        Vector3 guidePos = FindClearSpot(guideDesired, floorY, 0.65f, rigPos);
        Quaternion guideRot = Quaternion.LookRotation(Vector3.ProjectOnPlane(rigPos - guidePos, Vector3.up).normalized);
        if (oldGuide) UnityEngine.Object.DestroyImmediate(oldGuide);

        var guideGo = (GameObject)PrefabUtility.InstantiatePrefab(guidePrefab, scene);
        guideGo.name = "Lobby_Unisex_Test";
        guideGo.transform.position = guidePos;
        guideGo.transform.rotation = guideRot;
        guideGo.transform.localScale = Vector3.one * 0.1f;

        ApplyGuideMaterials(guideGo, guideSkin, guideLips, guideHair, guideSash, guideEyes, guideRobe, guidePants);
        AddSolidNpcCollider(guideGo, 0.1f);
        var guideAnim = guideGo.GetComponent<Animator>();
        guideAnim.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Lobby/LobbyPlayerBody.controller");
        guideAnim.applyRootMotion = false;
        guideAnim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        var behavior = guideGo.AddComponent<LobbyGuideBehavior>();
        behavior.viewer = cam ? cam.transform : null;
        behavior.noticeDistance = 3.2f;
        behavior.greetDistance = 2.2f;
        behavior.humClips = LoadAudioClips("UnisexGuide_Greeting.mp3", "UnisexGuide_Cue_02.mp3", "UnisexGuide_Cue_03.mp3");

        AddGuideFireflyHalo(guideGo.transform);

        if (orientation)
        {
            orientation.guide = guideGo.transform;
            EditorUtility.SetDirty(orientation);
        }
        foreach (var prox in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<LobbyRolePanelProximity>(true)))
        {
            prox.guide = guideGo.transform;
            EditorUtility.SetDirty(prox);
        }

        // 2. ZONE B & ZONE C — Spacious, Zero-Clone, Zero-Pillar-Clipping Tribe Zones (>= 5.5m from spawn!)
        var crowdRoot = new GameObject("Courtyard_TribalVillagers");
        SceneManager.MoveGameObjectToScene(crowdRoot, scene);

        var manPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/albatross/Refined/AlbatrossMan_Refined.fbx");
        var womanPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/albatross/Refined/AlbatrossWoman_Refined.fbx");

        var ctrlSit = EnsureSingleClipController("Assets/Lobby/Animators/Elder_Meditate.controller", "Assets/Models/Human/Sitting Idle.fbx");
        var ctrlTalkF = EnsureSingleClipController("Assets/Lobby/Animators/Villager_Talk_F.controller", "Assets/Models/Human/Idle.fbx");
        var ctrlTalkM = EnsureSingleClipController("Assets/Lobby/Animators/Villager_Talk_M.controller", "Assets/Models/Human/Idle.fbx");

        // ZONE B (South/Left courtyard flank, well clear of central doorway->staircase path): Solo Silver-Haired Elder meditating
        Vector3 elderPos = Vector3.zero;
        if (manPrefab)
        {
            elderPos = FindClearSpot(new Vector3(1.5f, floorY, axisZ - 4.4f), floorY, 0.85f, rigPos);
            var elderRot = Quaternion.LookRotation(Vector3.ProjectOnPlane(new Vector3(0f, floorY, axisZ) - elderPos, Vector3.up).normalized);
            var elder = SpawnVillager("Villager_Elder", manPrefab, crowdRoot.transform, elderPos, elderRot, Vector3.one, ctrlSit);
            OverrideMat(elder, "Object_2", elderHair);
            OverrideMat(elder, "clothePadme", elderRobe);
            AddSolidNpcCollider(elder, 1.0f);
            AddSoftTribeLight(elder.transform, new Color(0.95f, 0.85f, 0.72f), 0.60f);

            var stoolPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/RitualProps/CeremonialStool.fbx");
            if (stoolPrefab)
            {
                var stool = (GameObject)PrefabUtility.InstantiatePrefab(stoolPrefab);
                stool.name = "Elder_SeatStool";
                stool.transform.SetParent(crowdRoot.transform, true);
                stool.transform.position = elderPos;
                stool.transform.rotation = elderRot;
            }

            var elderVoice = elder.AddComponent<LobbyProximityAmbientVoice>();
            elderVoice.triggerDistance = 2.1f;
            elderVoice.stopDistance = 3.0f;
            elderVoice.clips = LoadAudioClips("Villager_ElderMeditate_01.mp3", "Villager_ElderMeditate_02.mp3");
        }

        // ZONE C (North-East courtyard flank, well separated from Stargazer at (-3.0, 4.2) and Elder at (1.5, -4.4))
        Vector3 pairPos = Vector3.zero;
        if (womanPrefab && manPrefab)
        {
            pairPos = FindClearSpot(new Vector3(4.6f, floorY, axisZ + 4.3f), floorY, 1.15f, rigPos);
            Vector3 pA = pairPos - Vector3.right * 0.55f; pA.y = SampleFloorY(pA, floorY);
            Vector3 pB = pairPos + Vector3.right * 0.55f; pB.y = SampleFloorY(pB, floorY);

            var vA = SpawnVillager("Villager_CompanionA", womanPrefab, crowdRoot.transform,
                pA, Quaternion.LookRotation((pB - pA).normalized), Vector3.one, ctrlTalkF);
            OverrideMat(vA, "clothePadme", femaleChatRobe);
            AddSolidNpcCollider(vA, 1.0f);

            var vB = SpawnVillager("Villager_CompanionB", manPrefab, crowdRoot.transform,
                pB, Quaternion.LookRotation((pA - pB).normalized), Vector3.one * 0.98f, ctrlTalkM);
            OverrideMat(vB, "clothePadme", maleChatRobe);
            AddSolidNpcCollider(vB, 1.0f);

            AddSoftTribeLight(vA.transform, new Color(0.95f, 0.88f, 0.74f), 0.55f);

            var chatterGo = new GameObject("Villager_CompanionChatter");
            chatterGo.transform.SetParent(crowdRoot.transform, false);
            var chatter = chatterGo.AddComponent<LobbyVillagerChatter>();
            chatter.speakerA = vA.transform;
            chatter.speakerB = vB.transform;
            chatter.triggerDistance = 2.1f;
            chatter.stopDistance = 3.0f;
            chatter.clipsA = LoadAudioClips("Villager_FemaleChat_01.mp3", "Villager_FemaleChat_02.mp3", "Villager_FemaleChat_03.mp3");
            chatter.clipsB = LoadAudioClips("Villager_MaleChat_01.mp3", "Villager_MaleChat_02.mp3", "Villager_MaleChat_03.mp3");
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();

        string summary = $"Installed v5.2 OK | hiddenChairs={hiddenChairs} | spawn={spawnPos} | mirrorPos={mirrorPos} | mirrorSize={verifiedMirrorSize} | guide={guidePos} | elder={elderPos} | chatPair={pairPos}\nscan: {scanLog}\n";
        File.WriteAllText("/private/tmp/courtyard_setup_log.txt", summary);
        Debug.Log("[CourtyardRedesignSetup] " + summary);
    }

    private static bool IsSpotClearOfWalls(Vector3 pos, float radius)
    {
        Vector3 p0 = pos + Vector3.up * (radius + 0.25f);
        Vector3 p1 = pos + Vector3.up * 1.65f;
        var overlaps = Physics.OverlapCapsule(p0, p1, radius, ~0, QueryTriggerInteraction.Ignore);
        foreach (var c in overlaps)
        {
            if (!c || c.isTrigger) continue;
            if (c.bounds.max.y <= pos.y + 0.30f) continue;
            if (c.bounds.min.y >= pos.y + 2.10f) continue;
            return false;
        }
        return true;
    }

    private static AudioClip[] LoadAudioClips(params string[] fileNames)
    {
        var list = new List<AudioClip>();
        foreach (var fn in fileNames)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/LobbyVoice/" + fn);
            if (clip) list.Add(clip);
        }
        return list.ToArray();
    }

    private static void AddSolidNpcCollider(GameObject npc, float rootScale)
    {
        var col = npc.GetComponent<CapsuleCollider>();
        if (!col) col = npc.AddComponent<CapsuleCollider>();
        float inv = 1f / Mathf.Max(0.01f, rootScale);
        col.radius = 0.34f * inv;
        col.height = 1.75f * inv;
        col.center = new Vector3(0f, 0.88f * inv, 0f);
        col.isTrigger = false;
    }

    private static float SampleFloorY(Vector3 pos, float fallbackY)
    {
        var hits = Physics.RaycastAll(pos + Vector3.up * 2.5f, Vector3.down, 5f, ~0, QueryTriggerInteraction.Ignore);
        float best = fallbackY;
        float bestDist = float.PositiveInfinity;
        foreach (var h in hits)
        {
            if (h.normal.y > 0.7f && Mathf.Abs(h.point.y - fallbackY) < 0.8f && h.distance < bestDist)
            {
                bestDist = h.distance;
                best = h.point.y;
            }
        }
        return best;
    }

    private static Vector3 FindClearSpot(Vector3 desired, float floorY, float clearanceRadius, Vector3 avoidRigPos)
    {
        // Spiral search around desired position until Physics.OverlapCapsule finds zero walls/pillars/fountains!
        for (int ring = 0; ring <= 8; ring++)
        {
            int steps = ring == 0 ? 1 : ring * 8;
            float r = ring * 0.45f;
            for (int s = 0; s < steps; s++)
            {
                float ang = (2f * Mathf.PI * s) / steps;
                Vector3 cand = desired + new Vector3(Mathf.Cos(ang) * r, 0f, Mathf.Sin(ang) * r);
                cand.y = SampleFloorY(cand, floorY);
                if (Vector3.Distance(new Vector3(cand.x, 0, cand.z), new Vector3(avoidRigPos.x, 0, avoidRigPos.z)) < 1.8f)
                    continue;
                Vector3 p0 = cand + Vector3.up * (clearanceRadius + 0.15f);
                Vector3 p1 = cand + Vector3.up * 1.65f;
                var overlaps = Physics.OverlapCapsule(p0, p1, clearanceRadius, ~0, QueryTriggerInteraction.Ignore);
                bool blocked = false;
                foreach (var c in overlaps)
                {
                    if (!c || c.isTrigger) continue;
                    // Ignore flat ground floor colliders
                    if (c.bounds.max.y <= cand.y + 0.18f) continue;
                    blocked = true;
                    break;
                }
                if (!blocked) return cand;
            }
        }
        desired.y = floorY;
        return desired;
    }

    private static void RebuildCleanPlayerBody(
        Scene scene, GameObject rig, Camera cam, LobbyOrientation orientation, Vector3 spawnPos,
        GameObject guidePrefab, Material skin, Material lips, Material hair, Material eyes, Material robe, Material pants)
    {
        if (!guidePrefab || !rig || !cam) return;
        var oldBody = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "LobbyPlayerBody");
        if (oldBody) UnityEngine.Object.DestroyImmediate(oldBody);

        var body = (GameObject)PrefabUtility.InstantiatePrefab(guidePrefab, scene);
        body.name = "LobbyPlayerBody";
        body.transform.position = spawnPos;
        body.transform.rotation = rig.transform.rotation;
        body.transform.localScale = Vector3.one * 0.1f;

        ApplyGuideMaterials(body, skin, lips, hair, null, eyes, robe, pants);
        // Hide the NPC Guide's ceremonial sash on the player avatar
        foreach (var t in body.GetComponentsInChildren<Transform>(true))
            if (t && t.name.Contains("Sash")) t.gameObject.SetActive(false);

        var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Lobby/LobbyPlayerBody.controller");
        var animator = body.GetComponent<Animator>();
        if (animator)
        {
            if (controller) animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        }

        var allRig = rig.GetComponentsInChildren<Transform>(true);
        var ik = body.GetComponent<UniversalIKController>() ?? body.AddComponent<UniversalIKController>();
        ik.enableHeadIK = false;

        var hands = body.GetComponent<FemaleHandTrackingPreview>() ?? body.AddComponent<FemaleHandTrackingPreview>();
        hands.ik = ik;
        hands.leftController = allRig.FirstOrDefault(t => t.name == "Left Controller");
        hands.rightController = allRig.FirstOrDefault(t => t.name == "Right Controller");

        var follow = body.GetComponent<LobbyPlayerBody>() ?? body.AddComponent<LobbyPlayerBody>();
        follow.viewer = cam.transform;
        follow.rig = rig.transform;
        follow.animator = animator;

        // Hide head-only meshes in first-person view (LobbyPlanarMirror unhides them during mirror render!)
        foreach (var r in body.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (r.bones.Length > 0 && r.bones.All(b => b && (b.name.Contains("Head") || b.name.Contains("Neck"))))
                r.enabled = false;
        }

        if (orientation)
        {
            orientation.playerBody = follow;
            EditorUtility.SetDirty(orientation);
        }
        EditorUtility.SetDirty(body);
    }

    private static void ConfigureImports()
    {
        var gImp = AssetImporter.GetAtPath(GuideFbx) as ModelImporter;
        if (gImp != null && gImp.animationType != ModelImporterAnimationType.Human)
        {
            gImp.animationType = ModelImporterAnimationType.Human;
            gImp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            gImp.importBlendShapes = true;
            gImp.SaveAndReimport();
        }
    }

    private static void ApplyGuideMaterials(GameObject go, Material skin, Material lips, Material hair, Material sash, Material eyes, Material robe, Material pants)
    {
        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
        {
            string n = r.name;
            if (n.StartsWith("bod"))
            {
                var mats = r.sharedMaterials;
                if (mats.Length >= 1) mats[0] = skin;
                if (mats.Length >= 2) mats[1] = lips;
                r.sharedMaterials = mats;
            }
            else if (n.Contains("Hair") || n.Contains("brows") || n.Contains("eyelashes"))
                r.sharedMaterial = hair;
            else if (n.Contains("Sash") && sash != null)
                r.sharedMaterial = sash;
            else if (n.StartsWith("eye."))
                r.sharedMaterial = eyes;
            else if (n.Contains("clothePadme"))
                r.sharedMaterial = robe;
            else if (n.StartsWith("Object_29"))
                r.sharedMaterial = pants;
        }
    }

    private static GameObject SpawnVillager(string name, GameObject prefab, Transform parent, Vector3 pos, Quaternion rot, Vector3 scale, RuntimeAnimatorController ctrl)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.name = name;
        go.transform.SetParent(parent, true);
        go.transform.position = pos;
        go.transform.rotation = rot;
        go.transform.localScale = scale;
        var anim = go.GetComponent<Animator>();
        if (anim && ctrl)
        {
            anim.runtimeAnimatorController = ctrl;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
        }
        return go;
    }

    private static void OverrideMat(GameObject root, string childName, Material mat)
    {
        if (!mat) return;
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            if (r.name == childName) r.sharedMaterial = mat;
    }

    private static void AddSoftTribeLight(Transform parent, Color color, float intensity)
    {
        var lgo = new GameObject("TribeSoftLight");
        lgo.transform.SetParent(parent, false);
        lgo.transform.localPosition = new Vector3(0f, 1.8f, 0.8f);
        var l = lgo.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = color;
        l.intensity = intensity;
        l.range = 3.8f;
    }

    private static void AddGuideFireflyHalo(Transform guideRoot)
    {
        var go = new GameObject("GuideStarlightMotes");
        go.transform.SetParent(guideRoot, false);
        go.transform.localPosition = new Vector3(0f, 13.5f, 0f);
        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.startLifetime = 4.5f;
        main.startSpeed = 0.06f;
        main.startSize = 0.038f;
        main.maxParticles = 10;
        main.startColor = new Color(1.0f, 0.92f, 0.64f, 0.85f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var em = ps.emission;
        em.rateOverTime = 2.0f;
        var sh = ps.shape;
        sh.shapeType = ParticleSystemShapeType.Sphere;
        sh.radius = 0.65f;
        var psr = go.GetComponent<ParticleSystemRenderer>();
        var mat = new Material(Shader.Find("Particles/Standard Unlit"));
        mat.color = new Color(1.0f, 0.93f, 0.65f, 0.9f);
        psr.sharedMaterial = mat;

        var lgo = new GameObject("GuideWarmStarlight");
        lgo.transform.SetParent(guideRoot, false);
        lgo.transform.localPosition = new Vector3(0f, 15.5f, 5.5f);
        var l = lgo.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = new Color(1.0f, 0.91f, 0.68f);
        l.intensity = 0.95f;
        l.range = 4.2f;
    }

    private static RuntimeAnimatorController EnsureSingleClipController(string ctrlPath, string clipFbxPath)
    {
        var existing = AssetDatabase.LoadAssetAtPath<AnimatorController>(ctrlPath);
        if (existing) return existing;
        var clip = AssetDatabase.LoadAllAssetsAtPath(clipFbxPath).OfType<AnimationClip>()
            .FirstOrDefault(c => !c.name.StartsWith("__preview__"));
        var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
        var st = ctrl.layers[0].stateMachine.AddState("Loop");
        st.motion = clip;
        ctrl.layers[0].stateMachine.defaultState = st;
        EditorUtility.SetDirty(ctrl);
        return ctrl;
    }

    private static Material MakeStandardMat(string fileName, Color color, float smoothness, float metallic, Texture2D albedo = null, Texture2D normal = null)
    {
        string path = Path.Combine(MatDir, fileName);
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!mat)
        {
            mat = new Material(Shader.Find("Standard"));
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.SetColor("_Color", color);
        mat.SetFloat("_Glossiness", smoothness);
        mat.SetFloat("_Metallic", metallic);
        if (albedo) mat.SetTexture("_MainTex", albedo);
        if (normal)
        {
            mat.EnableKeyword("_NORMALMAP");
            mat.SetTexture("_BumpMap", normal);
            mat.SetFloat("_BumpScale", 0.65f);
        }
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static void EnsureFolder(string folderPath)
    {
        string[] parts = folderPath.Split('/');
        string cur = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = cur + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next))
                AssetDatabase.CreateFolder(cur, parts[i]);
            cur = next;
        }
    }
}
