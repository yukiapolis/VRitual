# 4.3 · 安静的回应

保留 LobbyProximityAmbientVoice 的呼吸与低声哼唱。由 LobbyElderBehavior 协调抬头和点头，避免重复驱动脊柱。

- 路过不打断冥想。玩家靠近并短暂停留后，长者缓慢抬头。
- 持续面向他时，长者轻点一次头。若玩家随后点头，稍作停顿后给予一次更清晰的回应。
- 玩家没有回应、转身或离开时，长者缓慢低头恢复。无挥手、招呼、任务提示或正式礼仪示范。

验收时比较经过和停留，确认低头看手不会重复触发点头，呼吸和头部动作不互相覆盖。保存至 Captures/Phase4/Elder/。

## SEQ 22 实现与 SEQ 23 验收

- 沿用长者根节点上的 LobbyProximityAmbientVoice 和 LobbySocialPerception。新版协调器在 Start 标记参与者，声音组件在运行时自动接入 LobbyElderBehavior，无需手工再挂头部控制器。长者保持原有坐姿与呼吸，互动时降低哼唱音量，缓慢看向玩家。等待时轻点头，收到 Nod 后停顿约 0.22 秒再明显点头一次。
- Neon 核对座凳垫面朝上和坐姿贴合。旧 CourtyardCast 在检测 StoolCushion 后采用长者旋转乘 Quaternion.Euler(-90,0,0)、局部缩放 (1,1,1.21)、沿正面偏移 0.035 m，作为手工修正参考。不要启用旧脚本。测试路过、静候、点头、挥手、离开、重复靠近及禁用恢复。
- 追踪回归需先进入邀请，再禁用模拟头显，确保至少两次 Coordinator.Update 实际执行后检查 LastUpdateFrame、LastClearFrame、Owner 和动作状态。恢复后必须重新积累关注。记录模拟设备状态，异步等待不足时标记未测。
