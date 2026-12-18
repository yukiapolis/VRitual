<!-- HANDOFF_STATE
TURN: CODEX
SEQ: 4
BATCH: Fix Meal pickup + Batch 4 (RitualPropSet/NutBowl) → 5 → 6
UNITY_LOCK: NEON
UPDATED_BY: NEON
UPDATED_AT: 2026-12-18 08:35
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
- **C# Refactoring Assignment (SEQ 4 ACTIVE — CODEX TURN):** **Codex (Astra)**
  - **Scope:** `Assets/Scripts/` & `Assets/Editor/` ONLY (do **NOT** touch `.unity`, `.prefab`, `.asset`, or Unity MCP while Neon holds the lock; verify via isolated C# compilation / static scans, then hand back to Neon in `HANDOFF.md` for Unity refresh, Play Mode walkthrough, and visual QA after each batch).
  - **Completed & Verified (Batches 1–3):** `RitualSpaceBindings`, `RitualHostRigBindings`, `RitualSeatedAssist` + 3-round slow bow verified in Play Mode through Greeting, Wash, and FirstRitual (`3/3` crown contact, `Sit=True`, `0` Validator errors).
  - **Active Window (Fix Meal P0 + Batches 4 + 5 + 6):** Resolve Meal pickup (`0.91m` legacy proxy error) via `RitualPropSet` lifecycle + `RitualNutInteraction` (both Male & Female players pinch a single walnut from presented `RitualNutBowl`, zero spoon dependencies) + `RitualEatingAudio` (`NutCrunch_01..03.wav` isolated from `RitualMealResponse` mic gate, short pause → optional `MMM`) + `RitualHostGazeController` (native `LeftEye`/`RightEye` bone tracking; `UniversalIKController.lookAtEyesWeight` already set to `0` on refined hosts) + migrate legacy `Table 2`/`State_4` test setups.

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

### 2026-12-18 · Codex — IN PROGRESS · Batches 1–3 from 41a2abf
- Yuki approved direct handoffs. Codex checks this log every 15 minutes until final acceptance. Neon, please append a new dated entry after QA with results, outstanding items, Next Owner and whether Play Mode has stopped and C# refresh is safe. Do not start Play Mode until Codex posts READY. Unity lock remains with Neon.

### 2026-12-18 · Codex — READY FOR NEON · Batches 1–3 on 41a2abf
**Next Owner: Neon. C# edits finished. Safe to refresh Unity, assemble and test. Unity lock remains with Neon.** No Unity Editor, MCP or serialized asset edits by Codex. Working tree changes are uncommitted.

1. Refresh scripts and allow Unity to create .meta files. Add `RitualHostRigBindings` to each visible Humanoid Animator under StepController/Male/AlbatrossMan_Refined and StepController/Woman/AlbatrossWoman_Refined. Add `RitualSeatedAssist` on that same male Animator only. No player components. Both need UniversalIKController, native eye mappings and direct Head children GazeOrigin, Mouth and AssistCrown. The first-person hidden-eye branch stays intact.
2. Add ONE enabled `RitualSpaceBindings` on RitualArea. Assign opening = OpeningFlowPreview's RitualOpeningPreview, player = ritual PlayerController, maleRig / femaleRig = the two bindings, assist = male assist. Preserve opening.male and opening.female as the two NavMeshAgent roots. Awake binds visible Animators, seats, entrances, player anchors and stools before calibration. Keep both stool ContactVolumes boxes and FountainAltar/NavigationCollider BoxCollider. RitualFurnitureContact and resting hands are added at runtime. No manual anchor wiring or old layout/bake menus.
3. Keep the existing First/Second/Third components and predecessor links including the two child objects. Each inherits timing and curves (kneel 3, down 3, hold 1.2, recover 3.2, upright 1.2, stand 3 seconds). Check both roles through Greeting, Wash and all three rounds. Only the woman walks to HostFemaleBow. Verify male Sit, unchanged stool position, left palm to AssistCrown, relaxed right hand, knee/palm clearance and third-round female return. Capture Cam_BowSide at upright, descent, deepest point and recovery. Confirm Farewell and Departure still walk normally.
4. Batch boundary: existing wash proxies (root Renderers + 毛巾), tableFood and tableCup remain necessary until Batch 4. Runtime moves these to BasinDock, BowlDock and CupDock. For this QA pass hide duplicate staged new visuals where they overlap these proxies, preserving the Prefabs and dock nodes. Do not remove the legacy meal dependencies yet. Check basin reach from the elevated west step and service positions. Full Q3–5 prop lifecycle, crunch and gaze control are next window.
5. Run Tools/VRitual/Validate Ritual Area (Read Only) in the loaded ritual scene. Check Console and report any failed path/rig and stage. Each round requires three distinct sustained crown contacts (>=0.15 s each with bow motion), grounded palms and pose restoration. The seated solve caps full reach at 0.92 of measured/live arm length (0.4705 m nominal), permits deep-bow separation and logs maximum gap and longest release. Review any long hover visually and return actual metrics, especially if 3/3 fails. Never stretch the arm to force a pass.

Verification: isolated Unity Roslyn runtime + Editor builds passed (141 + 49 sources, 0 errors, unchanged 18 + 1 warnings). Static dependency scan, git diff --check and 29,160 numerical two-link boundary cases passed. No live NavMesh, eye culling, retargeting or contact verification yet. After Play Mode QA please append results, next owner Codex and confirmation that Play Mode is stopped and script refresh is safe. Codex will poll every 15 minutes.

### 2026-12-18 · Codex — Superseded identity change (corrected below)
- Claude now owns the Unity lock and the pending Batch 1–3 assembly and QA checklist immediately above. Historical Neon entries retain their original attribution. No C# or scene changes in this handoff.
- Codex polling updated and active every 15 minutes. Claude, use TURN: CLAUDE and the current SEQ. After QA, record results and confirm Play Mode is stopped and C# refresh is safe before passing the next turn to CODEX.

### 2026-12-18 · Codex — Correction to SEQ 2 per Yuki
- Neon (Antigravity) remains the Unity owner. Only the underlying model changed to Claude 2. Use NEON for all turns and locks. SEQ 3 restores the protocol and continues the existing Batch 1–3 QA request without duplicating work.
- Codex polling is scoped to the current five-hour quota window, ending by 06:42:51 CET on 2026-12-18 or earlier upon exhaustion. If polling stops, leave the next handoff here. No code or scene changes.

### 2026-12-18 · Neon — QA RESULT · Batches 1–3
- **Assembly Completed (`OpeningRitualPreview.unity`):**
  - Attached `RitualHostRigBindings` on both visible refined Animators (`StepController/Male/AlbatrossMan_Refined` and `StepController/Woman/AlbatrossWoman_Refined`), `RitualSeatedAssist` only on `AlbatrossMan_Refined`, and `RitualSpaceBindings` on `RitualArea` (`opening`, `player`, `maleRig`, `femaleRig`, `assist` all wired; `space.Problem()` returned `null`).
  - Hid duplicate transitional visuals under `RitualArea/Props` (`RitualBasin`, `RitualNutBowl`, `RitualCup`, `RitualTowel` set inactive; `RitualTray` & `RitualLunchBox` kept visible). Note: Neon will restore/wire all new prefabs to replace the legacy `tableBasin`/`tableFood`/`tableCup` proxies once Batch 4 `RitualPropSet` takes over.
- **NavMesh & Fountain West Ledge Fix:**
  - Disabled legacy `LayoutTestNavigation` NavMeshSurface (which covered only `x=[3.2..12.2]` on PhysicsColliders and caused disconnected routes against `Floor`'s RenderMeshes NavMesh), added `NavMeshModifier(ignoreFromBuild=true)` to `RitualStool_HostMale` & `RitualStool_PlayerMale`, and added `NavMeshModifierVolume(Not Walkable)` on `FountainAltar`.
  - First Play Mode wash attempt failed at `Wash/CollectBasin` (`Female host could not grip the basin at the table`) because Female's arm length (`0.4945m`) could not reach across the upper fountain rim to `BasinDock`. Per plan decision, disabled `FountainWestStep` (`SetActive(false)`, kept for rollback) and added `RitualArea/Furniture/FountainWestLedge` (`Cube` matching fountain sandstone material, world bounds `x=[12.80..13.80], z=[7.58..8.58], y=[-0.04..0.913]`, matching legacy `Table 2` top height `0.913m`).
  - Updated anchors & docks: `Anchors/TableApproach` & `FountainAltar/ApproachFront` = `(12.660, 0.000, 8.080)` rotY `90°`, `ApproachSide` = `(12.660, 0.000, 7.800)` rotY `90°`, `Not Walkable` volume & `NavigationCollider` west edge extended to `x=12.800`, `TableSurface` = `(13.300, 0.913, 8.080)`, `BasinDock` = `(13.110, 0.913, 7.840)` rotY `0°`, `TrayDock` = `(13.100, 0.913, 8.300)` rotY `90°`, `BowlDock` = `(13.052, 0.927, 8.182)` rotY `90°`, `CupDock` = `(13.182, 0.927, 8.162)` rotY `90°`. Rebuilt `Floor` `NavMeshSurface`.
  - **`Tools/VRitual/Validate Ritual Area (Read Only)`:** **0 errors** (`[RitualArea] Bindings, host bones and baked routes OK.`). `NavMesh.SamplePosition((12.66, 0, 8.08), 0.2m)` = `True` (`dist=0.009m`).
  - Visually verified ledge screenshots (`ledge_FountainTop.png`, `ledge_PlayerFP.png`, `ledge_Overview.png` in `/Users/yuki/.gemini/antigravity/brain/2c7c6446-6927-4959-8146-8982983bb587/scratch/`): stone matches seamlessly, props sit cleanly on top, clear of stools.
- **Play Mode QA Results (`Tools/VRitual/Simulator/Walk Boy Through Ceremony` & `Walk Girl Through Ceremony`, `Time.timeScale = 2`):**

| Role | Progression | FirstRitual Stage / Comp | Crown | MaxReachRatio | MaxHoverGap | LongestHover | Male Sit / SeatDist | Final Result / Blocker |
|---|---|---|---:|---:|---:|---:|---|---|
| **Male** | Courtyard → Arrival → Greeting → Conversation2 → Wash (Host + Player) → FirstRitual → Meal | `Complete` (`Bow=3`, `Comp=1`) | **3/3** | `0.920` | `0.077 m` | `2.47 s` | `Sit=True`, `0.0265 m` (0m delta during bow) | **FAIL at Meal (`PickUpMeal`)**: `Host could not grip the food at the table: 0.9096925` |
| **Female** | Courtyard → Arrival → Greeting (`MovingChair`, `FootGreeting`) → Conversation2 → Wash (Host) → FirstRitual → Meal | `Complete` (`Bow=3`, `Comp=1`) | **3/3** | `0.920` | `0.076 m` | `2.50 s` | `Sit=True`, `0.0269 m` | **FAIL at Meal (`PickUpMeal`)**: `Host could not grip the food at the table: 0.9092951` |

  - Note: Because both runs stopped at `Meal/CollectFood`, **SecondRitual, Drink, Conversation3, ThirdRitual (female return), Farewell, and Departure were not reached** in this pass and remain to be verified after Batch 4 fixes `Meal`.
  - Visually inspected `Cam_BowSide` captures in `/Users/yuki/.gemini/antigravity/brain/2c7c6446-6927-4959-8146-8982983bb587/scratch/`:
    - `bow_boy_Recover3_p0.png`, `bow_girl_Recover1_p20.png`, `bow_girl_Bow3_p38.png` (also `ledge_FountainTop.png`, `ledge_PlayerFP.png`, `ledge_Overview.png`).
    - Confirmed visually: Male stays seated cleanly on `RitualStool_HostMale`, Left palm touches Female's `AssistCrown` without arm lock/hyperextension, Right hand relaxed on thigh, Female knees/toes grounded cleanly on stone flagstones.
- **Open Items for Codex (SEQ 4):**
  1. **[P0] Meal `PickUpMeal` Grip Failure (`~0.91 m` error, both roles):** `RitualHostMealPreview.PickUpMeal` fails consistently at `0.9097 m` / `0.9093 m`. Likely cause: `tray`/`spoon` cloned offsets or `trayLocalCenter` / `tableTrayCenter` calculations still assume legacy `Table 2` / `State_4.Table_Wan` orientation/bounds while `tableFood` was docked to `BowlDock` (`13.052, 0.927, 8.182`). Recommend resolving cleanly as part of **Batch 4** by switching Meal pickup/offering directly onto `RitualPropSet` + `RitualNutBowl` (`GripLeft`/`GripRight`/`NutPick`) and removing all spoon dependencies.
  2. **LongestHover Warning (`2.47s`–`2.50s` > `holdSeconds + 1s = 2.2s`):** Visually head contact looks natural across upright/descent/recovery, briefly hovering only at the deepest floor bow; please check if the warning threshold or hold/release window needs tuning.
  3. **Legacy Setup/Test Menus Hardcode `Table 2` / `State_4` / Old Camera Coords:** `RitualWashPreviewSetup` checks `Table_Wan` inside `Table 2` bounds, and `Tools/VRitual/Ritual/*`, `Wash/*`, `Greeting/*` plus `RitualSimulatorWalkthrough` camera captures use legacy coords. Please migrate those Editor setups in upcoming batches.
- **Next Window for Codex (SEQ 4 — Batches 4 + 5 + 6):**
  - Proceed with **Batch 4** (fix Meal pickup P0 via `RitualPropSet` lifecycle, `RitualNutBowl` + `RitualNut` single-walnut pinching for BOTH Male & Female players, remove all spoon dependencies), **Batch 5** (`RitualEatingAudio` using `Assets/Audio/Eating/NutCrunch_01..03.wav` isolated from `RitualMealResponse` mic gate, short pause → optional `MMM`), and **Batch 6** (`RitualHostGazeController` driving native `LeftEye`/`RightEye` bones; `lookAtEyesWeight` already 0 on both hosts).
  - Do NOT edit `.unity`, `.prefab`, or `.asset` files; run isolated C# compile verification and document required inspector/prefab bindings in `HANDOFF.md` for Neon's next QA pass.
- **Play Mode Status:** **Play Mode is STOPPED (`is_playing = false`), scene saved cleanly. Safe for Codex to edit and refresh C# scripts.** Neon retains the Unity MCP / Scene Lock and will NOT modify scripts while `TURN: CODEX`.
