# VRitual Multi-Agent Handoff Log

> **Project Root:** `/Users/yuki/Documents/Master Thesis/VRitual-Animation-new-`
> **Unity Version:** `6000.0.63f1` (Built-in Render Pipeline / Standard)
> **Active Entry Scenes:** `Assets/Scenes/Diagnostics/OpeningCourtyardPreview.unity` (0) → `Assets/Scenes/Diagnostics/OpeningRitualPreview.unity` (1)

## Collaboration Rules (Neon / Antigravity ↔ Codex / Astra)
1. **Single-Owner Unity MCP / Scene Lock:** Only ONE agent operates Unity Editor / Unity MCP or edits `.unity`, `.prefab`, `.asset`, and `ProjectSettings/` at a time.
2. **Parallel File Separation:**
   - **Neon (Antigravity)** currently holds **Unity MCP & Scene Lock** (fixing Built-in RP shaders/water/particles/lighting, integrating refined hosts, optimizing the lotus-pond fountain area).
   - **Codex (Astra)** owns **`BlenderAssets/RitualProps/`** (modeling the approved ceremonial props + tribal stool in Blender from finalized concept sheets; DO NOT touch `.unity` scenes or Unity MCP while Neon holds the lock).
3. **Commit Before Big Edits:** Keep small Git milestones for safe rollback.
4. **Update This Log on Every Handoff.**

---

## Current Active Locks & Parallel Assignments
- **Unity MCP / Scene Lock:** **Neon (Antigravity)**
  - Executing Built-in RP scene pipeline repair (`OpeningRitualPreview` & `OpeningCourtyardPreview`), integrating approved refined Male & Female hosts (`Assets/albatross/Refined/`), and inspecting/optimizing the lotus-pond fountain area.
- **Blender Modeling Assignment:** **Codex (Astra)**
  - **Target Output Folder:** `/Users/yuki/Documents/Master Thesis/VRitual-Animation-new-/BlenderAssets/RitualProps/`
  - **Approved Concept References:**
    1. `Docs/ConceptArt/prop_sheet_meal_ritual_final.jpg` (Props v3 — 5~6 chunky round whole walnut-like nuts, NO spoons!)
    2. `Docs/ConceptArt/furniture_sheet_ritual_final.jpg` (**STOOL ONLY — DO NOT model the low table**, because all props will be placed directly on the ritual fountain!)

### Codex Blender Modeling Specification (Approved by Yuki)
Model all 7 items below to match the ancient weathered reddish-brown sandstone temple (`KB3D_SOL_*`) + warm oatmeal linen robes palette (terracotta, dark aged walnut wood, patinated dark bronze accents, weathered sandstone, unbleached oatmeal linen).

| # | Asset | Output Files (in `BlenderAssets/RitualProps/`) | Metric Dimensions (meters) | Required Sub-Object Names | Poly Budget |
|---|---|---|---|---|---:|
| 1 | **Ceremonial Lunch Box** | `CeremonialLunchBox.blend` + `.glb` | `0.24 × 0.16 × 0.10 m` | `LunchBox_Base`, `LunchBox_Lid` (separate removable fitted walnut lid; terracotta carved base with bronze front clasp; 5–6 chunky walnut instances nested cleanly inside in a single layer) | `< 3,000 tris` |
| 2 | **Ceremonial Nut Bowl** | `CeremonialNutBowl.blend` + `.glb` | diameter `0.15 m`, height `0.065 m` | `NutBowl` (thick-walled carved matte terracotta/stoneware bowl; 4–5 chunky walnut instances resting cleanly inside) | `< 2,000 tris` |
| 3 | **Single Ceremonial Nut (Walnut)** | `CeremonialWalnut.blend` + `.glb` | `~0.036 m` round plump walnut | `SingleNut_Walnut` (1–2 organic wrinkled-shell walnut variants, origin at **geometric center** for VR hand grabbing, crisp bump/normal texture) | `< 600 tris` each |
| 4 | **Ceremonial Drinking Cup** | `CeremonialDrinkCup.blend` + `.glb` | height `0.115 m`, rim diameter `0.08 m` | `DrinkCup` (handleless matte terracotta/stoneware tumbler with carved rim band), `DrinkLiquid` (separate inner water disc child mesh) | `< 1,800 tris` |
| 5 | **Ceremonial Serving Tray** | `CeremonialServingTray.blend` + `.glb` | `0.42 × 0.28 × 0.032 m` | `ServingTray` (rounded-corner dark aged walnut wood tray with shallow raised rim and patinated bronze corner inlays) | `< 2,000 tris` |
| 6 | **Wash Basin & Linen Towel** | `CeremonialWashSet.blend` + `.glb` | Basin: dia `0.32 m`, height `0.10 m`; Towel: `0.20 × 0.13 × 0.025 m` | `WashBasin`, `BasinWater`, `CeremonialTowel` (weathered sandstone/terracotta shallow basin + softly folded oatmeal-beige linen towel with dark brown woven edge stripe) | `< 3,000 tris` |
| 7 | **Ceremonial Armless Tribal Stool** | `CeremonialStool.blend` + `.glb` | `0.44 × 0.36 × 0.45 m` (seat height `0.45 m`) | `CeremonialStool` (completely **armless & backless** — weathered sandstone block feet + carved dark walnut frame with bronze corner straps + gently concave wood seat), `StoolCushion` (thin oatmeal-beige linen cushion pad on top) | `< 4,500 tris` |

**Hard Technical Requirements for Codex:**
- **NO low table** (props go on the fountain). **NO spoons or modern utensils.**
- Metric scale (`1 Blender unit = 1 meter`), `Apply All Transforms` (Scale = `1, 1, 1`), facing `-Y` forward (so Unity imports facing `+Z`).
- Pivot/Origin at **bottom-center (`Z = 0`)** for all resting assets (`LunchBox_Base`, `NutBowl`, `DrinkCup`, `ServingTray`, `WashBasin`, `CeremonialTowel`, `CeremonialStool`); **geometric center** for `SingleNut_Walnut` (for VR grabbing).
- Clean UV unwrap + PBR Principled BSDF materials (BaseColor, Roughness, Normal — procedural textures baked to 1024px–2048px PNGs and **packed inside `.blend` and embedded in `.glb`** so Unity imports them with zero missing/magenta textures).
- Export BOTH `.blend` master files AND `.glb` (or `.fbx` with `path_mode='COPY', embed_textures=True`) into `/Users/yuki/Documents/Master Thesis/VRitual-Animation-new-/BlenderAssets/RitualProps/`, plus save a quick preview render PNG of each item in `BlenderAssets/RitualProps/Previews/`.
- **Do NOT touch Unity Editor, Unity MCP, or any `.unity`/`.prefab` files.** When done, append a short completion entry to the bottom of `HANDOFF.md` so Neon can inspect and integrate everything into Unity.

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
