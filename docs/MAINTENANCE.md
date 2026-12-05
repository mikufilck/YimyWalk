# YimyWalk 当前维护记忆

> 最近核对为 2026-12-05。维护分支 `codex/bootstrap`，当前正式版 **1.0.0**，维护支持从 1.0.0 开始。验证证据见 [STATUS](STATUS.md)，代码定位见 [INDEX](INDEX.md)，职责复核见 [架构审查](reviews/2026-12-05-architecture-review.md)。

## 项目与维护方向

离线 Windows x64 桌宠引擎，.NET 8 + WinForms + AntdUI。Core/App 分层、单宿主与每实例一个分层窗口。历史 R01–R13 的具体证据与硬件边界见 [修复记录](reviews/2026-11-01-remediation.md)。

用户确认主要角色为 **Yimy（咿米），粉色头发的人形犬娘**。现版气泡参考角色原画的金铃、蝴蝶结和裙边，使用程序绘制。[视觉依据与复核入口](YIMY_VISUAL_STYLE.md)。

管理器是一本可翻的活页手账，五枚彩色书签在右侧。首页保留「欢迎回来！」与作者手绘原帧，粉色票根选择角色与数量，创建按钮位于票尾。单只快捷操作在桌宠上触发，全局命令集中在「更多操作」。界面维护从 [UI_DESIGN](UI_DESIGN.md) 进入，实际首页见 `docs/assets/ui-overview.png`。

