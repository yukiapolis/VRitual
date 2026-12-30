# VRitual 庭院研究记录规范 v1.0

设计依据为 [庭院交互设计](Courtyard_Interaction_Design.md) 的三项决定、统一动作语言和镜前恢复规则。仅观察庭院已有状态，不改变反馈、门槛、角色分支或加载时机。本文不包含记录器实现。两种角色使用同一测量方式。未回应、转身或拒绝均不判错误。

## 三种证据

1. **面向**。头显前向与目标方向的夹角是注意代理，无法证明眼睛注视，更不能证明已理解。
2. **理解**。如研究方案允许，体验后独立提问“你觉得引导员刚才想让你做什么？”。离线以随机试次号关联；先记录自由回答的编码，再看行为。编码 touch / enter / both / other / unsure，未问留空。双人独立编码，有分歧保留原码和裁决。日志不存录音或回答原文。
3. **行动**。由控制器确认再接触、有效触镜、退离和进入。不得从朝向、停留或成功进入反推理解。报告可交叉列联，例如按理解编码分组看有效触镜率，并单列缺访。

## 文件和时钟

应用私有 persistentDataPath/VRitualStudy/<session_id>/ 下选用 events.jsonl 或等价 events.csv，二者只写一种。离线生成 trials.csv、npc.csv、attempts.csv，理解编码额外来自访谈表。UTF-8，CSV 首行字段名、逗号分隔，字符串按双引号转义，小数点为点。JSON 空值 null，CSV 空字段。0 表示确实观察到零，禁止用 −1 表示缺失。时长均为整数毫秒，距离米，角度度。示例均为虚构数据。

|通用字段|类型及定义|
|---|---|
|schema, build, config_id|string，版本、构建与冻结参数集；参数集存各组实际半径、角阈、显示刷新率、触镜与入口判定版本|
|participant_id, session_id, trial_id|string，随机被试号、每次启动随机号、试次唯一号。重新开始另建试次，重试加载沿用原试次|
|seq, t_ms|会话递增整数、从会话开始的单调实时时钟。相同时间按 seq 排序，半开区间 [开始,结束)|
|event, target, value|string，事件、对象、分类值。数值另放 number，可空浮点|
|demo_id, activation_id, load_id|试次内从 1 递增的可空整数。示范、每次成功激活、每次加载分别编号|
|valid, reason|bool 与可空枚举，标记对应传感器及状态是否有效、排除或中断原因|

事件示例（每行一个 JSON 对象）

    {"schema":"1.0","build":"pilot","config_id":"C01","participant_id":"P704","session_id":"S82","trial_id":"T09","seq":37,"t_ms":24800,"event":"demo_end","target":"guide","value":"completed","number":null,"demo_id":1,"activation_id":null,"load_id":null,"valid":true,"reason":null}

## 事件字典与字段表

|事件|触发边界及载荷|
|---|---|
|trial_start, role_selected, calibration_confirmed|选角界面可用、实际确认角色、手动确认校准。value 使用原角色分支 male / female，不代表被试性别。number 为确认时地面至头显高度，未经验证不得称为真实身高。保留重新确认历史|
|explore_start, trial_end|自由探索可用、移交结束或退出。结局 handed_off / quit / interrupted / load_failed。未写末行以 incomplete 标记|
|near_on/off, face_on/off|分别记录进入/离开近区、开始/结束面向的边沿。target 为 guide、chat_pair、elder、stargazer。两类可独立起止|
|star_face_on/off, star_shared|目标为 StarTarget_1_NE / 2_SSW / 3_ENE 的完整场景名。按当前目标有效、无遮挡且在实际容差内计头向。成功以 SharedStar 事件为准，星空不累加到面向人物的时间|
|mirror_observe, guide_recontact|进入 Observe、InvitedBy 首次从 None 变为 Facing 或 Approach。value 为 turn / approach。示范等待期间不重记；中断后新一轮独立记录|
|demo_start, demo_ripple, demo_end, demo_cancel|进入 Demonstrate、示范首次涟漪、正常进入 AwaitTouch、示范中断。中断不构造结束时刻|
|touch_valid, portal_ready|AwaitTouch → Opening，记录 left / right；Opening → Open 单独记。普通照镜、示范期间已贴手、身体擦碰均不计。有效手须先离开再新触碰|
|portal_recover|Opening 或 Open 回到普通反射且已撤销激活。reason 为 retreat / tracking / frame_gap / reset / unknown。每个 activation_id 最多一次|
|entry_commit, load_begin, scene_loaded, handoff_ready, load_failed|Open → Loading 的新输入、发出场景请求、收到目的场景加载回调、现有入口确认角色与校准已移交、加载失败。entry_commit.value 为 stick / button / ambiguous。重试新建 load_id|
|gap_begin/end, dropped, pause/resume|跟踪丢失与恢复、事件丢弃数、暂停与恢复。reason 标记 head / hand_left / hand_right / frame_gap 等。恢复时重新建立基线，禁止合成转头或靠近|

