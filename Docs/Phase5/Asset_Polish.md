# Phase 5 ｜ 庭院离线资产交接 · 会话 B

2026-12-29 · 已完成只读扫描、离线加工、导出回读。暂存于 `BlenderAssets/Phase5_Polish/`。未运行 Unity、未导入、未修改正式仪式。会话 A 退出 Play Mode 后，仅在庭院副本验证。先试引导员、UI 和声音，长者暂缓。预览 PNG 不导入。

## 01 ｜ 引用与性能

|场景|文件格式|直接解析到 Assets|含递归|
|---|---|---:|---:|
|OpeningCourtyardPreview|YAML|87|273|
|OpeningRitualPreview|Unity SerializedFile v22 二进制|250|554|

共同可达 149 项，庭院独有 124 项。以 .meta 建 GUID 索引，文本扫描场景、材质、预制、控制器、动画、VFX、Shader Graph、导入器外部映射等，二进制扫描元数据外部 GUID（逐字节交换半字节，涵盖内置资源路径前后的引用）。首次从表尾连续读取只得到 205 项，已补齐内置路径之前的记录。仅计可解析本地路径。直接 C/R，间接 c/r，未命中用 -。依赖可能包含停用对象、碰撞体和材质空闲槽，无法证明实际绘制或排除动态加载、其他场景和 Resources。下方附完整路径和 GUID。

- Assets/new 与 Assets/Assets 下逐文件比对 ≥1 MiB 的同尺寸文件，共 236 组 SHA-256 相同，重复部分 1047.79 MiB。其中跨目录 235 组，每组一份共 1034.45 MiB。源目录重复量不能直接计为安装包收益。保留所有原件。
- Cobblestone_Normal.png 25.17、Skybox.png 20.80、Polyverse Skies - Night Sky.exr 11.76、KB3D_SOL_TrimRopesA_normal.png 10.15 MiB 在两个目录各有一份，均为 --。无需为这两场景重烘。
- RusticWoodenChair.obj 46.87、毛巾.fbx 45.28、饭盒.fbx 34.18、勺子.fbx 16.08 MiB 均为 -R，合计约 142.41 MiB，保护。旧 albatross/unisex-walking.fbx 同为 -R。
- 庭院 → new/Scenes/场景.prefab → new/Prefabs/1.fbx。449 条 m_Mesh 引用、69 个不同 fileID，含碰撞引用，最频繁一项 36 次。Blender 5.3.1 按导入对象累计 1167 个网格、3,872,793 三角，含重复实例和碰撞体。PropLadder 单体可达 44,678 三角，先核实可见性。对重复柱体等复用网格与材质，测试 GPU Instancing，隔墙分区遮挡；对实际可见的高面数装饰，按屏占高度 25% / 10% / 3% 试原版、40%、12% 和剔除，轮廓、门框例外。别对整个 FBX 一次减面。
- lod.fbx 的 120k / 60k / 30k / 15k / 7.5k 是五级，检查是否互斥，移动 VR 先试 30k 起步。portal2 与 fountaine 分别 92,376 / 23,452 三角。以上均共享。A 在出生点、靠镜、回望三处记录 GPU/CPU 帧时 P95、实际三角和批次，72/90 Hz 总帧预算 13.89/11.11 ms。未测实时 FPS 或构建体积。

### Textures

[同区域对照，左 2K 右 1K](../../BlenderAssets/Phase5_Polish/Textures/Preview.png) · [星夜预览](../../BlenderAssets/Phase5_Polish/Textures/NightPreview.png)

- 14 张 2048² PNG 从 99.89 到 25.91 MiB（全 1K，约减 74%）。原名追加 _Court1K，Moss 无 KB3D_SOL_ 前缀。色彩转线性求均值再编码，法线解码、平均并归一化，Mask 逐通道平均。保留平铺与原法线 Y 方向。只复制庭院使用的 1-KB3D_SOL_* 材质和依赖链，绝不改共享源。2K 项优先沿用现有原图，1K 可用于远景，避免同屏双档常驻。
- NightSand 材质无非空纹理槽，未替换为鹅卵石。Moss 在 New Terrain 2.asset 依赖内，预制中 TerrainData 引用落在碰撞体，不能据此推断可见。先查绘制，再决定是否导入 Moss。Mask 原 sRGB 开，按 shader 校验采样语义后决定是否用线性。BaseColor / Albedo 和彩色自发光开 sRGB，Normal Map 关 sRGB。开启 mip，地面各向异性 4，Read/Write 关。移动端 ASTC 6×6，近景法线可试 4×4，PC 色彩 BC7、法线 BC5。假定全 14 张常驻含 mip，统一 ASTC 6×6 粗估 33.2 → 15.4 MiB（4 张 2K + 10 张 1K），全 1K 约 8.3 MiB。具体以设备格式为准。
- Sky_NightGalaxy → EnvironmentStudy/NightGalaxy.exr，4096×2048 → NightGalaxy_Court2K.exr 2048×1024，12.46 → 4.36 MiB。线性半浮点 ZIP，保留 HDR。复制庭院天空材质，沿用经纬转 Cube，试面宽 512，近看星点不足则原图面宽 1024。PC 试 BC6H，移动端按 HDR 支持选择，锁定原曝光、旋转与色调映射对照。

|庭院贴图（KB3D_SOL_）|源 MiB|1K MiB|首选档|
|---|---:|---:|---|
|Moss_Albedo|5.73|1.65|1K|
|Moss_Mask|1.87|0.70|1K|
|Moss_Normal|9.64|2.47|1K|
|AncientBoulderRubble_basecolor|8.12|2.03|1K|
|AncientBoulderRubble_normal|9.09|2.27|1K|
|BrickworkAncientA_basecolor|7.89|2.02|1K|
|BrickworkAncientA_normal|9.10|2.34|1K|
|BrickworkAncientBigFlat_basecolor|7.63|1.94|2K|
|BrickworkAncientBigFlat_normal|8.56|2.15|2K|
|TrimAncientDecorDetails_basecolor|6.04|1.65|2K|
|TrimAncientDecorDetails_emissive|0.74|0.24|1K|
|TrimAncientDecorDetails_normal|9.43|2.27|2K|
|TrimStoneSideElementsAncient_basecolor|7.76|2.04|1K|
|TrimStoneSideElementsAncient_normal|8.29|2.14|1K|

#### 重复文件索引（≥1 MiB，SHA-256 相同，路径相对两个目录）
<details><summary>展开核对</summary>

