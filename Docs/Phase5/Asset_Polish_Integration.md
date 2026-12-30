# Phase 5 庭院优化资产接入与验收

**范围**　`phase5-mirror-vfx-v1` 工作区，提交基线 `fab3394`。使用[资产交接表第 01–04 节](Asset_Polish.md)中的成品。Unity 6000.0.63f1，Apple M4 Max，Metal。仅保存 [OpeningCourtyardPreview](../../Assets/Scenes/Diagnostics/OpeningCourtyardPreview.unity)。本次运行使用 XR Device Simulator，1×，只存测试报告、关键帧和性能采样。正式场景只观察加载、角色、站高和抵达淡入。没有操作正式仪式中的问候。

## 一、交付与回滚

[庭院专用目录](../../Assets/Lobby/Phase5/Polished/)包含 3 个 FBX、7 张 UI 图、18 个 WAV 和 12 个环境贴图文件。逐一比对 36 份离线成品与 4 份原版 2K 贴图副本，40 个文件均与来源逐字节一致。另有 5 个建筑材质副本、1 个天空盒材质副本、庭院 UI 和音频组件及 Editor 工具。未导入比较图、布局图、波形图，未删除或覆盖旧道具。交接表后续追加的火盆、脚步、目标星和观星者手掌资料未纳入本次 18 条音频与三名角色的替换。

- [原场景备份](../../Captures/Phase5/Polish/OpeningCourtyardPreview.before.unity)和所有图像均在本机 `Captures/Phase5/Polish/`。编辑器退出 Play Mode 并确认当前场景没有新修改后，可单独恢复原场景文件并保留原 .meta。若还需移除新增组件代码，应同时还原三处庭院发声锚点引用。
- [导入记录](../../Captures/Phase5/Polish/Setup.txt)记录首次试装，天空盒当时仍是 512 面。以[最终绑定核对](../../Captures/Phase5/Polish/Verify.txt)及[最终材质与贴图日志](../../Captures/Phase5/Polish/ReleaseBench/audit.txt)为准。
- 使用 Unity 的递归依赖查询核对正式场景返回的 762 个路径，未发现 Polished 目录引用。正式场景 SHA-256 前后一致，为 `f3e39a517c446529283a728f83f59fb70332e89d01f01972e437a9443279d635`。另核对交接表 678 条 GUID 和接入前 1,448 份文件快照，仅三个庭院脚本发生变化。既有未提交的正式仪式工作保留原状。

## 二、角色与穿模

在原角色的 SkinnedMeshRenderer 上逐个换 sharedMesh，先核对骨名顺序、绑定矩阵、子网格及表情索引。保留原 Transform、骨架、Humanoid Avatar、Animator、材质、引用和手掌锚点。模型按源文件厘米单位对齐，未用新根节点替代旧对象。网格三角数合计减少 9,984。

| 庭院实例 | 仅此实例使用的 FBX | 渲染器 | 网格三角数 | Unity 衣摆与裤腿交叉面片对 |
|---|---|---:|---:|---|
| Lobby_Unisex_Test | UnisexGuide_Refined_Court | 14 | 62,131 → 62,131 | 可对照样本均 0 → 0 |
| Villager_CompanionA | AlbatrossWoman_Refined_Court | 16 | 121,505 → 116,513 | 交谈 0 → 0 |
| Villager_CompanionB | AlbatrossMan_Refined_Court | 30 | 73,446 → 68,454 | 交谈 13 → 13，距根约 0.61 米 |
| 长者、观星者、玩家 | 保留各自的原版 | — | 未替换 | 坐姿、仰卧的残余风险保留 |

[接入前动画采样](../../Captures/Phase5/Polish/Before/audit.txt)与[接入后动画采样](../../Captures/Phase5/Polish/ManPass/audit.txt)取自 Play Mode。用 [BakeMesh 检测工具](../../Assets/Lobby/Phase5/Polished/Editor/CourtyardClothProbe.cs)取得实际变形网格，只统计下摆范围内的严格三角相交。引导员覆盖站立、转头、引路、步行、停步、让位、示范 0.70／1.23／1.88／2.29 秒及收手。原版行走片段采于 Check，优化版多采 Walking。与 Blender 的重定向、裁剪和相交算法不同，不能将离线 3,540 → 0 作为 Unity 实测降幅。B 仍有局部几何接触，保留指定成品，未另外改网格。

