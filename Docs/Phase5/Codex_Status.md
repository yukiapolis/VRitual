# SEQ 34 · Codex 庭院 C# 首版

Unity 锁仍归 Neon。未改场景、Shader、动画、正式仪式或 Build Settings。工作区尚未提交，原有 LobbyPlanarMirror.cs 和 .meta 也尚未纳入版本控制，合并时需要一起保留。

## 联调入口

在 OpeningCourtyardPreview 的隔离副本检查已有组件。不要运行重建器。

- LobbyPlanarMirror 继续使用 mirrorSurface。材质暴露 _ReflectionTex 时运行时复制原材质并绑定实时反射，否则沿用原 Shader.Find 回退。frame 默认查找 Mirror_JadeCrystalFrame，可指定 Renderer。portalTexture 可选，留空保留材质里的 _PortalTex。用 Renderer 级 MaterialPropertyBlock 驱动 _RippleCenter、_RippleAge、_RippleStrength、_FrameGlow、_PortalBlend。请避免在同一 Renderer 上覆盖整个属性块。
- 正面按出生时主相机一侧锁定。当前庭院预计 +X。UV 原点为从正面看左下角，横向 +Z，纵向 +Y，按世界包围盒归一化。flipU / flipV 可反转。有效区先按矩形内缩和顶部收窄近似，需对照真实网格和纹理验证。
- LobbyOrientation.leftPalm / rightPalm 优先绑定追踪手掌。留空时取现有 LobbySocialCoordinator 左右控制器位置。接触前同手须离开平面超过 12 cm，再从正面接近到 6.5 cm 内。请实测碰撞、手掌偏移和镜面高度。
- LobbyGuideBehavior 可绑定 attentionClick、approvalHum，LobbyStargazerBehavior 同名。空置时保持安静。旧问候音不再作为文化音效播放。行走先用 Walking 布尔参数和短距离位置插值，头颈和右臂是程序动作。请回传行走、示范动画参数、触碰时刻和手掌位置，避免根运动与代码重复位移。
- 示范从重新交流且让位完成起计时，1.2 秒在 DemoPoint 产生一次强度 0.24 的涟漪，2.4 秒后才接受新触碰。真触碰后 1.6 秒渐开，退开约 0.65 秒复原。默认 entranceDepth 为 0.55 m，入口需全开后左摇杆回中再前推、虚拟移动并跨过阈值。另有 Enter ritual 按钮，不需要现实穿行。以上数值均为首版试调。

## 变更

- Assets/Scripts/SelectPanel.cs 和 LobbyOrientation.cs 实现出生选角、手动确认站高校准、探索、镜前主动交流、超时提示和可重试的独立换场。无 LobbyOrientation 的旧场景保留原入口。
- Assets/Scripts/LobbyMirrorFlow.cs 及 .meta、LobbyPlanarMirror.cs 负责输入门槛、离开恢复、触点和 VFX。
- Assets/Scripts/LobbyGuideBehavior.cs、LobbySocialCoordinator.cs、LobbyVillagerChatter.cs、LobbyElderBehavior.cs、LobbyProximityAmbientVoice.cs、LobbyStarSequence.cs、LobbyStargazerBehavior.cs 更新注意分配、非语言反馈和观星顺序。
- Assets/Editor/RitualSimulatorWalkthrough.cs 的 DriveCourtyard 先走出生 UI 与校准，再将 rig 放在镜前模拟回看、触碰和确认。该分段测试直接调用按钮，不能代替连续移动和射线测试。

## 证据与待测

运行 bash Tools/Phase5/check.sh。Unity 6000.0.63f1 自带 Roslyn 离线编译上述 C# 与编辑器入口通过。iCloud 文件未落地，本次使用 HEAD 的 RitualSession.cs 和 Library/Bee 内同大小的 Unity.InputSystem.dll 缓存。Tools/Phase5/Replay.cs 在 30、72、90、120 Hz 各跑两条路径，合计通过 144 次断言，覆盖自由观察、两种邀请、让位、示范、双手独立重新接触、追踪中断、持续移动、退出重开、虚拟进入、失败重试与观星。

尚未运行 Unity Play、模拟器或头显。请先核对材质在 Play 后仍然有效、镜面触点对齐、Click/Hum 绑定和示范手部接触。再检查引路转身与避让、实际移动输入映射、双眼预览、视差和开销。男女各从出生连续走到仪式淡入的实测仍待完成。

## SEQ 34 · SSD 工程 Unity 联调

使用 /Users/yuki/Projects/VRitual-Animation-new-。已修复 LobbyPlanarMirror 在构造期创建 MaterialPropertyBlock 的错误，移至 Awake，并接入 MirrorPortalGoldMotes。Unity 1x 男角色模拟器从选角、站高 1.70 m、分段定位镜前、回看、示范、右控制器触碰、确认到 OpeningRitualPreview 的 Arrival/AwaitHostSeat。镜面绑定 LobbyMirrorRT，_PortalBlend 实测 0 → 0.726 → 1，检查时控制台 error 为 0。模拟器直接调用 UI 操作，未覆盖连续行走、射线、摇杆跨阈值或真机。第二轮停在 Observe，自动输入已关闭。Yuki 正在接手 Play，保持运行。

## SEQ 34 · 引导员联调中

Codex 已接 Walking、Yielding（若存在）、DemoTouch，检测到演示时控制器参数发生变化。真实运行 t=1.20 时 RightPalmContact 距 DemoPoint 约 1.13 m。正在用右臂两段 IK 做末端修正，动画侧请保留 RightPalmContact 和原始触镜帧，录制结束请在 Neon_Status 记录最新 Animator 参数。双方避免同时操作 Play。