- 25.17 MiB [--] `Assets/Idyllic Fantasy Nature/Textures/Ground/Cobblestone/Cobblestone_Normal.png` / [--] `new/Idyllic Fantasy Nature/Textures/Ground/Cobblestone/Cobblestone_Normal.png`
- 20.8 MiB [--] `Assets/Idyllic Fantasy Nature/Textures/Skybox/Skybox.png` / [--] `new/Idyllic Fantasy Nature/Textures/Skybox/Skybox.png`
- 13.18 MiB [--] `Assets/Prefabs/1.fbx` / [cR] `new/Prefabs/1.fbx`
- 11.76 MiB [--] `Assets/BOXOPHOBIC/Skybox Cubemap Extended/Demo/Textures/Polyverse Skies - Night Sky.exr` / [--] `new/BOXOPHOBIC/Skybox Cubemap Extended/Demo/Textures/Polyverse Skies - Night Sky.exr`
- 11.31 MiB [--] `Assets/PolishedSurfaces/System_RockSet_Sample/Documentation/Polished Surfaces - Rock Set 1 Docs.pdf` / [--] `new/PolishedSurfaces/System_RockSet_Sample/Documentation/Polished Surfaces - Rock Set 1 Docs.pdf`
- 10.15 MiB [--] `Assets/Material/textures/KB3D_SOL_TrimRopesA_normal.png` / [--] `new/Material/textures/KB3D_SOL_TrimRopesA_normal.png`
- 9.73 MiB [--] `Assets/Material/textures/KB3D_SOL_WoodHeartwoodAtlasJ_normal.png` / [--] `new/Material/textures/KB3D_SOL_WoodHeartwoodAtlasJ_normal.png`
- 9.64 MiB [--] `Assets/Idyllic Fantasy Nature/Textures/Moss/Moss_Normal.png` / [cr] `new/Idyllic Fantasy Nature/Textures/Moss/Moss_Normal.png`
- 9.52 MiB [--] `Assets/Cody Dreams/Low Poly Stylized Nature/Scene/Demo scene/OcclusionCullingData.asset` / [--] `new/Cody Dreams/Low Poly Stylized Nature/Scene/Demo scene/OcclusionCullingData.asset`
- 9.43 MiB [--] `Assets/Material/textures/KB3D_SOL_TrimAncientDecorDetails_normal.png` / [cr] `new/Material/textures/KB3D_SOL_TrimAncientDecorDetails_normal.png`
- 9.4 MiB [--] `Assets/Material/textures/KB3D_SOL_RockySoilGroundA_normal.png` / [--] `new/Material/textures/KB3D_SOL_RockySoilGroundA_normal.png`
- 9.33 MiB [--] `Assets/Material/textures/KB3D_SOL_MurkyWater_normal.png` / [-r] `new/Material/textures/KB3D_SOL_MurkyWater_normal.png`
- 9.29 MiB [--] `Assets/Material/textures/KB3D_SOL_AncientBoulderFloor_normal.png` / [--] `new/Material/textures/KB3D_SOL_AncientBoulderFloor_normal.png`
- 9.1 MiB [--] `Assets/Material/textures/KB3D_SOL_BrickworkAncientA_normal.png` / [cr] `new/Material/textures/KB3D_SOL_BrickworkAncientA_normal.png`
- 9.09 MiB [--] `Assets/Material/textures/KB3D_SOL_AncientBoulderRubble_normal.png` / [cr] `new/Material/textures/KB3D_SOL_AncientBoulderRubble_normal.png`
- 9.02 MiB [--] `Assets/PolishedSurfaces/System_RockSet_Sample/Art/Textures/1. Small/T_RockSet_01_Small_01_A.png` / [--] `new/PolishedSurfaces/System_RockSet_Sample/Art/Textures/1. Small/T_RockSet_01_Small_01_A.png`
- 9.01 MiB [--] `Assets/Material/textures/KB3D_SOL_AncientBoulderStairs_normal.png` / [--] `new/Material/textures/KB3D_SOL_AncientBoulderStairs_normal.png`
- 8.99 MiB [--] `Assets/Material/textures/KB3D_SOL_MummyBandagesL_normal.png` / [--] `new/Material/textures/KB3D_SOL_MummyBandagesL_normal.png`
- 8.94 MiB [--] `Assets/Material/textures/KB3D_SOL_AncientBigBoulderFloor_normal.png` / [--] `new/Material/textures/KB3D_SOL_AncientBigBoulderFloor_normal.png`
- 8.92 MiB [--] `Assets/Material/textures/KB3D_SOL_AncientStoneReddish_normal.png` / [--] `new/Material/textures/KB3D_SOL_AncientStoneReddish_normal.png`
- 8.79 MiB [--] `Assets/Material/textures/KB3D_SOL_TrimRopesA_basecolor.png` / [--] `new/Material/textures/KB3D_SOL_TrimRopesA_basecolor.png`
- 8.58 MiB [--] `Assets/Material/textures/KB3D_SOL_TrimStoneSideElementsAncientAqua_normal.png` / [-r] `new/Material/textures/KB3D_SOL_TrimStoneSideElementsAncientAqua_normal.png`
- 8.56 MiB [--] `Assets/Material/textures/KB3D_SOL_BrickworkAncientBigFlat_normal.png` / [cr] `new/Material/textures/KB3D_SOL_BrickworkAncientBigFlat_normal.png`
- 8.44 MiB [--] `Assets/Idyllic Fantasy Nature/Textures/Ground/Forest/Forest_Normal.png` / [--] `new/Idyllic Fantasy Nature/Textures/Ground/Forest/Forest_Normal.png`
- 8.4 MiB [--] `Assets/Material/textures/KB3D_SOL_TrimStoneSideElementsAncientAqua_basecolor.png` / [-r] `new/Material/textures/KB3D_SOL_TrimStoneSideElementsAncientAqua_basecolor.png`
- 8.29 MiB [--] `Assets/Material/textures/KB3D_SOL_TrimStoneSideElementsAncient_normal.png` / [cr] `new/Material/textures/KB3D_SOL_TrimStoneSideElementsAncient_normal.png`
- 8.24 MiB [--] `Assets/Material/textures/KB3D_SOL_TrimStoneSideElementsAncientRich_normal.png` / [--] `new/Material/textures/KB3D_SOL_TrimStoneSideElementsAncientRich_normal.png`
- 8.24 MiB [--] `Assets/Material/textures/KB3D_SOL_TrimStoneSideElementsAncientRich_basecolor.png` / [--] `new/Material/textures/KB3D_SOL_TrimStoneSideElementsAncientRich_basecolor.png`
- 8.2 MiB [--] `Assets/Idyllic Fantasy Nature/Textures/Ground/Sand/Sand_Normal.png` / [--] `new/Idyllic Fantasy Nature/Textures/Ground/Sand/Sand_Normal.png`
- 8.15 MiB [--] `Assets/Idyllic Fantasy Nature/Demo/Settings/Land_Terrain.asset` / [--] `new/Idyllic Fantasy Nature/Demo/Settings/Land_Terrain.asset`
- 8.12 MiB [--] `Assets/Material/textures/KB3D_SOL_AncientBoulderRubble_basecolor.png` / [cr] `new/Material/textures/KB3D_SOL_AncientBoulderRubble_basecolor.png`
- 8.07 MiB [--] `Assets/Prefabs/lod.fbx` / [cr] `new/Prefabs/lod.fbx`
- 8.02 MiB [--] `Assets/PolishedSurfaces/System_RockSet_Sample/Art/Textures/_Misc/WispySmoke03_8x8.exr` / [--] `new/PolishedSurfaces/System_RockSet_Sample/Art/Textures/_Misc/WispySmoke03_8x8.exr`
- 7.96 MiB [--] `Assets/AncientRuins/TextureMaterials/T_AncientRuins_Rocks_NOpenGL.png` / [--] `new/AncientRuins/TextureMaterials/T_AncientRuins_Rocks_NOpenGL.png`
- 7.9 MiB [--] `Assets/Material/textures/KB3D_SOL_MummyBandagesL_basecolor.png` / [--] `new/Material/textures/KB3D_SOL_MummyBandagesL_basecolor.png`
- 7.89 MiB [--] `Assets/Material/textures/KB3D_SOL_BrickworkAncientA_basecolor.png` / [cr] `new/Material/textures/KB3D_SOL_BrickworkAncientA_basecolor.png`
- 7.89 MiB [--] `Assets/Idyllic Fantasy Nature/Textures/Ground/Forest/Forest_Albedo.png` / [--] `new/Idyllic Fantasy Nature/Textures/Ground/Forest/Forest_Albedo.png`
- 7.89 MiB [--] `Assets/Material/textures/KB3D_SOL_AncientBoulderStairs_basecolor.png` / [--] `new/Material/textures/KB3D_SOL_AncientBoulderStairs_basecolor.png`
- 7.83 MiB [--] `Assets/Material/textures/KB3D_SOL_BrickworkAncientBigFlatAqua_basecolor.png` / [--] `new/Material/textures/KB3D_SOL_BrickworkAncientBigFlatAqua_basecolor.png`
- 7.76 MiB [--] `Assets/Material/textures/KB3D_SOL_WoodHeartwoodAtlasJ_basecolor.png` / [--] `new/Material/textures/KB3D_SOL_WoodHeartwoodAtlasJ_basecolor.png`
- 7.76 MiB [--] `Assets/Material/textures/KB3D_SOL_TrimStoneSideElementsAncient_basecolor.png` / [cr] `new/Material/textures/KB3D_SOL_TrimStoneSideElementsAncient_basecolor.png`
- 7.75 MiB [--] `Assets/Material/textures/KB3D_SOL_BrickworkAncientMedFlat_basecolor.png` / [--] `new/Material/textures/KB3D_SOL_BrickworkAncientMedFlat_basecolor.png`
- 7.71 MiB [--] `Assets/Material/textures/KB3D_SOL_BrickworkAncientMedFlat_normal.png` / [--] `new/Material/textures/KB3D_SOL_BrickworkAncientMedFlat_normal.png`
- 7.7 MiB [--] `Assets/AncientRuins/TextureMaterials/T_AncientRuins_Props_NOpenGL.png` / [--] `new/AncientRuins/TextureMaterials/T_AncientRuins_Props_NOpenGL.png`
- 7.66 MiB [--] `Assets/Material/textures/KB3D_SOL_BrickworkAncientBigFlatAqua_normal.png` / [--] `new/Material/textures/KB3D_SOL_BrickworkAncientBigFlatAqua_normal.png`
- 7.63 MiB [--] `Assets/Material/textures/KB3D_SOL_BrickworkAncientBigFlat_basecolor.png` / [cr] `new/Material/textures/KB3D_SOL_BrickworkAncientBigFlat_basecolor.png`
- 7.62 MiB [--] `Assets/Material/textures/KB3D_SOL_BrickworkAncientBigFlatRich_basecolor.png` / [--] `new/Material/textures/KB3D_SOL_BrickworkAncientBigFlatRich_basecolor.png`
- 7.57 MiB [--] `Assets/Material/textures/KB3D_SOL_RockySoilGroundA_basecolor.png` / [--] `new/Material/textures/KB3D_SOL_RockySoilGroundA_basecolor.png`
- 7.51 MiB [--] `Assets/PolishedSurfaces/System_RockSet_Sample/Art/Textures/1. Small/T_RockSet_01_Small_01_N.png` / [--] `new/PolishedSurfaces/System_RockSet_Sample/Art/Textures/1. Small/T_RockSet_01_Small_01_N.png`
- 7.35 MiB [--] `Assets/Material/textures/KB3D_SOL_MetalDarkWorn_normal.png` / [--] `new/Material/textures/KB3D_SOL_MetalDarkWorn_normal.png`
- 7.3 MiB [--] `Assets/Material/textures/KB3D_SOL_AncientBoulderFloor_basecolor.png` / [--] `new/Material/textures/KB3D_SOL_AncientBoulderFloor_basecolor.png`
- 7.19 MiB [--] `Assets/Material/textures/KB3D_SOL_BrickworkAncientBigFlatRich_normal.png` / [--] `new/Material/textures/KB3D_SOL_BrickworkAncientBigFlatRich_normal.png`
- 7.18 MiB [--] `Assets/Material/textures/KB3D_SOL_AncientBigBoulderFloor_basecolor.png` / [--] `new/Material/textures/KB3D_SOL_AncientBigBoulderFloor_basecolor.png`
- 7.08 MiB [--] `Assets/PolishedSurfaces/System_RockSet_Sample/Art/Textures/3. Large/T_M_RockSet_01_Large_01_A_A.png` / [-r] `new/PolishedSurfaces/System_RockSet_Sample/Art/Textures/3. Large/T_M_RockSet_01_Large_01_A_A.png`
- 7.05 MiB [--] `Assets/Material/textures/KB3D_SOL_MetalDarkWorn_basecolor.png` / [--] `new/Material/textures/KB3D_SOL_MetalDarkWorn_basecolor.png`
- 6.93 MiB [--] `Assets/Material/textures/KB3D_SOL_AncientBigBoulderSeaweed_normal.png` / [--] `new/Material/textures/KB3D_SOL_AncientBigBoulderSeaweed_normal.png`
- 6.89 MiB [--] `Assets/Material/textures/KB3D_SOL_WoodBrownWornA_basecolor.png` / [-r] `new/Material/textures/KB3D_SOL_WoodBrownWornA_basecolor.png`
- 6.89 MiB [--] `Assets/Material/textures/KB3D_SOL_AncientBigBoulderSeaweed_basecolor.png` / [--] `new/Material/textures/KB3D_SOL_AncientBigBoulderSeaweed_basecolor.png`
- 6.76 MiB [--] `Assets/Idyllic Fantasy Nature/Textures/Ground/Dirt & Stone/Dirt_Stone_Normal.png` / [--] `new/Idyllic Fantasy Nature/Textures/Ground/Dirt & Stone/Dirt_Stone_Normal.png`
- 6.45 MiB [--] `Assets/AncientRuins/TextureMaterials/T_AncientRuins_Rocks_D.png` / [--] `new/AncientRuins/TextureMaterials/T_AncientRuins_Rocks_D.png`
- 6.36 MiB [--] `Assets/Material/textures/KB3D_SOL_AncientStoneReddish_basecolor.png` / [--] `new/Material/textures/KB3D_SOL_AncientStoneReddish_basecolor.png`
- 6.35 MiB [--] `Assets/PolishedSurfaces/System_RockSet_Sample/Art/Textures/3. Large/T_M_RockSet_01_Large_01_A_A_1.png` / [-r] `new/PolishedSurfaces/System_RockSet_Sample/Art/Textures/3. Large/T_M_RockSet_01_Large_01_A_A_1.png`
- 6.3 MiB [--] `Assets/Idyllic Fantasy Nature/Textures/Ground/Grass/Grass_Albedo.png` / [--] `new/Idyllic Fantasy Nature/Textures/Ground/Grass/Grass_Albedo.png`
- 6.19 MiB [--] `Assets/AncientRuins/TextureMaterials/T_AncientRuins_Props_D.png` / [--] `new/AncientRuins/TextureMaterials/T_AncientRuins_Props_D.png`
- 6.17 MiB [--] `Assets/Material/textures/KB3D_SOL_WoodBrownWornA_normal.png` / [--] `new/Material/textures/KB3D_SOL_WoodBrownWornA_normal.png`
- 6.04 MiB [--] `Assets/Material/textures/KB3D_SOL_TrimAncientDecorDetails_basecolor.png` / [cr] `new/Material/textures/KB3D_SOL_TrimAncientDecorDetails_basecolor.png`
- 5.95 MiB [--] `Assets/PolishedSurfaces/System_RockSet_Sample/Art/Textures/3. Large/T_M_RockSet_01_Large_01_A_N.png` / [-r] `new/PolishedSurfaces/System_RockSet_Sample/Art/Textures/3. Large/T_M_RockSet_01_Large_01_A_N.png`
- 5.92 MiB [--] `Assets/PolishedSurfaces/System_RockSet_Sample/Art/Textures/3. Large/T_M_RockSet_01_Large_01_A_A_5.png` / [-r] `new/PolishedSurfaces/System_RockSet_Sample/Art/Textures/3. Large/T_M_RockSet_01_Large_01_A_A_5.png`
- 5.87 MiB [--] `Assets/LowPolyTropicalEnvironment_LITE/Terrain/TE_Lite_Terrain.asset` / [--] `new/LowPolyTropicalEnvironment_LITE/Terrain/TE_Lite_Terrain.asset`
- 5.73 MiB [--] `Assets/Idyllic Fantasy Nature/Textures/Moss/Moss_Albedo.png` / [cr] `new/Idyllic Fantasy Nature/Textures/Moss/Moss_Albedo.png`
- 5.72 MiB [--] `Assets/PolishedSurfaces/System_RockSet_Sample/Art/Textures/6. Pebbles/T_M_RockSet_01_Pebbles_01_A.png` / [--] `new/PolishedSurfaces/System_RockSet_Sample/Art/Textures/6. Pebbles/T_M_RockSet_01_Pebbles_01_A.png`
- 5.72 MiB [--] `Assets/Idyllic Fantasy Nature/Textures/Ground/Rock/Rock_Normal.png` / [--] `new/Idyllic Fantasy Nature/Textures/Ground/Rock/Rock_Normal.png`
- 5.63 MiB [--] `Assets/Idyllic Fantasy Nature/Textures/Cliff/Cliff_Normal.png` / [-r] `new/Idyllic Fantasy Nature/Textures/Cliff/Cliff_Normal.png`
- 5.5 MiB [--] `Assets/PolishedSurfaces/System_RockSet_Sample/Art/Textures/3. Large/T_M_RockSet_01_Large_01_A_N_2.png` / [-r] `new/PolishedSurfaces/System_RockSet_Sample/Art/Textures/3. Large/T_M_RockSet_01_Large_01_A_N_2.png`
- 5.48 MiB [--] `Assets/PolishedSurfaces/System_RockSet_Sample/Art/Textures/1. Small/T_RockSet_01_Small_01_M.png` / [--] `new/PolishedSurfaces/System_RockSet_Sample/Art/Textures/1. Small/T_RockSet_01_Small_01_M.png`
- 5.22 MiB [--] `Assets/Idyllic Fantasy Nature/Demo/Demo.unity` / [--] `new/Idyllic Fantasy Nature/Demo/Demo.unity`
- 5.21 MiB [--] `Assets/Prefabs/Materials/texture_normal.png` / [--] `new/Prefabs/Materials/texture_normal.png`
- 5.2 MiB [--] `Assets/PolishedSurfaces/System_RockSet_Sample/Art/Textures/3. Large/T_M_RockSet_01_Large_01_A_M.png` / [-r] `new/PolishedSurfaces/System_RockSet_Sample/Art/Textures/3. Large/T_M_RockSet_01_Large_01_A_M.png`
- 5.08 MiB [--] `Assets/Idyllic Fantasy Nature/Textures/Ground/Sand/Sand_Albedo.png` / [--] `new/Idyllic Fantasy Nature/Textures/Ground/Sand/Sand_Albedo.png`
- 4.98 MiB [--] `Assets/PolishedSurfaces/System_RockSet_Sample/Art/Textures/3. Large/T_M_RockSet_01_Large_01_A_N_6.png` / [-r] `new/PolishedSurfaces/System_RockSet_Sample/Art/Textures/3. Large/T_M_RockSet_01_Large_01_A_N_6.png`
- 4.97 MiB [--] `Assets/Scenes/ritualspace(cavebake）.unity` / [--] `new/Scenes/ritualspace(cavebake）.unity`
- 4.97 MiB [--] `Assets/Scenes/ritualspace(cave).unity` / [--] `Assets/Scenes/testscenes/ritualspace(cave).unity` / [--] `new/Scenes/ritualspace(cave).unity`
- 4.92 MiB [--] `Assets/PolishedSurfaces/System_RockSet_Sample/Art/Textures/_Misc/T_HDRI_Puresky.hdr` / [--] `new/PolishedSurfaces/System_RockSet_Sample/Art/Textures/_Misc/T_HDRI_Puresky.hdr`
- 4.85 MiB [--] `Assets/Idyllic Fantasy Nature/Textures/Rocks/Rock_Big_01_Normal.png` / [--] `new/Idyllic Fantasy Nature/Textures/Rocks/Rock_Big_01_Normal.png`
- 4.8 MiB [--] `Assets/Idyllic Fantasy Nature/Textures/Rocks/Rock_Big_03_Normal.png` / [--] `new/Idyllic Fantasy Nature/Textures/Rocks/Rock_Big_03_Normal.png`
- 4.6 MiB [--] `Assets/PolishedSurfaces/System_RockSet_Sample/Art/Textures/3. Large/T_M_RockSet_01_Large_01_A_M_3.png` / [-r] `new/PolishedSurfaces/System_RockSet_Sample/Art/Textures/3. Large/T_M_RockSet_01_Large_01_A_M_3.png`
- 4.53 MiB [--] `Assets/Idyllic Fantasy Nature/Textures/Ground/Cobblestone/Cobblestone_Albedo.png` / [--] `new/Idyllic Fantasy Nature/Textures/Ground/Cobblestone/Cobblestone_Albedo.png`
- 4.49 MiB [--] `Assets/HangingPlantsVolumeFive/Mesh/Plants/BotanicalGardenJar01c.fbx` / [-r] `new/HangingPlantsVolumeFive/Mesh/Plants/BotanicalGardenJar01c.fbx`
- 4.37 MiB [--] `Assets/Idyllic Fantasy Nature/Textures/Rocks/Rock_Big_02_Normal.png` / [--] `new/Idyllic Fantasy Nature/Textures/Rocks/Rock_Big_02_Normal.png`
- 4.36 MiB [--] `Assets/PolishedSurfaces/System_RockSet_Sample/Art/Textures/3. Large/T_M_RockSet_01_Large_01_A_M_7.png` / [-r] `new/PolishedSurfaces/System_RockSet_Sample/Art/Textures/3. Large/T_M_RockSet_01_Large_01_A_M_7.png`
- 4.31 MiB [--] `Assets/Material/textures/KB3D_SOL_MurkyWater_basecolor.png` / [-r] `new/Material/textures/KB3D_SOL_MurkyWater_basecolor.png`
- 4.27 MiB [--] `Assets/Prefabs/base.fbx` / [-R] `new/Prefabs/base.fbx`
- 4.25 MiB [--] `Assets/Idyllic Fantasy Nature/Textures/Rocks/Rock_Medium_03_Normal.png` / [--] `new/Idyllic Fantasy Nature/Textures/Rocks/Rock_Medium_03_Normal.png`
- 4.23 MiB [--] `Assets/PolishedSurfaces/System_RockSet_Sample/Art/Textures/2. Medium/T_RockSet_01_Medium_01_A_A.png` / [--] `new/PolishedSurfaces/System_RockSet_Sample/Art/Textures/2. Medium/T_RockSet_01_Medium_01_A_A.png`
- 4.14 MiB [--] `Assets/Material/textures/KB3D_SOL_CrystalsAtlas_emissive.png` / [--] `new/Material/textures/KB3D_SOL_CrystalsAtlas_emissive.png`
- 4.13 MiB [--] `Assets/HangingPlantsVolumeFive/Mesh/Plants/BotanicalGardenJar01d.fbx` / [-r] `new/HangingPlantsVolumeFive/Mesh/Plants/BotanicalGardenJar01d.fbx`
- 4.06 MiB [--] `Assets/Idyllic Fantasy Nature/Textures/Rocks/Rock_Medium_01_Normal.png` / [-r] `new/Idyllic Fantasy Nature/Textures/Rocks/Rock_Medium_01_Normal.png`
- 4.03 MiB [--] `Assets/Material/textures/KB3D_SOL_CrystalsAtlas_basecolor.png` / [--] `new/Material/textures/KB3D_SOL_CrystalsAtlas_basecolor.png`
- 4.0 MiB [--] `Assets/PolishedSurfaces/System_RockSet_Sample/Art/Textures/6. Pebbles/T_M_RockSet_01_Pebbles_01_N.png` / [--] `new/PolishedSurfaces/System_RockSet_Sample/Art/Textures/6. Pebbles/T_M_RockSet_01_Pebbles_01_N.png`
- 4.0 MiB [--] `Assets/PolishedSurfaces/System_RockSet_Sample/Art/Textures/_Misc/T_WispySmoke03_8x8.tga` / [--] `new/PolishedSurfaces/System_RockSet_Sample/Art/Textures/_Misc/T_WispySmoke03_8x8.tga`
- 3.97 MiB [--] `Assets/Idyllic Fantasy Nature/Textures/Ground/Grass/Grass_Normal.png` / [--] `new/Idyllic Fantasy Nature/Textures/Ground/Grass/Grass_Normal.png`
- 3.95 MiB [--] `Assets/Idyllic Fantasy Nature/Textures/Rocks/Rock_Medium_02_Normal.png` / [--] `new/Idyllic Fantasy Nature/Textures/Rocks/Rock_Medium_02_Normal.png`
- 3.78 MiB [--] `Assets/HangingPlantsVolumeFive/Mesh/Plants/BotanicalGardenJar01b.fbx` / [-r] `new/HangingPlantsVolumeFive/Mesh/Plants/BotanicalGardenJar01b.fbx`
- 3.76 MiB [--] `Assets/PolishedSurfaces/System_RockSet_Sample/Art/Textures/5. Ground/T_M_RocksSet_01_Ground_01_A.png` / [--] `new/PolishedSurfaces/System_RockSet_Sample/Art/Textures/5. Ground/T_M_RocksSet_01_Ground_01_A.png`
- 3.53 MiB [--] `Assets/Material/textures/KB3D_SOL_MummyBandagesL_ao.png` / [--] `new/Material/textures/KB3D_SOL_MummyBandagesL_ao.png`
- 3.53 MiB [--] `Assets/Idyllic Fantasy Nature/Textures/Ground/Dirt/Dirt_Normal.png` / [--] `new/Idyllic Fantasy Nature/Textures/Ground/Dirt/Dirt_Normal.png`
- 3.42 MiB [--] `Assets/HangingPlantsVolumeFive/Mesh/Plants/BotanicalGardenJar01f.fbx` / [-R] `new/HangingPlantsVolumeFive/Mesh/Plants/BotanicalGardenJar01f.fbx`
- 3.26 MiB [--] `Assets/PolishedSurfaces/System_RockSet_Sample/Art/Textures/2. Medium/T_RockSet_01_Medium_01_A_N.png` / [--] `new/PolishedSurfaces/System_RockSet_Sample/Art/Textures/2. Medium/T_RockSet_01_Medium_01_A_N.png`
- 3.24 MiB [--] `Assets/Material/textures/KB3D_SOL_AncientStoneReddish_ao.png` / [--] `new/Material/textures/KB3D_SOL_AncientStoneReddish_ao.png`
- 3.18 MiB [--] `Assets/Material/textures/KB3D_SOL_MetalDarkWorn_roughness.png` / [--] `new/Material/textures/KB3D_SOL_MetalDarkWorn_roughness.png`
- 3.14 MiB [--] `Assets/PolishedSurfaces/System_RockSet_Sample/Art/Textures/5. Ground/T_M_RocksSet_01_Ground_01_N.png` / [--] `new/PolishedSurfaces/System_RockSet_Sample/Art/Textures/5. Ground/T_M_RocksSet_01_Ground_01_N.png`
- 3.12 MiB [--] `Assets/Material/textures/KB3D_SOL_AncientBigBoulderFloor_roughness.png` / [--] `new/Material/textures/KB3D_SOL_AncientBigBoulderFloor_roughness.png`
- 3.12 MiB [--] `Assets/PolishedSurfaces/System_RockSet_Sample/Art/Textures/6. Pebbles/T_M_RockSet_01_Pebbles_01_M.png` / [--] `new/PolishedSurfaces/System_RockSet_Sample/Art/Textures/6. Pebbles/T_M_RockSet_01_Pebbles_01_M.png`
- 3.11 MiB [--] `Assets/Material/textures/KB3D_SOL_TrimRopesA_ao.png` / [--] `new/Material/textures/KB3D_SOL_TrimRopesA_ao.png`
- 3.1 MiB [--] `Assets/Material/textures/KB3D_SOL_AncientBoulderRubble_roughness.png` / [--] `new/Material/textures/KB3D_SOL_AncientBoulderRubble_roughness.png`
- 3.08 MiB [--] `Assets/Idyllic Fantasy Nature/Textures/Flowers/FlowerMeadow.png` / [cr] `new/Idyllic Fantasy Nature/Textures/Flowers/FlowerMeadow.png`
- 3.07 MiB [--] `Assets/Prefabs/Materials/texture_pbr.png` / [--] `new/Prefabs/Materials/texture_pbr.png`
- 3.05 MiB [--] `Assets/Material/textures/KB3D_SOL_BrickworkAncientBigFlat_roughness.png` / [--] `new/Material/textures/KB3D_SOL_BrickworkAncientBigFlat_roughness.png`
- 3.05 MiB [--] `Assets/Material/textures/KB3D_SOL_TrimRopesA_roughness.png` / [--] `new/Material/textures/KB3D_SOL_TrimRopesA_roughness.png`
- 2.98 MiB [--] `Assets/Idyllic Fantasy Nature/Textures/Flowers/Flower.png` / [cr] `new/Idyllic Fantasy Nature/Textures/Flowers/Flower.png`
- 2.97 MiB [--] `Assets/Idyllic Fantasy Nature/Textures/Ground/Rock/Rock_Albedo.png` / [--] `new/Idyllic Fantasy Nature/Textures/Ground/Rock/Rock_Albedo.png`
- 2.97 MiB [--] `Assets/Prefabs/Materials/shaded.png` / [--] `new/Prefabs/Materials/shaded.png`
- 2.97 MiB [--] `Assets/Material/textures/KB3D_SOL_BrickworkAncientA_roughness.png` / [--] `new/Material/textures/KB3D_SOL_BrickworkAncientA_roughness.png`
- 2.95 MiB [--] `Assets/Material/textures/KB3D_SOL_BrickworkAncientBigFlatAqua_roughness.png` / [--] `new/Material/textures/KB3D_SOL_BrickworkAncientBigFlatAqua_roughness.png`
- 2.93 MiB [--] `Assets/Idyllic Fantasy Nature/Textures/Cliff/Cliff_Albedo.png` / [-r] `new/Idyllic Fantasy Nature/Textures/Cliff/Cliff_Albedo.png`
- 2.93 MiB [--] `Assets/Material/textures/KB3D_SOL_RockySoilGroundA_ao.png` / [--] `new/Material/textures/KB3D_SOL_RockySoilGroundA_ao.png`
- 2.92 MiB [--] `Assets/Idyllic Fantasy Nature/Textures/Ground/Dirt & Stone/Dirt_Stone_Albedo.png` / [--] `new/Idyllic Fantasy Nature/Textures/Ground/Dirt & Stone/Dirt_Stone_Albedo.png`
- 2.9 MiB [--] `Assets/Material/textures/KB3D_SOL_BrickworkAncientMedFlat_roughness.png` / [--] `new/Material/textures/KB3D_SOL_BrickworkAncientMedFlat_roughness.png`
- 2.88 MiB [--] `Assets/Material/textures/KB3D_SOL_TrimStoneSideElementsAncientRich_roughness.png` / [--] `new/Material/textures/KB3D_SOL_TrimStoneSideElementsAncientRich_roughness.png`
- 2.86 MiB [--] `Assets/Material/textures/KB3D_SOL_BrickworkAncientBigFlatRich_roughness.png` / [--] `new/Material/textures/KB3D_SOL_BrickworkAncientBigFlatRich_roughness.png`
- 2.85 MiB [--] `Assets/Material/textures/KB3D_SOL_AncientBoulderStairs_ao.png` / [--] `new/Material/textures/KB3D_SOL_AncientBoulderStairs_ao.png`
- 2.82 MiB [--] `Assets/Material/textures/KB3D_SOL_AncientBoulderStairs_roughness.png` / [--] `new/Material/textures/KB3D_SOL_AncientBoulderStairs_roughness.png`
- 2.81 MiB [--] `Assets/Material/textures/KB3D_SOL_WoodHeartwoodAtlasJ_roughness.png` / [--] `new/Material/textures/KB3D_SOL_WoodHeartwoodAtlasJ_roughness.png`
- 2.81 MiB [--] `Assets/Material/textures/KB3D_SOL_AncientStoneReddish_roughness.png` / [--] `new/Material/textures/KB3D_SOL_AncientStoneReddish_roughness.png`
- 2.8 MiB [--] `Assets/Material/textures/KB3D_SOL_AncientBigBoulderSeaweed_roughness.png` / [--] `new/Material/textures/KB3D_SOL_AncientBigBoulderSeaweed_roughness.png`
- 2.8 MiB [--] `Assets/Material/textures/KB3D_SOL_AncientBoulderFloor_roughness.png` / [--] `new/Material/textures/KB3D_SOL_AncientBoulderFloor_roughness.png`
- 2.78 MiB [--] `Assets/Material/textures/KB3D_SOL_TrimStoneSideElementsAncient_roughness.png` / [--] `new/Material/textures/KB3D_SOL_TrimStoneSideElementsAncient_roughness.png`
- 2.78 MiB [--] `Assets/Material/textures/KB3D_SOL_MummyBandagesL_roughness.png` / [--] `new/Material/textures/KB3D_SOL_MummyBandagesL_roughness.png`
- 2.78 MiB [--] `Assets/Material/textures/KB3D_SOL_AncientBoulderFloor_ao.png` / [--] `new/Material/textures/KB3D_SOL_AncientBoulderFloor_ao.png`
- 2.76 MiB [--] `Assets/Material/textures/KB3D_SOL_TrimStoneSideElementsAncientAqua_roughness.png` / [--] `new/Material/textures/KB3D_SOL_TrimStoneSideElementsAncientAqua_roughness.png`
- 2.73 MiB [--] `Assets/Idyllic Fantasy Nature/Textures/Water/Water_Normal_02.png` / [--] `new/Idyllic Fantasy Nature/Textures/Water/Water_Normal_02.png`
- 2.73 MiB [--] `Assets/Material/textures/KB3D_SOL_MetalDarkWorn_ao.png` / [--] `new/Material/textures/KB3D_SOL_MetalDarkWorn_ao.png`
- 2.72 MiB [--] `Assets/Material/textures/KB3D_SOL_TrimAncientDecorDetails_roughness.png` / [--] `new/Material/textures/KB3D_SOL_TrimAncientDecorDetails_roughness.png`
- 2.71 MiB [--] `Assets/PolishedSurfaces/System_RockSet_Sample/Art/Textures/5. Ground/T_M_RocksSet_01_Ground_01_M.png` / [--] `new/PolishedSurfaces/System_RockSet_Sample/Art/Textures/5. Ground/T_M_RocksSet_01_Ground_01_M.png`
- 2.71 MiB [--] `Assets/PolishedSurfaces/System_RockSet_Sample/Art/Textures/2. Medium/T_RockSet_01_Medium_01_A_M.png` / [--] `new/PolishedSurfaces/System_RockSet_Sample/Art/Textures/2. Medium/T_RockSet_01_Medium_01_A_M.png`
- 2.67 MiB [--] `Assets/Idyllic Fantasy Nature/Textures/Bushes/Bush_01/Bush_Branch.png` / [--] `new/Idyllic Fantasy Nature/Textures/Bushes/Bush_01/Bush_Branch.png`
- 2.64 MiB [--] `Assets/Material/textures/KB3D_SOL_MurkyWater_refraction.png` / [--] `new/Material/textures/KB3D_SOL_MurkyWater_refraction.png`
- 2.63 MiB [--] `Assets/Idyllic Fantasy Nature/Textures/Ground/Dirt/Dirt_02_Albedo.png` / [--] `new/Idyllic Fantasy Nature/Textures/Ground/Dirt/Dirt_02_Albedo.png`
- 2.61 MiB [--] `Assets/Cody Dreams/Low Poly Stylized Nature/Scene/Terrain Data/New Terrain.asset` / [--] `new/Cody Dreams/Low Poly Stylized Nature/Scene/Terrain Data/New Terrain.asset`
- 2.57 MiB [--] `Assets/Idyllic Fantasy Nature/Textures/Water/Water_Normal_01.png` / [--] `new/Idyllic Fantasy Nature/Textures/Water/Water_Normal_01.png`
- 2.54 MiB [--] `Assets/Cody Dreams/Low Poly Stylized Nature/Documatation.pdf` / [--] `new/Cody Dreams/Low Poly Stylized Nature/Documatation.pdf`
- 2.52 MiB [--] `Assets/Idyllic Fantasy Nature/Textures/Rocks/Rock_Big_01_Albedo.png` / [--] `new/Idyllic Fantasy Nature/Textures/Rocks/Rock_Big_01_Albedo.png`
- 2.51 MiB [--] `Assets/Material/textures/KB3D_SOL_TrimAncientDecorDetails_ao.png` / [--] `new/Material/textures/KB3D_SOL_TrimAncientDecorDetails_ao.png`
- 2.49 MiB [--] `Assets/Material/textures/KB3D_SOL_AncientBigBoulderFloor_ao.png` / [--] `new/Material/textures/KB3D_SOL_AncientBigBoulderFloor_ao.png`
- 2.49 MiB [--] `Assets/Idyllic Fantasy Nature/Textures/Rocks/Rock_Big_03_Albedo.png` / [--] `new/Idyllic Fantasy Nature/Textures/Rocks/Rock_Big_03_Albedo.png`
- 2.46 MiB [--] `Assets/Idyllic Fantasy Nature/Textures/Ground/Dirt/Dirt_01_Albedo.png` / [--] `new/Idyllic Fantasy Nature/Textures/Ground/Dirt/Dirt_01_Albedo.png`
- 2.42 MiB [--] `Assets/Material/textures/KB3D_SOL_WoodBrownWornA_roughness.png` / [--] `new/Material/textures/KB3D_SOL_WoodBrownWornA_roughness.png`
- 2.41 MiB [--] `Assets/Material/textures/KB3D_SOL_CrystalsAtlas_normal.png` / [--] `new/Material/textures/KB3D_SOL_CrystalsAtlas_normal.png`
- 2.37 MiB [--] `Assets/Prefabs/Materials/texture_diffuse.png` / [--] `new/Prefabs/Materials/texture_diffuse.png`
- 2.35 MiB [--] `Assets/Prefabs/Materials/texture_normal 1.png` / [--] `new/Prefabs/Materials/texture_normal 1.png`
- 2.35 MiB [--] `Assets/Material/textures/KB3D_SOL_RockySoilGroundA_roughness.png` / [--] `new/Material/textures/KB3D_SOL_RockySoilGroundA_roughness.png`
- 2.34 MiB [--] `Assets/HangingPlantsVolumeFive/Mesh/Plants/BotanicalGardenJar01a.fbx` / [-r] `new/HangingPlantsVolumeFive/Mesh/Plants/BotanicalGardenJar01a.fbx`
- 2.34 MiB [--] `Assets/Idyllic Fantasy Nature/Textures/Trees/Bark_Albedo.png` / [cr] `new/Idyllic Fantasy Nature/Textures/Trees/Bark_Albedo.png`
- 2.3 MiB [--] `Assets/Idyllic Fantasy Nature/Textures/Rocks/Rock_Big_02_Albedo.png` / [--] `new/Idyllic Fantasy Nature/Textures/Rocks/Rock_Big_02_Albedo.png`
- 2.23 MiB [--] `Assets/Idyllic Fantasy Nature/Textures/Rocks/Rock_Medium_03_Albedo.png` / [--] `new/Idyllic Fantasy Nature/Textures/Rocks/Rock_Medium_03_Albedo.png`
- 2.16 MiB [--] `Assets/Idyllic Fantasy Nature/Textures/Rocks/Rock_Medium_01_Albedo.png` / [-r] `new/Idyllic Fantasy Nature/Textures/Rocks/Rock_Medium_01_Albedo.png`
- 2.14 MiB [--] `Assets/Cody Dreams/Low Poly Stylized Nature/Scene/Terrain Data/TerrainData_722e9bfc-bfc5-405f-ada1-56d084a318f6.asset` / [--] `new/Cody Dreams/Low Poly Stylized Nature/Scene/Terrain Data/TerrainData_722e9bfc-bfc5-405f-ada1-56d084a318f6.asset`
- 2.13 MiB [--] `Assets/HangingPlantsVolumeFive/Mesh/Plants/BotanicalGardenJar01e.fbx` / [-r] `new/HangingPlantsVolumeFive/Mesh/Plants/BotanicalGardenJar01e.fbx`
- 2.13 MiB [--] `Assets/Cody Dreams/Low Poly Stylized Nature/Scene/Terrain Data/TerrainData_54860666-a14e-43ff-808c-0f74564a9297.asset` / [--] `new/Cody Dreams/Low Poly Stylized Nature/Scene/Terrain Data/TerrainData_54860666-a14e-43ff-808c-0f74564a9297.asset`
- 2.12 MiB [--] `Assets/Material/textures/KB3D_SOL_TrimStoneSideElementsAncientAqua_ao.png` / [--] `new/Material/textures/KB3D_SOL_TrimStoneSideElementsAncientAqua_ao.png`
- 2.09 MiB [--] `Assets/Material/textures/KB3D_SOL_WoodHeartwoodAtlasJ_ao.png` / [--] `new/Material/textures/KB3D_SOL_WoodHeartwoodAtlasJ_ao.png`
- 2.08 MiB [--] `Assets/Material/textures/KB3D_SOL_BrickworkAncientA_ao.png` / [--] `new/Material/textures/KB3D_SOL_BrickworkAncientA_ao.png`
- 2.08 MiB [--] `Assets/Prefabs/Materials/shaded 1.png` / [--] `new/Prefabs/Materials/shaded 1.png`
- 2.07 MiB [--] `Assets/Idyllic Fantasy Nature/Textures/Rocks/Rock_Medium_02_Albedo.png` / [--] `new/Idyllic Fantasy Nature/Textures/Rocks/Rock_Medium_02_Albedo.png`
- 2.05 MiB [--] `Assets/Scenes/ritualspace(bake).unity` / [--] `Assets/Scenes/testscenes/ritualspace(bake).unity`
- 2.04 MiB [--] `Assets/Scenes/ritualspace(withoutxr).unity` / [--] `Assets/Scenes/testscenes/ritualspace(withoutxr).unity` / [--] `new/Scenes/ritualspace(withoutxr).unity`
- 1.99 MiB [--] `Assets/Scenes/testscenes/ritualspace.unity` / [--] `new/Scenes/ritualspace.unity`
- 1.99 MiB [--] `Assets/Material/textures/KB3D_SOL_AncientBoulderRubble_ao.png` / [--] `new/Material/textures/KB3D_SOL_AncientBoulderRubble_ao.png`
- 1.96 MiB [--] `Assets/Idyllic Fantasy Nature/Textures/Plants/Plants_Albedo.png` / [--] `new/Idyllic Fantasy Nature/Textures/Plants/Plants_Albedo.png`
- 1.96 MiB [--] `Assets/BOXOPHOBIC/Skybox Cubemap Extended/Demo/Textures/Polyverse Skies - Blue Sky.png` / [--] `new/BOXOPHOBIC/Skybox Cubemap Extended/Demo/Textures/Polyverse Skies - Blue Sky.png`
- 1.95 MiB [--] `Assets/Cody Dreams/Low Poly Stylized Nature/Scene/Terrain Data/TerrainData_365f4d11-1926-4730-bced-b3d1edc1ea4a.asset` / [--] `new/Cody Dreams/Low Poly Stylized Nature/Scene/Terrain Data/TerrainData_365f4d11-1926-4730-bced-b3d1edc1ea4a.asset`
- 1.94 MiB [--] `Assets/Cody Dreams/Low Poly Stylized Nature/Scene/Terrain Data/TerrainData_1fb719de-892b-4f3d-8912-743a1b76f7b1.asset` / [--] `new/Cody Dreams/Low Poly Stylized Nature/Scene/Terrain Data/TerrainData_1fb719de-892b-4f3d-8912-743a1b76f7b1.asset`
- 1.92 MiB [--] `Assets/Idyllic Fantasy Nature/Textures/Bushes/Bush_03/Bush_Branches.png` / [--] `new/Idyllic Fantasy Nature/Textures/Bushes/Bush_03/Bush_Branches.png`
- 1.91 MiB [--] `Assets/Material/textures/KB3D_SOL_TrimStoneSideElementsAncientRich_ao.png` / [--] `new/Material/textures/KB3D_SOL_TrimStoneSideElementsAncientRich_ao.png`
- 1.91 MiB [--] `Assets/Prefabs/Materials/texture_diffuse 1.png` / [--] `new/Prefabs/Materials/texture_diffuse 1.png`
- 1.9 MiB [--] `Assets/Material/textures/KB3D_SOL_TrimStoneSideElementsAncient_ao.png` / [--] `new/Material/textures/KB3D_SOL_TrimStoneSideElementsAncient_ao.png`
- 1.9 MiB [--] `Assets/Material/textures/KB3D_SOL_MetalDarkWorn_metallic.png` / [--] `new/Material/textures/KB3D_SOL_MetalDarkWorn_metallic.png`
- 1.89 MiB [--] `Assets/Idyllic Fantasy Nature/Textures/Bushes/Bush_02/Bush_Branches_Purple.png` / [--] `new/Idyllic Fantasy Nature/Textures/Bushes/Bush_02/Bush_Branches_Purple.png`
- 1.89 MiB [--] `Assets/Idyllic Fantasy Nature/Demo/Settings/OcclusionCullingData.asset` / [--] `new/Idyllic Fantasy Nature/Demo/Settings/OcclusionCullingData.asset`
- 1.89 MiB [--] `Assets/Idyllic Fantasy Nature/Textures/Bushes/Bush_02/Bush_Branches_Yellow.png` / [--] `new/Idyllic Fantasy Nature/Textures/Bushes/Bush_02/Bush_Branches_Yellow.png`
- 1.89 MiB [--] `Assets/Idyllic Fantasy Nature/Textures/Bushes/Bush_02/Bush_Branches_Red.png` / [--] `new/Idyllic Fantasy Nature/Textures/Bushes/Bush_02/Bush_Branches_Red.png`
- 1.88 MiB [--] `Assets/Idyllic Fantasy Nature/Textures/Bushes/Bush_02/Bush_Branches_Blue.png` / [--] `new/Idyllic Fantasy Nature/Textures/Bushes/Bush_02/Bush_Branches_Blue.png`
- 1.88 MiB [--] `Assets/Idyllic Fantasy Nature/Textures/Bushes/Bush_02/Bush_Branches_Turquoise.png` / [--] `new/Idyllic Fantasy Nature/Textures/Bushes/Bush_02/Bush_Branches_Turquoise.png`
- 1.88 MiB [--] `Assets/Cody Dreams/Low Poly Stylized Nature/Scene/Terrain Data/TerrainData_cf067721-3095-47fe-9bd8-61fdf1333e24.asset` / [--] `new/Cody Dreams/Low Poly Stylized Nature/Scene/Terrain Data/TerrainData_cf067721-3095-47fe-9bd8-61fdf1333e24.asset`
- 1.87 MiB [--] `Assets/Material/textures/KB3D_SOL_AncientBigBoulderSeaweed_ao.png` / [--] `new/Material/textures/KB3D_SOL_AncientBigBoulderSeaweed_ao.png`
- 1.87 MiB [--] `Assets/Idyllic Fantasy Nature/Textures/Bushes/Bush_02/Bush_Branches.png` / [--] `new/Idyllic Fantasy Nature/Textures/Bushes/Bush_02/Bush_Branches.png`
- 1.87 MiB [--] `Assets/Cody Dreams/Low Poly Stylized Nature/Scene/Terrain Data/TerrainData_e266e186-7982-4690-b485-79025a979834.asset` / [--] `new/Cody Dreams/Low Poly Stylized Nature/Scene/Terrain Data/TerrainData_e266e186-7982-4690-b485-79025a979834.asset`
- 1.87 MiB [--] `Assets/Idyllic Fantasy Nature/Demo/Settings/Water_Terrain.asset` / [--] `new/Idyllic Fantasy Nature/Demo/Settings/Water_Terrain.asset`
- 1.87 MiB [--] `Assets/Idyllic Fantasy Nature/Textures/Moss/Moss_Mask.png` / [cr] `new/Idyllic Fantasy Nature/Textures/Moss/Moss_Mask.png`
- 1.87 MiB [--] `Assets/Cody Dreams/Low Poly Stylized Nature/Scene/Terrain Data/TerrainData_6480e712-42d7-46de-b55b-f6212a7bc64b.asset` / [--] `new/Cody Dreams/Low Poly Stylized Nature/Scene/Terrain Data/TerrainData_6480e712-42d7-46de-b55b-f6212a7bc64b.asset`
- 1.87 MiB [--] `Assets/Cody Dreams/Low Poly Stylized Nature/Scene/Terrain Data/TerrainData_48beb30a-6043-4c93-87a6-7ce70b5acf36.asset` / [--] `new/Cody Dreams/Low Poly Stylized Nature/Scene/Terrain Data/TerrainData_48beb30a-6043-4c93-87a6-7ce70b5acf36.asset`
- 1.83 MiB [--] `Assets/Material/textures/KB3D_SOL_WoodBrownWornA_ao.png` / [--] `new/Material/textures/KB3D_SOL_WoodBrownWornA_ao.png`
- 1.82 MiB [--] `Assets/LowPolyTropicalEnvironment_LITE/Textures/TropicalEnvironmentLite_Grass_Normal.png` / [--] `new/LowPolyTropicalEnvironment_LITE/Textures/TropicalEnvironmentLite_Grass_Normal.png`
- 1.8 MiB [--] `Assets/Material/textures/KB3D_SOL_MurkyWater_roughness.png` / [--] `new/Material/textures/KB3D_SOL_MurkyWater_roughness.png`
- 1.79 MiB [--] `Assets/Material/textures/KB3D_SOL_BrickworkAncientBigFlat_ao.png` / [--] `new/Material/textures/KB3D_SOL_BrickworkAncientBigFlat_ao.png`
- 1.68 MiB [--] `Assets/Prefabs/Materials/texture_roughness.png` / [--] `new/Prefabs/Materials/texture_roughness.png`
- 1.6 MiB [--] `Assets/AncientRuins/TextureMaterials/T_Plants_NOpenGL.png` / [--] `new/AncientRuins/TextureMaterials/T_Plants_NOpenGL.png`
- 1.57 MiB [--] `Assets/Prefabs/Materials/texture_pbr 1.png` / [--] `new/Prefabs/Materials/texture_pbr 1.png`
- 1.52 MiB [--] `Assets/Idyllic Fantasy Nature/Textures/FX/Leaf_01.png` / [--] `new/Idyllic Fantasy Nature/Textures/FX/Leaf_01.png`
- 1.51 MiB [--] `Assets/Idyllic Fantasy Nature/Textures/Trees/Bark_Normal.png` / [cr] `new/Idyllic Fantasy Nature/Textures/Trees/Bark_Normal.png`
- 1.41 MiB [--] `Assets/Material/textures/KB3D_SOL_BrickworkAncientBigFlatRich_ao.png` / [--] `new/Material/textures/KB3D_SOL_BrickworkAncientBigFlatRich_ao.png`
- 1.4 MiB [--] `Assets/Material/textures/KB3D_SOL_BrickworkAncientBigFlatAqua_ao.png` / [--] `new/Material/textures/KB3D_SOL_BrickworkAncientBigFlatAqua_ao.png`
- 1.39 MiB [--] `Assets/Material/textures/KB3D_SOL_BrickworkAncientMedFlat_ao.png` / [--] `new/Material/textures/KB3D_SOL_BrickworkAncientMedFlat_ao.png`
- 1.38 MiB [--] `Assets/HangingPlantsVolumeFive/Mesh/Plants/BotanicalGardenJar01g.fbx` / [-R] `new/HangingPlantsVolumeFive/Mesh/Plants/BotanicalGardenJar01g.fbx`
- 1.37 MiB [--] `Assets/Idyllic Fantasy Nature/Textures/Trees/BroadleafTree_Leaves.png` / [--] `new/Idyllic Fantasy Nature/Textures/Trees/BroadleafTree_Leaves.png`
- 1.28 MiB [--] `Assets/Idyllic Fantasy Nature/Textures/Waterplants/LilyPad_Albedo.png` / [-r] `new/Idyllic Fantasy Nature/Textures/Waterplants/LilyPad_Albedo.png`
- 1.27 MiB [--] `Assets/Material/textures/KB3D_SOL_TrimAncientDecorDetails_metallic.png` / [--] `new/Material/textures/KB3D_SOL_TrimAncientDecorDetails_metallic.png`
- 1.22 MiB [--] `Assets/AncientRuins/TextureMaterials/T_AncientRuins_Props_MS.png` / [--] `new/AncientRuins/TextureMaterials/T_AncientRuins_Props_MS.png`
- 1.21 MiB [--] `Assets/PolishedSurfaces/System_RockSet_Sample/Documentation/_READ FIRST! - Rock set sample docs.pdf` / [--] `new/PolishedSurfaces/System_RockSet_Sample/Documentation/_READ FIRST! - Rock set sample docs.pdf`
- 1.18 MiB [--] `Assets/HangingPlantsVolumeFive/Mesh/SceneProps/BotanicalGardenJar01.fbx` / [-r] `new/HangingPlantsVolumeFive/Mesh/SceneProps/BotanicalGardenJar01.fbx`
- 1.15 MiB [--] `Assets/AncientRuins/TextureMaterials/T_Plants_AlbedoTransparency.png` / [--] `new/AncientRuins/TextureMaterials/T_Plants_AlbedoTransparency.png`
- 1.14 MiB [--] `Assets/Idyllic Fantasy Nature/Textures/Trees/Tree_Blossoms.png` / [--] `new/Idyllic Fantasy Nature/Textures/Trees/Tree_Blossoms.png`
- 1.11 MiB [--] `Assets/Idyllic Fantasy Nature/Textures/Rocks/Rock_Small_02_Normal.png` / [--] `new/Idyllic Fantasy Nature/Textures/Rocks/Rock_Small_02_Normal.png`
- 1.11 MiB [--] `Assets/AncientRuins/TextureMaterials/T_AncientRuins_Rocks_MS.png` / [--] `new/AncientRuins/TextureMaterials/T_AncientRuins_Rocks_MS.png`
- 1.1 MiB [--] `Assets/Idyllic Fantasy Nature/Textures/Waterplants/Waterlily_Bottom_Albedo.png` / [-r] `new/Idyllic Fantasy Nature/Textures/Waterplants/Waterlily_Bottom_Albedo.png`
- 1.09 MiB [--] `Assets/Cody Dreams/Low Poly Stylized Nature/Textures/Rock/Rock Normal.png` / [--] `Assets/Material/Rock/Rock Normal.png` / [--] `new/Cody Dreams/Low Poly Stylized Nature/Textures/Rock/Rock Normal.png` / [--] `new/Material/Rock/Rock Normal.png`
- 1.08 MiB [--] `Assets/Cody Dreams/Low Poly Stylized Nature/Scene/Demo scene/ReflectionProbe-0.exr` / [--] `new/Cody Dreams/Low Poly Stylized Nature/Scene/Demo scene/ReflectionProbe-0.exr`
- 1.06 MiB [--] `Assets/Idyllic Fantasy Nature/Textures/Rocks/Rock_Small_03_Normal.png` / [--] `new/Idyllic Fantasy Nature/Textures/Rocks/Rock_Small_03_Normal.png`
- 1.05 MiB [--] `Assets/Material/textures/KB3D_SOL_CrystalsAtlas_roughness.png` / [--] `new/Material/textures/KB3D_SOL_CrystalsAtlas_roughness.png`
- 1.05 MiB [--] `Assets/Cody Dreams/Low Poly Stylized Nature/Textures/Rock/Rcok Color.png` / [--] `Assets/Material/Rock/Rcok Color.png` / [--] `new/Cody Dreams/Low Poly Stylized Nature/Textures/Rock/Rcok Color.png` / [--] `new/Material/Rock/Rcok Color.png`
- 1.05 MiB [--] `Assets/Prefabs/Cave.fbx` / [--] `new/Prefabs/Cave.fbx`
- 1.05 MiB [--] `Assets/Idyllic Fantasy Nature/Textures/FX/Leaf_02.png` / [--] `new/Idyllic Fantasy Nature/Textures/FX/Leaf_02.png`
- 1.04 MiB [--] `Assets/Idyllic Fantasy Nature/Textures/FX/Blossom.png` / [--] `new/Idyllic Fantasy Nature/Textures/FX/Blossom.png`
- 1.02 MiB [--] `Assets/AncientRuins/TextureMaterials/T_AncientRuins_Props_AO.png` / [--] `new/AncientRuins/TextureMaterials/T_AncientRuins_Props_AO.png`
- 1.02 MiB [--] `Assets/Prefabs/Materials/texture_roughness 1.png` / [--] `new/Prefabs/Materials/texture_roughness 1.png`
- 1.01 MiB [--] `Assets/Idyllic Fantasy Nature/Textures/FX/Leaf_03.png` / [--] `new/Idyllic Fantasy Nature/Textures/FX/Leaf_03.png`

