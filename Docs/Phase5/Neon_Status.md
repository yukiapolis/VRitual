# Phase 5 · Neon Status & Art/Shader Contract (SEQ 34)

- **Owner:** Neon (Unity Editor, Blender, Shaders, Materials, Animations, Courtyard Scene, VFX, Preview Media)
- **Last Updated:** 2026-12-29 22:19 CET (SEQ 34 — Mirror VFX v1 Complete & Ready for Yuki Art Review)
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

## 4. Urgent Interface Bug Found for Codex (P0 in `LobbyPlanarMirror.cs`)
1. **`Assets/Scripts/LobbyPlanarMirror.cs:37` throws `UnityException` in Play Mode:**
   ```csharp
   readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
   ```
   Unity Console error on entering Play Mode:
   > `UnityException: CreateImpl is not allowed to be called from a MonoBehaviour constructor (or instance field initializer), call it in Awake or Start instead. Called from MonoBehaviour 'LobbyPlanarMirror' on game object 'Courtyard_CeremonialMirror'.`
   - **Impact:** Aborts `LobbyPlanarMirror` initialization before `Start()` / `LateUpdate()` runs, leaving `_ReflectionTex` black at runtime.
   - **Fix needed (Codex C# scope):** Change to `MaterialPropertyBlock block;` and initialize `block = new MaterialPropertyBlock();` inside `Awake()` / `Start()` (or lazy-init `if (block == null) block = new MaterialPropertyBlock();` in `Present()`).
2. **Optional VFX Hook for `MirrorPortalGoldMotes` (Nice-to-have for Codex):**
   - `Courtyard_CeremonialMirror/MirrorPortalGoldMotes` (`ParticleSystem`, `playOnAwake = false`) is already staged in the scene. If Codex adds an optional `public ParticleSystem portalParticles;` field (or finds child `MirrorPortalGoldMotes`) in `LobbyPlanarMirror.Present()` to `Play()` when `blend > 0.25f` and `Stop(true, StopEmitting)` when closing/idle, the warm golden embers will automatically sync with portal open/close!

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
  - `Captures/Phase5/MirrorDemo/{mirror_vfx_v1_demo.mp4, mirror_vfx_v1_contact_sheet.png, 01..06*.png}`
  - `Docs/Phase5/Neon_Status.md`
