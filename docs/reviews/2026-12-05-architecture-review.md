# 2026-12-05 架构复核

基线 `ad6352d`。复核角色加载与资源租约、会话与仿真、设置与阵容、Windows 窗口和渲染、管理器及桌面验收工具。基线本地实跑 Core 195 项和 App 25 项。审查时 GitHub 默认维护分支最近 25 次 `dotnet.yml` 均成功。R01–R13 的历史修复及边界见 [修复记录](2026-11-01-remediation.md)，本次验证见 [状态记录](../STATUS.md#2026-12-05-架构复核与双语说明)。

## 已确认并处理

| ID | 基线证据 | 处置 |
| --- | --- | --- |
| AR01 | `PetSession` 自有引擎，每个 `PetWindow` 又创建一份默认引擎处理拖拽。基线拖拽方法没有读取全局配置。桌面验收已明确要求暂停时仍能进行直接操控 | 拖拽命令统一由 `PetSession` 接收，以实例 ID 查找目标并检查状态。窗口只识别手势、计算坐标与速度。Core 测试和单屏桌面输入验证保留暂停拖拽及捕获丢失行为。[会话](../../src/YimyWalk.Core/Simulation/PetSession.cs) · [窗口](../../src/YimyWalk.App/Windows/PetWindow.cs) · [桌面输入工具](../../tools/DesktopInputSmoke/Program.cs) |
| AR02 | 运行配置散在引擎可写属性中，会话逐项转发。保存用的 `SettingsDocument` 原本就可序列化 | 引擎每步读取不可变的 `PetRuntimeSettings`。运行数值在构造或复制快照时统一归一化。设置文件继续在 IO 边界严格校验，App 一次应用整份快照。[运行配置](../../src/YimyWalk.Core/Simulation/PetRuntimeSettings.cs) · [设置格式](../../src/YimyWalk.Core/Settings/SettingsDocument.cs) |
| AR03 | 蓄力、攀爬、显示器挂载、自主计时等同级字段混在 `PetInstance` 中 | 按用途分组，单宠继续持有各自的状态。步进提取了待机和行走两个处理分支，保留其余已有的状态处理方法。[实例](../../src/YimyWalk.Core/Simulation/PetInstance.cs) · [内部状态](../../src/YimyWalk.Core/Simulation/PetSimulationState.cs) · [引擎](../../src/YimyWalk.Core/Simulation/PetEngine.cs) |
| AR04 | 赋值 `State` 时隐式归零状态与动画计时 | `State` 只读，`TransitionTo` 显式切换并归零。状态未发生变化时保留计时，原有动画回归覆盖帧切换。[实例](../../src/YimyWalk.Core/Simulation/PetInstance.cs) · [动画回归](../../tests/YimyWalk.Core.Tests/AnimationRegressionTests.cs) |
| AR05 | `Idle` / `Walk` 反复判断，移动只检查 X 到达，消费检查二维距离。当 X 差 1.8、Y 差 1.5 像素时，桌宠能停止却吃不到同高容差内的食物 | 分开定义地面移动资格、接近资格与进食距离。会话负责准备认领、步进、提交消费，新增二维距离和暂停行为回归。[食物系统](../../src/YimyWalk.Core/Simulation/VirtualFoodSystem.cs) · [会话命令回归](../../tests/YimyWalk.Core.Tests/SessionCommandTests.cs) |
| AR06 | 五个管理页直接接收 `AppHost`，页面事件要构造宿主才可验证 | 五个页面只接收所需的命令和查询，预览缓存显式传入。用假实现构造首页并触发真实菜单项，验证投放、暂停与继续回调。保留管理器和托盘的宿主接线。[接口](../../src/YimyWalk.App/UI/ManagerContracts.cs) · [页面测试](../../tests/YimyWalk.App.Tests/ManagerPageTests.cs) |
| AR07 | 气泡和食物各自实现 Win32 无激活与输入穿透窗口契约 | 提取共享 `PassiveLayeredWindow`，两个窗口分别保留各自的位置和绘制。跨进程点击穿透及焦点通过真机测试。[被动窗口](../../src/YimyWalk.App/Windows/PassiveLayeredWindow.cs) |
| AR08 | 隔离设置目录内只提供 slime，保存的角色暂时缺失。退出后原阵容被回退宠物覆盖 | 保存未恢复条目和单只覆盖，把仅用于启动回退的显示实例排除在持久阵容外。显式清空仍会清空记录。回归覆盖改设置后退出。[宿主](../../src/YimyWalk.App/Host/AppHost.cs) · [宿主回归](../../tests/YimyWalk.App.Tests/HostIsolationTests.cs) |
| AR09 | 在隔离宿主销毁一个食物窗口后运行一帧，基线进入全局暂停 | 把异常限制在对应食物或气泡，清理失效窗口、认领或台词，再记录诊断。回归验证食物窗口异常后该份食物消失，已有桌宠仍可推进。[宿主](../../src/YimyWalk.App/Host/AppHost.cs) · [宿主回归](../../tests/YimyWalk.App.Tests/HostIsolationTests.cs) |
| AR10 | 80 字符角色名可加载，设为默认时抛出 `ArgumentException`。角色阵容已支持最长 255 个字符 | 角色加载、默认角色设置和阵容使用同一 ID 校验。Windows 回归创建实际目录，选为默认并读回。[加载器](../../src/YimyWalk.Core/Characters/CharacterLoader.cs) · [设置](../../src/YimyWalk.Core/Settings/SettingsDocument.cs) · [宿主回归](../../tests/YimyWalk.App.Tests/HostIsolationTests.cs) |
| AR11 | 架构文档列有旧设计名，无法直接找到现有类型 | 架构文档用真实类型重建定位，索引添加新入口。原始需求作为历史规格保留。[当前架构](../ARCHITECTURE.md) · [原始需求](../PROJECT_SPEC.md) |

## 保留的架构与后续维护点

- Core 平台边界、Win32 声明集中、角色定义共享和每宠一窗均有实现与测试。宿主采用 16 ms 定时器驱动，界面线程串行处理仿真和窗口更新。位置、帧及尺寸没有变化时窗口可跳过呈现。源码支持“活动窗口越多，单线程工作量越大”的判断。100 窗口短测只核对了创建和清理，未测持续帧率。[窗口刷新](../../src/YimyWalk.App/Windows/PetWindow.cs) · [架构约束测试](../../tests/YimyWalk.App.Tests/ArchitectureTests.cs)
- `AppHost` 仍负责阵容恢复、设置保存和窗口清理。下次扩展阵容时可先把恢复计划和记录保留规则抽成可单测的逻辑，宿主继续持有窗口及队列。模拟器优先沿状态增加小方法。UI 文案仍放在对应页面，共用术语沿用 `UiText`，当前只提供中文界面。
- 当前无需整体重写。若目标转向跨平台、持续运行大量桌宠或 4K 多屏、签名与自动更新、多人并行维护，再按实际约束评估平台分层、性能预算、发行服务或模块所有权。较近的验收缺口仍是双扩展屏、真实系统 DPI 切换及睡眠唤醒。素材与早期贡献的授权边界按现有条款处理。[测试指南](../TESTING.md) · [使用条款](../../LICENSE.md)