</details>

## 02 ｜ Characters

[引导员](../../BlenderAssets/Phase5_Polish/Characters/Guide.png) · [村民](../../BlenderAssets/Phase5_Polish/Characters/Villagers.png) · 上原下新。Cycles 分色诊断材质，只看几何。实际使用原角色材质。

|绑定 / FBX（追加 .fbx）|三角前 → 后|骨骼|原顶点超过 4 权重数|衣摆相交面片对前 → 后|
|---|---:|---:|---:|---|
|Lobby_Unisex_Test / UnisexGuide_Refined_Court|62131 → 62131|65|633|站 276 → 0，行走十帧合计 2988 → 0，触镜 276 → 0|
|CompanionA / AlbatrossWoman_Refined_Court|121505 → 116513|67|2274|交谈 3 → 0|
|CompanionB、Elder、Stargazer / AlbatrossMan_Refined_Court|73446 → 68454|67|867|交谈 7 → 0，坐姿 265 → 235，仰卧 21 → 6|

- 五个实例按全网格估计 403,974 → 384,006 三角。引导员从 Lobby/Assets 实际绑定版出发，对 clothePadme.001 下摆渐变外扩、Object_29.001 裤腿小幅内收，再按多姿态接触区局部放量。村民微调衣摆，两眼球各减约一半三角，未替换头脸。长者和观星者仍有交叠，保留原版待复核，勿批量替换三位共享实例。重点检查坐姿髋部和仰卧膝部，照片式近看眼部高光。
- 三套 FBX 回读骨骼名、父子表完全一致，含 mixamorig:RightHand。引导员 bod.003 保留 Mouth_Open、Mouth_Ooh、Eye_Blink。两套村民源无 Shape Key。全部网格回读无零权重点；Guide_CeremonialSash 原无 UV，其余有 UV，保留层数。未全局裁切权重。A 复制原 Humanoid 映射、缩放、材质与蒙皮设置，检查 4 权重截断、Avatar、嘴眼、手部触点与接地。动画沿用现有外部片段。
- 检测用原骨架世界旋转差重定向，Guide_Idle 帧 90，Walking 帧 1 到 28 步长 3，触镜为站立加右臂前伸近似，未运行 Unity 肌肉曲线。村民 Talk_F / Talk_M / Elder_Meditate / Stargazer_Lying 各抽第 15 帧。BVH 计衣摆与裤腿相交多边形对，按静置世界 Z 上限 11.6 / 1.16 排除袖口与上衣。不是全动作零穿模保证。抽样未见明显关节塌陷。需复核动作过渡、袖口、长者起身和实际触镜。

## 03 ｜ UI

[排版与状态](../../BlenderAssets/Phase5_Polish/UI/Layout.png)。透明 PNG，参考 Mirror_JadeSlate 与暖金刻线。Sprite 单图、Full Rect、Clamp、sRGB、Image Sliced，按源像素设置四边。VR 缩小时检查 mip 和留边。

- SelectPanel 1536×1024、RitualOrientationPanel 1536×896，四边 168。正文避开角雕。仅供庭院侧 LobbyOrientationPanel 或同风格提示卡，禁止修改正式仪式使用的共享生成器。
- Button_Normal / Highlight / Pressed 768×176，左右 96，上下 52。用 Sprite Swap，白色 Tint，勿叠加变暗。
- Role_Star / Role_Ripple 512² 同轮廓同尺寸，星纹和水纹只作等权区分。预览文字仅示意，不绑定性别映射，不改变 SelectPanel 现有规则。

## 04 ｜ Audio

[波形，灰为原音、绿为成品](../../BlenderAssets/Phase5_Polish/Audio/Waveforms.png)。均为 48 kHz 单声道 PCM16。11 条 LobbyVoice 和 2 条 Phase5/Audio 同名母带按 −21 LUFS-I 对齐，65 Hz 高通、10.8 kHz 低通（Click 13 kHz）、弱段柔性扩展和必要的软限幅。淡入/出 9/35 ms，Click 2/18 ms。FFmpeg EBU R128 统一追加 0.5 秒测量静音，短 Click 仅供相对比较。静段代理为 20 ms RMS 第 10 百分位，下限 −120，持续人声不能视作纯噪声。未作头显听审，不承诺绝对无嘶声。

原创非乐音以短时扫频水滴、非整数比衰减共振和带限气流制作。四个单次事件依次对应示范、首次玩家触镜、开门、退离，防重复触发。每条 3D 设 Spatial Blend 1、Doppler 0，表内为线性衰减起止，短音 PCM 预载。30 秒环境为周期微风与稀疏虫鸣，首尾差 23 LSB，低于内部相邻差 P99 的 49，建议 PCM 循环，语音时再压低 3 dB。勿同时播放原音和母带。

|WAV 文件名（省略扩展名）|秒|LUFS-I 前→后|静段代理 dBFS 前→后|采样峰值 dBFS 前→后|成品 dBTP|绑定 · 距离 m|
|---|---:|---|---|---|---:|---|
|UnisexGuide_Cue_02|3.360|-20.6 → -21.0|-67.8 → -81.9|-8.6 → -9.1|-9.1|引导员口部 · 0.9–7|
|UnisexGuide_Cue_03|2.160|-24.4 → -21.0|-78.0 → -91.7|-10.6 → -7.3|-7.2|引导员口部 · 0.9–7|
|UnisexGuide_Greeting|2.000|-25.4 → -21.0|-67.8 → -73.2|-12.8 → -8.4|-8.4|引导员口部 · 0.9–7|
|Villager_ElderMeditate_01|4.000|-32.1 → -21.0|-73.5 → -73.7|-18.3 → -7.2|-7.2|长者口部 · 0.7–4|
|Villager_ElderMeditate_02|4.480|-29.6 → -21.0|-72.5 → -72.9|-13.7 → -4.9|-4.9|长者口部 · 0.7–4|
|Villager_FemaleChat_01|2.000|-29.0 → -21.0|-67.9 → -76.2|-14.5 → -6.6|-6.6|聊天角色口部 · 0.7–5|
|Villager_FemaleChat_02|2.720|-27.1 → -21.0|-62.1 → -69.0|-10.8 → -4.8|-4.8|聊天角色口部 · 0.7–5|
|Villager_FemaleChat_03|2.800|-24.9 → -21.0|-74.1 → -82.1|-6.4 → -4.7|-4.7|聊天角色口部 · 0.7–5|
|Villager_MaleChat_01|2.000|-18.9 → -21.0|-83.7 → -95.8|-3.0 → -5.1|-5.0|聊天角色口部 · 0.7–5|
|Villager_MaleChat_02|2.880|-26.1 → -21.0|-72.8 → -80.5|-8.0 → -4.6|-4.6|聊天角色口部 · 0.7–5|
|Villager_MaleChat_03|2.720|-27.3 → -21.0|-70.3 → -75.2|-4.6 → -4.8|-4.8|聊天角色口部 · 0.7–5|
|Albatross_ApprovalHum|0.740|-11.8 → -21.0|-22.1 → -31.3|-3.4 → -12.6|-12.6|引导员口部 · 0.9–7|
|Albatross_AttentionClick|0.280|-24.4 → -21.0|-120.0 → -120.0|-2.9 → -4.0|-4.0|引导员口部 · 0.9–7|
|Mirror_DemoRipple|0.800|— → -30.0|— → -58.8|— → -13.0|-13.0|镜面示范点 · 0.6–5|
|Mirror_PlayerTouchRipple|1.500|— → -26.7|— → -56.7|— → -10.0|-10.0|镜面接触点 · 0.6–6|
|Mirror_PortalOpen_GoldResonance|2.200|— → -21.7|— → -46.7|— → -9.0|-9.0|门框中心 · 1.4–10|
|Mirror_PortalRecover|1.000|— → -31.8|— → -53.3|— → -14.0|-14.0|镜心 · 0.9–6|
|Courtyard_NightAmbience_Loop|30.000|— → -44.2|— → -48.1|— → -29.0|-29.0|庭院环境总线 · 2D 循环|

## 附录 ｜ 导入核验

以下相对 Phase5_Polish，预览图仅供评审。按 SHA-256 核对。

- `Audio/Albatross_ApprovalHum.wav` · 71084 B · `9f86155a49e623dfeaad4c22d87b68e2046d08bd64480d55324505e3528149b7`
- `Audio/Albatross_AttentionClick.wav` · 26924 B · `de1641771a890d4ee8e215247683f785acf82fd1cdd77e05fab55bc3ead609ae`
- `Audio/Courtyard_NightAmbience_Loop.wav` · 2880044 B · `24581414ed530abdbaec64ef53bd72e3e0aabf206dbb072276385a4351faed6c`
- `Audio/Mirror_DemoRipple.wav` · 76844 B · `61f409a054894e36ce60149d3d394ef07878cbf8759643e12d70e10f8479ae0d`
- `Audio/Mirror_PlayerTouchRipple.wav` · 144044 B · `b26803739dd81d8895a5d4cf8d9f90f1d695807a46180afc6510214493647fa4`
- `Audio/Mirror_PortalOpen_GoldResonance.wav` · 211244 B · `e9feaccc73a0a2420affff3e325dd2ebedadbbd25f78931e0e98e1bde1ff26e2`
- `Audio/Mirror_PortalRecover.wav` · 96044 B · `2563a32146bad20adb673a12fe71ed2f58d995bbc9794e0ba34c7543b0b42d0f`
- `Audio/UnisexGuide_Cue_02.wav` · 322604 B · `12f53706b33b323a0e3a7a06d0c19aa86ebfa89b33e9f4d65d020a0917ccce26`
- `Audio/UnisexGuide_Cue_03.wav` · 207404 B · `698906baceccf97ec836ac814813e6bfab10953bb3c5fc19338e121f1d4a5226`
- `Audio/UnisexGuide_Greeting.wav` · 192044 B · `bf67f7fc3ef6981114b9b1cd62027bd02af78d68f3fb686d4cac7403cb2de693`
- `Audio/Villager_ElderMeditate_01.wav` · 384044 B · `a85d8dafc04456eec4756e95fedf985931fc05e4e09a70c65fe65f119afb3519`
- `Audio/Villager_ElderMeditate_02.wav` · 430124 B · `e2abb828ea4055642c9c76cdab3a60ae4bbc767381dec6b4f1d82bafa3fa2fc0`
- `Audio/Villager_FemaleChat_01.wav` · 192044 B · `337c2f2de9598c3f2da6f95269dc4628d44b3b6e758a47ea50e17eb1716bd876`
- `Audio/Villager_FemaleChat_02.wav` · 261164 B · `baa2a53d27ecbc0522c35c81740d917ea4e61599be0d3e1a5b32956cacbeb33b`
- `Audio/Villager_FemaleChat_03.wav` · 268844 B · `5a42ec9faf79ddf3baae29c95ba2c555e80a835b5ec57a9ed1d0b69e6795e41f`
- `Audio/Villager_MaleChat_01.wav` · 192044 B · `198406558b0533de9cf3d2e8be7d5ed6fbd7364290ecf456865d1dff3428389b`
- `Audio/Villager_MaleChat_02.wav` · 276524 B · `0b516046273d8f19d0efec9f4a64c467d573fda6232f3ef192682faa7f323ae5`
- `Audio/Villager_MaleChat_03.wav` · 261164 B · `5c8ac27eb39f95925c90c84dce096e88fb7d59f792716d30792a50de9c2a3c7c`
- `Audio/Waveforms.png` · 130463 B · `fbf8f6d4ba4927a4903e579392b668545ee05d0d8f981312eaec4593072920f8`
- `Characters/AlbatrossMan_Refined_Court.fbx` · 4616348 B · `cfd1901c84e2057d01ac9d1c6817f12fc9207cbb901a9f17f6bab817dc96a0f4`
- `Characters/AlbatrossWoman_Refined_Court.fbx` · 6105340 B · `cd5b29c235a1e63315085d4c96a6916ec36c9519cc3ff8b610711395573f7d78`
- `Characters/Guide.png` · 859387 B · `0b9810f15fb641ceb48f60d570e78b5af8c9a09d24bad64060331d66caaffbd9`
- `Characters/UnisexGuide_Refined_Court.fbx` · 3525036 B · `ca503a03f2db22bb0b08ff863d0676f5a48bff5e2b92409db416602384560ae8`
- `Characters/Villagers.png` · 885548 B · `8c71818fdd619c060f10628559265b080c15fb0c3d00280286500e4d4c2bfc88`
- `Textures/KB3D_SOL_AncientBoulderRubble_basecolor_Court1K.png` · 2129058 B · `da1710c6e88220a47def9121783fd3914de968a53054dea6e9cd043bd2ea764c`
- `Textures/KB3D_SOL_AncientBoulderRubble_normal_Court1K.png` · 2383134 B · `780038af0c1259441f12a14de4a9725e197e433bf37a6a1322f5dbd7a656abe9`
- `Textures/KB3D_SOL_BrickworkAncientA_basecolor_Court1K.png` · 2118341 B · `a881c9d6af2e2109803cc3805561e292b786685ad7b6361450811c69cf51acf6`
- `Textures/KB3D_SOL_BrickworkAncientA_normal_Court1K.png` · 2454295 B · `1ee6d188a13e49f07e088ce4d1635a6af907b388f21be321a83aa69530ab7f67`
- `Textures/KB3D_SOL_BrickworkAncientBigFlat_basecolor_Court1K.png` · 2030099 B · `903c07ad3f5f790b213bd8545eaca27671ff031a2cf00edd4df71e2d1a244a48`
- `Textures/KB3D_SOL_BrickworkAncientBigFlat_normal_Court1K.png` · 2252720 B · `ee464c3781ef8993545876a384695ccb4d77047b2025423b080ca7ac8342d582`
- `Textures/KB3D_SOL_TrimAncientDecorDetails_basecolor_Court1K.png` · 1726416 B · `3f0c4bbd396807552dbb036d81a3d3b155e4017fca8d3992e37e41724d2377dd`
- `Textures/KB3D_SOL_TrimAncientDecorDetails_emissive_Court1K.png` · 251483 B · `ddecde32079a90971ad6e62cafcb7b0deb52a040900d1e6763512ad3c21f5d99`
- `Textures/KB3D_SOL_TrimAncientDecorDetails_normal_Court1K.png` · 2385100 B · `0cce748c3e7e4323c586163890563fba0b4d554842ab9a9f5f1cd177a4f9bca2`
- `Textures/KB3D_SOL_TrimStoneSideElementsAncient_basecolor_Court1K.png` · 2140590 B · `4379c2fc9f76c7a72b70295a1c74cf31129ceea850cb6a6302576ae21dfc9e63`
- `Textures/KB3D_SOL_TrimStoneSideElementsAncient_normal_Court1K.png` · 2243051 B · `24feb98f03672cca25e421efc2f5f5be446d79fb8526fe974bbf9fff05286e0e`
- `Textures/Moss_Albedo_Court1K.png` · 1727702 B · `e02f937c647d2a8b8fc8403b54027db25c677af7a08c1818097e7b1a60c3808a`
- `Textures/Moss_Mask_Court1K.png` · 734448 B · `fb054a275964e523e649433cbdfa99de8fba242e704cf17a6c0f32f52fed2ecd`
- `Textures/Moss_Normal_Court1K.png` · 2593761 B · `f7887b837991e9572913f8cc822841e04ffdcd93a47a18311b1f4b540c522468`
- `Textures/NightGalaxy_Court2K.exr` · 4568567 B · `ee08012cd9dfa23d329ef6fdd9e1f2cc976178cd25b870bd6d19a0896c225e7e`
- `Textures/NightPreview.png` · 1434366 B · `70b3ebfbf20c0dc4065d4645d5f87340aaf502230a7625843846805718251d4b`
- `Textures/Preview.png` · 2376378 B · `ed83dd793b3facbaad6641e99199792dbeb235639f6a0b6d7839c7cba4a3b739`
- `UI/Button_Highlight.png` · 2257 B · `16497e3ce60133705733753e89c1ef991ba684b03aec1835b315ee6ff785be4e`
- `UI/Button_Normal.png` · 2201 B · `1054cbd626589a4ac024988a18b32583b43511d11b9a3c88479c2912fd02da6f`
- `UI/Button_Pressed.png` · 2248 B · `de48b559ecfd5456bfc4612d926e853712279947b4a4e4304931aa95761eb9b7`
- `UI/Layout.png` · 179049 B · `bab6d948b51f7fda72ebb32e5f357643e841b36a0531fedce35ca9b7505db396`
- `UI/RitualOrientationPanel.png` · 12480 B · `f71701d9727a44abd7a4b64077c91850c444d02d9845d5355de4e56d9b8307b2`
- `UI/Role_Ripple.png` · 58142 B · `84881c5ec997658f07c7edf1d4e8574c5b69e937fce70a85e6e7e86ed2423f3e`
- `UI/Role_Star.png` · 54625 B · `04e1745dbdd629c6a4fb22402ac52ae0ebe2e2e56785a6701dd46ace11785ef4`
- `UI/SelectPanel.png` · 13552 B · `0246aea507a7dfb6daee8af1fdd8e1a24bce570fa1042dd54e88c9debbfd1c53`

<details><summary>场景依赖索引</summary>