**观测口径。** 从 explore_start 到 entry_commit 或退出，在有效头显时段累计。近区为头显到 NPC 的水平距离 ≤ interactionRadius（代码默认 2.8 m），面向为复用已有无遮挡和可见范围且头向夹角 ≤ attentionAngle（默认 25°）。记录运行配置，不能把默认值当作实测。复用 LobbySocialPerception 已算的单人结果，聊天两人按任一成员满足取时间并集，不能用 PartnerLeads 选中的距离替代最小距离。Mutual 额外要求 NPC 面向玩家，不能代替玩家单向面向。无可用角度时记缺失，不新增射线。星目标按现有 tolerance（默认 20°）。不同组可同时驻留，跨组总和可超过试次时长。

**镜前口径。** 以 LobbyMirrorFlow 实际判定为准。自由照镜后才接受新信号。现版先判主动靠近，再判转离后重新面向持续 0.35 s，同帧皆满足记 approach，另可记并发标志。NPC 移动、出生朝向、恢复抖动不算。实际进入只认激活后重新回中再前推越界，或可确认后的新按钮输入。若两条分支同时成立且无法判断来源，记 ambiguous。失去追踪或帧间隔超过 250 ms 优先归入失效。仅有效追踪且玩家退出近区引起的复原计 retreat。加载失败回 Open 不算复原。

## 离线统计

|表与粒度|输出列及计算|
|---|---|
|trials，每试次一行|participant_id, session_id, trial_id, selected_role, calibrated_hmd_height_m（探索前最后确认值）, calibration_count, first_recontact, demo_count, first_touch_rt_ms, retreat_count, entry_mode, transfer_ms, load_ms, load_attempts, outcome, valid_ms, gap_ms, dropped_n, quality_flag|
|npc，每试次固定四行|trial_id, npc_group, dwell_ms（near 区间并集）, facing_ms（face 并集，可在远处）, facing_near_ms（两者交集）, visits, first_face_ms（探索起点至首次面向）, valid_ms, facing_share（facing_near_ms / dwell_ms，分母为零留空）|
|attempts，每个示范及后续激活分行|trial_id, demo_id, activation_id, recontact_mode, demo_start_ms, demo_end_ms, touch_ms, touch_hand, rt_ms, recovery_reason, load_id, entry_mode, transfer_ms, censor_reason。无触碰保留空激活行，多次加载按 load_id 展开，统计去重|
|interview，每试次一行|trial_id, asked, coder_a, coder_b, intent_code, confidence（可选 1–5 自评）。无访谈时理解未知|

- 主反应时为首个完整示范结束到该示范首次有效新触镜的差。辅助量可报告从 demo_ripple 开始的差，不能混用。退离再激活不重复计算首触。新示范、退出、暂停、关键跟踪中断前未触碰时右删失，记录观察截止时间。不得把后续成功递补为首次成功。
- 每个 load_id 单独计算 load_ms = scene_loaded − load_begin；transfer_ms = handoff_ready − entry_commit。只用现有可观察回调。若只能看到 scene_loaded，保留 load_ms 并令 transfer_ms 为空，不修改正式仪式。加载耗时使用实际时钟，保留失败行。成功试次取最终成功方式。
- 合并重叠失效区间，近区与面向截到可观察窗口。跟踪恢复延续原驻留时不额外计 visit。手失效仅影响涉及该手的指标。退出、丢行、未闭合段标记质量问题，不补零。按被试聚类，报告有效人数、删失比例、两类再接触比例、反应时中位数与四分位距。若含删失，另报告生存分析或明确仅成功样本。

## 开销和数据保护

记录默认关闭，按研究授权启用。只订阅已有状态变化，主线程写预分配定长结构环形队列（建议 4096 条），不得逐帧写盘、拼字符串、加射线、拍照或采集连续头手坐标。后台线程批量编码，每 2 秒或 128 条落盘，暂停、移交和退出请求刷新，不阻塞加载。队列满则计丢弃并标记受影响试次，磁盘异常停记而不影响体验。禁止后台访问 Unity 对象。

无法保证开启后绝对零开销。目标为稳态主线程 0 B GC/帧、无同步文件 I/O，真机同路线开关各三次比较 CPU 帧时 P95、日志耗时及丢行，建议记录器 P95 <0.1 ms 且丢行 0。仅存随机号，分离映射表，按研究批准的保留期限制访问及清理。禁止姓名、设备号、精确墙钟和原始音视频。

## 验收样例（合成，非实验结果）

- 聊天 A 近区 [1000,4000)，B [3000,6000)，面向 [2000,4500)，无失效。驻留 5000，面向 2500，比例 0.5。
- 12,400 ms 示范结束，13,250 ms 新触镜，退离一次再触镜，按钮在 20,000 ms 生效，21,230 ms 确认移交。首触 850 ms，退离 1 次，移交 1230 ms。
- 已贴手不离开、加载失败、失去追踪三种情况分别验证无假激活、无假退离、无假反应时。主动走开且未回应保留观察截止，不填写理解失败。
