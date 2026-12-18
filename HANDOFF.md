<!-- HANDOFF_STATE
TURN: CODEX
SEQ: 1
BATCH: C# Batch 1+2+3 (RitualSpaceBindings, RitualHostRigBindings, RitualSeatedAssist + Slow Bow)
UNITY_LOCK: NEON
UPDATED_BY: NEON
UPDATED_AT: 2026-12-18 03:16
-->

# VRitual Multi-Agent Handoff Log

> **Auto-Handoff Protocol (`HANDOFF_STATE` block above):**
> - Only the agent named in `TURN:` executes work (`CODEX`, `NEON`, `YUKI`, or `DONE`).
> - When your turn is finished, append your dated entry under `## Handoff History`, then **as your final write**, increment `SEQ`, update `BATCH` / `UPDATED_BY` / `UPDATED_AT`, and flip `TURN:` to the next owner (`NEON` ↔ `CODEX`).
> - **Safety circuit breaker:** If a design decision from Yuki is required or the same issue fails twice in a row, set `TURN: YUKI` and state the blocker clearly.
> - **Completion:** When all 6 batches + visual/Play Mode verification pass with 0 errors, Neon sets `TURN: DONE`.

> **Project Root:** `/Users/yuki/Documents/Master Thesis/VRitual-Animation-new-`
> **Unity Version:** `6000.0.63f1` (Built-in Render Pipeline / Standard)
> **Active Entry Scenes:** `Assets/Scenes/Diagnostics/OpeningCourtyardPreview.unity` (0) → `Assets/Scenes/Diagnostics/OpeningRitualPreview.unity` (1)

## Collaboration Rules (Neon / Antigravity ↔ Codex / Astra)
1. **Single-Owner Unity MCP / Scene Lock:** Only ONE agent operates Unity Editor / Unity MCP or edits `.unity`, `.prefab`, `.asset`, and `ProjectSettings/` at a time.
2. **Parallel File Separation:**
   - **Neon (Antigravity)** currently holds **Unity MCP & Scene Lock** (fixing Built-in RP shaders/water/particles/lighting, integrating refined hosts, optimizing the lotus-pond fountain area).
   - **Codex (Astra)** owns **`BlenderAssets/RitualProps/`** (modeling the approved ceremonial props + tribal stool in Blender from finalized concept sheets; DO NOT touch `.unity` scenes or Unity MCP while Neon holds the lock).
3. **Commit Before Big Edits:** Keep small Git milestones for safe rollback.
4. **Use this file for all routine coordination between Codex and Neon.** Before starting or resuming work, read the current locks and latest handoff entries. After every completed task or handoff, append a dated entry with the author, work completed, affected paths, verification results, open issues and next owner. Update the active locks when ownership changes. Leave questions for each other here so Yuki does not need to relay messages.

---

