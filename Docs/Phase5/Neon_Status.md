# Phase 5 · Neon Status & Art/Shader Contract (SEQ 34)

- **Owner:** Neon (Unity Editor, Blender, Shaders, Materials, Animations, Courtyard Scene, VFX, Preview Media)
- **Last Updated:** 2026-12-29 23:04 CET (SEQ 34 — Mirror VFX v1 + Guide Albatross Suite v1 + Courtyard 4-NPC Polish, Soft Particles & Gaze Lighting Complete)
- **Active Local Project Root (Migrated off iCloud per Yuki Option B):** `/Users/yuki/Projects/VRitual-Animation-new-` *(clean SSD clone from `vritual-refined` + 100% lossless overlay of all 339 Phase 4 & Phase 5 files; 0 dataless files; `OpeningRitualPreview.unity` untouched)*
- **Unity Lock:** `NEON` (Play Mode **STOPPED**, `OpeningCourtyardPreview.unity` clean `isDirty=False`)

---

## 1. Pre-Phase-5 Backup
- **Backup Path:** `/Users/yuki/.gemini/antigravity/scratch/VRitual_Phase5_Backup_2026-12-29/` (`manifest_sha256.txt` verified for `OpeningCourtyardPreview.unity`, `LobbyPlanarMirror.shader`, `CeremonialMirror.fbx`, `Mirror_JadeSlate_{Dark,Mid,Light}.mat`).

---

## 2. Live Unity Mirror Audit (`Courtyard_CeremonialMirror` in `OpeningCourtyardPreview.unity`)

Verified live inside Unity `6000.0.63f1` AND Blender (`CeremonialMirror.fbx`):

