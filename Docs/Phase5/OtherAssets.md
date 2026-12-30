# SEQ 37 · 会话 B 其余 13 项庭院资产核查

2026-12-30 · Unity 6000.0.63f1 · `OpeningCourtyardPreview`。本表只检查其余 13 项，使用沙丘替换前的基线和当前代码。新沙丘、仪式主人外观和 R2 动作单列在本轮接入报告中。本表所列资产与行为均未改动。

**状态说明**　① 已导入且当前有生效路径　② 已导入但未绑定　③ 尚未导入或实现　④ 已有替代版本或等效实现　⑤ 存在冲突或需进一步处理。一个项目有多个版本或功能时分别标明。① 表示资源有明确使用者，不保证随机池每一项都在本次运行中被选中。

本次核查以接手时的目录和庭院为准。离线制作仍在继续，其他会话随后写入的源文件不在这次绑定范围内。

## 核查结果

| 项目 | 状态 | 证据和当前处理 |
|---|---|---|
| 01 建筑 LOD | ③ | `Architecture_LOD_R2` 的 9 组、18 个 FBX 均无同内容导入件。编辑态有 2 个旧五级 LODGroup，均未激活，关联 `lod.fbx` 的 10 个 MeshFilter。实际场景预制体中 `1.fbx` 的 1,169 个及 `portal2.fbx` 的 26 个 MeshFilter 均没有 LODGroup 祖先。保留现状。 |
| 02 建筑、地面和环境贴图 | ① ② ③ ④ | ① 5 份独立建筑材质共 2,999 槽，使用 7 张 B 版 1K。④ 地面大砖与精雕的底色和法线采用 4 张原始 2K 庭院副本，逐字节匹配 `Assets/new/Material/textures`，相应 4 张 B 版 1K 未导入。③ Moss 3 张无导入匹配。② `NightGalaxy_Court2K.exr` 已导入但未被天空盒引用，④ `Court_NightGalaxy` 使用原版 `NightGalaxy.exr`，实取 2048² BC6H。按[原试装对照](Asset_Polish_Integration.md)保留星点。 |
| 03 引导员衣摆和裤腿 | ① | `Lobby_Unisex_Test` 的 14 个蒙皮网格均已引用 R1 `UnisexGuide_Refined_Court.fbx`，GUID 前缀 `d53d6aa5`。既有 Avatar、`Guide_Phase5_Albatross` 和 `bod.003` 上的 Mouth_Open、Mouth_Ooh、Eye_Blink 保留。[此前 Unity 衣物抽样](Asset_Polish_Integration.md)可对照片段交叉面片计数为 0。 |
| 04 聊天村民 A 和 B | ① ③ ⑤ | ① A 的 16 个、B 的 30 个蒙皮网格分别使用 R1 `AlbatrossWoman_Refined_Court` 和 `AlbatrossMan_Refined_Court`，GUID 前缀 `254719f2`、`697227a0`。保留 `Villager_Phase5_TalkA/B`。③ `CompanionB_ClothR2.fbx` 未导入。⑤ 旧版 Unity 检测在 B 交谈时仍有 13 对交叉面片。离线试验未复现该处，不能宣布已修复。 |
| 05 长者、观星者 | ③ ⑤ | `Elder_ClothR2` 与 `Stargazer_ClothR2` 未导入。两个实例各 30 个蒙皮网格，仍为原始 `AlbatrossMan_Refined.fbx`，GUID 前缀 `02819b6c`。控制器分别为 `Elder_Phase5_Meditate` 和 `Villager_Idle`。保留原版，深屈髋和仰卧恢复动作的腰部交叠需另测。五名 NPC 编辑态均有有效 Humanoid Avatar。 |
| 06 选角与提示 UI | ① | 7 张 PNG 全部匹配。选角 SelectPanel 和动态 RitualOrientationPanel 四边均 168 px。按钮 304 × 76，边框左右 96、上下 52，Normal、Highlight、Pressed 由 Sprite Swap 驱动。Role_Star 与 Role_Ripple 均为 246 × 246。脚本 [CourtyardPolishUI](../../Assets/Lobby/Phase5/Polished/CourtyardPolishUI.cs) 装饰原选角和运行时生成的提示卡，角色映射未改。 |
| 07 庭院语音母带 | ① ⑤ | 13 条同名 WAV 内容和序列化引用均匹配。① 聊天池各 3 条，长者 2 条，引导员和观星者共享 AttentionClick、ApprovalHum。⑤ 旧 Greeting、Cue_02、Cue_03 在 `LobbyGuideBehavior.humClips` 中有引用，但当前引导员不读取该池，未重新开启播放。与庭院同内容的首次问候用 Click、Hum 位于 `Resources/FirstGreeting`，GUID 不同。 |
| 08 玉镜与夜晚声源 | ① | 5 条 WAV 均由 [CourtyardPolishAudio](../../Assets/Lobby/Phase5/Polished/CourtyardPolishAudio.cs) 引用。Mirror_DemoRipple 由示范触点和 RightPalmContact 距离触发。Mirror_PlayerTouchRipple 与 Mirror_PortalOpen_GoldResonance 由有效开门触发。Mirror_PortalRecover 由退离恢复触发。4 个独立 3D 声源的 Doppler 均为 0。Courtyard_NightAmbience_Loop 为 2D 循环，入场启动，加载时淡出。[此前事件日志](../../Captures/Phase5/Polish/EdgePass/audit.txt)与本轮绑定分开核对。 |
| 09 四条石板脚步 | ③ | `Courtyard_Footstep_Stone_01…04.wav` 四条无同内容导入件，无庭院播放路径。[RitualHostMotion](../../Assets/Scripts/RitualHostMotion.cs) 动态读取的是正式仪式主人的 `Interaction/Footsteps/BarefootStep1…4`，用途不同。 |
| 10 火盆循环 | ③ | `Courtyard_BrazierFire_Loop.wav` 无同内容导入件。庭院未查到该音频的声源或加载路径。 |
| 11 目标星柔光 | ③ ④ | ③ `StarTarget_Halo_Soft.png` 未导入。④ 三个目标均已有 Glow 子物体与 [LobbyStarFeedback](../../Assets/Scripts/LobbyStarFeedback.cs)。SharedStar 可触发现有 0.70 s 缩放脉冲，场景强度为 0.35。该效果没有使用新光晕贴图。以对象 `1_NE / 2_SSW / 3_ENE` 为准，旧材质名的方位缩写有差异。 |
| 12 观星者双侧开放手掌 | ③ ⑤ | 两份 `Stargazer_OpenPalm` JSON 是离线姿态资料，未导入。已有 [LobbyStargazerBehavior](../../Assets/Scripts/LobbyStargazerBehavior.cs) 依目标选同侧手臂，在 LateUpdate 驱动上臂、前臂和手腕。当前 `Aim(2, index, blend)` 按指轴对星，新掌心和手指旋转尚未重定向。直接叠加会造成腕部重复写入。 |
| 13 实验数据记录 | ③ | [Telemetry_Spec v1.0](Telemetry_Spec.md) 已有。[LobbySocialState](../../Assets/Scripts/LobbySocialState.cs)、[LobbyMirrorFlow](../../Assets/Scripts/LobbyMirrorFlow.cs) 与观星行为已暴露状态、邀请来源、触手和 SharedStar 等信号。项目中未查到把它们按试次写入 VRitualStudy、events.jsonl 或 events.csv 的记录器，亦未查到相应埋点事件名。编辑器验收和性能 CSV 不计为被试数据。本次未启用记录。 |

