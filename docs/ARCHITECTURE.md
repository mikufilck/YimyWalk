# YimyWalk 架构与职责

源代码对照日期为 2026-12-13。复核和回归证据见 [架构审查](reviews/2026-12-05-architecture-review.md) 与 [状态记录](STATUS.md)。

## Core 与 Windows 应用

`YimyWalk.Core` 实现角色加载、仿真、显示几何、食物、台词和设置数据。`YimyWalk.App` 实现 Windows 窗口、位图、托盘、输入、设置文件与管理界面。程序集测试检查 Core 的平台依赖和 App 的 Win32 声明位置。系统调用集中于 `Windows/NativeMethods.cs`。

```text
Program → AppHost (单宿主，WinForms 消息循环)
  CharacterCatalog → CharacterLoader → CharacterDefinition
  PetSession → PetEngine → PetInstance
  DesktopWorldSurface → WindowsDisplayAdapter / WindowSurfaceResolver
  PetWindowRegistry → PetWindow → FrameSurfaceCache → LayeredWindowRenderer
  DialogueScheduler / DialogueEventTracker → BubbleWindow → PassiveLayeredWindow
  VirtualFoodSystem → FoodWindow → PassiveLayeredWindow
  VirtualToySystem → ToyWindow → PassiveLayeredWindow
  PetSocialSystem / CommandDispatcher
  SettingsDocument / RosterPlanner → SettingsStore / SettingsSaveCoordinator
  TrayIconHost / ManagerForm → 管理页的命令与查询接口
```

## 仿真、输入与设置

- `PetSession` 持有唯一用于生产会话的引擎。Windows 把鼠标手势换算成屏幕坐标和甩出速度，向会话提交开始拖拽、更新位置和结束拖拽。暂停停止仿真步进，直接拖拽仍然可用。
- 每次仿真取一份不可变 `PetRuntimeSettings` 快照。`PetEngine` 使用快照和注入的随机源、世界表面推进宠物。持久化设置用 `SettingsDocument` 校验和序列化，宿主把运行选项整体应用到会话。
- 角色定义持有不可变帧、锚点、运动默认值和台词。位置、速度、饥饿、动画以及自主行动、蓄力、攀爬和显示器挂载状态归各自的 `PetInstance`。通过 `TransitionTo` 进入新状态时重置状态与动画时钟，同一状态延续播放相位。
- `PetSession.Tick` 先准备食物认领，再推进宠物，最后提交进食。地面行走资格、饱腹、允许走动、与食物同高及进食距离各有明确检查。已消费的目标只触发一次进食事件。App 绘制食物向嘴边收缩和碎屑效果。
- `DialogueScheduler` 管理最多同时可见的台词、过期与每宠冷却。直接点击及骨头专属反应可以替换当前气泡。`BubbleRenderer` 按文字长度、DPI 和工作区绘制曲线气泡及文本。食物和气泡在绘制失败时撤掉对应效果并记录诊断。
- `SettingsStore` 保存到 `%LocalAppData%/YimyWalk`，原子替换前保留有效备份。阵容保存角色、数量和单只覆盖。恢复时从当前默认显示器重新入场。暂时缺失的角色记录会保留，显式清空会保存空阵容。

## 桌面与资源

每只桌宠对应一个分层窗口。`DefinitionLease` 保留正在使用的版本，角色热刷新后已有实例继续使用原定义。渲染缓存按最终尺寸复用 BGRA 位图、alpha 与惰性共享 `HBITMAP`，64 MiB 限额覆盖缓存本身。在用位图由 `SurfaceLease` 保持，`PetWindow` 仅坐标变化时走 `LayeredWindowRenderer.Move` 跳过位图重传，换帧时同步 `Location` 与 `UpdateLayeredWindow`。气泡、食物与玩具球共享不激活、点击穿透的 `PassiveLayeredWindow`；开启「桌宠点击穿透」时，`PetWindow` 同步切换 `WS_EX_TRANSPARENT` 与 `HTTRANSPARENT`，并保留托盘恢复入口。

窗口落脚由 App 的 `WindowSurfaceResolver` 低频枚举并筛选窗口，Core 的 `SurfaceSelector` 选择下一步会经过的可见窗口顶边。默认启用窗口落脚。关闭窗口后重新选取表面或下落。可选全屏收起和手动隐藏共同控制场景可见性，手动隐藏状态跨全屏切换保留。可选应用切换反馈使用前台进程 ID，并沿用 `program_opened` 台词组。

宿主帧定时器的配置间隔为 16 ms，仿真和窗口更新共用 UI 线程。实际画面频率受消息循环、桌面环境和工作量影响。静态且位置不变的宠物跳过呈现。管理器刷新、批量生成和设置保存各有自己的 WinForms 定时器。

## 管理器与验证

五个页面依赖各自所用的 `IPetCommands`、`ISceneCommands`、`ISettingsCommands` 和 `IAppQueries`。角色选择读取只读定义，桌宠页读取实例投影。`ManagerForm` 协调页面和手账翻页。布局复用 `SettingRows`、`UiLayout` 和 `ThemedListView`，单只覆盖复用 `NumberOverrideEditor`。页面命令可用假实现验证，焦点、DPI 和点击穿透仍通过 Windows 桌面验收。

角色包数据契约、测试和运行入口分别见 [角色格式](CHARACTER_FORMAT.md)、[测试指南](TESTING.md) 与 [仓库索引](INDEX.md)。