- **Root Path:** `Courtyard_CeremonialMirror`
  - World Position: `(-7.00, 0.13, -0.64)`, Euler: `(270.00, 90.00, 0.00)`, Scale: `(1, 1, 1)`
  - World Front Normal (facing Courtyard / Player): **`+X (1, 0, 0)`** (`worldUp = (-1, 0, 0)` points behind mirror; `worldRight = (0, 0, -1)` points to player's right when facing West toward the mirror)
  - Existing `BoxCollider`: `isTrigger = False`, World Center `(-7.02, 1.36, -0.64)`, Extents `(0.12, 1.15, 0.85)`
- **Mirror Surface Renderer:** `Courtyard_CeremonialMirror/MirrorSurface`
  - World Bounds: Center `(-6.97, 1.34, -0.64)`, Size `(0.00, 1.92, 1.56)`, Min `(-6.97, 0.38, -1.42)`, Max `(-6.97, 2.30, 0.14)`
  - Effective Touch Plane: `X = -6.97`, Height `Y ∈ [0.38, 2.30]` (`1.92 m`), Width `Z ∈ [-1.42, 0.14]` (`1.56 m`), Aspect `W/H = 0.814`
  - **UV Orientation Check (Matches Codex `LobbyPlanarMirror.UV()` with `flipU = false, flipV = false`):**
    - `U = 0.0 → 1.0`: runs `+Z` (player's Left) → `-Z` (player's Right) — exact match with Codex `Side = Cross(Front, Up) = (0, 0, -1)`!
    - `V = 0.0 → 1.0`: runs `Y = 0.38` (bottom) → `Y = 2.30` (top) — exact match!
  - Material Slot `[0]`: `Assets/Lobby/Phase5/Materials/MirrorSurface_Phase5.mat` (`VRitual/LobbyPlanarMirror`)
- **Jade Frame Renderer:** `Courtyard_CeremonialMirror/Mirror_JadeCrystalFrame`
  - World Bounds: Center `(-7.02, 1.36, -0.64)`, Size `(0.10, 2.30, 1.70)`
  - Local Bounds (Blender FBX Z-up preserved via root `-90° X` rotation): `X ∈ [-0.85, 0.86]`, `Y ∈ [-0.02, 0.07]`, `Z ∈ [0.08, 2.38]` (`_UpAxisIsZ = 1.0`)
  - Original UV0 is strip-packed Smart-UV (not front-planar) → solved cleanly via **object-space front-plane projection** (`_ProjMin = (-0.86, 0.08)`, `_ProjSize = (1.72, 2.30)`), zero UV stretching!
  - Material Slots `[0..2]` (all 3 receive Renderer-level `MaterialPropertyBlock` `_FrameGlow`):
    - `[0]` `Assets/Lobby/Phase5/Materials/Mirror_JadeSlate_Dark_Phase5.mat` (`#334D45`, Smoothness `0.38`)
    - `[1]` `Assets/Lobby/Phase5/Materials/Mirror_JadeSlate_Mid_Phase5.mat` (`#456157`, Smoothness `0.42`)
    - `[2]` `Assets/Lobby/Phase5/Materials/Mirror_JadeSlate_Light_Phase5.mat` (`#597569`, Smoothness `0.46`)
- **Inspector Bindings Wired on `Courtyard_CeremonialMirror`:**
  - `LobbyPlanarMirror.mirrorSurface` = `MirrorSurface`
  - `LobbyPlanarMirror.frame` = `Mirror_JadeCrystalFrame`
  - `LobbyPlanarMirror.portalTexture` = `Assets/Lobby/Phase5/Textures/PortalPreview_RitualCourtyard.png`
  - `LobbyPlanarMirror.flipU = false`, `flipV = false`
  - Child VFX: `Courtyard_CeremonialMirror/MirrorPortalGoldMotes` (`Assets/Lobby/Phase5/VFX/MirrorPortalGoldMotes.prefab`, `playOnAwake = false`, ready to be toggled when portal opens)

---

## 3. Shared Shader & Material Contract (Verified Live in Unity Play Mode)

### A. `Assets/Lobby/Shaders/LobbyPlanarMirror.shader` (`VRitual/LobbyPlanarMirror`)
- **Preserved:** `_ReflectionTex`, `_Tint`, `_EdgeGlow`, `_RimStrength`, `_Shimmer`.
- **Shared Contract Properties (exact match to `Parallel_Work.md` & `Codex_Status.md`):**
  - `_RippleCenter` (`Vector`, `xy` in mirror UV `0–1`, circularized by `_SurfaceAspect = 0.814`)
  - `_RippleStrength` (`Float`, `0–1`)
  - `_RippleAge` (`Float`, seconds)
  - `_FrameGlow` (`Float`, `0–1`, subtle inner-glass warm gold kiss synced with frame)
  - `_PortalBlend` (`Float`, `0–1`, organic radial fluid dissolve expanding outward from `_RippleCenter.xy`; guaranteed exact `0%` at `0.0` and `100%` at `1.0`)
  - `_PortalTex` (`Texture`, default bound to `PortalPreview_RitualCourtyard.png`)
- **Stereo VR:** Supports Single-Pass Instanced XR (`UNITY_VERTEX_INPUT_INSTANCE_ID` / `UNITY_VERTEX_OUTPUT_STEREO`).

### B. `Assets/Lobby/Phase5/Shaders/LobbyPhase5JadeFrame.shader` (`VRitual/LobbyPhase5JadeFrame`)
- **Shared Contract Property:** `_FrameGlow` (`Float`, `0–1`).
- **Behavior:** Standard PBR lighting/shadows; at `0`, preserves original dark/mid/light jade slate look with zero emission; at `0 → 1`, warm molten gold radiates smoothly along carved tribal double-grooves, nested wave medallions, and slab bevels across all top/bottom/left/right jade slabs (`JadeFrame_TribalCarving_Mask.png` & `JadeFrame_TribalCarving_Normal.png`).

---

## 4. Interface Findings & Sync Notes for Codex
1. **RESOLVED — `LobbyPlanarMirror.cs` `MaterialPropertyBlock` & `MirrorPortalGoldMotes`:**
   - Verified fixed in the latest `Assets/Scripts/LobbyPlanarMirror.cs` (`Awake()` now initializes `block = new MaterialPropertyBlock();` and binds `MirrorPortalGoldMotes` automatically when `blend > 0.25f`).
2. **NEW P1 Scene Clearance Finding (`Assets/Scripts/LobbyGuideBehavior.cs:199` — `Aside` destination):**
   - Codex's current `Aside` destination (`edge + side * 0.14f + front * 0.30f` → world **`(-6.67, 0.214, +0.28)`**) still overlaps the North stone staircase balustrade collider (`Physics.OverlapCapsule` r=`0.24m`, y=`0.25..1.55m` hits **`KB3D_SOL_BldgTemple_B|KB3D_SOL_Reusable_Stairs_B|Dupli|0.229`** — `1` collision).
   - **Verified Collision-Free `Aside` Destination:** **`(-6.44, 0.214, +0.14)`** (`edge + side * 0.00f + front * 0.53f` — `0` collider overlaps in `Physics.OverlapCapsule`, feet planted cleanly on `floorY = 0.214`, and places the Guide's right shoulder `~0.55 m` from `DemoPoint`, matching her `0.575 m` arm reach cleanly!).
   - **Suggested `DemoPoint` Offset (Optional Polish):** `(-6.97, 1.48, -0.06)` (`Center + Side * Width * 0.37f + Vector3.up * 0.14f`) sits slightly further inside the open mirror oval glass than `0.4f / +0.20f`, keeping the Guide's palm and demo water ripple completely clear of the outer right jade crystal teeth.

---

## 5. Mirror VFX v1 Art Review Deliverables (For Yuki)

All captured from the **exact same real courtyard first-person camera** (`1280×720`, `30 fps`, live real-time planar reflection with full standing player avatar, zero camera push, zero scene jump):

- **Continuous 20s Same-Camera Demo Video (`600` frames @ 30fps, H.264):**
  - `Captures/Phase5/MirrorDemo/mirror_vfx_v1_demo.mp4`
  - Timeline: `0–2.5s` Calm reflection → `2.5–5.5s` Guide demo small ripple at right-side `DemoPoint` & clean decay → `5.5–7.8s` Player touch concentric water ripples → `7.8–11.2s` Warm golden carved veins ignite + organic radial dissolve into Eastern Fountain Ritual Courtyard → `11.2–15.8s` Full-open portal steady hold with silver-aqua rim & floating warm-gold embers → `15.8–20.0s` Smooth reversible recovery back to calm reflection.
- **2×3 Storyboard Contact Sheet:** `Captures/Phase5/MirrorDemo/mirror_vfx_v1_contact_sheet.png`
- **Individual Keyframes:** `Captures/Phase5/MirrorDemo/{01_idle_reflection, 02_guide_demo_ripple, 03_player_touch_ripple, 04_half_open_gold_veins, 05_full_open_portal, 06_recovered_reflection}.png`

### Preview vs. Final Disclosures (Per `Parallel_Work.md` #3)
1. **Static Preview Texture vs. Live Portal Camera:** `_PortalTex` (`PortalPreview_RitualCourtyard.png`, `1024×1258`) is a high-res read-only snapshot of the actual `OpeningRitualPreview.unity` Eastern Fountain space with shader-driven recessed window parallax (`_ParallaxStrength = 0.032`). Stereo parallax & real-headset comfort/cost will be evaluated in HMD (`A10`).
2. **Reflection Driver in v1 Video:** Because Codex's `LobbyPlanarMirror.cs:37` currently throws `CreateImpl` on field init, the v1 demo video ran the exact same planar reflection math + `MaterialPropertyBlock` curve in an isolated Play Mode preview harness so art review is unblocked. Once Codex fixes line 37, live Play Mode will drive the exact same shaders and materials natively.
3. **Not Yet Tested:** Physical VR stereo rendering (Single-Pass Instanced HMD), live hand-touch trigger integration with Codex's `LobbyMirrorFlow`, and Guide Albatross non-verbal animations (next task after Yuki's Mirror VFX v1 review!).

---

## 6. Files Added / Modified by Neon (SEQ 34)
- Modified: `Assets/Lobby/Shaders/LobbyPlanarMirror.shader`, `Assets/Scenes/Diagnostics/OpeningCourtyardPreview.unity`
- Added under `Assets/Lobby/Phase5/`:
  - `Shaders/LobbyPhase5JadeFrame.shader`
  - `Textures/{PortalPreview_RitualCourtyard.png, JadeFrame_TribalCarving_Mask.png, JadeFrame_TribalCarving_Normal.png, PortalGoldMote_Soft.png}`
  - `Materials/{MirrorSurface_Phase5.mat, Mirror_JadeSlate_Dark_Phase5.mat, Mirror_JadeSlate_Mid_Phase5.mat, Mirror_JadeSlate_Light_Phase5.mat, PortalGoldMote.mat}`
  - `VFX/MirrorPortalGoldMotes.prefab`
- Added Media & Docs:
  - `Captures/Phase5/MirrorDemo/{mirror_vfx_v1_demo.mp4, mirror_vfx_v1_contact_sheet.png, 01..06*.png}` *(Approved by Yuki)*
  - `Captures/Phase5/GuideDemo/{guide_albatross_v1_demo.mp4, guide_albatross_v1_contact_sheet.png, 01..04*.png, guide_telemetry.txt}`
  - `Docs/Phase5/Neon_Status.md`

---

## 7. Guide Albatross Non-Verbal Animation & Cultural Audio Suite v1 (SEQ 34)

Strictly follows Albatross cultural communication rules: **ZERO waving, ZERO beckoning, ZERO social smiling, ZERO affirmative nodding, ZERO courtyard Hiss, gender-neutral treatment**, with dynamic Head/Neck gaze tracking (`LobbySocialPose`) preserved 100% unobstructed.

### A. Animator Controller, AvatarMask & Animation Clip
- **Controller:** `Assets/Lobby/Phase5/Animators/Guide_Phase5_Albatross.controller` (assigned to `Lobby_Unisex_Test`, `applyRootMotion = false`, `cullingMode = AlwaysAnimate`).
  - **Parameters:** `Walking` (`Bool`), `DemoTouch` (`Trigger`) — matches `LobbyGuideBehavior.BindController()` verbatim (`Wave` trigger removed; no `Yielding` sinking clip so Codex cleanly falls back to grounded `Walking` locomotion for sidestep).
  - **Layer 0 (`Base Layer`, full-body grounded mocap):**
    - `Idle` (`Guide_Idle`, 13.93s loop) ↔ `Walking` (`walk.com`, speed `0.62`, calibrated to Codex's `0.72 m/s` walk speed).
  - **Layer 1 (`DemoOverlay`, `Override`, weight `1.0`, mask `Assets/Lobby/Phase5/Animators/Guide_RightArmTouch_Mask.mask`):**
    - Mask enables **ONLY `RightArm + RightFingers`** — keeps legs/hips grounded on `Guide_Idle`, left arm calm at side, and **Head/Neck 100% free for `LobbySocialPose`**.
    - States: `Empty` → `DemoTouchMirror` (on `DemoTouch` trigger) → `Empty` (auto exit).
- **Clip:** `Assets/Lobby/Phase5/Animations/Guide_Albatross_DemoTouchMirror.anim` (`2.20s` @ `30 fps` = `66` frames, `loopTime = false`, `29` humanoid right-shoulder/arm/forearm/wrist/finger curves):
  - `0.00–0.20s`: Calm neutral rest matching `Guide_Idle`.
  - `0.20–1.20s`: Smooth unhurried right-arm reach forward with calm open palm facing glass.
  - **Exact Touch Frame:** **Frame 36 (`1.20s`, normalized `0.545`)**, holding calmly through **Frame 43.5 (`1.45s`)** — aligns with Codex's `LobbyGuideBehavior` `reach` curve (`0.45..1.15s` reach, `1.15..1.40s` hold, `1.40..2.10s` retract).
  - `1.45–2.15s`: Smooth calm retraction back to side rest.
  - **Measured Raw Clip Frame 36 Pose** (from verified clear `AsidePos = (-6.44, 0.214, +0.14)`):
    - `RightPalmContact` raw clip world pos: `(-6.876, 1.569, -0.036)` (`gapX = 0.094 m`, `dist = 0.099 m` to Codex `DemoPoint`).
    - Combined with Codex's `LobbySocialPose.PlacePalm(palm, touchPoint, reach)` 2-bone analytical IK: seals cleanly to **`(-6.970, 1.480, -0.060)` (`gapX = 0.000 m` flush glass contact)** while preserving the clip's calm open-palm wrist & finger pose!

### B. Semantic Palm Contact Mounts & Mirror UV Verification (`OpeningCourtyardPreview.unity`)
- **Guide Palm Mount:** `Lobby_Unisex_Test/.../mixamorig:RightHand/RightPalmContact` (positioned 72% along metacarpals toward `RightHandMiddle1`) — automatically discovered by `LobbyGuideBehavior.Start()`.
- **Player Palm Mounts:** `LobbyPlayerBody/.../mixamorig:LeftHand/LeftPalmCenter` & `mixamorig:RightHand/RightPalmCenter` — wired to `LobbyOrientation.leftPalm` & `LobbyOrientation.rightPalm`.
- **Mirror UV Confirmed:** `LobbyPlanarMirror.flipU = false, flipV = false` verified visually (`U = 0 → 1` maps `-Z` South → `+Z` North / Guide side; water ripple centers directly under `RightPalmContact`!).

### C. Synthesized Albatross Cultural Audio (48 kHz 16-bit PCM Mono, Zero Hiss)
- `Assets/Lobby/Phase5/Audio/Albatross_AttentionClick.wav` (`0.28s`, warm organic alveolar double-click, peak `0.72`).
- `Assets/Lobby/Phase5/Audio/Albatross_ApprovalHum.wav` (`0.74s`, warm gender-neutral closed-mouth resonant hum, peak `0.68`).
- Bound to `attentionClick` and `approvalHum` on **both** `Lobby_Unisex_Test` (`LobbyGuideBehavior`) AND `Villager_Stargazer` (`LobbyStargazerBehavior`) in `OpeningCourtyardPreview.unity`.

### D. Guide Non-Verbal Demo Media (For Yuki Art Review)
- **Continuous 14s Same-Camera Demo Video (`420` frames @ 30fps, H.264 + AAC with real `AttentionClick` at `0.90s` & `ApprovalHum` at `12.10s`):**
  - `Captures/Phase5/GuideDemo/guide_albatross_v1_demo.mp4`
  - Timeline: `0–2.0s` Calm Notice (`AttentionClick` at `0.90s`) → `2.0–4.4s` Walk Lead (`Walking=true`, `0.62x`) → `4.4–6.4s` Pause & Look Back (`Head/Neck` gaze check) → `6.4–8.4s` Sidestep Yield to collision-free `(-6.44, 0.214, +0.14)` → `8.4–11.4s` Open-Palm Touch Mirror (`DemoTouch` trigger + exact `0.000 m` glass contact & cool-jade demo ripple at `9.70s` / Frame 36) & Calm Retract → `11.4–14.0s` Calm Watch & Wait (`ApprovalHum` at `12.10s`, ripple decays back to calm reflection).
- **2×2 Contact Sheet:** `Captures/Phase5/GuideDemo/guide_albatross_v1_contact_sheet.png`
- **Individual Keyframes & Telemetry:** `Captures/Phase5/GuideDemo/{01_guide_walk_lead, 02_guide_pause_lookback, 03_guide_sidestep_yield, 04_guide_palm_touch_ripple}.png`, `guide_telemetry.txt`.

### E. Additional Files Added / Modified by Neon (Guide & Audio Suite)
- Modified: `Assets/Scenes/Diagnostics/OpeningCourtyardPreview.unity`, `Docs/Phase5/Neon_Status.md`
- Added under `Assets/Lobby/Phase5/`:
  - `Animators/{Guide_Phase5_Albatross.controller, Guide_RightArmTouch_Mask.mask, Elder_Phase5_Meditate.controller, Villager_Phase5_TalkA.controller, Villager_Phase5_TalkB.controller}`
  - `Animations/Guide_Albatross_DemoTouchMirror.anim`
  - `Audio/{Albatross_AttentionClick.wav, Albatross_ApprovalHum.wav}`
  - `Materials/{GuideStarlightMote_Phase5.mat, CourtyardFirefly_Phase5.mat}`

---

## 8. Courtyard Four-NPC Albatross Polish, Soft Particles & VR Gaze Lighting (SEQ 34)

Completed full-courtyard visual & asset hygiene pass across all 4 NPC groups in `OpeningCourtyardPreview.unity` (zero C# edits, zero formal ceremony changes):

1. **Eliminated All Square-Quad Pixel Particles in Courtyard:**
   - `Lobby_Unisex_Test/GuideStarlightMotes` previously used untextured `Particles/Standard Unlit` (`tex = NULL`), rendering opaque yellow squares in front of the Guide and mirror. Upgraded to `Assets/Lobby/Phase5/Materials/GuideStarlightMote_Phase5.mat` (`PortalGoldMote_Soft.png`, additive radial glow + smooth alpha fade-in/out).
   - Courtyard `Firefiles`, `Firefiles (1)`, `Firefiles (2)` previously rendered as opaque yellow squares via shared `RitualFirefly`. Bound `Assets/Lobby/Phase5/Materials/CourtyardFirefly_Phase5.mat` (soft radial firefly glow + lifetime fade) to the 3 courtyard instances only (shared `RitualFirefly.mat` left untouched for formal ceremony).
2. **Albatross-Clean Phase 5 Animator Controllers for All Courtyard NPCs:**
   - Created single-loop Phase 5 controllers under `Assets/Lobby/Phase5/Animators/` (`Elder_Phase5_Meditate.controller`, `Villager_Phase5_TalkA.controller`, `Villager_Phase5_TalkB.controller`) and assigned them to `Villager_Elder`, `Villager_CompanionA`, and `Villager_CompanionB`, stripping legacy unused `Nod` / `Point` / `Rise` states while preserving original shared controllers untouched.
   - Zeroed `Lobby_Unisex_Test`'s Edit Mode residual BlendShapes (`Mouth_Open`, `Mouth_Ooh`, `Eye_Blink` → `0`) so Frame 0 and Scene View open calmly.
3. **Zero-Shadow VR Gaze-Readability Fill Lighting:**
   - Added 3 subtle, zero-shadow (`LightShadows.None`, zero VR shadow-map cost) warm bounce fill lights under `Phase5_CourtyardNPCFillLights` (`Fill_ChattingVillagers`, `Fill_ElderMeditate`, `Fill_Stargazer`) so subtle Albatross head turns and eye directions read clearly at night in HMD without flattening the starry twilight mood.
4. **Courtyard 4-NPC Albatross Showcase Deliverables:**
   - **16s Showcase Video (`480` frames @ 30fps, H.264 + AAC with real Albatross `ApprovalHum` & `AttentionClick` cues):** `Captures/Phase5/CourtyardNPCs/courtyard_all_npcs_v1_demo.mp4`
   - **2×2 Four-NPC Contact Sheet:** `Captures/Phase5/CourtyardNPCs/courtyard_all_npcs_v1_contact_sheet.png`
   - **Individual Keyframes:** `Captures/Phase5/CourtyardNPCs/{01_villagers_albatross, 02_elder_albatross, 03_stargazer_albatross, 04_guide_soft_motes_mirror}.png`
