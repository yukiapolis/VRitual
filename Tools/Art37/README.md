# 正式仪式连续验收

供 Unity 6000.0.63f1 编辑器使用。依赖本项目的 Phase5CourtyardAcceptance、Phase61Acceptance 和已配置的 XR Device Simulator。安装前确认当前工程已包含这两个验收脚本。若缺少未提交的 6.1 依赖，先恢复对应工作区版本。工具不运行场景重建器。

本轮提交仅包含美术、表现层和验收源文件。独立检出时，若缺少对应 Phase 6.1 交接版本，请保留这些验证脚本在 Tools 下。Player 与 Editor 的正常运行无需它们。会话 B 的离线附件也无需参与构建。

## 安装和运行

1. 在保存完毕的 OpeningCourtyardPreview 编辑状态下，确认 Unity 当前已退出 Play Mode，检查现有 Git 改动。把 `Tools/Art37/EditorSources/` 下的 C# 文件复制到空的 `Assets/Editor/Art37QA/` 临时目录。不要在现有脚本上覆盖。使用 `git apply --check Tools/Art37/Continue.patch` 检查交接点，再用 `git apply Tools/Art37/Continue.patch` 增加一行回调。若目录不同，按实际路径替换补丁文件位置。不要复制第二份 Phase61Acceptance 类。
2. 等待 Unity 刷新和编译，分别执行 `Tools/VRitual/Art37/Full Boy Spawn to Exit (1x)` 与 `Full Girl Spawn to Exit (1x)`。也可以通过编辑器调用 `Art37Full.Run(1)` 或 `Art37Full.Run(2)`。每次单独运行一条，先等上一条回到编辑模式。接管后无进展超时 75 秒，全程上限 720 秒。
3. 在 `Captures/Art37/Full/Male/` 或 `Captures/Art37/Full/Female/` 阅读 `report.txt`，并检查同目录的 `courtyard.txt`、`first-greeting.txt`。报告每次按角色重写。截图为 Unity 当前场景内临时旁观相机的单帧渲染，只采用当前报告列明的 Captured 项。旧截图可能保留，不可据此认定当前运行已通过。
4. 结束后退出 Play Mode，使用 `git apply -R --check Tools/Art37/Continue.patch` 和 `git apply -R Tools/Art37/Continue.patch` 移除验收回调。仅移除本次添加的临时脚本及其 Unity 生成的 meta，保留原本存在的工作区改动。

## 取样与复核

- 所有编辑态命令都以已保存的庭院为起点。`B37DunesEditor.Capture("Before")` 使用原场景，`B37DunesEditor.Capture("After")` 用同一位置的预览副本拍摄并恢复，均记录到 Captures/Art37。两次都不会保存场景。
- 对于已接入的资产，使用 `B37Check.Analyze()`、`B37Import.Inspect()` 复核依赖，使用 `B37Pose.Run(false)` 和 `B37Pose.Run(true)` 在临时预览场景中用同一 R2 动作比较原版和 R2 网格。Unity Humanoid 逐帧采样 0–264 帧，按姿势临时烘焙当前蒙皮，仅独立取景时排除其他角色的蒙皮。请确认返回的根位移与收尾误差接近 0，坐稳时双踝相交量超过 0.08 m、纵深差超过 0.06 m。
- 在启动指定路线前调用 `B37Bench.Set("After")` 可记录该次运行的两个 36 帧窗口。第一个采样点为庭院站高校准完成，第二个为主人入座后的首次对话。提交的 Before 是接入前记录，不能在已启用沙丘后仅靠把参数改成 Before 就重现。请在另一个独立副本中测试基线，或按接入报告说明回退。运行处于播放状态时不要修改配置。
- 主人对照组使用 `B37Build.Activate(false,false)`、`B37Bench.Set("Control")`，女线模拟入座及全程。要恢复接入，请先运行修订版独立姿态验收，再执行 `B37Build.Activate(true,true)`。此步骤会保存配置，结束后确认两个开关均开启。日常仅运行测试时无需切换配置。
- `B37Live` 只读观察模拟路线，记录原始缺脚本数、眼睑闭合、坐姿切换、搭膝 IK 所有权、真实镜面纹理和少量关键帧。`B37Bench` 与 `Art37Full` 取景相机只在抓帧时创建，立即释放。未录制视频。没有输入设备的真实佩戴、音质、舒适度或移动端 GPU 结论。
- `B37Import` 的重导入函数、`B37Build.Build/Motions` 和 `B37DunesEditor.Prepare` 是初次构建工具，在已交付的资产上不要重复执行。`B37Build` 的单位转换、权重映射和控制器派生保留为可审查源代码。

## R3 定向检查

- 在独立预览中调用 `B37Pose.Run(true,false)`、`B37Pose.Run(true,true)` 检查 F 网格。用 `B38Star.Dense=false`、`B38Star.Run(false)` 和 `B38Star.Run(true)` 比较 S 正放和逆放。Dense 只影响留图数量。B38Fit 的统计见各自的 fit.tsv。未启用 S 服装。
- 运行 `Art37Full.CheckHands()` 从出生到男主人休息手势、问候、洗手和擦手。验收器在洗手流程自然完成后结束，输出 Captures/Art37/Focused/Male。仅对已走过的阶段判定。女线用 `B37Bench.Set("After")` 后接 `Phase61Acceptance.RunFromSpawn(2)`，结束于首次问候。
- 可选的 `StarFollow.patch` 仅用于给庭院边界验收增加模拟转头看目标星的操作。应用前用 git apply --check 校验，测试后用 git apply -R 还原。先检查报告内独立的 SharedStar 记录，单看 edge 的原生判定只能确认互动开始。
- `B38Garments.Build()` 从三个 Generic、NoAvatar、无曲线无材质的部分 FBX 构建网格。`B38Garments.Activate(true,true)` 选择 M、F 两组。已保存的资产无需重做。

## 判定范围

使用已有庭院模拟设备输入完成选角、校准、移动、引导和入镜，再沿用 Phase 6.1 的输入及判定完成落座和首次问候。在原验收写完通过记录并交给 Conversation2 后，本工具才通过 Input System 注入模拟 HMD 和左右手柄状态。工具不会设置业务状态、触发成功回调、移动 NPC 或颠倒原本的动作和时序。

男线实际模拟洗手、擦手和被喂水。女线按现有规则旁观洗手，自行接杯、举杯、放低并交回。两线均使用右手从碗中取核桃。女线模拟点头，男线等待系统自己的应答替代按钮可用后点击。若当前场景已开放麦克风且实际收到了有效应答，报告如实记录现有程序返回的方法。本工具不申请新权限、不打开或录制麦克风。

通过要求包括三轮各三次俯身与触顶、膳食和饮水计数正确、告别完成、托盘器物收齐、男女主人按顺序离场，且到达一次 ExperienceComplete，期间无 Error、Exception 或 Assert。警告独立列出。报告中的帧耗含编辑器、脚本和截图开销，不能作为实际 VR 性能结论。
