# VRitual 当前体验入口

在 Unity 中直接点 Play：从最新庭院开始，熟悉操作、靠近引导员、选择角色，然后进入最新仪式流程。每次重新 Play 都会清空上一次的角色选择。

需要手动恢复默认入口时：Tools → VRitual → Start Here。这个菜单也会关闭自动测试输入。

当前构建启用的场景：
1. Assets/Scenes/Diagnostics/OpeningCourtyardPreview.unity
2. Assets/Scenes/Diagnostics/OpeningRitualPreview.unity

虽然文件夹名仍叫 Diagnostics，这两个是当前最新体验使用的场景。原 Select/Main 保留作旧版本参考，不再作为当前构建入口。

角色选择跳转已在运行时实现，不依赖 Codex、MCP 或编辑器临时替换按钮事件。

此项目已配置上述构建场景，但尚未在本轮生成或验证 Windows 可执行文件。当前 Mac 缺少 Windows Build Support；头显体验也尚待对应设备核验。