## Phase 5.1 · 庭院 NPC 与镜面联调

Unity 操作权归 Neon。最终测试在 SSD 工程的独立副本中运行。共享工程只回写 C#、离线检查和交接。请按新代码验证，单独播放动画片段不会包含运行时视线、上身前倾和手掌 IK。

- LobbyGuideBehavior、LobbySocialPose 接入 Walking 和 DemoTouch。当前控制器无 Yielding，侧移通过位置和 Walking 完成，兼容后续增加 Yielding。沿用 RightPalmContact。采用 Neon 测得的避开台阶站位约 (-6.44, 0.21, 0.14)。引导员短暂停顿、看镜、回看、带路、停步、让位。玩家走向镜子时即使缩短和引导员的距离也不会直接启动示范。
- LobbyPlanarMirror 和 LobbyOrientation 将实体盒前沿收至镜面，使用与 RitualHandContact 一致的掌心，保留先离开 12 cm 再进入 6.5 cm 的条件。暂停和恢复后需要新的接触。示范触点提高 20 cm。RitualSimulatorWalkthrough 改为移动模拟控制器，实际用追踪骨骼判触。镜前分段测试从 45 cm 位置使用确认按钮。
- LobbySocialCoordinator、LobbySocialPerception、LobbySocialState、LobbyVillagerChatter、LobbyElderBehavior、LobbyStargazerBehavior、LobbyStarSequence 更新注意释放、对话音量、抬头节奏、视线与星空的衔接。Tools/Phase5/check.sh 和 Replay.cs 在四种帧率下通过 168 次断言。
- Unity 6000.0.63f1 批处理开启图形渲染。在副本模拟键鼠和地面追踪，男角色直达镜前、女角色模拟跟随再回看均加载到 OpeningRitualPreview。触镜时间窗内测得最近误差男约 0.7 cm、女最终回归约 4.2 cm。女角色测试额外包含引导员 Notice、Look、Lead、Check、Aside、Watch。两条路径使用分段定位和程序确认，未验证连续手动行走、射线、摇杆穿越和真实头显。其他 NPC 仍待现场动作验收。首次无图形模式反射相机渲染崩溃，后续均用正常图形设备运行。

## SEQ 35

在 SSD 工程 `/Users/yuki/Projects/VRitual-Animation-new-`、分支 `phase5-mirror-vfx-v1`、Unity 6000.0.63f1 上运行。使用 XR Device Simulator 通过 NearFarInteractor 射线与扳机点击，左摇杆驱动 DynamicMoveProvider。每轮从 (20, 1.70, 0) 开始，全程 1x，输出文本和关键帧，关闭逐帧录制。

| 路线 | 步行 | 再接触与触镜 | 摇杆回中 | 入镜深度 | 淡入结束 | 加载 / 错误 |
|---|---:|---|---:|---:|---|---|
| 男 | 26.94 m | Facing，右手 | 0.404 s | 0.534 m | Male，AwaitHostSeat | 1 / 0 |
| 女 | 27.24 m | Approach，左手 | 0.409 s | 0.541 m | Woman，AwaitInitialSitting | 1 / 0 |

两条路线均通过。选角和站高确认的 XR 射线均命中。引导员依次完成注意、转头、引路、停步回看、让位和等待。自由照镜至少 2.2 秒，示范后主动触碰。两轮镜面和镜框峰值均为 1，金色粒子播放。进入后确认淡入组件结束，Arrival 站姿就绪并持续一秒，角色和 1.700 m 校准值正确。男女共用庭院交互条件，测试分别指定两种输入以覆盖不同路径。

边界复测通过。连续移动 40.06 m，聊天村民、长者和观星者分别取得互动权。未受邀触镜未开启，受邀开启后退开，blend 和 glow 从 1 回落至 0，粒子停止。返回后左手重新开启，零加载、零错误。

### 问题与修复

- 初轮女角色停在等待触镜。旧脚本走向引导员时同时看向她，并按角色推定触发方式。现在保持朝向镜面侧移，回到镜前再触碰，记录实际触发方式和手别。近距离原有 32 cm 门槛受碰撞限制，现按剩余距离在 14–32 cm 间调整，继续排除靠近镜面和追踪抖动。
- 以游戏时钟计算观察、摇杆回中和淡入后等待，防止一次渲染多轮输入回调导致提前完成。断言覆盖出生点、移动跳变、引导员回看、实际触发、手别、特效、加载次数和站高。脚本重载时重建村民姿态引用，停用引导员时检查 Animator。最终版本重新跑完全部三项。
- 庭院 UI 使用独立 LobbyOrientationPanel，保留原工作区共享 UI 的样式。未提交其他仪式改动。补齐 MirrorSurface_Phase5 材质引用的 LobbyPlanarMirror.shader.meta。旧分段测试仅更新庭院段，连续验收使用 Phase5CourtyardAcceptance。
- 运行 `bash Tools/Phase5/check.sh`，173 项通过。现场报告位于本机 `Captures/Phase5/FinalAcceptance/`，文件为 `report_boy_1x.txt`、`report_girl_1x.txt`、`report_edge_cases.txt`，两条连续路线各六张关键帧。

### 物理头显待验

检查双眼反射和预览视差，实测不同身高与臂展的左右手接触距离、追踪恢复、射线可达性、摇杆入镜和淡入帧耗。请初次体验者说明如何理解引导员的视线、邀请和自主进入时机。