## 证据与限制

- [离线内容比对](Art37/inventory.tsv)逐一检查 72 份文件，排除排版、预览及不在 13 项中的资产。按文件长度筛选整个 `Assets` 下的候选文件后比较 SHA-256。36 份有内容相同的导入件，36 份没有。两条语音同时匹配仪式副本，表内保留多条路径。出现不同哈希的同名文件不算匹配。因 Click、Hum 两份副本各占一行，清单共 74 行数据。源文件目录均相对于 `BlenderAssets/Phase5_Polish/`。
- [Unity 引用清单](Art37/bindings.tsv)记录文件路径、GUID、SHA-256、庭院 YAML 直接引用次数、经预制体和材质等文本引用可达性及部分导入设置。建筑贴图启用 Mipmap，关闭 Read/Write，普通图使用 sRGB，法线使用 Normal Map。Standalone 为 BC7/BC5，Android 为 ASTC 6×6。18 个已导入 WAV 文件均核为 48 kHz、16 位 PCM、单声道。文本引用次数不等于绘制次数，也无法独立证明运行时播放。
- [编辑态快照](Art37/evidence/audit_edit.txt)读取当前 Unity 场景中的 Renderer、Animator、材质、UI、AudioSource 和脚本字段，包含非激活对象。旧 LODGroup 来自模型层级，不能仅按 YAML 搜索结果判断。时间与参考范围见[离线交接](Asset_Polish.md)、[庭院规范](Courtyard_Interaction_Design.md)和[上轮实测](Asset_Polish_Integration.md)。
- [运行态快照](Art37/evidence/audit_play.txt)确认 5 个 NPC 的 Humanoid Avatar 有效，运行时 Image 和按钮状态已引用全部 7 张 UI 图，动态提示卡与 468 × 94 的确认按钮已创建，选角期间暂不显示。玉镜与夜晚 5 个声源均启用，环境声已开始循环。快照只反映当前帧，单次播放和退离恢复需按完整路线的触发记录判断。