站立时引导员两脚相对碰撞面约 +2.0／+2.6 cm，与原版相近。聊天村民足底有毫米级偏差。原有动作会抬脚，碰撞面与可见石面也可能有差距。抽样未见明显关节塌陷。引导员 Eye_Blink、Mouth_Open、Mouth_Ooh 都记录到非零权重。局部袖口、关节、接地和动态穿插仍需头显近看。

### 图像对照

相同观察方式分别运行，动作相位略有差异。部分侧视角受镜框或另一位村民遮挡，结合上面的网格检测判读。

| 画面 | 原版 | 本次 |
|---|---|---|
| 引导员站立 | [原版](../../Captures/Phase5/Polish/Before/Stand.png) | [优化版](../../Captures/Phase5/Polish/ManPass/Stand.png) |
| 转头 | [原版](../../Captures/Phase5/Polish/Before/Look.png) | [优化版](../../Captures/Phase5/Polish/ManPass/Look.png) |
| 行走与停步 | [原版](../../Captures/Phase5/Polish/Before/Check.png) | [行走](../../Captures/Phase5/Polish/ManPass/Walking.png) · [停步](../../Captures/Phase5/Polish/ManPass/Check.png) |
| 触镜与收手 | [触镜](../../Captures/Phase5/Polish/Before/Demo1.23.png) · [收手](../../Captures/Phase5/Polish/Before/Withdraw.png) | [触镜](../../Captures/Phase5/Polish/ManPass/Demo1.23.png) · [收手](../../Captures/Phase5/Polish/ManPass/Withdraw.png) |
| 聊天村民 | [A](../../Captures/Phase5/Polish/Before/Villager_CompanionA.png) · [B](../../Captures/Phase5/Polish/Before/Villager_CompanionB.png) | [A](../../Captures/Phase5/Polish/ManPass/Villager_CompanionA.png) · [B](../../Captures/Phase5/Polish/ManPass/Villager_CompanionB.png) |
| 庭院 | [原版](../../Captures/Phase5/Polish/BeforeBench/Courtyard.png) | [优化版](../../Captures/Phase5/Polish/ReleaseBench/Courtyard.png) |

## 三、庭院界面

[选角](../../Captures/Phase5/Polish/EdgePass/Role.png) · [悬停](../../Captures/Phase5/Polish/EdgePass/RoleHover.png) · [按下](../../Captures/Phase5/Polish/EdgePass/RolePressed.png) · [站高校准](../../Captures/Phase5/Polish/EdgePass/Calib.png) · [入镜提示](../../Captures/Phase5/Polish/EdgePass/Help.png)

原始两按钮、监听器、英语内容及左右映射保留。星纹位于左侧，水纹位于右侧，图标均为 246 × 246，按钮均为 304 × 76，统一色值和三态 Sprite Swap。Single、Full Rect、Sliced。面板四边 168 px，按钮左右 96 px、上下 52 px。庭院独立组件装饰现有提示卡，未改共享提示生成器。

首次测试发现 XR 初始眼高变化后按钮落出平视画面。现仅在初始 0.6 秒内针对超过 10 cm 的高度偏差做一次修正，之后保持世界定位。实测面板距玩家正前方 1.15 m，中心低于视点 14 cm。屏幕归一化范围横向 0.274–0.726、纵向 0.126–0.663。两条路线均从 XR 射线实际选角并确认站高。

## 四、声音与触发验证

[三组 NPC 与退离重开日志](../../Captures/Phase5/Polish/EdgePass/audit.txt) · [男线日志](../../Captures/Phase5/Polish/ManPass/audit.txt) · [女线日志](../../Captures/Phase5/Polish/WomanPass/audit.txt)

18 条 WAV 均已核对为 48 kHz、16-bit PCM、单声道。原有 13 条同名庭院引用改指母带，含 AttentionClick、ApprovalHum、UnisexGuide_Greeting、Cue_02／03、FemaleChat 与 MaleChat 各 01–03、ElderMeditate 01–02。保留随机池顺序、语音时机与口型。未另外开启引导员原本未使用的旧问候语音池。实际听距内捕获引导员、村民 A、B、长者各自的播放状态，未逐条强制点播随机素材。

