# 4.1 · NPC 如何判断玩家在回应

建议把距离、视线与遮挡放入 LobbySocialPerception，转头转身由 LobbyAttentionController 单独控制。LobbyPlayerGestureDetector 汇集玩家动作，LobbySocialCoordinator 协调主动邀请。沿用已有兼容组件，避免多个脚本同时写同一骨骼。

- 使用头显位置计算水平距离，头显前向与 NPC 面部方向夹角估计注意力。头朝向不能当作眼动。视线被墙或柱遮住时暂停判定。NPC 也需有合理视野，身后接近可先引起转头，不能隔墙问候。
- 初值为 4–6 m 发现、1.5–3 m 交流、25° 内保持 0.6–1 s 认可关注。退出距离大于进入距离。反应延迟 0.3–0.8 s，头先动、身体后转，保持自然角度。各角色可覆盖。
- 待机 → 发现 → 关注 → 邀请 → 等待 → 确认 → 恢复。任一步离开或失去追踪都可安全中断。恢复后重新判断，不能沿用旧手势或累计丢失时间。
- 挥手检测任一有效手在抬起后相对躯干左右往返，点头检测头部俯仰后回正。仅接受邀请后新发生的一次动作。过滤走路摆臂、瞬移、看镜子低头、持续按键及重复采样。无手部追踪时允许持续面向或接近。
- 同时只允许一组主动邀请。优先维持玩家已回应的对象，再考虑正面关注、距离和主线。后台交谈可继续，避免盖过邀请声音。离开、超时、禁用和换场景均释放占用。冷却 15–25 s，主线恢复不受冷却阻断。

## SEQ 20 已实现 · SEQ 21 场景接入单

先确认 Editor 已完成 reload。以当前庭院副本做检查，再保存通过的绑定。不要运行重建生成器。保持原始场景和旧版资源可回退。

1. 只挂一个 LobbySocialCoordinator，在场景加载前启用。rig 绑定 XR Origin，viewer 绑定 HMD 相机，左右手绑定实际控制器 Transform。沿用 RitualXRInput.IsTracked，模拟器也要发送 tracked 标记。blockers 保留墙和柱，排除纯装饰与独立的玩家代理碰撞层。不要把整个场景根节点当作 rig。
2. 在 Guide、Elder、CompanionA 根节点各挂 LobbySocialPerception，face 绑定头骨，三个组件分别加入 actors 一次。A 代表谈话组，B 留给后续联动。Guide 勾 guide。后续观星者加入时关闭 acceptPassive，单独处理天空目标。不要在不存在的观星者上创建占位绑定。
3. 初次集成用副本开启 replaceLegacyCast 后从头加载。旧版在 sceneLoaded 实例化 CourtyardCast，核心行为发生在 Start。协调器执行顺序 −100，在当前场景停用尚未运行的旧组件，保留其资源。若出现 already running，停止并重载，禁止在已运行的场景热切换。关闭开关并重载可恢复旧逻辑。检查仅一条停用日志、没有额外观星者、没有强制换控制器或关闭 Chatter。新分支暂时缺少旧版自动生成的草地、凳子和观星者，逐项核实并在后续接入，不能当作视觉验收通过。
4. LobbyAttentionController 为可选转头组件。先用无其他骨骼驱动的测试角色验证，turnBody 默认关闭。不要叠加在旧向导或其他正在控制头骨的脚本上。原 LobbyOrientation 和 LobbyGuideBehavior 的问候、聊天音频与后续手势反馈仍待各自阶段迁移。本轮不把旧 UI 当作新系统回应。
5. 运行时通过协调器组件菜单 Log current social state 检查状态。测试接近、擦肩、背后、隔柱、两对象同向、已获得邀请再靠近别人、左右挥手、点头、静候、离开、追踪丢失和恢复。观察 Owner 是否唯一，丢失后是否清空。短暂停留和持续观察应产生不同结果。完整记录至 Captures/Phase4/Baseline/SEQ21，区分已测和未测。

后续角色读取 Encounter.State 和 Response 的变化，一次性触发动画。外部行为可在 WaitForResponse 调用 Respond 或在需要让出时调用 Finish。观星者需在 SEQ 24 扩展专用响应和阶段时长；当前时间窗面向通用问候。禁用或移出时检查占用释放。

离线复核运行 `bash Tools/Phase4/check-seq20.sh`。依赖本机 Unity 6000.0.63f1、已有的输入程序集及本地庭院脚本。32 项检查覆盖纯状态、选择规则和手势样本，未运行物理、Animator、Unity 生命周期或头显。