- -r `d6e481586f018b2429340f49d1c101d0` `Assets/Animation/喂食物/Eat.anim`
- -r `1195b324f247d1640a4ce68f677292e9` `Assets/Animation/喂食物/Idle.anim`
- -r `3d052a2a58f032842ab6370641480163` `Assets/Animation/喂食物/喂食物.controller`
- -r `a616c057a36b98547b204fc96d3b2805` `Assets/Animation/喝水/Eat.anim`
- -r `b6403e348ab8f6948b1b8093ffec6019` `Assets/Animation/喝水/Idle.anim`
- -r `1ea3f25bd5de2284787ada271fa7720f` `Assets/Animation/喝水/喂水.controller`
- -r `7df0fddab4d02ba4294e3bee6bb9916d` `Assets/Animation/擦手/CaShou.anim`
- -R `43c3f3b1bb7d8234f8712c4959b614a4` `Assets/Animation/擦手/擦手IK.controller`
- -r `d0225ee5d08ecdb4082ff9e21de14746` `Assets/Animation/洗手/XiShou.anim`
- -R `9409e5a2b1bc68a468fd9545e9a9a0ae` `Assets/Animation/洗手/洗手IK.controller`
- -R `bf3582c5d41cb5a4aa807c933256ebd6` `Assets/Assets/Material/ocean.mat`
- cR `535956e1ff585f54c977040c39110483` `Assets/Assets/New Terrain 2.asset`
- -r `e82313257bb4f714c8c1afd3c3abc0f2` `Assets/Assets/Prefabs/Materials/bowl.mat`
- -r `e10ec72ec1d5ec04393eb389b84c0d91` `Assets/Assets/Prefabs/Materials/shaded 2.png`
- -R `e27110196ba86164c907a6e60b192202` `Assets/Assets/Prefabs/bowl.fbx`
- -R `036e6e5e831a1d94c837cfd6eb115b4c` `Assets/Assets/Script/Add.shader`
- -R `c75837e9a5ac7d94cb6427e6d9d11ff3` `Assets/Assets/Script/RippleEffect.cs`
- -R `26d4b946eff2c4d4b85309ef61b6381b` `Assets/Assets/Script/RippleShader.shader`
- -R `b5fa2da40d8867d4ab6c48dcfd834dda` `Assets/Assets/TerrainData_9fdf8c2c-1ee2-4b4d-8adf-3636ad42df9a.asset`
- -R `814ca61990337413e97376a57221807e` `Assets/Audio/Eating/NutCrunch_01.wav`
- -R `b8c5f1613e3bb4631adbf3eb4b216c1b` `Assets/Audio/Eating/NutCrunch_02.wav`
- -R `ab16993edc8b84e8087e926249f6da03` `Assets/Audio/Eating/NutCrunch_03.wav`
- C- `95f7a98eabbb241d989a55f85747e894` `Assets/Audio/LobbyVoice/UnisexGuide_Cue_02.mp3`
- C- `ff7ad7698db7f4d49a4f2fe87aa62ebf` `Assets/Audio/LobbyVoice/UnisexGuide_Cue_03.mp3`
- C- `782f2586477df4a969441b16c658fd9e` `Assets/Audio/LobbyVoice/UnisexGuide_Greeting.mp3`
- C- `102a438874b944455a554b96bc887410` `Assets/Audio/LobbyVoice/Villager_ElderMeditate_01.mp3`
- C- `9727eeed92ebe4e78a5444c2ce7a59f8` `Assets/Audio/LobbyVoice/Villager_ElderMeditate_02.mp3`
- C- `113ca7d9fc773481386617aa3532f02b` `Assets/Audio/LobbyVoice/Villager_FemaleChat_01.mp3`
- C- `d3564439346c74f759ae49a60f424912` `Assets/Audio/LobbyVoice/Villager_FemaleChat_02.mp3`
- C- `989206db3cd6a4801ad76f507d03a44a` `Assets/Audio/LobbyVoice/Villager_FemaleChat_03.mp3`
- C- `64765072023e8492cab92429c5ded807` `Assets/Audio/LobbyVoice/Villager_MaleChat_01.mp3`
- C- `252d18eaf687f42d8891ac176f69b5e4` `Assets/Audio/LobbyVoice/Villager_MaleChat_02.mp3`
- C- `7b42b47d51cac4feeaf13b6b539721fc` `Assets/Audio/LobbyVoice/Villager_MaleChat_03.mp3`
- -R `873e66a98ddde4b1daee14e7843e32ff` `Assets/Audio/NPCResponses/FemaleHost_MMM.wav`
- -R `c86ccc1542e6f43da8aae91fab525499` `Assets/Audio/NPCResponses/Host_MMM.wav`
- -R `b303f0a7f49a043ddb55aa160333f7c8` `Assets/Audio/psspss.mp3`
- CR `03fa88c259efb479a9154ed01f5d378c` `Assets/EnvironmentStudy/Dunes.asset`
- -R `283a6f519c69a49a1b16da4e5be407ff` `Assets/EnvironmentStudy/DuskSand.mat`
- -R `b548001308e8b46af9760b91f2bae758` `Assets/EnvironmentStudy/Env_Cliff.mat`
- -R `1158556ae2ca546caa41f302078cc00c` `Assets/EnvironmentStudy/Env_Fir_Bark.mat`
- -R `984af8213d544459daf5aa3c8d88ea85` `Assets/EnvironmentStudy/Env_Fir_Branch.mat`
- -R `54921f1279ba646f2945b7e03d250475` `Assets/EnvironmentStudy/Env_Flower.mat`
- -R `dd40dcdd5fb3b4c2488b71b185e62c5d` `Assets/EnvironmentStudy/Env_Grass_01.mat`
- -R `12132200902204f01b03d71eacbafc3f` `Assets/EnvironmentStudy/Env_Grass_02.mat`
- -R `402698ffe926549d8b8b12c33e5ea0fa` `Assets/EnvironmentStudy/Env_Grass_03.mat`
- -R `21031461adba34552b0312d3295eac5e` `Assets/EnvironmentStudy/Env_LilyPad.mat`
- -R `d93a427c463964e09838afc56ffb1f79` `Assets/EnvironmentStudy/Env_M_RockSet_01_Large_01_A_Sample.mat`
- -R `7d2b81efa9fd84af38e82051c7a337d7` `Assets/EnvironmentStudy/Env_M_RockSet_01_Large_01_B_Sample.mat`
- -R `4e21f5cb2b1004e7aaf6274210ed557d` `Assets/EnvironmentStudy/Env_M_RockSet_01_Large_01_C_Sample.mat`
- -R `0797407dbebc64299b2c19994678a68d` `Assets/EnvironmentStudy/Env_Mat_FountainMossBed.mat`
- -R `a2a08957366c84a1a875a163eff4d7e2` `Assets/EnvironmentStudy/Env_Pond.mat`
- -R `fee16ce018c60411aace29123e41df98` `Assets/EnvironmentStudy/Env_Ripple.mat`
- -R `c3153a96fc0fc4b3f979570556275119` `Assets/EnvironmentStudy/Env_Spring.mat`
- -R `8cd64f0aef71e45c5b20110c33b29ef5` `Assets/EnvironmentStudy/Env_Tree_Bark.mat`
- -R `2e56008cdcd57445e8db061f8585dc85` `Assets/EnvironmentStudy/Env_Tree_Bark_02.mat`
- -R `daf0f67f2b78f4df3bd1a8a53ce8bb3b` `Assets/EnvironmentStudy/Env_Waterlily.mat`
- -R `d4cf51c28a93c4a708e0ff803c62f3a1` `Assets/EnvironmentStudy/Env_Waterlily_Bottom.mat`
- -R `28f1a2e1384fa4773ac066b266d72c0a` `Assets/EnvironmentStudy/Env_Willow_Branch_Blue.mat`
- -R `58218497afb864bacb389b8b6a1954ba` `Assets/EnvironmentStudy/Env_Willow_Branch_Green.mat`
- -R `79191e1fa011246eb8ce0ddbcfea7136` `Assets/EnvironmentStudy/Env_Willow_Branch_Pink.mat`
- -R `8133879742b594b07bd3bc501392077c` `Assets/EnvironmentStudy/Env_Willow_Branch_Purple.mat`
- C- `60348967c9d3047f481bf879663de984` `Assets/EnvironmentStudy/Firelight.mat`
- -r `3b4241051daa24df0b2bdef5e589dad0` `Assets/EnvironmentStudy/Foliage.shader`
- -r `cc6a003b89b5a4f2bb010d30ec29fe26` `Assets/EnvironmentStudy/Horizon.shader`
- c- `6bd15abdb69997640ad668fffa5206c6` `Assets/EnvironmentStudy/NightGalaxy.exr`
- C- `665b31c8d2cb844d8ba394643cf27c13` `Assets/EnvironmentStudy/NightSand.mat`
- -r `f85cc15e7a62e4d65adfd4fccf096025` `Assets/EnvironmentStudy/Pond.shader`
- -R `b6ead9e829cb1486aa907aadb7b1bda5` `Assets/EnvironmentStudy/PondLevel.asset`
- -r `da08e22a41f954979affc3741ed65059` `Assets/EnvironmentStudy/RitualFireflyGlow.png`
- -R `9fd67de147eac4a9e90fa2f8544312bf` `Assets/EnvironmentStudy/RitualFireflyMat.mat`
- cr `0cc3cc3c839fd4d7fb44634f9f807a92` `Assets/EnvironmentStudy/Sand.shader`
- C- `65476c670c59f45e7a1f548997c10ca9` `Assets/EnvironmentStudy/Sky_NightGalaxy.mat`
- -R `96ac44a84173443b48ed3d4ca3663580` `Assets/EnvironmentStudy/Sky_Sunset.mat`
- -r `4b9d96d54fb751d4d92da9e7ae4f2774` `Assets/EnvironmentStudy/Sunset.exr`
- -R `d2a54251f1d1f4c57ac5d3543dd68c51` `Assets/EnvironmentStudy/Sunset_Backdrop.mat`
- -R `78317d1d05acd43c38208f823bf529fe` `Assets/ImportedFurniture/RusticWoodenChair/RusticWood.mat`
- -R `d0f07d41de44746ce9a6e86ba73479ab` `Assets/ImportedFurniture/RusticWoodenChair/RusticWoodenChair.obj`
- -r `ca8f66351c5d34f32aa34aedacca3863` `Assets/ImportedFurniture/RusticWoodenChair/Wood_BaseColor.png`
- -r `04adee1dda881402485715653e3b67b4` `Assets/ImportedFurniture/RusticWoodenChair/Wood_MetallicSmoothness.png`
- -r `c564db0bb033a4b3f9bd6f01e5bbc7f3` `Assets/ImportedFurniture/RusticWoodenChair/Wood_Normal.png`
- C- `888fa03f994a242ef80933f534266541` `Assets/Lobby/Assets/CeremonialMirror.fbx`
- C- `fad205400d02c42e0a41596025fa0558` `Assets/Lobby/Assets/UnisexGuide_Refined.fbx`
- c- `91e5794fd489a42b6861d8e9774ea7bd` `Assets/Lobby/Assets/unisex_guide_eye.png`
- C- `8631f7507cfd64b02a49e205d9de690c` `Assets/Lobby/LobbyPlayerBody.controller`
- C- `f27926d872cd3415ea6083643a135648` `Assets/Lobby/Materials/Guide_Sash_Gold.mat`
- C- `65c6e9cee036d4452ae8ccbbbedb72c9` `Assets/Lobby/Materials/StarTarget_1_NE_Glow.mat`
- C- `357366994483041669af88be01966d4f` `Assets/Lobby/Materials/StarTarget_2_SE_Glow.mat`
- C- `626d9b3ffa0f64b338979b9bc6b6a1fa` `Assets/Lobby/Materials/StarTarget_3_NNW_Glow.mat`
- C- `7a9221e9025a0472bb65a958c8c4487a` `Assets/Lobby/Materials/UnisexGuide_Eyes.mat`
- C- `ca166ac0ef2f64488a642bd9850b12fb` `Assets/Lobby/Materials/UnisexGuide_Hair.mat`
- C- `fa6b5d6bcf0c74c9696d6e21b44c91d8` `Assets/Lobby/Materials/UnisexGuide_Lips.mat`
- C- `75a08e1c93b774deeb014cdd7eb0bbc3` `Assets/Lobby/Materials/UnisexGuide_Pants.mat`
- C- `c21ef3fe9575e4b4d8a969bf187477e9` `Assets/Lobby/Materials/UnisexGuide_Robe.mat`
- C- `a03157a2e3a584180b3c9f98d3d70398` `Assets/Lobby/Materials/UnisexGuide_Skin.mat`
- C- `ac618d064e208493dbd975e3155b4d4b` `Assets/Lobby/Materials/Villager_ElderHair.mat`
- C- `657878a892aee4551b0ec97780ddfbd5` `Assets/Lobby/Materials/Villager_ElderRobe.mat`
- C- `188ac706eef39476dba4ea7ae98ea5ca` `Assets/Lobby/Materials/Villager_KeeperRobe.mat`
- C- `48707013158a14b28a8912514e754771` `Assets/Lobby/Materials/Villager_StargazerRobe.mat`
- c- `eaefb85f0f0a140ce9700d5110c9a32c` `Assets/Lobby/Phase5/Animations/Guide_Albatross_DemoTouchMirror.anim`
- C- `28af3e5b03d394f479f0addbead3862c` `Assets/Lobby/Phase5/Animators/Elder_Phase5_Meditate.controller`
- C- `a7cf16444a5b4473f8d3d3d3d4fef5d8` `Assets/Lobby/Phase5/Animators/Guide_Phase5_Albatross.controller`
- c- `5ced1eed15e5d49fc869caf5b18c3c7b` `Assets/Lobby/Phase5/Animators/Guide_RightArmTouch_Mask.mask`
- C- `f4ac3f8a0a2a147ff9a664a8725a4fab` `Assets/Lobby/Phase5/Animators/Villager_Phase5_TalkA.controller`
- C- `d9f7571c42d5144839710e03dcc861bd` `Assets/Lobby/Phase5/Animators/Villager_Phase5_TalkB.controller`
- C- `c4655a46fa2d94bd7868f698eeffaf0c` `Assets/Lobby/Phase5/Audio/Albatross_ApprovalHum.wav`
- C- `351bf5d434017477f896eff2a88df62b` `Assets/Lobby/Phase5/Audio/Albatross_AttentionClick.wav`
- C- `28724a3d2dcfe429fb21d529e07f7451` `Assets/Lobby/Phase5/Materials/CourtyardFirefly_Phase5.mat`
- C- `d5a15fb4225ac4e75bf97c3dd4e644f9` `Assets/Lobby/Phase5/Materials/GuideStarlightMote_Phase5.mat`
- C- `69dfe591882fd4f76ad8cfe069512393` `Assets/Lobby/Phase5/Materials/MirrorSurface_Phase5.mat`
- C- `2ad3701ca16474e9aa42f0140e21c21e` `Assets/Lobby/Phase5/Materials/Mirror_JadeSlate_Dark_Phase5.mat`
- C- `7b88381bbd1a94a30ac3115cb2641c51` `Assets/Lobby/Phase5/Materials/Mirror_JadeSlate_Light_Phase5.mat`
- C- `255f77fb97a9740f39374562262e0829` `Assets/Lobby/Phase5/Materials/Mirror_JadeSlate_Mid_Phase5.mat`
- c- `fad339890e3404ad0a5d5094059a3dd2` `Assets/Lobby/Phase5/Materials/PortalGoldMote.mat`
- c- `3ee820161442a4a4ebcb85f8c0b9e213` `Assets/Lobby/Phase5/Shaders/LobbyPhase5JadeFrame.shader`
- c- `49e89f72026e64b3fa5c3daa0e1f5d3d` `Assets/Lobby/Phase5/Textures/JadeFrame_TribalCarving_Mask.png`
- c- `fadcc223f47ef484fb680ba8cc12336a` `Assets/Lobby/Phase5/Textures/JadeFrame_TribalCarving_Normal.png`
- c- `12204762d35384035a28699ed141b54f` `Assets/Lobby/Phase5/Textures/PortalGoldMote_Soft.png`
- C- `bc61bc8d10fb24d289c4b1d567ef878d` `Assets/Lobby/Phase5/Textures/PortalPreview_RitualCourtyard.png`
- C- `e660dbeb9e0584d328f0f28e9cba1cda` `Assets/Lobby/Phase5/VFX/MirrorPortalGoldMotes.prefab`
- c- `15cb2e57d85044a43a3d878f20b1ea5e` `Assets/Lobby/Shaders/LobbyPlanarMirror.shader`
- C- `8ecbc560ddbff4d6188ce1faa42f962e` `Assets/Lobby/Villager_Idle.controller`
- -R `9e124387ca0394e8383d903a498636e1` `Assets/Materials/PipelineFix/Mat_BubbleParticle.mat`
- -r `af4f987e90b334b459f0741d85aa93a9` `Assets/Materials/PipelineFix/Mat_FountainWater.mat`
- -R `118c9d9784a0b46848c375fd39d8a96d` `Assets/Materials/PipelineFix/Mat_LotusPondWater.mat`
- -r `b4e149b8200a34d1ebf9df18efc522f5` `Assets/Materials/PipelineFix/Tex_SoftBubble.png`
- -r `86e49a2b47dee7e4997b1069373d3760` `Assets/MoCapCentral/MC_Idles/Characters/MCUnity/Materials/M_BodyL.mat`
- -r `e71836505ddad314cb899d436f1de80c` `Assets/MoCapCentral/MC_Idles/Characters/MCUnity/Materials/M_BodyR.mat`
- -R `0e53f5d75564f1b4ab528a780174621e` `Assets/MoCapCentral/MC_Idles/Characters/MCUnity/Meshes/rig_MCUnity.fbx`
- -r `cd0f9b44fb2641b489c3f08efcd292d9` `Assets/MoCapCentral/MC_Idles/Characters/MCUnity/Textures/T_BodyL_Color.png`
- -r `44c227cb69dde1040aa4a6ba81c0f2f4` `Assets/MoCapCentral/MC_Idles/Characters/MCUnity/Textures/T_BodyR_Color.png`
- -R `4d332319fc04ead4d9bd59571bc380dd` `Assets/Models/Computer Classroom/Material/Bin.mat`
- -R `bf39dc8329518a342ac16a04b2fdf0f3` `Assets/Models/Computer Classroom/Material/Board.mat`
- -R `4b8f46fe643f12841ac47bca4061c7ea` `Assets/Models/Computer Classroom/Material/Books 1.mat`
- -R `b4d07b56cd67b32478918237992c24bb` `Assets/Models/Computer Classroom/Material/Buildings.mat`
- -R `f55d5af2e326c8f4586149054ce4a11a` `Assets/Models/Computer Classroom/Material/Clock calendar.mat`
- -R `846e5db6829ee4345b1ea4c10935c0e0` `Assets/Models/Computer Classroom/Material/Cork Board.mat`
- -R `2f2b1aac24fb0f44481f4d45ce1be4b5` `Assets/Models/Computer Classroom/Material/Light.mat`
- -R `4ee95eb0f05a47c40b5fa4717767201b` `Assets/Models/Computer Classroom/Material/Material #2142148435.mat`
- -R `d892a5d54a95cde4c94909cf3b850545` `Assets/Models/Computer Classroom/Material/Papers 2.mat`
- -R `5936f3b3f93c69a49950a692244c1c86` `Assets/Models/Computer Classroom/Material/Printer.mat`
- -R `1458469553e87af4c8f6d11b6dda5532` `Assets/Models/Computer Classroom/Material/Proyector.mat`
- -R `2c00c6a40eec51f488b386272a1e8beb` `Assets/Models/Computer Classroom/Material/Texts.mat`
- -R `dd13ff95dea1aec43854cc5995d0fd72` `Assets/Models/Computer Classroom/Material/Wall material 1.mat`
- -R `a5ee372b30d35e344a611725c18aeb1a` `Assets/Models/Computer Classroom/Material/Whiteboard eraser.mat`
- -R `e6ebab8513d29e748bfc2d52f752565e` `Assets/Models/Computer Classroom/Material/Whiteboard.mat`
- -R `39fe492aa1c60c744a7cf2d6620ec877` `Assets/Models/Computer Classroom/Material/ceiling 1.mat`
- -R `12138cc8299de564eb38529bdcefd218` `Assets/Models/Computer Classroom/Material/door color.mat`
- -R `0f683e63b23ce1d45986d6dc510783b8` `Assets/Models/Computer Classroom/Material/floor.mat`
- -R `f4b915ae94c84924aa949f0ab2dfe010` `Assets/Models/Computer Classroom/Material/glass.mat`
- -R `a6a341a813efc6d44abe895408f6b2b0` `Assets/Models/Computer Classroom/Material/grating.mat`
- -R `a03918c25ab037648a3c8b66f039c8a8` `Assets/Models/Computer Classroom/Material/metallic.mat`
- -R `7a2487906caf825468e2f0e4f84a5693` `Assets/Models/Computer Classroom/Material/molding.mat`
- -R `0ba3aa063178ee542b08f432e0acd56f` `Assets/Models/Computer Classroom/Material/paper material.mat`
- -R `a9277c859434d4149881689aff5177ee` `Assets/Models/Computer Classroom/Material/plastic lamp.mat`
- -R `fe01a241eb11da74da6b762751c20342` `Assets/Models/Computer Classroom/Material/rattan.mat`
- -R `545aed616c9fff34183508b067b1dde0` `Assets/Models/Computer Classroom/Material/window glass.mat`
- -R `a2376a42bc3da8e42bc0a1b5ec323b66` `Assets/Models/Computer Classroom/Material/window.mat`
- -R `29b34f8dd23695045b52021246ca6a2e` `Assets/Models/Computer Classroom/Material/wood2.mat`
- -R `622e364760879d548b3a15e19da69773` `Assets/Models/Computer Classroom/Material/wood3.mat`
- -R `409f436ca3bf5bc4fa0bdfccb8dce2d3` `Assets/Models/Computer Classroom/Mesh/Bin.asset`
- -R `26924e94fcdc3c547afd53bc1eca2d7a` `Assets/Models/Computer Classroom/Mesh/Blind.asset`
- -R `edffc2b11ab9a124e912199f227a5dfc` `Assets/Models/Computer Classroom/Mesh/Board.asset`
- -R `cdf7988b31a015347a72cdb5cd658788` `Assets/Models/Computer Classroom/Mesh/Books 2.asset`
- -R `9cd37ee6e0795694099be1ad4bcf65ad` `Assets/Models/Computer Classroom/Mesh/Building.asset`
- -R `7736d9280464eb6438a1fb1190c4dc9a` `Assets/Models/Computer Classroom/Mesh/Calendar.asset`
- -R `552e470c037c2c94c8cc95384f00899c` `Assets/Models/Computer Classroom/Mesh/Ceiling.asset`
- -R `4a655f0f12aed4649a8dc9413ab82dd7` `Assets/Models/Computer Classroom/Mesh/Chair.asset`
- -R `dc8378f6c3f01bb4eb491402615d6ea8` `Assets/Models/Computer Classroom/Mesh/Clock.asset`
- -R `faaf6412bf2bb0b4c8bedaf464fdac15` `Assets/Models/Computer Classroom/Mesh/Cork Board.asset`
- -R `bc8248a5795932045b3181bcabe2fecb` `Assets/Models/Computer Classroom/Mesh/Grating 1.asset`
- -R `5abe28b70e0ae944da5d0a65e40c94cf` `Assets/Models/Computer Classroom/Mesh/Grating 2.asset`
- -R `391c12a81efa9a74d8ae364205726ead` `Assets/Models/Computer Classroom/Mesh/Paper 1.asset`
- -R `b01be2699c6c37648840a8bb2d5b8752` `Assets/Models/Computer Classroom/Mesh/Papers 2.asset`
- -R `69f5718d640d3724fbb09c750bcc911f` `Assets/Models/Computer Classroom/Mesh/Printer.asset`
- -R `771993d4232eee04d933e1d8bcc44a63` `Assets/Models/Computer Classroom/Mesh/Projector .asset`
- -R `7f5b6d1a5e5d846468f93ea3b3a2813a` `Assets/Models/Computer Classroom/Mesh/Table 2.asset`
- -R `6f0715b8222a1894e8e4096667ccf147` `Assets/Models/Computer Classroom/Mesh/Text 1.asset`
- -R `2c5611e5318f4aa46978dbdd290acec8` `Assets/Models/Computer Classroom/Mesh/Text 2.asset`
- -R `704e11d1df238b14e9350a0865a52972` `Assets/Models/Computer Classroom/Mesh/Wall 1.asset`
- -R `c537ed00c8f53204286a02e4f8788c93` `Assets/Models/Computer Classroom/Mesh/Wall 2.asset`
- -R `1c6cb6d483a0cd046ad3f13457164d65` `Assets/Models/Computer Classroom/Mesh/Wall 3.asset`
- -R `fe8d8879d748bbd4ebf35a04ed784610` `Assets/Models/Computer Classroom/Mesh/Wall 4.asset`
- -R `6aef975daf6b62f4b838e2318f48e93e` `Assets/Models/Computer Classroom/Mesh/Whiteboard .asset`
- -R `d4b09cca3d6475f45aee5515ca84a8d8` `Assets/Models/Computer Classroom/Mesh/Whiteboard eraser.asset`
- -R `7e5d0cd2ffd75cc42aeb1858113affc3` `Assets/Models/Computer Classroom/Mesh/Window.asset`
- -R `dcf70d3be8d712a4287953ad9ab4c936` `Assets/Models/Computer Classroom/Mesh/ceiling lamp.asset`
- -R `7bade3483752e17458dc8f1abbd381b6` `Assets/Models/Computer Classroom/Mesh/door.asset`
- -R `c7e850a615eb53d478bb98f377fef0aa` `Assets/Models/Computer Classroom/Mesh/frame door.asset`
- -R `740a17648e56f5b4bb3dad5f630d827b` `Assets/Models/Computer Classroom/Mesh/sideboard.asset`
- -R `4d6def57dab6ba64d9e38ab24b010362` `Assets/Models/Computer Classroom/Scenes/ClassRoomSettings.lighting`
- -R `60369b8e0c9e72e41aa731e3fe11b9b5` `Assets/Models/Computer Classroom/TerrainData/New Terrain.asset`
- -r `e8aa6f4fc63b8744bb388ade781a4ea4` `Assets/Models/Computer Classroom/Texture2D/Bin N.asset`
- -r `e96840b713037f246b4a6cb24ce033b7` `Assets/Models/Computer Classroom/Texture2D/Bin.asset`
- -r `36a10e0a7954bc84f995e7114739dc3e` `Assets/Models/Computer Classroom/Texture2D/Board.asset`
- -r `f66928becf096e8479baae4b53130194` `Assets/Models/Computer Classroom/Texture2D/Books 1.asset`
- -r `08b11fb6713b7064e95a74e9faf12262` `Assets/Models/Computer Classroom/Texture2D/Buildings.asset`
- -r `e5a22d2c9d868194686cf248b6cd71b2` `Assets/Models/Computer Classroom/Texture2D/Clock calendar.asset`
- -r `f29482d8b8056894c8111bd67681ad21` `Assets/Models/Computer Classroom/Texture2D/Cork Board N.asset`
- -r `d6b7b46835db10d4eacc5d9682005ed9` `Assets/Models/Computer Classroom/Texture2D/Cork Board.asset`
- -r `ae253a794ef3c6b478a8bd5013b66321` `Assets/Models/Computer Classroom/Texture2D/Printer N.asset`
- -r `c74d7594c9b9d3341ad91547b03f3517` `Assets/Models/Computer Classroom/Texture2D/Printer.asset`
- -r `165c694f61c5e22468d8a8404f00e4ab` `Assets/Models/Computer Classroom/Texture2D/Proyector.asset`
- -r `f56b679e268a7104ba9e26eb40309868` `Assets/Models/Computer Classroom/Texture2D/Texts.asset`
- -r `b92ff59e0bca75543a47e3bcca72a695` `Assets/Models/Computer Classroom/Texture2D/Whiteboard eraser N.asset`
- -r `77bfff0dc9498f241961d6199b476a83` `Assets/Models/Computer Classroom/Texture2D/Whiteboard eraser.asset`
- -r `978efef12a427114da931d28e19b4367` `Assets/Models/Computer Classroom/Texture2D/floor N.asset`
- -r `937bee1ddd3bfac4f8465c634c4d3146` `Assets/Models/Computer Classroom/Texture2D/floor.asset`
- -r `652d54cb080c61a4fab372eda25a9eda` `Assets/Models/Computer Classroom/Texture2D/grating N.asset`
- -r `4b4790c9cab905d46906a8af28eaa406` `Assets/Models/Computer Classroom/Texture2D/grating.asset`
- -r `a583e991cdde2ef4082df279fe784c13` `Assets/Models/Computer Classroom/Texture2D/rattan N.asset`
- -r `d32716117333be846a3f5db24916f60f` `Assets/Models/Computer Classroom/Texture2D/rattan.asset`
- -r `dbcd881f5ce78bc4aba2a3f5dc239599` `Assets/Models/Computer Classroom/Texture2D/text 3.asset`
- -r `a166374f616f29a448ce0046b9836378` `Assets/Models/Computer Classroom/Texture2D/wood2 N.asset`
- -r `fbe8ace064c41d543ab17044a46164da` `Assets/Models/Computer Classroom/Texture2D/wood2.asset`
- -r `55bad8e59900d1941aaa5b4309991d09` `Assets/Models/Computer Classroom/Texture2D/wood3 N.asset`
- -r `89c177f3ba1802d42bc43d4762cd12a7` `Assets/Models/Computer Classroom/Texture2D/wood3.asset`
- cR `c72913d5af4b4584987d783e8d58da0e` `Assets/Models/Human/Idle.fbx`
- c- `4da37c35675f6400ead21fa14a6cc92d` `Assets/Models/Human/Lobby/Elder_Meditate.fbx`
- c- `eade33518407b44b2adc4f700347dcca` `Assets/Models/Human/Lobby/Guide_Idle.fbx`
- c- `15ae9bc5ccd6f44e5a54a0adfb9eab33` `Assets/Models/Human/Lobby/Villager_Talk_F.fbx`
- c- `369aa6f36df24414c888ab46068ee253` `Assets/Models/Human/Lobby/Villager_Talk_M.fbx`
- -R `f7b4dd8380a29e149b336c6616adea7d` `Assets/Models/Human/Materials/Beta_HighLimbsGeoSG3 1_男.mat`
- -R `ea0669f1bc3d6fe4f97b051c032d30c0` `Assets/Models/Human/Npc_男.controller`
- -r `ffa6e67dd6c46a9488549d48f0356a0f` `Assets/Models/Human/Sitting Idle.fbx`
- -r `232fd1a373798d9468edb515356d604e` `Assets/Models/Human/Situps.fbx`
- -r `aee1d323ff1031e47a7436ce8cb19644` `Assets/Models/Human/Squat down.fbx`
- -r `2333588b1883b864dbc027e74c06780e` `Assets/Models/Human/TaiShou.fbx`
- cr `c0953376324254f429724bd30ee3ff92` `Assets/Models/Human/Walking.fbx`
- -r `8c6fb24d91fbc4a60ab457c0b44b0c0d` `Assets/Models/RitualProps/CeremonialDrinkCup.fbx`
- -r `c02a47068c2674b10ac56dfc1a722555` `Assets/Models/RitualProps/CeremonialLunchBox.fbx`
- -r `fdf0a7ee210f048deacf01e1689912aa` `Assets/Models/RitualProps/CeremonialNutBowl.fbx`
- -r `c7c473fcecad4486e9ad3c335e68e2ba` `Assets/Models/RitualProps/CeremonialServingTray.fbx`
- Cr `1f529e0083a134b5283f9152f69aa1b0` `Assets/Models/RitualProps/CeremonialStool.fbx`
- -r `63430f2db58f243dfba43af54718986b` `Assets/Models/RitualProps/CeremonialWalnut.fbx`
- -r `0e615739447044751801982ecc00a549` `Assets/Models/RitualProps/CeremonialWashSet.fbx`
- -R `74654149f8f038640986114b91b313dd` `Assets/Models/勺子/勺子.fbx`
- -r `c1a7b3b0a11b36e40b6410b261215c62` `Assets/Models/杯子/Materials/texture_pbr_20250901.mat`
- -r `b76901c568436a746a6092db5b3130e8` `Assets/Models/杯子/杯子.fbm/texture_pbr_20250901.png`
- -r `15de4dfed470c3d4c99accfed0b658fe` `Assets/Models/杯子/杯子.fbm/texture_pbr_20250901_normal.png`
- -R `2db04ae479508f44696269d4b2ec089e` `Assets/Models/杯子/杯子.fbx`
- -R `07f9bf23bf93f264fbb14a4facb09917` `Assets/Models/毛巾/Materials/texture_pbr_20250901.mat`
- -r `d740bcfaa1b836b458a24a411e4be6cc` `Assets/Models/毛巾/毛巾.fbm/texture_pbr_20250901.png`
- -r `b7b29674cc01a0740a4c0ca12ad5077e` `Assets/Models/毛巾/毛巾.fbm/texture_pbr_20250901_normal.png`
- -R `3875607c9e00e2b43b4107122dac43ef` `Assets/Models/毛巾/毛巾.fbx`
- -R `feaef7e7d01965140aaeb57f1e9d2509` `Assets/Models/洗手盆/Materials/texture_pbr_20250901.mat`
- -r `916b515a31c0467478fa99f43fd80b11` `Assets/Models/洗手盆/洗手盆.fbm/texture_pbr_20250901.png`
- -r `61e983e2e765f884fbe689b4fbb08b73` `Assets/Models/洗手盆/洗手盆.fbm/texture_pbr_20250901_normal.png`
- -R `5bfc36673062a4443ac3c5a69be6da26` `Assets/Models/洗手盆/洗手盆.fbx`
- -R `ab9aea1918cfcf04e85034c19136e214` `Assets/Models/饭盒/饭盒.fbx`
- -R `8ad1f586670374903b0a4ea495222ee3` `Assets/Prefabs/RitualProps/RitualBasin.prefab`
- -R `2b0af982637454b848a37590081e1b6c` `Assets/Prefabs/RitualProps/RitualCup.prefab`
- -R `7b2b095c8d6f343b7b7b148cf855ab44` `Assets/Prefabs/RitualProps/RitualLunchBox.prefab`
- -R `60696db4d7c084e4c8c540902f114611` `Assets/Prefabs/RitualProps/RitualNut.prefab`
- -R `cba6fa36d5df74192b5fc48dbfb585b2` `Assets/Prefabs/RitualProps/RitualNutBowl.prefab`
- -R `1e59dd271937f4343b0c87785ab25d89` `Assets/Prefabs/RitualProps/RitualStool.prefab`
- -R `8c612508a240049e482a12544bd838f4` `Assets/Prefabs/RitualProps/RitualTowel.prefab`
- -R `0cd7943a0771b4f0fba856b1b9e1af07` `Assets/Prefabs/RitualProps/RitualTray.prefab`
- -R `429e150f4d90bd244a6aa67d27e8471a` `Assets/Prefabs/喂水.prefab`
- -R `142e89c1571b2d6469280cb2b13ccdb1` `Assets/Prefabs/喂食物.prefab`
- -R `a92d7e8b883dec0469628b2fecccbb7b` `Assets/Prefabs/擦手IK.prefab`
- -R `0a455514150f9b04f8849ec99a05bc24` `Assets/Prefabs/洗手IK.prefab`
- -R `90e21d93d8cbf49d7a67749e2f4f4dc7` `Assets/Resources/Visuals/RitualFirefly.mat`
- -r `9d50ed57f3ec34eb78dc0dc1cbda47ed` `Assets/Resources/Visuals/RitualFirefly.png`
- -R `bae9fa8d419439444aa9ee8e42736cda` `Assets/SCI-FI UI Pack_Components v1/Resources_V1/Sliced Elements/Components5/Btn_button04_h.png`
- c- `8b0b5aede76faac438e02d2a468f4805` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/AffordanceThemes/HighlightInteractionColor.asset`
- c- `795305341a8dbbd46ae54e9a01d6ea95` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/AffordanceThemes/HighlightStrengthInteraction.asset`
- cr `fc690d1505c48cb4696838b71abd2ca0` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/AffordanceThemes/PokeSphereColor.asset`
- cr `ebfa13455423c254e943b87bf6e1f310` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/Animations/ArrowBounce.anim`
- cr `db6239f7ccb29ca4aac63126c6a35e7d` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/Animations/Climb Teleport Arrow.controller`
- cr `3ec238cb3e80e274c844d7b56f585392` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/DemoAssets/AffordanceThemes/InteractionColor.asset`
- C- `16fba6d30ed741d4a9fdd6e79ee2f3ac` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/DemoAssets/Audio/Button Pop.wav`
- cr `bbb56ac3cf3c61a46ab3887c0fdbda8f` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/DemoAssets/Materials/Concrete Dark Blue.mat`
- C- `842f1b88643f1bb458ba6243088e344e` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/DemoAssets/Materials/Concrete Grey.mat`
- cr `830d28b607e09a2479e2005c2eb5c75e` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/DemoAssets/Materials/Concrete Light Blue.mat`
- C- `fc226930e8fad4c499969204cecfbc05` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/DemoAssets/Materials/Lit White.mat`
- c- `e8cf87fef9298444ca38948b2c8a4073` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/DemoAssets/Models/Primitive_Blaster.fbx`
- c- `e51d3dbfe79e4c646bb30424a11f23a0` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/DemoAssets/Models/Primitive_Blaster_Long.fbx`
- c- `73b694bb0f61cd14e9e1ed7b578ac09a` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/DemoAssets/Models/Primitive_Cylinder.fbx`
- c- `e3493855a112e8248a2ea2c9828a51a1` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/DemoAssets/Models/Primitive_Tapered_Cylinder.fbx`
- c- `f077c919501a44778a0c2edb6eb1a54a` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/DemoAssets/Models/Primitive_Torus.fbx`
- c- `46c1c422ff6897f49a404b012dc924d3` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/DemoAssets/Models/Primitive_Torus_Cut.fbx`
- c- `7ab6f3b0fd1a6ba41b2a47766c16613f` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/DemoAssets/Models/PushButton.fbx`
- C- `2ea572d587ee60f44bd5baa3bc2d6503` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/DemoAssets/Prefabs/Climb/Climb Sample.prefab`
- c- `6eb816e9b7ce30f4cadff3d4ad7ad10c` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/DemoAssets/Prefabs/Climb/ClimbTeleportReticle.prefab`
- c- `a0ea40bd139aedc43b0e8374d6139437` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/DemoAssets/Prefabs/Climb/Climbing Wall.prefab`
- c- `b3830b3b2f190ee46a9c88433e985221` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/DemoAssets/Prefabs/Climb/Ladder.prefab`
- c- `652585f331bff7e44afb8fe71ec2119f` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/DemoAssets/Prefabs/Climb/Multi Floor Ladder.prefab`
- c- `1f62bdd0e59688d4bb754afe89fa2f5a` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/DemoAssets/Prefabs/Climb/Single Floor Ladder.prefab`
- C- `f5ee409d69254d64da7a3b74d31a5a40` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/DemoAssets/Prefabs/Far Grab Samples.prefab`
- C- `4f7b6e4d9c721834e97d07d4cd95bf74` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/DemoAssets/Prefabs/GazeActivationZone.prefab`
- C- `6821e1b7f44d8c44b8a2ba02f37309d5` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/DemoAssets/Prefabs/Interactables Sample.prefab`
- c- `fe7fcf44eedd467489de26ce92577bc3` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/DemoAssets/Prefabs/Interactables/Blaser-Long.prefab`
- c- `3549fdaf258e11846b85a316c16c699c` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/DemoAssets/Prefabs/Interactables/Blaser.prefab`
- c- `7942e6544a2b2ae48bcf988d9aed838d` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/DemoAssets/Prefabs/Interactables/Confetti.prefab`
- c- `2ed984a58a974166bf92c82a74380454` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/DemoAssets/Prefabs/Interactables/Cylinder.prefab`
- c- `d5615d616019430d9c2e8727e71c97fb` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/DemoAssets/Prefabs/Interactables/Pot.prefab`
- c- `76f3439a0ae796e4b81bee3f91f888ee` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/DemoAssets/Prefabs/Interactables/Push Button.prefab`
- c- `833cb867d186193418fc107735ae3139` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/DemoAssets/Prefabs/Interactables/Torus-Cut.prefab`
- c- `521327bdbcb341f782d36f02cab76cb0` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/DemoAssets/Prefabs/Interactables/Torus.prefab`
- cr `eb9104ef66b7305468adb3697fdeed5e` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/DemoAssets/Prefabs/InteractionAffordance.prefab`
- C- `88246f8e9c3765d49be8da34eca3c630` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/DemoAssets/Prefabs/Poke Interactions Sample.prefab`
- CR `037ba65d346be2a48ad006b9a9a3873e` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/DemoAssets/Prefabs/Teleport/Snap Teleport Anchor.prefab`
- cr `fad94b617f0540568dbf4c9c4011248c` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/DemoAssets/Prefabs/Teleport/Teleport Anchor.prefab`
- cr `beb4e2871579447497fe41dfb108e2cd` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/DemoAssets/Prefabs/Teleport/Teleport Area.prefab`
- CR `3e07eccb5e6f459d886de95044adb1d9` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/DemoAssets/Prefabs/Teleportation Environment.prefab`
- c- `ba6ff5e7c92519444bc2a7ca46558963` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/DemoAssets/Scripts/IncrementUIText.cs`
- c- `e001d3dc91354f8f8c590b4e1d1d3da9` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/DemoAssets/Scripts/MultiAnchorTeleportReticle.cs`
- c- `14af1242b4be8e2458dd5bee35c06ae5` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/DemoAssets/Settings/GazeTeleportAnchorFilter.asset`
- c- `8d66c9762e1587643a1164368c8a2c58` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/DemoAssets/Settings/TeleportDestinationSettings.asset`
- c- `2f8349570a152884fb6cf7ebdc8c18b3` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/DemoAssets/Sprites/Circle_60x60 Outline 4.png`
- c- `e45f8f823c093d941855bb23b53b9414` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/DemoAssets/Sprites/Circle_60x60_Horizontal.png`
- cr `f8ecc54972abacc46a93f671b0602139` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/DemoAssets/Sprites/Forward.png`
- cr `a85d80c1edb5d2f458d42e79f78055b9` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/DemoAssets/Sprites/LegibilityMask.png`
- cr `f3fb518ec70eb4047b1c6ec34933fbce` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/DemoAssets/Textures/Concrete_Metallic.tif`
- cr `cdebec39dbf81a14688e1de8d12897b4` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/DemoAssets/Textures/Concrete_Normal.tif`
- cr `0f906c94e2aa0c3488832acc1db04295` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/Filters/AnyGazedAtTeleportAnchorFilter.asset`
- cr `99685157b02e4d446bbecb015645e5e8` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/Materials/Controller_Grey.mat`
- cr `9f12d299d16099343a3c5c0d7285822a` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/Materials/Controller_White.mat`
- Cr `91ff3830fc4055a4fb0d0d2be32101a7` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/Materials/Flat Blue.mat`
- cr `f5ccd52dc494e054fbe7d7161dcabe25` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/Materials/FresnelHighlight.mat`
- Cr `76618f7490c40334fa7b685859587d2e` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/Materials/Interactable.mat`
- cr `fd3c5d8fce991e04f9c11109dde95b3b` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/Materials/Telport Anchor.mat`
- cr `be1e10ce8a6f8cc4fb08d11c7f722469` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/Materials/Telport Area.mat`
- cr `6f3d696f7c3365846b6dc2402afb3d3e` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/Materials/UI-NoZTest.mat`
- cr `27b7629e54b332449bfa3a4065ffe17a` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/Models/BlinkVisual.fbx`
- cr `e053b8fbc416ba349b4a58a26410bba2` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/Models/Pinch_Pointer_LOD0.fbx`
- cr `9e1dc1c14313460d872de39e35129b39` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/Models/Primitive_Cylinder.fbx`
- cr `be2911572dc3afa448d24b4e97edc5f1` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/Models/Reticle_Torus.fbx`
- cr `147ae308eec018b40a7b312ae58f44c7` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/Models/UniversalController.fbx`
- C- `6b12f432fa58c224baf0d659706362be` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/Prefabs/Affordances/HighlightInteractionAffordance.prefab`
- cr `bb91fcbcb3cc896468b372b1c762bfab` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/Prefabs/Affordances/PokePointerAffordance.prefab`
- cr `1392f805216c47742996d4742c80721c` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/Prefabs/Controllers/XR Controller Left.prefab`
- cr `9f3369e30fbd31f4bb596b1a99babe83` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/Prefabs/Controllers/XR Controller Right.prefab`
- cr `b84cd05e1160fe34cab2585022c8cd99` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/Prefabs/Interactors/Gaze Interactor.prefab`
- cr `3df3e1220f2164f448701a6de8084f92` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/Prefabs/Interactors/Left_NearFarInteractor.prefab`
- cr `27024f5809f4a4347b9cd7f26a1bdf93` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/Prefabs/Interactors/Poke Interactor.prefab`
- cr `b200f6587d118224eba8467281481800` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/Prefabs/Interactors/Right_NearFarInteractor.prefab`
- cr `c1800acf6366418a9b5f610249000331` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/Prefabs/Interactors/Teleport Interactor.prefab`
- cr `a3fde713df4d99042a0403c4be9eea32` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/Prefabs/Teleport/Blocking Teleport Reticle.prefab`
- cr `ae1968658b9687b47976fe86c062168f` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/Prefabs/Teleport/Climb Teleport Arrow.prefab`
- cr `893219773891c784ab469a39151879b4` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/Prefabs/Teleport/Directional Teleport Reticle.prefab`
- CR `f6336ac4ac8b4d34bc5072418cdc62a0` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/Prefabs/XR Origin (XR Rig).prefab`
- cr `e766f86cb7d2461683eb37d8a971fb14` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/Scripts/ClimbTeleportDestinationIndicator.cs`
- cr `4a5f76f9ea8c80547973ab01877f9567` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/Scripts/ControllerAnimator.cs`
- cr `f9ac216f0eb04754b1d938aac6380b31` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/Scripts/ControllerInputActionManager.cs`
- Cr `9b1e8c997df241c1a67045eeac79b41b` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/Scripts/DynamicMoveProvider.cs`
- cr `6ef0e4723b64c884699a375196c13ac0` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/Scripts/GazeInputManager.cs`
- c- `7da98a0edd844d83b9b4de3f91de030c` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/Scripts/TeleportVolumeAnchorAffordanceStateLink.cs`
- c- `5fe39fdeebcc91a45919bfcb77ef6eb4` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/Scripts/ToggleComponentZone.cs`
- c- `07b3638c2f5db5b479ff24c2859713d4` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/Scripts/XRPokeFollowAffordance.cs`
- cr `b24c216c4acb0094c892a61dfbbb76b4` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/Shaders/BiRP_Fresnel.shader`
- cr `a661e7516de55c047905f40ca76fe701` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/Shaders/UI-NoZTest.shader`
- cr `85e675893a909864d9c237e20202651b` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/Textures/DefaultMaterial_AO.png`
- c- `0a35b7e20f75a8540a2c14b9555078cb` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/TunnelingVignette/TunnelingVignette.mat`
- C- `6c8af5c8012f01440af6cb2bc3eb987c` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/TunnelingVignette/TunnelingVignette.prefab`
- c- `e51b4af1e50be764e8de46e07d4e3f3f` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/TunnelingVignette/TunnelingVignette.shader`
- c- `5833e680dc0f7ae47aec6b4286570484` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/TunnelingVignette/TunnelingVignetteHemisphere.fbx`
- CR `c348712bda248c246b8c49b3db54643f` `Assets/Samples/XR Interaction Toolkit/3.4.0/Starter Assets/XRI Default Input Actions.inputactions`
- -R `4b425621c659d470caae205eedcd566e` `Assets/Scenes/Diagnostics/MaleViewMeshes/bod.003.asset`
- -R `d263be5666fde47d8ac2b4886609f95d` `Assets/Scenes/Diagnostics/ViewMeshes/Lisa - Woman Head with BlendShapes.001_Material.001_0.008.asset`
- -R `17096f1aa987a4026ade8d5c7dfc440a` `Assets/Scenes/Diagnostics/ViewMeshes/bod.asset`
- -R `3f11c208f03514ff18a29682186e74f5` `Assets/Scenes/Diagnostics/ViewMeshes/clothePadme.asset`
- -R `10e289eedd85c7a409f05725c3957f09` `Assets/Scripts/Choose/Fonts/Alibaba-PuHuiTi-Medium SDF.asset`
- -R `d8361087520634c9c8f8c0895d28de82` `Assets/Scripts/DebugSeatCube.cs`
- CR `015da5bcbf1964cbba6f9675075889e5` `Assets/Scripts/FemaleHandTrackingPreview.cs`
- -R `0ef528ce77ca9ee448135873b3f5bb85` `Assets/Scripts/IK/Basin.cs`
- CR `38e32b72c7e1a98449a4c452ab4922d6` `Assets/Scripts/IK/UniversalIKController.cs`
- C- `f38f5a17e83044449bfe3c34f23b1786` `Assets/Scripts/LobbyGuideBehavior.cs`
- C- `e41a39ec47a2f45debc2f6f444cd0076` `Assets/Scripts/LobbyOrientation.cs`
- C- `06f23b3cb8bf347d1919b4c5d98770e7` `Assets/Scripts/LobbyPlanarMirror.cs`
- C- `b9f675ba1eb2a43218aee39c148064b9` `Assets/Scripts/LobbyPlayerBody.cs`
- C- `1776a929bb86a4294842fe8e8e5f52af` `Assets/Scripts/LobbyPlayerCollisionGuard.cs`
- C- `4363a96d118104ef8b56a95b88a9b8d9` `Assets/Scripts/LobbyProximityAmbientVoice.cs`
- C- `e13d95e71d6bb41af9a752cbc354923d` `Assets/Scripts/LobbyRolePanelProximity.cs`
- C- `5a422074dda34cc0a465fa532f6d8255` `Assets/Scripts/LobbySocialCoordinator.cs`
- C- `93e7a334581745c289a52435392e2b79` `Assets/Scripts/LobbySocialPerception.cs`
- C- `017609450bc44b74b0c56ee6061e394e` `Assets/Scripts/LobbyStarFeedback.cs`
- C- `8b4c30f1e1e8464298f1db1151b4ad26` `Assets/Scripts/LobbyStarTarget.cs`
- C- `555101de8cbd4dfb8dbc80c009c05199` `Assets/Scripts/LobbyStargazerBehavior.cs`
- C- `c48d4a63e8b114fa3a21d7423c834d55` `Assets/Scripts/LobbyVillagerChatter.cs`
- -R `7245d8e1b90f14077adba87e5d4f52b4` `Assets/Scripts/MaleSeatCubeController.cs`
- -R `f3fde5c9d86f05d409bfe966923d2918` `Assets/Scripts/NPCNavController.cs`
- -R `1e654bb3c7ccd6c4981124fff166f657` `Assets/Scripts/PlayerController.cs`
- -R `f127ccab9b22d4692bae73fd3201d8cb` `Assets/Scripts/PlayerLocomotionLock.cs`
- -R `e1fac01abb3594e13a070b9a6c08a103` `Assets/Scripts/PlayerPoseController.cs`
- -R `b5925b056122c4c04a1d0b4842909a80` `Assets/Scripts/PlayerVisualFollower.cs`
- -R `bcba5a9de11004b77800b6dddc664658` `Assets/Scripts/RitualArrivalOrientation.cs`
- -R `aba2fe2eeb611441d97fb4cf7844be36` `Assets/Scripts/RitualArrivalPlacement.cs`
- -R `2ec81235337fe44c98a350ef04891525` `Assets/Scripts/RitualDeparturePreview.cs`
- -R `a5424b8afa36a431da0b812a7d8c8656` `Assets/Scripts/RitualDrinkPreview.cs`
- -R `d316ec2c284064eb8896f90b26953bc5` `Assets/Scripts/RitualEatingAudio.cs`
- -R `d6fa67bd1f90c48719d52298ff2306ce` `Assets/Scripts/RitualFarewellPreview.cs`
- -R `768fc41a1c1da473f8e3ae8ab1fc8e16` `Assets/Scripts/RitualFinalConversationPreview.cs`
- -R `9412059fdaa2b41fc843fe1ec3ee6b87` `Assets/Scripts/RitualFirstBowPreview.cs`
- -R `4c95160d86f2f49548f570dd2c71f701` `Assets/Scripts/RitualGreetingPreview.cs`
- -R `6b7a01ed248ac4e69be746c474701b48` `Assets/Scripts/RitualHostMealPreview.cs`
- -R `4ba9d20db2fb84971979495315bca284` `Assets/Scripts/RitualHostRigBindings.cs`
- -R `211cf5fa9b4a548de818cbcad179afc7` `Assets/Scripts/RitualMealResponse.cs`
- -R `73f133cc6d83d4ee1ad078ef8d55fff0` `Assets/Scripts/RitualOpeningPreview.cs`
- -R `f242296535dc544e59bc35cc9a206156` `Assets/Scripts/RitualPropSet.cs`
- -R `14217ba86507f401a899edf1dea132e1` `Assets/Scripts/RitualSeatedAssist.cs`
- -R `1ac37b0395b5c4b43bed30760be86d0f` `Assets/Scripts/RitualSecondBowPreview.cs`
- -R `322f22551f9464f84850d972dca97ad6` `Assets/Scripts/RitualSpaceBindings.cs`
- -R `d0c91969335e14184a0ebf93b4011d3f` `Assets/Scripts/RitualThirdBowPreview.cs`
- -R `3a17df66c33d8480d8804e438937e57c` `Assets/Scripts/RitualWashPreview.cs`
- C- `9da7469a43c9d9241bb79ffd766a9403` `Assets/Scripts/SelectPanel.cs`
- -R `a24324944f6f28c44b42a937ce988021` `Assets/Scripts/Step/GrabItem.cs`
- -R `917ab58d89ae7d94296b95119d42e683` `Assets/Scripts/Step/State_1.cs`
- -R `b6af0ca5e68e58f468bce3bcfec77aaa` `Assets/Scripts/Step/State_2.cs`
- -R `b5ca7ca7a0639644bb16929e2a99bd72` `Assets/Scripts/Step/State_3.cs`
- -R `e7a299e02e0eb4c47b91c36e26e4898d` `Assets/Scripts/Step/State_4.cs`
- -R `68e5537004ac4824f88a693a8e0e292a` `Assets/Scripts/Step/State_5.cs`
- -R `98a018775fa2efc4e955a2443846fce8` `Assets/Scripts/Step/State_6.cs`
- -R `a8e6a5b0a0edd48cb98f8ef6718628e5` `Assets/Scripts/Step/State_Conversation.cs`
- -R `be700d7c4b1d03f41838ca49dee08742` `Assets/Scripts/Step/StepController.cs`
- -R `4d10226814e9949479a7d3b2bb8a7c20` `Assets/Scripts/StepAffirmPanel.cs`
- -R `1765d50cce1360b4a9c41f350db45080` `Assets/Scripts/Tools/PublicAtribuite.cs`
- -R `2d7dd060ebe614998b4548354f9358ef` `Assets/Scripts/XRSeatAlignmentDebugger.cs`
- -r `09b1339f0f1cc41778ee5956a926d2e1` `Assets/Shaders/VRitual_BiRP_Water.shader`
- c- `e3265ab4bf004d28a9537516768c1c75` `Assets/TextMesh Pro/Fonts/LiberationSans.ttf`
- c- `2e498d1c8094910479dc3e1b768306a4` `Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF - Fallback.asset`
- C- `8f586378b4e144a9851e7b34d9b748ee` `Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset`
- c- `fe393ace9b354375a9cb14cdbbc28be4` `Assets/TextMesh Pro/Shaders/TMP_SDF-Mobile.shader`
- -r `68e6db2ebdc24f95958faec2be5558d6` `Assets/TextMesh Pro/Shaders/TMP_SDF.shader`
- C- `5e0889a560b05b649875897194380b43` `Assets/UI/Male.png`
- C- `2961077abc228474b8fff9eebea6712e` `Assets/UI/Woman.png`
- CR `02819b6cab9314d7cbd2024f9a5dd7f5` `Assets/albatross/Refined/AlbatrossMan_Refined.fbx`
- CR `8762d0f9472714f769985656efcdb065` `Assets/albatross/Refined/AlbatrossWoman_Refined.fbx`
- cr `1cd201af3cecf40bf90130ab8454b470` `Assets/albatross/Refined/Materials_v3/AlbatrossMan_Eyes_v3.mat`
- cr `a26328230289f480a9b858b7efd71d86` `Assets/albatross/Refined/Materials_v3/AlbatrossWoman_Eyes_v3.mat`
- cr `868c45e80b2fa4e18903ed5c150e177a` `Assets/albatross/Refined/Materials_v3/Man_BodySkin_v3.mat`
- cr `66aa5678c598846bd8b64a1121a6c230` `Assets/albatross/Refined/Materials_v3/Man_Brows_v3.mat`
- cr `19e0bbbf0dcb74f5d8262a7fe99abdc9` `Assets/albatross/Refined/Materials_v3/Man_Drape_v3.mat`
- cr `e4b1db8cfd854450485c1738109c3732` `Assets/albatross/Refined/Materials_v3/Man_Hair_v3.mat`
- cr `1f96d5e40e5544671a9958115c4471cb` `Assets/albatross/Refined/Materials_v3/Man_HeadSkin_v3.mat`
- cr `5a8262092a8774908bf3bd6f75cde97d` `Assets/albatross/Refined/Materials_v3/Man_Pants_v3.mat`
- cr `5edf098ade1754524ac94712a22da283` `Assets/albatross/Refined/Materials_v3/Man_Robe_v3.mat`
- cr `69c499a5b82d44715bd52238c7b0f1b8` `Assets/albatross/Refined/Materials_v3/Woman_Drape_v3.mat`
- cr `c230891c04fe24373b198693eb6f9e41` `Assets/albatross/Refined/Materials_v3/Woman_HairStrand_v3.mat`
- cr `919c3db303e644a288cf5927351af062` `Assets/albatross/Refined/Materials_v3/Woman_Hair_v3.mat`
- cr `27a233c61685f47b5bfaab8e024f7dbd` `Assets/albatross/Refined/Materials_v3/Woman_Pants_v3.mat`
- cr `70aa39ccf623d417ba1f711cbd35a8eb` `Assets/albatross/Refined/Materials_v3/Woman_Robe_v3.mat`
- cr `85777d5dfc69944fea55130d861ef894` `Assets/albatross/Refined/Materials_v3/Woman_Skin_v3.mat`
- cr `c3c3219ec1c734f3e854e8d7f561cf57` `Assets/albatross/Refined/Textures/eye_man_v2.png`
- cr `d4817eeafb18e406085d5290404822c5` `Assets/albatross/Refined/Textures/eye_woman_v2.png`
- cr `d7dee078872a1457085d602f22be5645` `Assets/albatross/Refined/Textures/man_drape_v3_albedo.png`
- cr `b22431656683744dd96d2a1de765f33c` `Assets/albatross/Refined/Textures/man_hair_v3_albedo.png`
- cr `779a0d3fa30704e1a9f42c65186a33a1` `Assets/albatross/Refined/Textures/man_head_v3_albedo.png`
- cr `53285512903a84c1ab5d1d7aa5a4a769` `Assets/albatross/Refined/Textures/robe_diffuse.jpg`
- cr `1c52619562f334359ab6672e395fafee` `Assets/albatross/Refined/Textures/robe_normal.jpg`
- cr `d77f01491c92742228f8d1338281aff5` `Assets/albatross/Refined/Textures/scalp_normal.png`
- cr `41e5bbdc0768a4a73b5312b022932207` `Assets/albatross/Refined/Textures/woman_bod_v3_albedo.png`
- cr `b24c0c71494644cdda05134e248e061e` `Assets/albatross/Refined/Textures/woman_drape_v3_albedo.png`
- cr `de675f32fa935436e82713d1d52cee52` `Assets/albatross/Refined/Textures/woman_hair_v3_albedo.png`
- -R `7b1aae482b9edc5498e4f01ba4a3e99e` `Assets/albatross/albatrossWoman.fbx`
- -R `3957323b6909ce646be25d612fb9c885` `Assets/albatross/unisex-walking.fbx`
- cr `46674a79bc7f60445bec7b7f685b208c` `Assets/new/Cody Dreams/Low Poly Stylized Nature/Prefabs/Nature/Effects/Fire.prefab`
- cR `a27daddb8b260e041bebf75d6adcbf67` `Assets/new/Cody Dreams/Low Poly Stylized Nature/Prefabs/Nature/Effects/Firefiles.prefab`
- -r `3bd52d67f952574429962f31dfcaf490` `Assets/new/Cody Dreams/Low Poly Stylized Nature/Textures/Water Normal.png`
- -R `4a73554ed299d0646ba8fd9d386146b6` `Assets/new/HangingPlantsVolumeFive/Materials/Plants/BlossomSingle.mat`
- -R `cc929b941f26d6d409f27107c2374adc` `Assets/new/HangingPlantsVolumeFive/Materials/Plants/StemBranch.mat`
- -R `284df18265a1f4a4b8d211b6f7d28785` `Assets/new/HangingPlantsVolumeFive/Materials/Plants/tree_birch_leaf_summer.mat`
- -r `855dc15774547a149899eb3917ea232a` `Assets/new/HangingPlantsVolumeFive/Materials/SceneProps/Anchors.mat`
- -r `d0c72daaa71497d499d9313b3e9040e7` `Assets/new/HangingPlantsVolumeFive/Materials/SceneProps/GOLDFOIL.mat`
- -r `75716c9070c9cc54c80b18e3c0ac9dfe` `Assets/new/HangingPlantsVolumeFive/Materials/SceneProps/GlassTexture.mat`
- -r `93f575c6af9024e47b4473089c7c72a7` `Assets/new/HangingPlantsVolumeFive/Materials/SceneProps/material85.mat`
- -r `3368f0f6a3fd73d4fa1295f717a1d39d` `Assets/new/HangingPlantsVolumeFive/Materials/Textures/Anchors.png`
- -r `22b1df2f21b24cb49b17126826c71830` `Assets/new/HangingPlantsVolumeFive/Materials/Textures/BlossomSingle.png`
- -r `28e34fe15ff33c1409e96d907535ed86` `Assets/new/HangingPlantsVolumeFive/Materials/Textures/Floor04.png`
- -r `ba2d5e56c0581424ca384794353851e8` `Assets/new/HangingPlantsVolumeFive/Materials/Textures/GOLDFOIL.png`
- -r `6d57e5c59854b404a94484467ec6e7e1` `Assets/new/HangingPlantsVolumeFive/Materials/Textures/glass_64PNG.png`
- -r `fc0fe5f72ca1c284eb1f65d9ff4edbab` `Assets/new/HangingPlantsVolumeFive/Materials/Textures/texture8.png`
- -r `af59c775f94f22041a84fdca561863ee` `Assets/new/HangingPlantsVolumeFive/Materials/Textures/tree_birch_leaf_summer.png`
- -r `0fae1c71fe318c546bd3be21fe49cc4d` `Assets/new/HangingPlantsVolumeFive/Mesh/Plants/BotanicalGardenJar01a.fbx`
- -r `693946e600452f64ab233a512618dcf0` `Assets/new/HangingPlantsVolumeFive/Mesh/Plants/BotanicalGardenJar01b.fbx`
- -r `2d86b5442b752794b81ee1c63b3a7f17` `Assets/new/HangingPlantsVolumeFive/Mesh/Plants/BotanicalGardenJar01c.fbx`
- -r `d5d9c5e506cc12a478fc0a30d4e023d0` `Assets/new/HangingPlantsVolumeFive/Mesh/Plants/BotanicalGardenJar01d.fbx`
- -r `074b7384e8045f949b9e4b1df570b07b` `Assets/new/HangingPlantsVolumeFive/Mesh/Plants/BotanicalGardenJar01e.fbx`
- -R `6a994d127f73e884b8f66ed0300a8cae` `Assets/new/HangingPlantsVolumeFive/Mesh/Plants/BotanicalGardenJar01f.fbx`
- -R `fe1ee8d7ead77a64b8d54fd110d1e32c` `Assets/new/HangingPlantsVolumeFive/Mesh/Plants/BotanicalGardenJar01g.fbx`
- -r `403ecf2bb13a8de4baa3665bb51d916e` `Assets/new/HangingPlantsVolumeFive/Mesh/SceneProps/BotanicalGardenJar01.fbx`
- -R `e14694a188473e648997c2d2dde8eef3` `Assets/new/HangingPlantsVolumeFive/Prefabs/BotanicalGardenJar01 (3).prefab`
- -r `b25f06fc722393544814c32a7c0296a3` `Assets/new/Idyllic Fantasy Nature/Animations/Butterfly_Path_02.controller`
- -r `93ef7b452196aaa4d8bfa0e0659e3138` `Assets/new/Idyllic Fantasy Nature/Animations/Butterfly_Path_03.controller`
- -r `1445bc8c6fb0e024689244ac788d2006` `Assets/new/Idyllic Fantasy Nature/Materials/Butterfly/Butterfly_Body.mat`
- -r `2e38290bc1de8654b915eb50b8d9688d` `Assets/new/Idyllic Fantasy Nature/Materials/Butterfly/Butterfly_Wings_02.mat`
- -r `1c2300e487e6d0743812edf012afde27` `Assets/new/Idyllic Fantasy Nature/Materials/Butterfly/Butterfly_Wings_03.mat`
- cr `cef103c3c4d4f3c48bac1eff7d881a62` `Assets/new/Idyllic Fantasy Nature/Materials/Flowers/Flower.mat`
- cr `a803901a8f304c745aaafbe0260beaed` `Assets/new/Idyllic Fantasy Nature/Materials/Flowers/FlowerMeadow.mat`
- -r `76ef7e3a05c197a4ca75eadeb25e8c48` `Assets/new/Idyllic Fantasy Nature/Materials/Grass/Grass_01.mat`
- -r `10483612dc26c1041b3d6687bd972505` `Assets/new/Idyllic Fantasy Nature/Materials/Grass/Grass_02.mat`
- cr `e85669880144e1f4ab0ee9d8a4abce6a` `Assets/new/Idyllic Fantasy Nature/Materials/Grass/Grass_03.mat`
- -r `b0a00d378697b584391c424d0ecf58ac` `Assets/new/Idyllic Fantasy Nature/Materials/Rocks/Cliff.mat`
- -r `a39f3ba40e70f274882a8800f41a3035` `Assets/new/Idyllic Fantasy Nature/Materials/Rocks/Stone_Big_01.mat`
- -r `b5856b150e06d9c41a9c6e3a6988e7d3` `Assets/new/Idyllic Fantasy Nature/Materials/Rocks/Stone_Big_02.mat`
- -r `ce21bf5bc5bebd94d8ee450716aac08f` `Assets/new/Idyllic Fantasy Nature/Materials/Rocks/Stone_Big_03.mat`
- -r `f3d708e1dbacd3246b4f953b99d23f0b` `Assets/new/Idyllic Fantasy Nature/Materials/Rocks/Stone_Medium_01.mat`
- -r `449715d2a0c78564c8c1a1767f305f7e` `Assets/new/Idyllic Fantasy Nature/Materials/Rocks/Stone_Medium_02.mat`
- -r `c54126f734b228244956af3a67a6f8f7` `Assets/new/Idyllic Fantasy Nature/Materials/Rocks/Stone_Medium_03.mat`
- -r `18fcf51a9ce28ac43bbcf1c40e8b314f` `Assets/new/Idyllic Fantasy Nature/Materials/Trees/Fir_Bark.mat`
- -r `0200ed8b82506f647a0cf289a244b119` `Assets/new/Idyllic Fantasy Nature/Materials/Trees/Fir_Branch.mat`
- cr `333733ceb992ddb448188a2f476222e8` `Assets/new/Idyllic Fantasy Nature/Materials/Trees/Tree_Bark.mat`
- cr `1a2776aad3b57804994baf2fcd717291` `Assets/new/Idyllic Fantasy Nature/Materials/Trees/Tree_Bark_02.mat`
- cr `af0497010901f254a9fe6230f5a174a4` `Assets/new/Idyllic Fantasy Nature/Materials/Trees/Willow_Branch_Blue.mat`
- cr `6baca70dc3434ed41acb5be62febe897` `Assets/new/Idyllic Fantasy Nature/Materials/Trees/Willow_Branch_Green.mat`
- cr `8609a57ab3cc6964da7080bd8f65fa29` `Assets/new/Idyllic Fantasy Nature/Materials/Trees/Willow_Branch_Pink.mat`
- cr `e37878cc1ec405d4da01f8fab6fac40f` `Assets/new/Idyllic Fantasy Nature/Materials/Trees/Willow_Branch_Purple.mat`
- -r `7da7c3a003bf2d949bac1d4b7b1663f1` `Assets/new/Idyllic Fantasy Nature/Materials/Waterplants/Cattail.mat`
- -r `6136d910f509c19498acbd79c1b5e724` `Assets/new/Idyllic Fantasy Nature/Materials/Waterplants/LilyPad.mat`
- -r `ebe13fef39580c64ab6982b5ad6d781c` `Assets/new/Idyllic Fantasy Nature/Materials/Waterplants/Waterlily.mat`
- -r `05841633944d5bf4ea37cf6fc048e3f9` `Assets/new/Idyllic Fantasy Nature/Materials/Waterplants/Waterlily_Bottom.mat`
- -r `cd05cddec3f3cc34598bb5e2bf9fc218` `Assets/new/Idyllic Fantasy Nature/Models/Butterfly/Butterfly.fbx`
- -r `e5254615676f2c84985548e5762a73de` `Assets/new/Idyllic Fantasy Nature/Models/Flowers/FlowerMeadow_Blue.fbx`
- cr `39d38145bce3ee94783446c7135451e5` `Assets/new/Idyllic Fantasy Nature/Models/Flowers/FlowerMeadow_Orange.fbx`
- -r `b00a06c9fea368a4c8f690e5bc7d9637` `Assets/new/Idyllic Fantasy Nature/Models/Flowers/FlowerMeadow_RedPurple.fbx`
- cr `96b09d329ea31f048b2abe19056f7802` `Assets/new/Idyllic Fantasy Nature/Models/Flowers/Flower_Blue_01.fbx`
- cr `21dce519978f449458e3b9bf24b85cc7` `Assets/new/Idyllic Fantasy Nature/Models/Flowers/Flower_Blue_02.fbx`
- -r `ee9c0814d692eeb44a9ba17875d29d89` `Assets/new/Idyllic Fantasy Nature/Models/Flowers/Flower_Orange.fbx`
- cr `2531962c0af5c954fb2b6f7f7a89edc6` `Assets/new/Idyllic Fantasy Nature/Models/Flowers/Flower_Pink.fbx`
- -r `8ea92d7956df4f5418abaa187c5edca2` `Assets/new/Idyllic Fantasy Nature/Models/Flowers/Flower_Purple.fbx`
- -r `194ee513840487748a4d9bbef3082cac` `Assets/new/Idyllic Fantasy Nature/Models/Flowers/Flower_Red.fbx`
- -r `b514ba2c5da256744b145cb002d2a6bd` `Assets/new/Idyllic Fantasy Nature/Models/Flowers/Flower_White.fbx`
- -r `9f26305d9e9ccd24a8c00db6b3505fc1` `Assets/new/Idyllic Fantasy Nature/Models/Flowers/Flower_Yellow.fbx`
- -r `c0ace43fe4e2a8444a42fd4a116edb43` `Assets/new/Idyllic Fantasy Nature/Models/Flowers/Flower_YellowRed.fbx`
- cr `a8a66a89963935b4e966c8e617de4cb3` `Assets/new/Idyllic Fantasy Nature/Models/Grass/Grass.fbx`
- -r `188399d292f9b9f4eaf483238be7bc14` `Assets/new/Idyllic Fantasy Nature/Models/Rocks/Cliff_05.fbx`
- -r `da8409f9a46275c4ea0dc7f0dd8644ae` `Assets/new/Idyllic Fantasy Nature/Models/Rocks/Stone_Big_01.fbx`
- -r `330abbb821c16ca4780f204c3480eb50` `Assets/new/Idyllic Fantasy Nature/Models/Rocks/Stone_Big_02.fbx`
- -r `1c5b9549091d5e046b453d5d53e58589` `Assets/new/Idyllic Fantasy Nature/Models/Rocks/Stone_Big_03.fbx`
- -r `7c67ea0891674cd408ecd0254eaabf16` `Assets/new/Idyllic Fantasy Nature/Models/Rocks/Stone_Medium_01.fbx`
- -r `f9ec1ea112537054ea006c9fdbd375f4` `Assets/new/Idyllic Fantasy Nature/Models/Rocks/Stone_Medium_02.fbx`
- -r `9ec7226a24d35c64695910655ed7ef26` `Assets/new/Idyllic Fantasy Nature/Models/Rocks/Stone_Medium_03.fbx`
- -r `c53171523a0afe34b89cebcae1c10877` `Assets/new/Idyllic Fantasy Nature/Models/Trees/Fir_01.fbx`
- -r `e69a9a32a2b02e34999c84bfcb9d1ea9` `Assets/new/Idyllic Fantasy Nature/Models/Trees/Fir_03.fbx`
- -r `5229ad4b4db606e42b9644072ac098d8` `Assets/new/Idyllic Fantasy Nature/Models/Trees/Fir_05.fbx`
- cr `a95a6195a5c9f094a8e6c9be8110396d` `Assets/new/Idyllic Fantasy Nature/Models/Trees/WillowTree_01.fbx`
- -r `3f0f70bcce5b7de4186eda5f485bb9e1` `Assets/new/Idyllic Fantasy Nature/Models/Trees/WillowTree_02.fbx`
- -r `a160378458d67c54188339ada176c110` `Assets/new/Idyllic Fantasy Nature/Models/Trees/WillowTree_03.fbx`
- -r `0a01ad30d84d5fd48958192c72e2b96c` `Assets/new/Idyllic Fantasy Nature/Models/Trees/WillowTree_04.fbx`
- cr `290c1de21dde0be42ad0fee255ef8a88` `Assets/new/Idyllic Fantasy Nature/Models/Trees/WillowTree_05.fbx`
- -r `7ee5afc1e95b2da4bb8f2c7bab67f481` `Assets/new/Idyllic Fantasy Nature/Models/Waterplants/Cattail_01.fbx`
- -r `e8a55e4dd6b83c3438a0643b65c74d18` `Assets/new/Idyllic Fantasy Nature/Models/Waterplants/LilyPads_01.fbx`
- -r `88c5073c445b5dc4287c0c2918f543ce` `Assets/new/Idyllic Fantasy Nature/Models/Waterplants/Waterlily_01.fbx`
- -r `72620cd22f5939848805d58f48b883d3` `Assets/new/Idyllic Fantasy Nature/Models/Waterplants/Waterlily_02.fbx`
- -R `4690936875b5bea46ba0689fdd3bedac` `Assets/new/Idyllic Fantasy Nature/Prefabs/Cattail_01.prefab`
- -R `7df3af01473dd7841ae339df250b9cd8` `Assets/new/Idyllic Fantasy Nature/Prefabs/Cliff_05.prefab`
- -R `b58e673bb8fe1a34ca92d7a89efc1470` `Assets/new/Idyllic Fantasy Nature/Prefabs/Code Related/Butterfly_02.prefab`
- -R `44616610751b01b47bc32e329c7f6c2a` `Assets/new/Idyllic Fantasy Nature/Prefabs/Code Related/Butterfly_03.prefab`
- -R `4aa7a928cc83c7d49819fe52f53ec261` `Assets/new/Idyllic Fantasy Nature/Prefabs/Fir_01.prefab`
- -R `a5e5ef299cff96b43a90c8cfe59e376b` `Assets/new/Idyllic Fantasy Nature/Prefabs/Fir_03.prefab`
- -R `ea4b22d3800ce0b46b7304dfd8f7ac78` `Assets/new/Idyllic Fantasy Nature/Prefabs/Fir_05.prefab`
- -R `eafd13021a73e9140961c184aa34fa00` `Assets/new/Idyllic Fantasy Nature/Prefabs/FlowerMeadow_Blue.prefab`
- cr `b00dca55598cb7d4a9317537cb0551f4` `Assets/new/Idyllic Fantasy Nature/Prefabs/FlowerMeadow_Orange.prefab`
- -R `9271bb9f2906db34baeb4f659e22c8d3` `Assets/new/Idyllic Fantasy Nature/Prefabs/FlowerMeadow_RedPurple.prefab`
- cR `eae282ced33b74140b668fb902af6d44` `Assets/new/Idyllic Fantasy Nature/Prefabs/Flower_Blue_01.prefab`
- cR `a22de254fda32184784881cbf3b484e1` `Assets/new/Idyllic Fantasy Nature/Prefabs/Flower_Blue_02.prefab`
- -R `de0f9463ada7f44488e1849fdf5e1ef8` `Assets/new/Idyllic Fantasy Nature/Prefabs/Flower_Orange.prefab`
- cR `3f69ce91617ada5408f4e710ccb230eb` `Assets/new/Idyllic Fantasy Nature/Prefabs/Flower_Pink.prefab`
- -R `be88ccc41855af94c9a8e89f1658ddf9` `Assets/new/Idyllic Fantasy Nature/Prefabs/Flower_Purple.prefab`
- -R `c91f6136c646d894b86e255f5327a7ce` `Assets/new/Idyllic Fantasy Nature/Prefabs/Flower_Red.prefab`
- -R `8c7bc13b48e07624cbeab19070eac416` `Assets/new/Idyllic Fantasy Nature/Prefabs/Flower_White.prefab`
- -R `6cbc1a6123e1a5f42b589f21ac531d94` `Assets/new/Idyllic Fantasy Nature/Prefabs/Flower_Yellow.prefab`
- -R `2e5167dccc642314c842bf62085fdd7f` `Assets/new/Idyllic Fantasy Nature/Prefabs/Flower_YellowRed.prefab`
- -R `954b7a467a8ef9341bd209a76d738cb9` `Assets/new/Idyllic Fantasy Nature/Prefabs/Grass_01.prefab`
- cR `28e7215f7f3d4af479961532235129be` `Assets/new/Idyllic Fantasy Nature/Prefabs/Grass_02.prefab`
- -R `af43153991420fe4fac16a0543fd9e2d` `Assets/new/Idyllic Fantasy Nature/Prefabs/Grass_03.prefab`
- -R `7a6c70703c526a444a46d605cdb2df95` `Assets/new/Idyllic Fantasy Nature/Prefabs/LilyPads_01.prefab`
- -r `78f4fda6b7fccb646bf8ac8de2537205` `Assets/new/Idyllic Fantasy Nature/Prefabs/Stone_Big_01.prefab`
- -r `fda1d90552c23d54093acc5a44c8067a` `Assets/new/Idyllic Fantasy Nature/Prefabs/Stone_Big_02.prefab`
- -r `532217a856dbab64ab8d9bdb743876dc` `Assets/new/Idyllic Fantasy Nature/Prefabs/Stone_Big_03.prefab`
- -r `e39885b587dd8e2438efc0dcb990777a` `Assets/new/Idyllic Fantasy Nature/Prefabs/Stone_Medium_01.prefab`
- -r `47490ed8bcdce3f4382f5555146d49a5` `Assets/new/Idyllic Fantasy Nature/Prefabs/Stone_Medium_02.prefab`
- -R `c189ce17a14e05443809b879e3fe6c30` `Assets/new/Idyllic Fantasy Nature/Prefabs/Stone_Medium_03.prefab`
- -R `fd48fa88773e85c4eb7a499bc2e4226b` `Assets/new/Idyllic Fantasy Nature/Prefabs/Stones_03.prefab`
- -R `a81a0fe017bf8a944a5540d5d1d5f200` `Assets/new/Idyllic Fantasy Nature/Prefabs/Waterlily_01.prefab`
- -R `fa84a38b82cd6f94ea00bd70b2af5992` `Assets/new/Idyllic Fantasy Nature/Prefabs/Waterlily_02.prefab`
- cr `107cac4590a2a764daf1cbcf0a7e7daf` `Assets/new/Idyllic Fantasy Nature/Prefabs/WillowTree_01_Blue.prefab`
- cr `558b79c01c25d53428c6c3656b89375f` `Assets/new/Idyllic Fantasy Nature/Prefabs/WillowTree_01_Green.prefab`
- -R `cf4ab81a9ba01734fa5a7945c05d0c7d` `Assets/new/Idyllic Fantasy Nature/Prefabs/WillowTree_02_Green.prefab`
- -R `b0695c356c279e845abdba6c9f5676b9` `Assets/new/Idyllic Fantasy Nature/Prefabs/WillowTree_02_Pink.prefab`
- -R `e6ad2a80893d15548b36e714dfe58447` `Assets/new/Idyllic Fantasy Nature/Prefabs/WillowTree_03_Purple.prefab`
- -R `6ec2816b271f90945b1ac48dcb242f7d` `Assets/new/Idyllic Fantasy Nature/Prefabs/WillowTree_04_Green.prefab`
- -R `357fbdb8cd9c6264688e6f54e3bc7874` `Assets/new/Idyllic Fantasy Nature/Prefabs/WillowTree_05_Blue.prefab`
- cR `ce74ed55b452af54a8844b0ae8b24aa2` `Assets/new/Idyllic Fantasy Nature/Prefabs/WillowTree_05_Pink.prefab`
- cR `8c4cc3103abb4a648a0a400ea79ea752` `Assets/new/Idyllic Fantasy Nature/Prefabs/WillowTree_05_Purple.prefab`
- -r `7b2d1c42e3127af4085a6e78ce29e663` `Assets/new/Idyllic Fantasy Nature/Scripts/ButterflySpawn.cs`
- cr `3230f6c5d09dd114c82b2287fcc7e15b` `Assets/new/Idyllic Fantasy Nature/Shader/Vegetation.shadergraph`
- -r `f438e7acc455dc140ad288cc89017d86` `Assets/new/Idyllic Fantasy Nature/Textures/Butterfly/Butterfly_Wing_Albedo.png`
- -r `325a105e04967ea42925945935e7aa6f` `Assets/new/Idyllic Fantasy Nature/Textures/Cliff/Cliff_Albedo.png`
- -r `6a898f57b56b0f84ea45006ffbac097a` `Assets/new/Idyllic Fantasy Nature/Textures/Cliff/Cliff_Normal.png`
- cr `866455fa47d07a04ebbd60a4c75bf6d1` `Assets/new/Idyllic Fantasy Nature/Textures/Flowers/Flower.png`
- cr `9d61ab2d1e6ced44994c681e8f16f782` `Assets/new/Idyllic Fantasy Nature/Textures/Flowers/FlowerMeadow.png`
- cr `1fc3f8be4baf4ac48b10d918759e45a2` `Assets/new/Idyllic Fantasy Nature/Textures/Grass/Grass_01.png`
- -r `caa550437d58b4d4b97164adaae954f1` `Assets/new/Idyllic Fantasy Nature/Textures/Grass/Grass_02.png`
- cr `add9db1e4f4dd694ca64187a4da5d757` `Assets/new/Idyllic Fantasy Nature/Textures/Grass/Grass_03.png`
- cr `f376cc266817dee4da6304ba5d61d808` `Assets/new/Idyllic Fantasy Nature/Textures/Moss/Moss_Albedo.png`
- cr `0f0fac1c900a11549b62bc8a6cae262a` `Assets/new/Idyllic Fantasy Nature/Textures/Moss/Moss_Mask.png`
- cr `fbbd995df5b957648be34444c365cbd7` `Assets/new/Idyllic Fantasy Nature/Textures/Moss/Moss_Normal.png`
- -r `0db96fe90949505409d1c2ebf04e03ce` `Assets/new/Idyllic Fantasy Nature/Textures/Rocks/Rock_Medium_01_Albedo.png`
- -r `32383be6727641f4db03f0677e5b16f1` `Assets/new/Idyllic Fantasy Nature/Textures/Rocks/Rock_Medium_01_Normal.png`
- -r `658d1d7322e12c547b9c282bc6403bc6` `Assets/new/Idyllic Fantasy Nature/Textures/Stones/Stone_Big_01_Albedo.png`
- -r `70066bceb1a5fd4489472041ae42844c` `Assets/new/Idyllic Fantasy Nature/Textures/Stones/Stone_Big_01_Normal.png`
- -r `39a8f85c6b80fbe47a930cca19092c5d` `Assets/new/Idyllic Fantasy Nature/Textures/Stones/Stone_Big_02_Albedo.png`
- -r `f300c4eb2abeadc42a53845f7059b07c` `Assets/new/Idyllic Fantasy Nature/Textures/Stones/Stone_Big_02_Normal.png`
- -r `93d7e15ada5c2ab42a8a1fb900b6a907` `Assets/new/Idyllic Fantasy Nature/Textures/Stones/Stone_Big_03_Albedo.png`
- -r `7aa56272b92e9b748b1213c7c3be2117` `Assets/new/Idyllic Fantasy Nature/Textures/Stones/Stone_Big_03_Normal.png`
- -r `2e332a74d38042942ae78cf3fb1d6328` `Assets/new/Idyllic Fantasy Nature/Textures/Stones/Stone_Medium_01_Albedo.png`
- -r `eecb10020653a37489a22dbcf5f75daf` `Assets/new/Idyllic Fantasy Nature/Textures/Stones/Stone_Medium_01_Normal.png`
- -r `d135ea72904071144ac45b598675c877` `Assets/new/Idyllic Fantasy Nature/Textures/Stones/Stone_Medium_02_Albedo.png`
- -r `f759a1507fd184a43bcab04ad824be83` `Assets/new/Idyllic Fantasy Nature/Textures/Stones/Stone_Medium_02_Normal.png`
- -r `5fade10842ee66c4292e97d1134b6f86` `Assets/new/Idyllic Fantasy Nature/Textures/Stones/Stone_Medium_03_Albedo.png`
- -r `66f8b2fd86ea40a4eb100b84b3bde472` `Assets/new/Idyllic Fantasy Nature/Textures/Stones/Stone_Medium_03_Normal.png`
- cr `17a37cd0101440044ba0b3e55a1ae61e` `Assets/new/Idyllic Fantasy Nature/Textures/Trees/Bark_Albedo.png`
- cr `2affd080f0247a2409435d9bde482780` `Assets/new/Idyllic Fantasy Nature/Textures/Trees/Bark_Normal.png`
- -r `e70f453e05929c34096a618972d8b53a` `Assets/new/Idyllic Fantasy Nature/Textures/Trees/Fir_Branch.png`
- cr `594d72797cf45384b9bdf93a388cdf98` `Assets/new/Idyllic Fantasy Nature/Textures/Trees/WillowTree_Branch.png`
- -r `9341cd24532a143429e0743f2de77588` `Assets/new/Idyllic Fantasy Nature/Textures/Waterplants/Cattail_Albedo.png`
- -r `a9d6ce204e6dd494eb94cc00a7ef56f8` `Assets/new/Idyllic Fantasy Nature/Textures/Waterplants/LilyPad_Albedo.png`
- -r `d96192ef368cb5248a7c6bbbfd3e3f2f` `Assets/new/Idyllic Fantasy Nature/Textures/Waterplants/Waterlily_Bottom_Albedo.png`
- -r `f558d6e8c61fd7244ad2e6322c9505a4` `Assets/new/Idyllic Fantasy Nature/Textures/Waterplants/Waterlily_Leaf.png`
- -r `19443322d7eb5c1428de0721999a6208` `Assets/new/Material/Shader Graphs_ripple.mat`
- -R `8156ca1a522a44b4fbe7c14ec4656096` `Assets/new/Material/ripple 1.renderTexture`
- -R `f6d0ff551a0da0840995a37a005b817b` `Assets/new/Material/ripple.renderTexture`
- -r `715a92634aaea32418d3699be4cf258f` `Assets/new/Material/ripple.shadergraph`
- cR `87a8834424f2a624ebad00af14d51f60` `Assets/new/Material/sand.mat`
- cr `ae7494b3c93f3274f9fc05772d5ff180` `Assets/new/Material/sand.shadergraph`
- cr `f126268d4076df340b65f92af54bf817` `Assets/new/Material/textures/KB3D_SOL_AncientBoulderRubble_basecolor.png`
- cr `710342d6731ef934cbe4db7e3bc88e46` `Assets/new/Material/textures/KB3D_SOL_AncientBoulderRubble_normal.png`
- cr `3898d40060203d54c87ee3b3c8e97737` `Assets/new/Material/textures/KB3D_SOL_BrickworkAncientA_basecolor.png`
- cr `8e0f9f3ef2d6dc04090ee4a04e057428` `Assets/new/Material/textures/KB3D_SOL_BrickworkAncientA_normal.png`
- cr `99a8934186693764b920c1d091d925c6` `Assets/new/Material/textures/KB3D_SOL_BrickworkAncientBigFlat_basecolor.png`
- cr `0b34b186d66f5174d9c9b97784e73feb` `Assets/new/Material/textures/KB3D_SOL_BrickworkAncientBigFlat_normal.png`
- -r `c87c925adf88bc1429c7d0d8948793b7` `Assets/new/Material/textures/KB3D_SOL_MurkyWater_basecolor.png`
- -r `0c752aff7de333e43879caeb4e58aea2` `Assets/new/Material/textures/KB3D_SOL_MurkyWater_normal.png`
- cr `e72733f31207c6148ac32375f285368a` `Assets/new/Material/textures/KB3D_SOL_TrimAncientDecorDetails_basecolor.png`
- cr `ae82f16e371982e478c5c5b1ebb30314` `Assets/new/Material/textures/KB3D_SOL_TrimAncientDecorDetails_emissive.png`
- cr `a83068a99cab883449293a35d82564a8` `Assets/new/Material/textures/KB3D_SOL_TrimAncientDecorDetails_normal.png`
- -r `412fb738f951336418e6f227479a905b` `Assets/new/Material/textures/KB3D_SOL_TrimStoneSideElementsAncientAqua_basecolor.png`
- -r `ce4f14e8f5ac818419e0922d1e1dbf2f` `Assets/new/Material/textures/KB3D_SOL_TrimStoneSideElementsAncientAqua_normal.png`
- cr `da8f3190b5966b3459b9c6afe3c20a49` `Assets/new/Material/textures/KB3D_SOL_TrimStoneSideElementsAncient_basecolor.png`
- cr `2be38a9dcae40e948850225c2f35515d` `Assets/new/Material/textures/KB3D_SOL_TrimStoneSideElementsAncient_normal.png`
- -r `84e2943e3de4d094999adc40a0c3d18e` `Assets/new/Material/textures/KB3D_SOL_WoodBrownWornA_basecolor.png`
- cR `4a9e2752f35cc784b9e3c9b0e6ef44a0` `Assets/new/Material/vfxs/fire.vfx`
- cR `3795cf6c9a4ff2c458bccac262a9ebd4` `Assets/new/Material/vfxs/smoke.vfx`
- -R `151523fbef4a0b144b91bc397685a325` `Assets/new/Material/water.mat`
- -r `5ed39cb6ca12f814595c81c5c9d86423` `Assets/new/Material/water.shadergraph`
- -R `66376f5c551f6f04e90af7c432d51ebb` `Assets/new/PolishedSurfaces/System_RockSet_Sample/Art/Materials/2. URP/3. Large/M_RockSet_01_Large_01_A_Sample.mat`
- -R `df00216da71bc064588695bcb9565093` `Assets/new/PolishedSurfaces/System_RockSet_Sample/Art/Materials/2. URP/3. Large/M_RockSet_01_Large_01_B_Sample.mat`
- -R `9e55c14634ce87f44b39d3e149d55f1c` `Assets/new/PolishedSurfaces/System_RockSet_Sample/Art/Materials/2. URP/3. Large/M_RockSet_01_Large_01_C_Sample.mat`
- -r `32c5ce8247e817a438d7243fe114bbb2` `Assets/new/PolishedSurfaces/System_RockSet_Sample/Art/Materials/2. URP/M_RockSet_01_Master_0_All_Sample.mat`
- -r `7a276f424eda7b942afb297abd65a439` `Assets/new/PolishedSurfaces/System_RockSet_Sample/Art/Materials/2. URP/M_RockSet_01_Master_3_Large_Sample.mat`
- -R `e1c816b17cdae2442b37a753dbb4f31c` `Assets/new/PolishedSurfaces/System_RockSet_Sample/Art/Meshes/3. Large/SM_Large_01_Sample.fbx`
- -R `6713423a5516d264da9e4967681ddeff` `Assets/new/PolishedSurfaces/System_RockSet_Sample/Art/Prefabs/3. Large/SM_Large_01_Sample.prefab`
- -r `098bf26bec931dc47a65e3058e956aa2` `Assets/new/PolishedSurfaces/System_RockSet_Sample/Art/Textures/3. Large/T_M_RockSet_01_Large_01_A_A.png`
- -r `6ae048ae4b0c25549b29ebf08cebdefc` `Assets/new/PolishedSurfaces/System_RockSet_Sample/Art/Textures/3. Large/T_M_RockSet_01_Large_01_A_A_1.png`
- -r `4409610a7cab2ac4fb4e09c16195490b` `Assets/new/PolishedSurfaces/System_RockSet_Sample/Art/Textures/3. Large/T_M_RockSet_01_Large_01_A_A_5.png`
- -r `408f860d0630b4743af60ced3b68d8bf` `Assets/new/PolishedSurfaces/System_RockSet_Sample/Art/Textures/3. Large/T_M_RockSet_01_Large_01_A_M.png`
- -r `7efb2beb56262d947a9ef5c341622625` `Assets/new/PolishedSurfaces/System_RockSet_Sample/Art/Textures/3. Large/T_M_RockSet_01_Large_01_A_M_3.png`
- -r `0e854e16a2dc36649aff3344376e5794` `Assets/new/PolishedSurfaces/System_RockSet_Sample/Art/Textures/3. Large/T_M_RockSet_01_Large_01_A_M_7.png`
- -r `c21efb4700a00a746bfdae0865f72b35` `Assets/new/PolishedSurfaces/System_RockSet_Sample/Art/Textures/3. Large/T_M_RockSet_01_Large_01_A_N.png`
- -r `099b0827cddd860419412aa01736e00b` `Assets/new/PolishedSurfaces/System_RockSet_Sample/Art/Textures/3. Large/T_M_RockSet_01_Large_01_A_N_2.png`
- -r `cc1b352834f555e479edc91585c87107` `Assets/new/PolishedSurfaces/System_RockSet_Sample/Art/Textures/3. Large/T_M_RockSet_01_Large_01_A_N_6.png`
- -r `7176211a1218f9140b81833491146154` `Assets/new/PolishedSurfaces/System_RockSet_Sample/Art/Textures/_Misc/T_StyleLock_01_A.png`
- -r `2ad0ecba3cf122d4cbb39c16223ae055` `Assets/new/PolishedSurfaces/System_RockSet_Sample/Art/Textures/_Misc/T_StyleLock_01_M.png`
- -r `6b226b94b9817b04cbdaab3b60346a43` `Assets/new/PolishedSurfaces/System_RockSet_Sample/Art/Textures/_Misc/T_StyleLock_01_N.png`
- cR `7ea0e0f1e37344a45818e8839e116435` `Assets/new/Prefabs/1.fbx`
- cR `659e73fdae9ff184890cddae40e512fa` `Assets/new/Prefabs/Materials/1-KB3D_SOL_AncientBoulderRubble.mat`
- cR `c130c209bdae85e40aa3249ecf440dad` `Assets/new/Prefabs/Materials/1-KB3D_SOL_BrickworkAncientA.mat`
- cR `e1a6c438cf0d9e84bb0a867e60ab9a68` `Assets/new/Prefabs/Materials/1-KB3D_SOL_BrickworkAncientBigFlat.mat`
- cR `1721a24e9d1c34d44b9f26b34ca772ae` `Assets/new/Prefabs/Materials/1-KB3D_SOL_TrimAncientDecorDetails.mat`
- cR `0cf590143a092464e8d6b5bdc8d41c58` `Assets/new/Prefabs/Materials/1-KB3D_SOL_TrimStoneSideElementsAncient.mat`
- -R `d25c83006f0f52045bdfb3d85851ea24` `Assets/new/Prefabs/Materials/1-KB3D_SOL_TrimStoneSideElementsAncientAqua.mat`
- -r `f4d66d1a08913cd4697c36f8e62875d8` `Assets/new/Prefabs/Materials/model.mat`
- -R `dc8c7cee2e87e1c4bbbbbaa665554ab3` `Assets/new/Prefabs/base.fbx`
- cR `1d7ca19d707221c4a89f09beb3a6ce7b` `Assets/new/Prefabs/fountaine.fbx`
- cr `aa51ba548986a3743bfae28ff7923a09` `Assets/new/Prefabs/lod.fbx`
- cR `55032a577bcdb1544867c1d1a5735c35` `Assets/new/Prefabs/portal2.fbx`
- CR `69110d699e20a184d9c00b0c30a21cb1` `Assets/new/Scenes/场景.prefab`

</details>

## 05 ｜ 会话 B 追加资产 · 2026-12-30

以下均在 BlenderAssets/Phase5_Polish 下。未导入。只把运行所需的贴图和声音交给庭院；JSON 是 Blender 姿势参考数据，预览图不导入。研究字段、判定、缺失值和测试样例见 [Telemetry_Spec.md](Telemetry_Spec.md)。

### Audio · 近场环境

[波形预览](../../BlenderAssets/Phase5_Polish/Audio/Courtyard_Audio_Preview.png)。原创程序合成，单声道 48 kHz PCM16。短音 LUFS 按末尾补 0.5 秒静音测量，仅作相对参考。

|文件|秒|采样峰值 dBFS|LUFS-I|位置 / 线性衰减起止|
|---|---:|---:|---:|---|
|Courtyard_Footstep_Stone_01.wav|0.41|−16.0|−37.8|左或右脚下 0.9–3.0 m|
|Courtyard_Footstep_Stone_02.wav|0.45|−17.0|−35.1|左或右脚下 0.9–3.0 m|
|Courtyard_Footstep_Stone_03.wav|0.39|−16.5|−34.7|左或右脚下 0.9–3.0 m|
|Courtyard_Footstep_Stone_04.wav|0.43|−17.2|−35.8|左或右脚下 0.9–3.0 m|
|Courtyard_BrazierFire_Loop.wav|24.00|−21.0|−45.5|左右火盆炭床中心 0.6–4.5 m|

- 脚跟、前掌二段石面短冲击与鞋底摩擦。ContinuousMove 实际水平行程每 0.62–0.72 m 一步，27 m 约 38–44 步。接地且有主动输入才累计，去掉转身、传送、追踪恢复和碰墙位移。四条打乱播放，跨轮不连重，左右交替，最短间隔 0.29 s。预加载 PCM，Spatial Blend 1、Doppler 0。
- 火盆采用周期低频气流与环形炭粒噼啪。首尾差 2 LSB，内部相邻差 P99 为 73 LSB。按 1,152,000 帧整段无交叉淡化循环。左右错开 0 / 9.7 s，Spatial Blend 1、Doppler 0，远处静音。语音、Click 或 Hum 时可再下压 3 dB。无交流含义的 Hiss 提示音。音量和接缝待头显复听。

### Textures · 目标星

[预览](../../BlenderAssets/Phase5_Polish/Textures/StarTarget_Preview.png) · StarTarget_Halo_Soft.png 为 512² RGBA 直通透明度，4×4 子采样，浅暖白。StarTarget_1_NE、StarTarget_2_SSW、StarTarget_3_ENE 各挂独立朝相机子面片，无碰撞、无投影、保留深度测试。Clamp、Bilinear/Trilinear、mip、保留 Alpha。推荐 SrcAlpha One；若用 One One，着色器先将 RGB 乘 Alpha 一次，否则会出现亮方块。

- 整张面片视角约 1.6°–2.2°，边长 = 2 × 距离 × tan(视角/2)，40 m 时约 1.12–1.54 m。先试 1.30 m。只突出当前可见目标，基础强度 0.55，0.16 Hz 正弦呼吸 ±5%，不改位置与判定角。
- 仅 SharedStar 成功时触发一次现有 LobbyStarFeedback.Pulse，独立 glow 子物体 0.70 s 平滑伸缩 1 → 1.18 → 1。呼吸只调亮度，避免与缩放争写。沿用 flash 开关，取消时复位，未回应不闪。

### Characters · 观星者同侧开放手掌

[原姿态与左右手对照](../../BlenderAssets/Phase5_Polish/Characters/Stargazer_OpenPalm_Preview.png)。Blender 5.3.1 使用 albatross/Refined/AlbatrossMan_Refined.fbx 与 Stargazer_Lying 第 15 帧旋转差重定向。使用原 67 骨架，不改角色、网格、骨名或 FBX。诊断材质，左右以角色自身为准。

- Stargazer_OpenPalm_Left.json 与 Stargazer_OpenPalm_Right.json 各 18 骨，含同侧 Arm、ForeArm、Hand 及五指各三节。Blender 骨骼局部 matrix_basis 四元数 WXYZ，reference × delta = hold。使用静置矩阵和同一参考帧重建后再重定向，勿按 Unity XYZW 原样套用。两份样例掌面法向在 Blender 世界约为 (±0.36, 0.48, 0.80)，左正右负，以掌根到中指和掌宽叉积估计。运行时按目标星到掌心的反向向量，即星位置减掌心位置校正。手指保持微弯，拇指外展，不伸直食指，不左右摆动。
- 沿用 LobbyGuideFlow.LeftTarget 与当前星选择，先头、再躯干，仍需辅助才启用单侧。现有 LobbyStargazerBehavior 的 Aim(2,index,blend) 会将腕指轴转向星，覆盖掌向；接入时同侧腕只保留一个最终写入者。若保留原上臂与肘驱动，只取腕指增量，勿再叠加 JSON 中整臂旋转。先按掌法线对齐，再核对前臂旋转和袖口。另一侧、根、躯干、头、腿均不写。
- Humanoid AvatarMask 仅开目标侧手指与需要的手臂通道。以下为待 A 校准的归一化肌肉起点，非实测转换值。左右使用对应 Left / Right 通道，按 Avatar 正向检查外展符号。以参考姿势为零的 Additive 层使用目标值减参考值，勿直接叠加绝对值。

|单侧肌肉|托举目标建议|
|---|---|
|Thumb 1/2/3 Stretched|0.34 / 0.43 / 0.40|
|Index 1/2/3 Stretched|0.53 / 0.44 / 0.39|
|Middle 1/2/3 Stretched|0.55 / 0.46 / 0.40|
|Ring 1/2/3 Stretched|0.48 / 0.38 / 0.33|
|Little 1/2/3 Stretched|0.43 / 0.34 / 0.30|
|Thumb / Index / Middle / Ring / Little Spread|外展幅度 0.26 / 0.10 / 0.01 / 0.06 / 0.14|
|Hand Down-Up、Hand In-Out|参考增量朝托起方向 0.08、向外 0.04，避免反折|

权重参考秒/值为 (0,0)、(0.65,1)、(1.45,1)、(2.12,0)，零端速平滑过渡，单次不循环。已有 Trial.Arm 驱动时优先服从状态，勿重复平滑或另设通关倒计时。共同观看、失去目标或玩家离开即从当前权重收手，不要求重试。仰卧衣摆问题仍按上文保留原角色处理。

### 追加文件校验

- `Audio/Courtyard_Audio_Preview.png` · 46037 B · `d93fb1bc2bcd23757c28c8ce01ef4f14fc18d37b7d12ab2bdbe8b3d4e9023ac6`
- `Audio/Courtyard_BrazierFire_Loop.wav` · 2304044 B · `b7a7dca5d40411300498183e52ec8166a4db8641a396bb5c3292cbc77135dc1a`
- `Audio/Courtyard_Footstep_Stone_01.wav` · 39404 B · `a8fe1d3d6060c5a4d46e6f6075fba6dc807dd2d9bf080910411d4441e581ab00`
- `Audio/Courtyard_Footstep_Stone_02.wav` · 43244 B · `835b28142b9a8af55308157fdfcb951f521eb8341f673c4195cbf11d367b7432`
- `Audio/Courtyard_Footstep_Stone_03.wav` · 37484 B · `31ad10cdde8f8c849e6338d050ef376cf67ce05338fca77884ee781244734fe7`
- `Audio/Courtyard_Footstep_Stone_04.wav` · 41324 B · `6ee96f8ba4dee35e7ff0106c558d117fff1950919e664bd1178d3fa6ae9e37a2`
- `Characters/Stargazer_OpenPalm_Left.json` · 8959 B · `c14150fa00750f9840d2dbbcb4a9032b68a10d5732859c0e045a13834daf4838`
- `Characters/Stargazer_OpenPalm_Preview.png` · 1175715 B · `39473d4ff2bba030b8b517efef253d73ad1c397ab599222f2e7833627e2be76a`
- `Characters/Stargazer_OpenPalm_Right.json` · 9009 B · `ecbacf6255d6ab2b05de3e89a752c8eedcf8f6896cf90ce910f5581ab4c5e297`
- `Textures/StarTarget_Halo_Soft.png` · 20988 B · `ed4900002b1a17536879b8b30bffa59fc44218da8a95e2733888283ac28a3994`
- `Textures/StarTarget_Preview.png` · 48621 B · `c7097dcdb2e5c468f009a29a0ad600e39d589e4991b731848adaf468e42cd033`

## 06 ｜ R2 建筑 LOD 与三人衣物修复 · 离线候选

2026-12-30。仅新增在 BlenderAssets/Phase5_Polish/Characters/ 下的 Architecture_LOD_R2 与 Cloth_R2。未运行 Unity。保留所有 R1 文件、全部近景网格和仪式资产。以下为会话 B 的离线检查。

### 建筑

[柱体、拱门与地砖线框](../../BlenderAssets/Phase5_Polish/Characters/Architecture_LOD_R2/Compare_1.png) · [地面](../../BlenderAssets/Phase5_Polish/Characters/Architecture_LOD_R2/Compare_2.png) · [台阶、屋顶及梯子](../../BlenderAssets/Phase5_Polish/Characters/Architecture_LOD_R2/Compare_3.png)

源为 Assets/new/Prefabs/1.fbx 和 portal2.fbx。匹配依据是 Captures/Phase5/Polish/AfterBench/audit.txt 中的 Mesh 统计。每种构件仅两份文件，格式为“短名_LOD1.fbx、短名_LOD2.fbx”。[映射表](../../BlenderAssets/Phase5_Polish/Characters/Architecture_LOD_R2/LOD_Map_R2.json) 记录源 GUID、审计中的 Unity Mesh 名、Blender 数据块名、局部 bounds 和材质槽顺序。

|短名|实例|原版三角/件（Unity）|中景|远景|槽数|
|---|---:|---:|---:|---:|---:|
|FloorSmallB|73|6334|3230|2306|5|
|FloorSmallC|55|5276|2690|2084|5|
|CrossShort|8|35814|18264|13325|11|
|FloorLargeB|9|23900|12186|8738|5|
|FloorSmallA|37|3530|1800|1414|5|
|StairsB|24|4662|2378|1072|7|
|ArchMiddle|8|12898|6578|4188|6|
|LadderB|2|44678|22786|10275|3|
|RoofB|6|17346|8846|4994|8|

按上述 222 个实例全量加权，原 1,793,288，全部中景 914,470（−49.0%），全部远景 630,264（−64.9%）。这是单次网格数量估算，实际同屏距离分布、剔除、多 pass 与镜面均会改变结果。FloorLargeB 在 Blender 原网格 23,902，Unity 审计 23,900，2 个三角差异按工具各自报告计，须核对源网格。LOD 不减少材质槽数，不能按同一比例推算 draw calls。

1. 以源局部坐标构建，保留材质分区、UV0 和角法线，使用带属性的网格简化。锁地板外沿、几何极值，中景额外锁开放边。导出后三角、材质槽名称顺序、UV 层、法线存在性、FBX 单位（1 cm）及局部 bounds 已回读核对。预览为 Blender 诊断材质，未还原 Unity 夜景、烘焙光照与法线贴图。
2. 只在庭院中按源 Mesh、三角、槽序和包围盒核对，先试一件。复用原 Transform 下本地单位变换的子 MeshFilter，绑定导入的 sharedMesh，复用该实例原 sharedMaterials 与渲染参数。禁止叠加 FBX 包装节点的额外旋转、缩放。逐档检查世界 bounds、轴向、法线、材质与 UV。烘焙光照对象须单独验证 UV2 和光照，未验证则保留原版。
3. 原 Renderer 作 LOD0，先试屏占高度 0.30 / 0.11 / 0 三区，不做远端剔除。大地面按模块评估，必要时保留近景以避免硬接缝。不要动碰撞体、导航、交互、公共预制及仪式。保留 GPU Instancing，禁止每实例复制 Mesh/材质。沿玩家与反射相机路线核对裂缝、闪跳、阴影、交叉淡化额外开销。对比 AfterBench 同视角帧时、三角与批次，未达收益则逐件回退。

### 角色

[常用姿态](../../BlenderAssets/Phase5_Polish/Characters/Cloth_R2/Cloth_Compare_1.png) · [过渡姿态](../../BlenderAssets/Phase5_Polish/Characters/Cloth_R2/Cloth_Compare_2.png) · [逐帧结果](../../BlenderAssets/Phase5_Polish/Characters/Cloth_R2/Cloth_Probe_R2.csv)

三套 FBX 均按各自现用版本制作，未换脸或减面。回读骨名及父子表 67 骨、30 网格、顶点和三角数、UV 层数、表情名称列表、材质槽顺序与各自源一致。只建议按名替换 clothePadme 和 pants.001 两个 SkinnedMeshRenderer 的网格。完整 FBX 供骨架核对，原 Avatar、动画、材质、其他网格及姿态脚本均保留。导入前核对 bone 顺序、bindposes、权重截断、局部尺寸及缩放，禁止全局替换。

|角色文件|源|改动与验收|
|---|---|---|
|CompanionB_ClothR2.fbx|庭院 R1 AlbatrossMan_Refined_Court|修侧缝、下摆和裤腿局部余量。Talk_M 第 34 帧衣摆顶点到裤面最小距离 2.86 → 11.89 mm，低边 8.03 → 19.57 mm，非全表面最小间隙。Blender 未复现 Unity 的 13 对。必须在 Villager_Talk_M normalizedTime 约 1.275 及整轮重测。|
|Elder_ClothR2.fbx|albatross/Refined/AlbatrossMan_Refined|前摆随大腿、后摆随髋，收整裤腰。检验坐姿、起身、反放坐回及凳面接触。|
|Stargazer_ClothR2.fbx|同长者源|调整前后摆权重、腰部与腿根内衬空间。仰卧改善。深屈髋动作仍有上腰交叠，仅供隔离试验，不直接替换。|

Blender 5.3.1 通过源动作各骨相对静止朝向重定向，逐整数帧用 BVH 统计衣摆面片与裤腿面片相交对，非可见穿帮像素数。窄范围取静置衣片三角顶点最高 Z < 1.16，扩展至 <1.32 纳入腰腹，排除袖口等其他区域。此定义与 Unity 中实时 BakeMesh 和 Humanoid 解算不同。图中橙红区为参与相交的衣片，部分可能被挡。未检查所有部件间碰撞，也未模拟跨状态混合、IK 和运行时手势。

|动作|帧数|衣摆有交叠帧 前→后|扩大到腰腹后有交叠帧 前→后|
|---|---:|---:|---:|
|Villager_Talk_M / Villager_Point|119 + 84|0 → 0|0 → 0|
|Elder_Meditate|130|130 → 0|130 → 0|
|Elder_Rise|146|146 → 0|146 → 0|
|Stargazer_Lying|309|309 → 0|309 → 0|
|Stargazer_Rise|133|133 → 0|133 → 48|
|Idle To Situp|117|117 → 0|117 → 46|

扩展范围的两段观星过渡累计相交对 76,031 → 13,328。复核起身约 0.30–0.48 与躺回约 0.5 处深屈髋、腰部折叠、背面及手臂。出现可见穿插或动作变形则保留原版。优先以实际游戏动作验证，不能将这组离线数字作为真机通过凭证。

### R2 文件 SHA-256（路径相对 Characters）

- `Architecture_LOD_R2/ArchMiddle_LOD1.fbx` · 298300 B · `82c284c8be2379f1ae333aa80de71fc503b26e0b00e30d4b267e7083cfa10419`
- `Architecture_LOD_R2/ArchMiddle_LOD2.fbx` · 207388 B · `566b0a1844d951f73d5b76437728394f52bc5fcf6cdfed0a48a63762549bd1ef`
- `Architecture_LOD_R2/Compare_1.png` · 1718153 B · `a55335cfeeac23bf69b928349df5a8690cb0ba19221f0a271298c3ead3b6f13a`
- `Architecture_LOD_R2/Compare_2.png` · 860330 B · `f3764b3c2a6b9e5b562420c0094d9c5eddb37934a98f6084f84e569c2a5b182f`
- `Architecture_LOD_R2/Compare_3.png` · 1027516 B · `16e71e291cd19807729822af35d2d4165622f9b2950cb2e740539c9aac3d51d7`
- `Architecture_LOD_R2/CrossShort_LOD1.fbx` · 811116 B · `0f5262f5fc7bb39b276c6c56fec7c4fd59458131d2322ec0ac0f046f8fe2ddf8`
- `Architecture_LOD_R2/CrossShort_LOD2.fbx` · 611308 B · `74b6f05563527a0f133a6bbf544c0e5003e58a2c412b3c96a0a27e7ad5630178`
- `Architecture_LOD_R2/FloorLargeB_LOD1.fbx` · 523852 B · `5a61e9991128d454877381429e6e9aa9e30960a942aef5db3483dc37c6fef369`
- `Architecture_LOD_R2/FloorLargeB_LOD2.fbx` · 390524 B · `22fcf6ebde373db5fea4660d40ca8ce0f30dafe80aec62a8756b7e0824ba97fc`
- `Architecture_LOD_R2/FloorSmallA_LOD1.fbx` · 97996 B · `1d4c5ad5b7a40fd2d7f8eb44acf352ba444d95df9cec009f311e6b5638e0e214`
- `Architecture_LOD_R2/FloorSmallA_LOD2.fbx` · 82780 B · `fb821edbccf0cb3e1e76e085fcc85f9e1397a3a513f92df4dc592baf3ef28ce3`
- `Architecture_LOD_R2/FloorSmallB_LOD1.fbx` · 159436 B · `0c7ae370307e37814b718dd82b88f6ba4b36c1dd8862219357adb43ce7788842`
- `Architecture_LOD_R2/FloorSmallB_LOD2.fbx` · 122380 B · `a5c721cf8b378bac58fe17c126ec63b047e7523f0317f54bb4507517315b95e1`
- `Architecture_LOD_R2/FloorSmallC_LOD1.fbx` · 133660 B · `66f96e65dc4faaf398c99e1b57a278a1b06f9d36c780a364fe6aa8e97ea3a6bd`
- `Architecture_LOD_R2/FloorSmallC_LOD2.fbx` · 110172 B · `0508262ffb7ace25e6c9c864898a2e8498bbd71d7438dd22629bc584d88f11ad`
- `Architecture_LOD_R2/LOD_Map_R2.json` · 8351 B · `5cdceea293767f07af1f53eb9b9905f6607eeb7d7637b0c471beca05fb37524e`
- `Architecture_LOD_R2/LadderB_LOD1.fbx` · 673548 B · `a2343b96b3523a099144ff03b29f97c12738761bd8c13bcf7c6936b3d7966556`
- `Architecture_LOD_R2/LadderB_LOD2.fbx` · 319644 B · `6e3da0182eb9c924350d88be66d1f2524814ad0c62f8febfd358fdf8095d0f3b`
- `Architecture_LOD_R2/RoofB_LOD1.fbx` · 438812 B · `d0403672ec98e740e1a8f93a494d966e6d160875e89ffec720b889466f2a9bb2`
- `Architecture_LOD_R2/RoofB_LOD2.fbx` · 272620 B · `cbbcd4b0e73161ff1a39555c7c07141aa5ba937c86e2f7e99202095658d51952`
- `Architecture_LOD_R2/StairsB_LOD1.fbx` · 116188 B · `4f21ab3fec4bbd176f470ac51675c891cfdd3c48f32893ed42bc3d3b82e3985e`
- `Architecture_LOD_R2/StairsB_LOD2.fbx` · 68396 B · `fa6a5ea4730881b6defd3a4751d301b7e76416b1a2fcc214ee0ad6a172e85fee`
- `Cloth_R2/Cloth_Compare_1.png` · 1352647 B · `09d7173acfdc95a8d43b6d08ecad4404d3de3ec4982709a47e34ab44659e168c`
- `Cloth_R2/Cloth_Compare_2.png` · 1166621 B · `2ecaba6c9cde1efeb601757b9a6fd0de526641cc9fc61ed267ea536422f2e733`
- `Cloth_R2/Cloth_Probe_R2.csv` · 30182 B · `7a186fdc3c3bc9534e6b970b329d0ce28b518694e9dd07d566476fadcb9ab040`
- `Cloth_R2/CompanionB_ClothR2.fbx` · 4617100 B · `732fca077e1bca944eec35dc251f2e4aa0200c074267e6b9d190d06749d6bfeb`
- `Cloth_R2/Elder_ClothR2.fbx` · 4698988 B · `efa9cb647814aecca1c630cf3068d321ce0e9d54766b055067b09c69b44d2313`
- `Cloth_R2/Stargazer_ClothR2.fbx` · 4699180 B · `85e37053aadfa17c76a95ed075ae4ebaef1e1928b13b58acac4828aa03151167`

## 07 ｜ 正式仪式男女主人 · B 方案离线样稿

[面部](../../BlenderAssets/Phase5_Polish/Characters/RitualHosts_B/Preview/Face.png) · [全身](../../BlenderAssets/Phase5_Polish/Characters/RitualHosts_B/Preview/Full.png) · [衣料](../../BlenderAssets/Phase5_Polish/Characters/RitualHosts_B/Preview/Fabric.png) · [动作](../../BlenderAssets/Phase5_Polish/Characters/RitualHosts_B/Preview/Motion.png)

由 Assets/albatross/Refined 下两份 Refined FBX 离线派生。Blender 5.3.1 调整下颌、眼睑、眉睫、发束、衣褶、肤色、虹膜与织纹。保留男主人鞋履、女主人赤足与手镯。Cycles 对照采用同光同机位 Idle 第 10 帧，原版近似还原 V3 材质。未操作 Unity 或替换正式资源。

|角色|原顶点权重复核|三角面原版 → B|动作抽样|关节位置最大差值|
|---|---:|---:|---:|---:|
|男主人|37,707|73,446 → 80,010|6 组 30 帧|0.00135 mm 以内|
|女主人|63,764|121,505 → 125,717|5 组 25 帧|0.00089 mm 以内|

FBX 回读各 67 根骨骼名称与父子关系一致，原顶点有效权重一致。额外面数来自 Head 蒙皮的独立 Filaments 网格，可按预算移除。blend 已打包贴图，FBX 需保持 Models 与 Textures 同级。源模型无内嵌动作和形态键，沿用外部动作，不烘焙。动作图为离线抽帧，女主人坐下时前臂与膝盖投影重叠，需侧视复核。未验证运行时眨眼、重定向、全程穿插或性能。仅供审阅。

### 文件清单与 SHA-256

- `Characters/RitualHosts_B/Models/RitualHost_Man_B.blend` · 65981236 B · `a3431fd11d6cc3656a8c6a686cd939eba80924cfd6bd6029e30d7093ac660305`
- `Characters/RitualHosts_B/Models/RitualHost_Man_B.fbx` · 4923708 B · `16d234bfac1de0b78e2d69cfeda100a1594f73aa17c00921c5ddb261fe722c7c`
- `Characters/RitualHosts_B/Models/RitualHost_Woman_B.blend` · 66764843 B · `d457522dde7a503eae28fb2c7fe9ab97827ba7ae20d73eee4405bef3d0b59e42`
- `Characters/RitualHosts_B/Models/RitualHost_Woman_B.fbx` · 6353500 B · `59fa59dd8d573908daccfc6b6b1c0dc3ad7cb600db23ffd5c2e599a1ffb4a922`
- `Characters/RitualHosts_B/Preview/Fabric.png` · 1968924 B · `9e0193aeaed6c769acf88fafb2b7e65e07120427aed8289b930bfba292fb867c`
- `Characters/RitualHosts_B/Preview/Face.png` · 2222876 B · `ba41d2a3478a1af317a66af74a44263f3ca61e80c868caa49bb05d97b10c0a46`
- `Characters/RitualHosts_B/Preview/Full.png` · 1436862 B · `f6ae812660e2094451981cdfedd8da7a506de88427a0edc520e9ada36ea6695a`
- `Characters/RitualHosts_B/Preview/Man.png` · 1078778 B · `f83d13f6555d5109d1af69a48c7f6f5d95df9d79d5f1f560c19db11a2ab88a15`
- `Characters/RitualHosts_B/Preview/Motion.png` · 983455 B · `0ff4287eb26510349024c355b3673595f3d0e0b5a24fa4db69c0fc75dd232d52`
- `Characters/RitualHosts_B/Preview/Woman.png` · 1142883 B · `745c6eb9439bde52770906144e2cfebe1cb318ec789ff78cf22f0f18eb8e035e`
- `Characters/RitualHosts_B/Textures/Flax_Weave_N.png` · 21474051 B · `aad68ea3df51ab8f62a7b9c0cbaa2223ea14f93a3e7f5d713f8947c8570f76fb`
- `Characters/RitualHosts_B/Textures/Hair_Fibres_N.png` · 5252641 B · `ebb08e2f8f0135e31fc274fbdf62f1abb981edb0598a7fc034863ed97d980680`
- `Characters/RitualHosts_B/Textures/Man_Chestnut.png` · 1122840 B · `7ff3697045c58167b3f96e0b881aabea64011f725e22be86ce05a733b4ae5876`
- `Characters/RitualHosts_B/Textures/Man_Complexion.png` · 959458 B · `fea734f5d2da06c224e0152a43a193a60030d5bbbca7b4db14acd6260a4d5a51`
- `Characters/RitualHosts_B/Textures/Man_Iris.png` · 510529 B · `0e64c4c1cfa1e52abae753703e0bc45d065d77c0d79f42a98de05f6f9a2cd6c4`
- `Characters/RitualHosts_B/Textures/Mantle_Ochre.png` · 3069102 B · `1408b2b2b702b1a5c4b7498c9d9a18900770b8d0e8eab9dfd7dce170c5017cab`
- `Characters/RitualHosts_B/Textures/Robe_Linen.png` · 5892852 B · `87d6d5fbb09f110b90810d5fac078edfac3d19d3ec995e357107bb93a4ad5045`
- `Characters/RitualHosts_B/Textures/Skin_Pore_N.png` · 5352647 B · `55cd4b49175e9603b8b4b31534465d405d45ce8dda3828ef94d4aacc4f4ef801`
- `Characters/RitualHosts_B/Textures/Trouser_Twill.png` · 18265822 B · `a1118b080af833a7032fc06324f426cdacd2911cad301deaf59344c9f86ca3eb`
- `Characters/RitualHosts_B/Textures/Woman_Chestnut.png` · 1036554 B · `8e4292dd03f2b569d5506a941b3f7c2d0a1b7f634f021367fea22e253f9a8e49`
- `Characters/RitualHosts_B/Textures/Woman_Complexion.png` · 1267027 B · `47869e66de5473ecf94d0e8c2b76b71522120f55bcee07f9878dfba824df2865`
- `Characters/RitualHosts_B/Textures/Woman_Iris.png` · 450299 B · `1ab49099448c1e44e51b3c4a58265786f7228f60b930f2eb38649fbf7cb92ba9`
- `Characters/RitualHosts_B/Textures/Woman_Mantle.png` · 3089317 B · `9e5bcaa8832b8754e79b9dad808b16f01379b0caa831ea241957f655e1a0c431`
- `Characters/RitualHosts_B/Textures/head_sub_base.png` · 657747 B · `d1c47b2b2b458a01e53be735c34c233d7f7686f7c286884eff8c32fdf3227c5d`
- `Characters/RitualHosts_B/Textures/head_sub_normal.png` · 942843 B · `91fe91207d34fb1866aa2b84ab8cdbd6988b6e79d6cfc2deb6ae21740301d0d8`
- `Characters/RitualHosts_B/Textures/shoes_base.png` · 240909 B · `02536b6ccee428b8d4b065ffb9b0083568e37dd42b36043bd4c9dcb10920b93a`

## 08 ｜ 庭院月光沙丘 · 离线配色方案

[原图](../../BlenderAssets/Phase5_Polish/Textures/MoonlitDunes/Before.png) · [概念图](../../BlenderAssets/Phase5_Polish/Textures/MoonlitDunes/Concept.png) · [手动参数表](../../BlenderAssets/Phase5_Polish/Textures/MoonlitDunes/MoonlitDunes.json)

仅供会话 A 在 OpeningCourtyardPreview 使用。复制 NightSand.mat 为庭院专用 Courtyard_MoonlitDunes，保留 EnvironmentStudy/Sandstone，颜色选择器输入 _Color #10162B、_Lit #465777。只替换 Environment Dunes 的材质，保持位置和旋转，将本地 Y 缩放从 1 调为 0.62，网格高度从 53.86 m 降至 33.39 m，三角面保持 73,728。保留天空盒、火光和雾设置。着色器依据法线固定方向混色，无需加灯。禁止修改共享网格和原材质。

概念图仅供美术参考，JSON 供手动配置。接入后从出生点和玉镜两侧检查山脊与墙顶间距、地面接缝和镜面反射。若仍遮天，继续降低 Y 缩放，若出现缝隙则回调。回退时恢复原材质与单位缩放。

## 09 ｜ 月光沙丘烘焙版与女主人地坐候选

- Textures/MoonlitDunes/Baked 下 Dunes_Moonlight.fbx 与 Moonlit.png 配套。原网格派生，200 × 200 m，73,728 三角面，Y 已烘焙至 62%。仅庭院使用，保持原位置、单位缩放，核对轴向与接缝。用独立 Unlit/Texture 材质，1024² sRGB、Clamp。不要再叠加第 08 节缩放。Concept.png 是概念图，天空盒未修改。
- Characters/FloorSeat_B 下 Woman_FloorSeat_B.blend 为带模型动作源，Woman_FloorSeat_B.fbx 为独立骨架动作，30 fps，零基 0–83 落座、83–113 坐稳、113–196 逆向起身。未覆盖原有动作。SeatCompare.png 和 Transition.png 为离线对照。
- 原第 84 帧手臂或手部主权重身体面与裤子相交 252 面，新动作落座 84 帧逐帧该指标均为 0。仅测身体对裤子，不涵盖袖口、手镯与其他布料。FBX 自带骨架抽查 5 帧姿态正常，直接移植原始曲线到另一个导入骨架发生错位。须通过 Humanoid 重定向核对髋部位移、脚跟滑动、地面接触与原有手部 IK。未接入正式仪式。

## 10 ｜ 女主人静态坐姿评选

Characters/SeatOptions/SeatOptions.png 为同机位 Blender 渲染，A 侧坐、B 盘坐、C 高低膝。各自附单图及 Pose.json 骨骼局部四元数 WXYZ，适用于本次 Blender 导入骨架，仅作静态造型参考，未修改动画。

## 11 ｜ 女主人 B 盘坐 · 离线动作候选

Characters/Woman_CrossSeat_B 下 Woman_CrossSeat.blend 为带模型动作源，Woman_CrossSeat.fbx 为单独骨架及动作，Seated.png 为坐姿，CrossSeat.png 为过程，CrossSeat.mp4 为 10 fps 抽帧预览。30 fps 源动作按零基帧 0–108 落座，108–156 静止盘坐，156–264 反向起身。保留现有 67 骨名称层级，髋部有位移。先在独立副本验证 Humanoid、地面接触、脚滑和手部 IK。不得直接覆盖原动作或照搬局部曲线。

落座 109 帧未检出手臂手部主权重身体面与裤腿相交。Blender 第 45–109 帧复核脚部和裤腿左右主权重区域，未检出左右脚、左右裤腿及脚与对侧裤腿相交。检测未覆盖混合权重边界、衣摆和手镯。FBX 自带骨架回读抽查 5 帧。未进行 Unity 运行时验证。

## 12 ｜ 女主人盘坐 R2 · 修复屈膝及收腿时裤裆露肤

[对照](../../BlenderAssets/Phase5_Polish/Characters/Woman_CrossSeat_R2/PantsCompare.png) · [视频](../../BlenderAssets/Phase5_Polish/Characters/Woman_CrossSeat_R2/CrossSeat_R2.mp4)

同目录 CrossSeat_R2.blend 中 bod 的 Conceal clothed skin 为非破坏性遮罩，仅供当前全长裤与长衣搭配。Woman_R2.fbx 为单独角色，遮罩已应用，bod 29,515 → 18,198 顶点。回读 67 骨与 9 张贴图。Woman_CrossSeat.fbx 沿用第 11 节动作，仅替换动作无法修复露肤。不要用于换装或裸露该区域的服饰。原始资源未改。

Blender 46、67 帧同机位对照。落座 109 帧按身体相交面首顶点距 Hips 21.5 cm 内筛查为零。仍有每帧 29 对相交面，抽查定位于左脚踝裤口。尚未验证 Unity 重定向、其他动作与视点。

## 13 ｜ 仪式手型、拟音与论文图版

### 角色手型与接触测试

Characters/RitualHandStudy 内含两套 Blender 指骨姿态库。每套 6 个单帧 Action，配套 PNG 与 JSON 同名。库仅含骨架，使用相应 Blender 导入骨架，男主人 B，女主人 R2。只在副本测试手指叠加，保留原有手腕 IK 与仪式角色分工。本轮未修改原控制器或动作。

以 RitualPropGrip 的食指和小指根部中点为参考。杯、果碗、托盘、水盆的抓点间距依次为 84、150、420、320 mm。手部测试网格截自腕部，器皿使用原 FBX，材质简化。两侧手掌独立平移至未检测到三角面相交，额外留约 0.3 mm。静态无相交不能证明贴合、承重或全程无穿插。毛巾为双手触巾，偏移沿上方；核桃取右手接近样稿，尚未验证稳定夹持。男女同物对照仅为测试。

finger_delta_wxyz 为 Blender 局部旋转，rest_world_to_prop_rotation 为测试手部参考方向，test_origin_m 为测试坐标系中的掌心位置（米），非 Unity 局部变换。pairs_after 仅统计手与目标主体，未含其他手、配饰和内容物。勿直接套用偏移、改锚点或放宽抓取判定。

| 角色 | 道具 | 左手偏移 mm | 右手偏移 mm |
|---|---|---:|---:|
| Man | CeremonialTowel | 31.67 | 32.14 |
| Man | DrinkCup | 10.94 | 11.04 |
| Man | NutBowl | 16.63 | 15.12 |
| Man | ServingTray | 28.52 | 28.82 |
| Man | SingleNut_Walnut | — | — |
| Man | WashBasin | 23.91 | 23.96 |
| Woman | CeremonialTowel | 15.78 | 15.53 |
| Woman | DrinkCup | 17.05 | 15.27 |
| Woman | NutBowl | 7.53 | 7.53 |
| Woman | ServingTray | 14.8 | 14.85 |
| Woman | SingleNut_Walnut | — | — |
| Woman | WashBasin | 9.85 | 9.75 |

### 拟音

Audio/RitualFoley 内含 11 条离线程序合成单声道 PCM，48 kHz，16 bit。下表为串听顺序。建议使用道具定位，近端 0.35 m、远端 3 m 对数衰减，避免覆盖语音。勺声与脚步仅备选，先查已有音源。未经实验负责人确认不更改刺激条件。

| 文件 | 秒 | dBFS 峰值 | 建议位置 |
|---|---:|---:|---|
| Stool_Load.wav | 1.05 | -14.0 | 男主人坐凳承重 |
| Robe_Settle.wav | 1.48 | -17.0 | 女主人收腿至坐稳 |
| Robe_Rise.wav | 1.13 | -18.0 | 起身衣摆 |
| Cup_Dock.wav | 0.69 | -14.0 | 杯底接触托盘 |
| Bowl_Dock.wav | 0.83 | -15.0 | 果碗回托盘 |
| Tray_Rest.wav | 0.81 | -14.0 | 托盘放回桌面 |
| Basin_Sway.wav | 1.72 | -17.0 | 端盆水面晃动 |
| Hand_Wash.wav | 2.12 | -15.0 | 洗手触水 |
| Towel_Dry.wav | 1.44 | -17.0 | 双手擦拭毛巾 |
| Utensil_Tap.wav | 0.53 | -18.0 | 金属勺触碗，仅备选 |
| Stone_Step.wav | 0.62 | -16.0 | 仪式区脚步，仅备选 |

### 论文图版

Characters/RitualFigures 内含 5 张 2400 × 1700 PNG 与 VRitual_Figures.pdf。仅作离线模型、静态接触和修复过程展示，不代表真机结果。


## 14 ｜ 七人动作与衣物接触专项检查

[报告与范围](../../BlenderAssets/Phase5_Polish/Characters/ContactAudit_07/Report.md) · [坐姿](../../BlenderAssets/Phase5_Polish/Characters/ContactAudit_07/SeatAudit.png) · [动作](../../BlenderAssets/Phase5_Polish/Characters/ContactAudit_07/PoseAudit.png)

优先复核双人坐姿的手掌与前摆，长者 R2 可试穿，观星者 R2 起身仍有 22 帧衣裤相交。未改动模型或场景。

## 15 ｜ R3 坐姿、衣摆和裤口离线候选

位置为 BlenderAssets/Phase5_Polish/Characters/Contact_R3。R3 为增量服装网格，不能代替完整角色。采用当前 Art37 系列、女主人 CrossSeat_R2.blend 及观星者 Cloth_R2 为基准。仅对照 Blender，未验证运行时或头显。旧版本保留。

|项目|修前|R3|说明|
|---|---:|---:|---|
|女主人衣摆与裤子命中帧|265/265|161/265|累计相交面片对 56739 → 9752，峰值 524 → 169。F109 由 245 降至 12。内层重叠仍存在|
|女主人剩余身体与裤口|265/265|0/265|左脚踝裤口内侧放量，保留 R2 身体遮罩，原每帧 29 对|
|男主人衣摆与裤子|130/130|0/130|重分配前后摆权重，调整上段裤型|
|男主人手臂与下摆|130/130|0/130|包含离线手指和手臂姿势修正。不是对运行时悬手问题的验收|
|观星者起身衣摆与裤腰|22/133|0/133|F37–45、53–65 重点抽看。腰前内收，衣内身体与裤子累计对数 64487 → 66169，峰值 934 → 998，隔离检查后再定|

Checks 下 revision 0 是各自基线，1 为 R3。robe_pants 为静置顶点全低于高度阈值的上衣面与裤子（女 1.1455，男与观星者 1.18637，Blender 米）。body_pants 为身体网格对裤子，arms_robe 为包含主权重手臂或手指顶点的身体面对下摆。男主人 body_pants 每帧仍有命中，峰值 225 → 79。观星者 arms_robe 仍有 118 帧命中。指标不是穿入深度或可见破面数量。F 直接求值 265 帧，M、S 分别以 Sitting Idle 和 Stargazer_Rise 的静置相对旋转近似映射，未运行 Unity IK。视频按每 4 帧取样，女主人反向起身复用对称帧。M、S 简化材质、相机跟随髋部，不用于判断脚滑或离地。截面图为截取局部网格的几何示意。

三个 FBX 均含骨架及两件衣裤，已回读核对 67 骨名与层级，导出前后对应顶点权重一致。F 用 clothePadme 和 Object_29；M、S 用 clothePadme 和 pants.001。S 的上衣是原 R2 配套上衣。请复用现有材质。Blender 中女主人文件包含盘坐源动画，另两份为离线骨架参考，不能替代原动作控制器。

Hands/Hands_IK.csv 每行是对应帧手腕、掌心和手肘相对髋骨的位置，单位米，Blender 世界轴，+Z 朝上、-Y 朝前、+X 为角色左侧，掌心取食指和小指近端根部的中点。SeatRotations.json 是 Blender 姿势骨局部四元数 wxyz，数组首项为 F1。只供校准，不能直接复制到 Unity。运行时应根据实际膝盖与衣料表面确定掌心目标，不能把腕高当作掌心高度。