三个庭院脚本仅调整各自创建语音源时的挂点，优先使用原骨架下颌或头部。引导员 0.9–7 m，聊天 0.7–5 m，长者 0.7–4 m。四个交互声均为线性衰减、Spatial Blend 1、Doppler 0。下表为独立声源的实际播放次数。

| 声源 | 时长与位置 | 触发条件 | 男线 | 女线 | 退离重开 |
|---|---|---|---:|---:|---:|
| Mirror_DemoRipple | 0.8 s，0.6–5 m | 示范水波已发出，RightPalmContact 在镜面接触带内 | 1 | 1 | 1 |
| Mirror_PlayerTouchRipple | 1.5 s，0.6–6 m | 有效触镜进入 Opening，按触点定位 | 1 右 | 1 左 | 2 右、左各一次 |
| Mirror_PortalOpen_GoldResonance | 2.2 s，1.4–10 m | 同次有效交互开始显现金纹，位于框中心 | 1 | 1 | 2 |
| Mirror_PortalRecover | 1.0 s，0.9–6 m | 已开门后退离，位于镜心 | 0 | 0 | 1 |
| Courtyard_NightAmbience_Loop | 30 s，2D 循环 | 进入庭院启动，语音期间下压约 3 dB | 1，淡出至 0 | 1，淡出至 0 | 1，循环 |

示范音最初以到目标点的三维距离判断，女线曾因偏移 6.7 cm 漏响。现在按镜面法向深度 −9 至 +6.5 cm 和示范点附近 10 cm 范围一起判断，发声点取手掌在镜面的投影。最终法向间距男线 4.9 cm、女线 4.8 cm、边界路线 0.4 cm。只读取事件，未改触镜规则。原环境声在庭院临时静音，离开时恢复原状态。新环境声基准音量 0.70，加载前用 0.26 秒降至零。未加入音乐。环境循环首尾差 23 LSB，低于内部相邻差 P99 的 49 LSB。设备听感、嘶声、接缝、截断和远近层次仍需头显复听。

## 五、贴图和实际性能

- 5 份独立材质分别对应 AncientBoulderRubble、BrickworkAncientA、BrickworkAncientBigFlat、TrimAncientDecorDetails、TrimStoneSideElementsAncient。965 个庭院渲染器、2,999 个材质槽改用副本，启用 GPU Instancing。未改变建筑网格、布局、LOD、遮挡烘焙或原始共享材质。
- 碎石、普通砖、侧边饰件的底色与法线，以及精雕自发光使用 7 张 1K。近地大砖与精雕底色、法线保留 4 张 2K 庭院副本。法线使用 Normal Map，开启 Mipmap，关闭 Read/Write。常规建筑纹理为 Standalone BC7／BC5、Android ASTC 6×6。未匹配到在用材质的 Moss 不接入。
- 天空盒保留原色调、曝光约 0.38、旋转 0°。[原天空](../../Captures/Phase5/Polish/BeforeBench/Sky.png)、[2K 试装](../../Captures/Phase5/Polish/AfterBench/Sky.png)、[最终回退](../../Captures/Phase5/Polish/ReleaseBench/Sky.png)同机位比较。1600 × 900 截图取上方星野，灰度局部极大值超过相距两像素的八邻域均值 20 级的数量为 1,341 → 0 → 1,341。这是亮点保留的比较指标。2K EXR 转为 512 面后亮星明显丢失，因此庭院材质重新绑定原 2048 面 HDR。试装 EXR 保留未引用。

**测量口径**　[接入前 CSV](../../Captures/Phase5/Polish/BeforeBench/frames.csv)与[最终 CSV](../../Captures/Phase5/Polish/ReleaseBench/frames.csv)来自同一编辑器，1280 × 720，三个固定视角，各预热约 60 帧后取 120 帧中位数。UnityStats 含多次渲染提交，不能直接当作模型面数。CPU／GPU 为 FrameTimingManager，单位 ms。

| 视角 | 三角数 | Draw Calls | Batches | CPU ms | GPU ms |
|---|---:|---:|---:|---:|---:|
| 出生点 | 20,672,801 → 20,617,891 | 17,301 → 10,286 | 17,280 → 10,265 | 15.11 → 12.04 | 5.37 → 5.23 |
| 镜前 | 15,400,561 → 15,400,559 | 13,746 → 7,863 | 13,731 → 7,848 | 11.09 → 8.96 | 4.37 → 4.09 |
| 背向镜子 | 7,480,924 → 7,431,036 | 6,425 → 3,760 | 6,414 → 3,750 | 6.23 → 5.68 | 2.41 → 2.41 |