M0–M4 仍是完整目标。图标分身、扩展动作图集、完整事件调度与社交等方向见 [原审查 §4](reviews/2026-11-01-project-review.md#4-需求覆盖与真实缺口) 和原始需求。当前实现见下表。

## 接手时必须知道的当前行为

| 主题 | 当前实现与定位 |
| --- | --- |
| 启动 / 关闭 | 首次启动创建一只 `咿米_Yimy`，缺失时回退 `slime` / 首个可用角色。之后从默认显示器分批恢复角色、数量和单只覆盖。暂时找不到的角色与覆盖保留在存档中，临时回退宠物不计入阵容。显式清空后保持空桌面。托盘打开管理器，普通关闭隐藏回托盘，显式退出结束宿主 |
| 时间与诊断 | `RuntimeServices` 提供注入的单调时钟。日志仅写稳定操作码和异常类型，每份约 1 MiB、一份轮换、同类限频。帧循环故障暂停，单宠、食物窗口、气泡窗口与批量失败分别隔离 |
| 资源所有权 | 定义通过 DefinitionLease 共享；渲染窗口与预览必须持有 SurfaceLease，先释放 handle 再释放定义使用权。禁止拿到裸 surface 后丢弃 handle |
| 像素与缓存 | 最终缩放统一走 `PetLimits.EffectiveScale`，单边 ≤1024、总像素 ≤1,048,576；缓存像素 + alpha 预算 64 MiB。预算紧张保留上一帧并显示诊断，不代表整个进程内存上限 |
| 投放、争食与饱腹 | 脚下工具栏和首页「更多操作」都调用投放，每次一份，位置是所选显示器工作区底部中央。可达且未饱腹的桌宠按距离认领，一份只被一只吃掉。饱腹是 30 秒仿真计时，会让出新食物，并提升自主走动和普通跳跃的倾向。PetSession 与物理同 Tick 推进，暂停时计时冻结 |
| 行为 | 行走上限统一 2000 px/s；发呆等待在 `idleSecondsMin`–`idleSecondsMax` 随机一次（默认 5–35 秒），自主行走受 `walkSecondsMin`–`walkSecondsMax` 限制（默认 3–20 秒）且到时回到发呆；跟随食物不受行走时长限制。全局缩放与实例覆盖的合成结果仍包含角色倍率和 DPI，超过最终像素预算会限制呈现大小 |
| 动画播放 | `character.json` 的 `animation.idleFrames` / `walkFrames` 覆盖默认序列。`walkStridePixels` 按实际位移推进，否则按时间。`rendering.sampling` 控制最近邻 / 双三次。`TransitionTo` 在状态实际变化时重置时间和相位，Apex 至少 0.08 s |
| 设置 | `%LocalAppData%/YimyWalk/settings.json` + `.bak` / `.tmp`。全局设置、单只覆盖和阵容自动保存，只用合法主文件轮换备份。默认角色和阵容共享加载器的角色 ID 规则。会话按步读取不可变 `PetRuntimeSettings`。窗口落脚默认开启，全屏自动收起默认为关 |
| 场景显隐 | 手动隐藏和前台全屏独立控制同一场景。收起桌宠、食物和脚下菜单，撤下现有气泡。已收起时新建对象也保持隐藏，仿真继续推进 |
| 外部与图标边界 | 外部反馈默认关闭，读取前台进程 ID，沿用 program_opened 台词组，实际语义是前台切换。食物由程序绘制，气泡和食物整窗输入透明，也从宿主落脚与遮挡集合排除 |
| 气泡与直接点击 | BubbleRenderer 绘制曲线、饰件和文字，BubbleWindow 按所在屏定位并被动置顶。轻点从 `[clicked]` 随机选句，替换上一条。骨头饼干触发咿米的 `[ate_bone]`，遵守气泡开关。鼠标移动超过系统阈值才向会话提交拖拽，暂停自主活动时仍可直接拖动 |
| PNG 与角色 | Core 的 PngImage 只开放受限 PNG，采用 StbImageNext 1.0.0；ImageSharp 已从依赖图移除。三套随包角色仍为 1254×1254 / 单格 418×418，素材未改；cat 只作测试 fixture |
| 版本与构建 | 版本真源 Directory.Build.props = 1.0.0；构建、publish 与验包脚本从同一文件读取默认值。.sln 为 Core / App / Core.Tests / App.Tests / CharacterValidator 五个项目 |
| 界面文案 | 用户可见文字集中在 `UI/Pages/*.cs` 与 `UI/TrayIconHost.cs`；枚举转中文经 `UI/UiText.cs`。直接描述功能，统一「桌宠 / 设置 / 默认值 / 缩放 / 倾向」，保留真实错误和全局开关影响。保存失败时任意页底部显示链接，点击进入设置重试，成功后隐藏 |
| 单只设置 | NumberOverrideEditor 统一五组数值的全局继承、百分比换算与静默刷新；切换目标不串值。恢复默认调用 AppHost.ResetPetOverrides，同时清除行为和缩放。详情显示饱腹或饥饿读数 |
| 角色操作 | 页头刷新按角色 ID 保留当前预览选择与首行，缺失时才回退默认角色；点击设为默认才改变创建角色。列表同步核对显示名及默认标记 |
| 管理器与右键菜单 | CharacterPostcard 绘制首页，原帧控件复用缓存。PetContextMenu 在脚下展开透明底的按钮，右键同一只桌宠收起，宿主每帧跟随脚点。「详情」直接选中对应桌宠。管理页依赖 `ManagerContracts` 的命令和查询。SettingRows 用于全局与单只设置，ThemedListView 统一列配置 |
| 手账绘制 | 书签按燕尾裁切，阴影由封面绘制。双向都固定在左侧装订，翻向后页收起当前页，返回前页展开目标页。折页期间真实控件移到封面裁剪范围外，结束后复位；见 [界面设计](UI_DESIGN.md) |
| 测试隔离 | 完整宿主 smoke 均从构造函数注入临时设置目录，日志也随之隔离；ManagerUiSmoke 不再反射替换已构造的 store。Windows App 测试有独立项目，CI 在 Ubuntu 跑 Core、Windows 跑 Core + App 并编译 smoke，不执行桌面验收 |

## 当前验证摘要

本轮实跑范围如下，完整命令和最终输出在 STATUS；修改代码后不能直接继承这些结论。

| 档位 | 结果 |
| --- | --- |
| ① 代码已实现 | 会话命令、运行设置快照、显式状态转换、进食资格、管理页接口、被动窗口，及阵容和长角色名存档修正 |
| ② 构建通过 | Release x64 App 与桌面验收工具构建通过 |
| ③ Core 测试通过 | Core 198 / App 29 均通过，0 失败、0 跳过 |
| ④ Windows 桌面已验证 | 单屏 144 DPI 的覆盖范围与复跑边界见 [本轮交接](STATUS.md#2026-12-05-架构复核与双语说明) |

**Windows 桌面未验证**：至少两块扩展显示器的矩阵、真实负坐标布局、物理拔插、睡眠唤醒、完整 OS DPI 组合和长时间资源趋势。UI 渲染的 96/120/144/192 DPI 像素计算不是操作系统 DPI 切换验收。短测试清空的 GDI 回落不等同于长期无泄漏。

## 下一次工作的入口

GitHub 已启用私下漏洞报告。对外联系渠道、支持版本和披露方式见 [安全政策](../.github/SECURITY.md)。

阵容再扩展时优先拆出恢复计划与保全规则。Windows 双扩展屏、系统 DPI 切换、睡眠唤醒仍待真机条件。逐项证据见 [架构审查](reviews/2026-12-05-architecture-review.md)。

游戏并行或大量桌宠的线程调整先查看单屏 CPU 竞争的样本、场景和结论。[性能记录](reviews/2026-12-05-thread-budget.md)

角色导入与动作预览按用户说明留作后续。1.0.0 功能与验收依据见 [发布验收](STATUS.md#2026-12-02-100-发布验收)。

项目的 [非商业使用条款](../LICENSE.md) 按权利范围适用，早期贡献与角色素材见 [第三方声明](../THIRD_PARTY_NOTICES.md)。新包清单格式 2 会附带项目条款与还原版本的运行时许可，验包兼容格式 1。GitHub fork 状态核对见 [README 重写交接](STATUS.md#2026-12-02-readme-重写与非商业条款)。

咿米彩色和线稿原画获准随官方包发布。原图、改图和含原画的重打包须由素材权利人另行授权。将来如采用 CC BY-NC-SA 4.0，先记录权利人同意的具体文件和署名方式；当前资产按 [咿米原画条款](../LICENSE.md#咿米原画) 处理。

当前正式版为 [v1.0.0](https://github.com/mikufilck/YimyWalk/releases/tag/v1.0.0)，标签指向 `f95aabc`，当前为 latest。Windows x64 ZIP 和 SHA256SUMS.txt 已发布并完成下载校验。证据见 [正式发布记录](STATUS.md#2026-12-02-v100-正式发布)，本地产物位于 `artifacts/release-1.0.0/`。后续修改进入下一维护版本。组件维护继续复用 NumberOverrideEditor / SettingRows / UiLayout，多屏等硬件验收具备条件时继续。

保留 HardLimit 公开 API 与 WarningLimit 设置字段的兼容性；它们未在生产启用，不自动构成获准删除的理由。后续结构拆分由实际改动需要决定，不照抄旧评审的拆类数量目标。

## 记忆维护方法

用户于 2026-11-01 明确要求提交修改，并允许直接推送 GitHub。按任务提交本轮范围，沿用现有维护分支与远端，正常推送并核对同步结果；保留其他工作区改动，不强制推送。不要把本地发布包、SDK、日志或临时探针纳入 Git。

R01–R13 实现已提交为 `c447b93`，咿米气泡实现为 `2a2f3d8`，逐角色动画配置进入 0.3.0 发布。推送阻塞已定位并解决：全局 `credential.https://github.com.helper` 指向另一个项目临时目录里的 `gh.exe`，其 OAuth 令牌缺 `workflow` scope；执行 `gh auth refresh -h github.com -s workflow` 后推送恢复，不是 Git 作者身份问题。

1. 从 AGENTS 进入，用 INDEX 顶部导航定位；先读本页与 STATUS 最新相关条目，按任务读原始需求。
2. 本页维护当前结论；完整命令、失败与修复过程写带日期的 STATUS / 审查记录。旧证据保持日期和范围。
3. 改行为后更新 STATUS 四档状态，再更新本页；新增结构 / 入口同步 INDEX，格式契约变化同步作者模板。
4. 推测不能升格为事实，未执行不能写成通过。中文 Markdown 用 `Get-Content -Encoding UTF8`；含中文的 Windows PowerShell 脚本保留 UTF-8 BOM。
5. 中断前保存已改文件、实跑命令、未完成任务和四档状态；后续会话由仓库文件恢复，不依赖聊天记忆或后台承诺。
6. 历史设计与实施计划已于 2026-11-02 清理；需要追溯时用 git 历史，不再在 `docs/` 内保留副本。