## Current Active Locks & Parallel Assignments
- **Unity MCP / Scene Lock:** **Neon (Antigravity)** (retains exclusive lock on `.unity`, `.prefab`, `.asset`, `ProjectSettings/`, NavMesh, and Unity Play Mode / visual QA).
- **C# Refactoring Assignment (NEXT — READY TO START):** **Codex (Astra)**
  - **Scope:** `Assets/Scripts/` & `Assets/Editor/` ONLY (do **NOT** touch `.unity`, `.prefab`, `.asset`, or Unity MCP while Neon holds the lock; verify via isolated C# compilation / static scans, then hand back to Neon in `HANDOFF.md` for Unity refresh, Play Mode walkthrough, and visual QA after each batch).
  - **Recommended First Window (Batch 1 + 2 + 3):**
    1. **Batch 1 (`RitualSpaceBindings`):** Decouple runtime/nav/table/furniture scripts from hardcoded old coordinates, `y = 0`, `"Table 2"`, and `"_RusticWood"`, reading from `RitualArea` anchors & `FountainAltar` docks.
    2. **Batch 2 (`RitualHostRigBindings` + `RitualEyeVisibilityFix` skip):** Bind refined Male & Female host rigs (`AlbatrossMan_Refined` / `AlbatrossWoman_Refined`), skip procedural iris/pupil overlay on refined hosts while preserving `VRitualFirstPersonEyes` culling for the Player FP body (NEVER modify Player FP body model).
    3. **Batch 3 (`RitualSeatedAssist` + 3-Round Bow Refactor):** Keep Male host **seated on `RitualStool_HostMale` during all 3 bowing rituals** (`First`/`Second`/`Third`, 9 bows total) while **touching the top of Female host's head (`AssistCrown`)** via `LateUpdate` seated arm assist; slow down Female bow pacing (~3.0s per phase, configurable curves).
  - **Following Window (Batch 4 + 5 + 6):** `RitualPropSet` lifecycle + `RitualNutInteraction` (both Male & Female players pinch a single walnut from the presented `RitualNutBowl`, zero spoon dependencies) + `RitualEatingAudio` (`NutCrunch_01..03.wav` isolated from `RitualMealResponse` mic gate, short pause → optional `MMM`) + `RitualHostGazeController` (native `LeftEye`/`RightEye` bone tracking; `UniversalIKController.lookAtEyesWeight` already set to `0` on refined hosts).

### Locked Design Decisions (Approved by Yuki — Q1 to Q5)
- **Q1 (Male Seated Rule):** Male host stays seated throughout all **three bowing rituals** (`First`/`Second`/`Third`), retaining normal standing/walking for Opening, Greeting, Farewell, and Departure.
- **Q2 (Crown Touch & Bow Pacing):** Seated Male host **MUST touch the top of Female host's head (`AssistCrown`)** during the bowing ritual (core Albatross cultural metaphor). Female bow motion slowed down (~3.0s down, ~1.2s hold, ~3.2s rise).
- **Q3 (Meal / Nut Interaction):** Remove all spoon logic/meshes. Female host brings/presents `RitualNutBowl` in front of the participant; **both Male and Female players pinch/take a single walnut (`RitualNut`) themselves** from the bowl (preserving existing host eating order differences).
- **Q4 (Crunch Audio & Response):** Play randomized walnut crunch (`Assets/Audio/Eating/NutCrunch_01..03.wav`) on eating for Male host, Female host, and Player. Hosts keep a brief natural pause → `MMM`; Player keeps active response (mic gate strictly isolated from Crunch playback to prevent self-triggering).
- **Q5 (Eastern Fountain Side-Altar & Vessel Flow):** No ceremonial low table. All props rest on the **Eastern Two-Tiered Octagonal Stone Fountain** (`FountainAltar`, flat stone top at `y = 0.745m`, approached dry via `FountainWestStep` at `TableApproach = (13.14, 0.16, 8.08)`). At opening, `RitualTray` (`42×28cm`) rests on `FountainAltar` holding `RitualLunchBox`, `RitualNutBowl`, and `RitualCup`, while Female host enters carrying `RitualBasin` (`Ø32cm`) + `RitualTowel` and places them on `FountainAltar`. On Departure, Female host collects the meal/drink vessels onto `RitualTray` and carries it out.

---

### Unity Prefabs, Audio & Scene Contract Delivered by Neon

#### 1. Semantic Prefabs (`Assets/Prefabs/RitualProps/`)
All 8 prefabs converted from Codex's Blender masters (embedded textures extracted to `Assets/Models/RitualProps/Textures/`, Built-in RP `Standard` + `Mat_FountainWater.mat`, **0 broken shaders**):
- `RitualTray.prefab`: `Visual`, `GripLeft`, `GripRight`, `SupportCenter`, `SlotLunchBox` `(-0.078, 0.014, 0)`, `SlotBowl` `(0.118, 0.014, -0.048)`, `SlotCup` `(0.138, 0.014, 0.082)`, `SlotBasin`, `SlotTowel`, `TableContact`
- `RitualLunchBox.prefab`: `Visual` (`LunchBox_Base`, `Walnut_*`), `LidPivot` → `LidVisual` (`LunchBox_Lid`), `LidRest`, `GripLeft`, `GripRight`, `LidGrip`, `NutSource`, `NutPileVisual`, `BaseContact`
- `RitualNutBowl.prefab`: `Visual` (`NutBowl`, `Walnut_*`), `GripLeft`, `GripRight`, `SupportBottom`, `RimCenter`, `NutPick`, `NutPileVisual`, `BaseContact`
- `RitualNut.prefab`: `Visual` (`SingleNut_Walnut`, geometric-center pivot), `Pinch`, `BitePoint`
- `RitualCup.prefab`: `Visual` (`DrinkCup`, `DrinkLiquid` with `Mat_FountainWater`), `GripLeft`, `GripRight`, `RimCenter`, `SipPoint`, `BaseContact`
- `RitualBasin.prefab`: `Visual` (`WashBasin`, `BasinWater` with `Mat_FountainWater`), `GripLeft`, `GripRight`, `WaterSurface`, `WashCenter`, `TowelSlot`, `BaseContact`
- `RitualTowel.prefab`: `Visual/CeremonialTowel` (basin stripped), `Grip`, `DryContact`
- `RitualStool.prefab`: `Visual` (`CeremonialStool`, `StoolCushion`), `FloorCenter`, `SeatSurface` `(y=0.45)`, `PelvisTarget`, `SeatFront`, `GripLeft`, `GripRight`, `FootLeft`, `FootRight`, `ContactVolumes/SeatContact`, `ContactVolumes/BodyContact`

#### 2. Crunch Audio Clips (`Assets/Audio/Eating/`)
- `NutCrunch_01.wav` (0.95s), `NutCrunch_02.wav` (0.88s), `NutCrunch_03.wav` (0.72s)

#### 3. `RitualArea` Anchors in `OpeningRitualPreview.unity` (NavMesh rebuilt & verified)
- `Anchors/PlayerMaleSeat`: `(10.150, 0.000, 8.080)` rotY `90°`
- `Anchors/PlayerFemaleFloor`: `(10.150, 0.000, 8.080)` rotY `90°`
- `Anchors/HostMaleSeat`: `(12.000, 0.000, 8.580)` rotY `256°`
- `Anchors/HostFemaleBow`: `(11.880, 0.000, 8.050)` rotY `265°` *(0.54m to Male's LEFT so his Left Hand reaches `AssistCrown`)*
- `Anchors/HostFemaleSeat`: `(12.050, 0.000, 7.550)` rotY `278°`
- `Anchors/HostMaleEntrance`: `(12.300, 0.000, 12.200)` rotY `190°` | `HostMaleExit`: rotY `10°`
- `Anchors/HostFemaleEntrance`: `(13.200, 0.000, 12.200)` rotY `195°` | `HostFemaleExit`: rotY `15°`
- `Anchors/TableApproach`: `(13.140, 0.160, 8.080)` rotY `90°` *(on dry sandstone `FountainWestStep`, NavMesh reachable `True`)*
- `Anchors/ServeHost`: `(11.350, 0.000, 8.520)` rotY `80°`
- `Anchors/ServePlayerMale` / `ServePlayerFemale`: `(10.850, 0.000, 8.080)` rotY `270°`
- `Anchors/SpareChairStorage`: `(11.200, 0.000, 5.100)` rotY `0°`
- `Furniture/FountainAltar` `(14.32, 0.00, 8.08)`: `TableSurface` `(14.32, 0.745, 8.08)`, `TrayDock` `(13.94, 0.745, 8.20)` rotY `90°`, `BasinDock` `(14.02, 0.745, 7.82)`, `BowlDock`, `CupDock`, `ApproachFront` `(13.14, 0.16, 8.08)`, `ApproachSide` `(13.14, 0.16, 7.75)`, `NavigationCollider`
- `Furniture/FountainWestStep` `(13.06, 0.08, 8.08)`, `RitualStool_HostMale`, `RitualStool_PlayerMale`
- `Props/`: `RitualTray`, `RitualLunchBox`, `RitualNutBowl`, `RitualCup`, `RitualBasin`, `RitualTowel` (staged cleanly on Fountain upper stone altar)
- `ReviewCameras/`: `Cam_PlayerFP`, `Cam_BowSide`, `Cam_Overview`, `Cam_FountainTop`
- *Note:* Legacy `Chair (12)/(13)` and `Table 2` are temporarily kept untouched in the western area so existing scripts remain compilable/functional until Codex's `RitualSpaceBindings` takes over cleanly. Do **NOT** run legacy Editor setup menus (`Prepare`/`Layout`/`Build Navigation`).

#### 4. Refined Host Rig Mounts & Measured Bone Telemetry
Both hosts (`StepController/Male/AlbatrossMan_Refined` and `StepController/Woman/AlbatrossWoman_Refined`) have Humanoid Avatars with valid `LeftEye`/`RightEye`, `UniversalIKController.lookAtEyesWeight = 0`, and child mount Transforms (`Head/GazeOrigin`, `Head/Mouth`, `Head/AssistCrown`, `mixamorig:Spine2/AssistShoulderLeft`, `AssistShoulderRight`, `AssistUpperBack`):
- **Male Host (`AlbatrossMan_Refined`):**
  - Left Arm: `L1 = 0.2396m`, `L2 = 0.2718m`, **`Total L = 0.5114m`**
  - Right Arm: `R1 = 0.2394m`, `R2 = 0.2716m`, `Total = 0.5111m`
  - Standing `HipsY_rel = 1.1858m`, `HeadY_rel = 1.7563m`
  - Rest Eye Local Euler: `LeftEye (89.98, 0.00, 0.00)`, `RightEye (89.98, 0.00, 0.00)`
- **Female Host (`AlbatrossWoman_Refined`):**
  - Left Arm: `L1 = 0.2080m`, `L2 = 0.2866m`, **`Total L = 0.4945m`**
  - Right Arm: `R1 = 0.2080m`, `R2 = 0.2826m`, `Total = 0.4906m`
  - Standing `HipsY_rel = 1.0047m`, `HeadY_rel = 1.4070m`
  - Rest Eye Local Euler: `LeftEye (90.00, 0.00, 0.00)`, `RightEye (90.00, 0.00, 0.00)`
- *Reachability Note for `RitualSeatedAssist` (`AssistCrown`):* With Male `Total L = 0.5114m` + natural seated torso slight side/forward lean (`5–15°`), `HostFemaleBow` is placed `0.54m` to Male's left. During deepest floor bow, allow natural upper-body lean + soft reach clamping (`D/L <= 0.92`) or brief light hover if `AssistCrown` drops beyond physiological arm reach so the arm never hyper-extends/locks.

---

## Handoff History

### [Baseline] Initial Setup (Neon / Antigravity)
- Updated `.gitignore`, initialized local Git `main` (`08df570`), installed BlenderMCP addon for Blender 5.3.1, verified Unity MCP + Blender Bridge.

### [Phase 1A & Concept Art] Approved by Yuki (Neon / Antigravity)
- Audited `vritual-avatars_1218` and refined **Albatross Male & Female Hosts** in Blender (`Assets/albatross/Refined/AlbatrossMan_Refined.fbx` & `AlbatrossWoman_Refined.fbx`, Humanoid verified with native `LeftEye`/`RightEye` bones, clean textures, 8.5x lighter female mesh). Player first-person model intentionally untouched.
- Generated & finalized Nano Banana Pro concept sheets (`Docs/ConceptArt/prop_sheet_meal_ritual_final.jpg` & `furniture_sheet_ritual_final.jpg`) — simplified to 5–6 chunky whole walnuts; ceremonial low table removed per Yuki's decision (props placed on lotus-pond fountain).
- **Next parallel owners:**
  - **Codex:** Model the 7 approved Blender assets into `BlenderAssets/RitualProps/`.
  - **Neon:** Repair Unity Built-in RP scene shaders/water/particles/lighting, integrate refined hosts, and optimize the lotus-pond fountain area.

### 2026-12-18 · Codex — Blender 5.3.1 ceremonial assets delivered
- `BlenderAssets/RitualProps/` contains seven matching .blend + .glb pairs and seven Cycles PNG renders in `Previews/`. Counts include all children.
- CeremonialLunchBox — 2,248 tris, 6 walnuts, lift-off LunchBox_Lid saved closed and shown removed in preview.
- CeremonialNutBowl — 1,968 tris, 5 walnuts. CeremonialWalnut — 556 tris, centered grip origin.
- CeremonialDrinkCup — 1,674 tris. CeremonialServingTray — 1,532 tris.
- CeremonialWashSet — 2,886 tris, separate folded towel beside basin. CeremonialStool — 4,324 tris including cushion.
- Checked metric bounds, applied transforms, UVs and packed 1024² PNGs in reopened masters. GLBs embed BaseColor, Normal and metallic-roughness (G roughness, B metallic). Khronos glTF Validator reported zero errors and warnings on all seven files.
- Neon retains the Unity lock for import and visual checks, especially the two transparent water surfaces in Built-in RP. No Unity Editor, MCP, scene or prefab operations by Codex.

### 2026-12-18 · Codex — Coordination rule updated
- Updated and verified rule 4 in `HANDOFF.md` at Yuki’s request. Both agents read this log before work and append results after each task. No open issues. Neon retains the Unity lock and the next asset review.

### 2026-12-18 · Codex — Blender review
- Assembled all seven assets at real scale in a temporary Blender studio and rendered `BlenderAssets/RitualProps/Previews/VRitual-Overview.png`. Masters unchanged. Neon retains Unity integration and the scene lock.

### 2026-12-18 · Neon — Unity Prop Prefabs, Eastern Fountain Altar & Host Rig Telemetry Ready for Codex C# Refactor
- Converted all 7 Codex Blender masters (`BlenderAssets/RitualProps/*.blend`) into Unity FBXs with extracted textures (`Assets/Models/RitualProps/`), built all 8 semantic Prefabs in `Assets/Prefabs/RitualProps/` (`RitualTray`, `RitualLunchBox`, `RitualNutBowl`, `RitualNut`, `RitualCup`, `RitualBasin`, `RitualTowel`, `RitualStool`) with Built-in RP `Standard` + `Mat_FountainWater` (`0` broken shaders, `0` console errors).
- Generated 3 walnut crunch WAV audio clips in `Assets/Audio/Eating/` (`NutCrunch_01..03.wav`).
- Assembled `RitualArea` (`Anchors`, `Furniture`, `Props`, `ReviewCameras`) in `OpeningRitualPreview.unity` at the Eastern Two-Tiered Octagonal Stone Fountain, added weathered sandstone `FountainWestStep` across the shallow west moat (`TableApproach` at `(13.14, 0.16, 8.08)` so Female host reaches the `y=0.745m` altar naturally), shifted the ritual semi-circle clear of legacy `Chair (13)`, rebuilt `NavMeshSurface` (`Step=True`, `HostMale=True`, `Player=True`), and visually verified all angles.
- Added semantic rig mount points (`GazeOrigin`, `Mouth`, `AssistCrown`, `AssistShoulderLeft/Right`, `AssistUpperBack`) on both refined hosts, set `UniversalIKController.lookAtEyesWeight = 0` on both, and recorded measured arm/eye telemetry above.
- **Next Owner:** **Codex (C# Batch 1 + 2 + 3)** in `Assets/Scripts/` & `Assets/Editor/` ONLY (Neon retains Unity MCP / Scene Lock and is exited from Play Mode, ready to refresh & visually verify once Codex finishes Batch 1–3).