出生点实例化批次从 14 增至 1,702，Draw Calls 降低约 40.5%。同处 SetPass 从 5,408 增至 5,494。出生点 CPU P95 从 15.81 降至 12.54 ms，GPU P95 从 6.04 降至 5.69 ms。背向镜子 GPU P95 从 2.79 微升至 2.83 ms。高面数建筑仍在，重复地砖单种网格有 73 个实例、每个 6,334 三角。后续可在目标设备上单独评估 LOD 和遮挡剔除。

**贴图内存仍有代价。** 对场内材质引用的 KB3D 与天空纹理去重后，以 Profiler.GetRuntimeMemorySizeLong 求和为 586.73 → 562.74 MiB，约少 24 MiB。编辑器全局 Texture.currentTextureMemory 为 402.39 → 437.44 MiB，增加约 35 MiB。两个计数器覆盖对象与计算口径不同，不能相加。当前未证明总显存下降。需在独立构建中冷启动并按资源查明常驻副本与 UI 占用，不能将编辑器数据换算成头显帧率。

## 六、连续实测与已知问题

| 路线 | 实际观察 | 结论 |
|---|---|---|
| [男线 1×](../../Captures/Phase5/Polish/ManPass/report_boy_1x.txt) | 默认出生点，XR 射线选角与校准，27.40 m 连续移动，引导员引路、让位，自由照镜，转头再邀请，示范，右手开门，摇杆回中 0.808 s 后从距镜 0.613 m 前推。一次加载，Male，1.700 m，AwaitHostSeat | PASS，0 错误 |
| [女线 1×](../../Captures/Phase5/Polish/WomanPass/report_girl_1x.txt) | 同起点与流程，27.72 m 连续移动，靠近再邀请，示范，左手开门，回中 0.810 s 后从 0.610 m 前推。一次加载，Woman，1.700 m，AwaitInitialSitting | PASS，0 错误 |
| [庭院边界](../../Captures/Phase5/Polish/EdgePass/report_edge_cases.txt) | 40.00 m 连续移动，依次访问聊天村民、冥想长者、观星者。未受邀触镜被拒，右手开门，退离后 blend 与 glow 由 1 降至 0，粒子停止。返回后左手重开 | PASS，0 加载，0 错误 |

男女手别和再邀请路径是测试覆盖选择。两次都观察到 Notice、Look、Lead、Check、Aside、Watch，均只加载一次并完成抵达淡入。两次抵达状态的差别来自原有正式仪式分支。

- [首轮超时](../../Captures/Phase5/Polish/Girl/report_girl_first_attempt.txt)发生在尚未进入注意范围时，测试驱动已改向镜子。改为持续朝向引导员，进入注意范围后等待引路。[第二轮超时](../../Captures/Phase5/Polish/FinalGirl/report_girl_intermediate.txt)出现在前推阶段。已减少连拍干扰，让模拟摇杆在提示卡稳定后再前推并记录起点深度。两条路线使用同样的测试逻辑。正常进入仍须主动回中再前推。未改玩家判定、传送门阈值或加载逻辑。帧耗尖峰下从门槛附近立即前推的情况仍需头显复测。
- `bash Tools/Phase5/check.sh` 在 30／72／90／120 Hz 下共 173 项通过。庭院的脚本缺失数为 0。三份验收日志没有新增 Error、Exception、Missing Reference 或 Avatar 错误。正式场景加载时两线各出现 16 条与[接入前](../../Captures/Phase5/Polish/Before/audit.txt)相同的警告，其中缺脚本 10 条（空名称 5、Light prefab 5）、植被着色器 4 条、ButterflySpawn 2 条。受保护的正式场景未作修复。
- 保留[接入前既有验收档案](../../Captures/Phase5/Polish/AcceptanceBefore/)，本次结论以本页链接的三份最终报告为准。编辑器已退出 Play Mode，活动场景为已保存的庭院。
- **待头显复核**　双眼镜像和门内预览、不同身高与臂展的触达、稳定帧耗、音量和循环接缝、村民 B 下摆、引导员脚底及衣摆、手部动作过渡。还需要初次体验者独立描述他们如何理解引导员的注意、邀请和入镜时机。
