# YimyWalk 当前维护记忆

> 最近核对为 2026-12-02。维护分支 `codex/bootstrap`，当前版本 **0.3.2**。验证证据见 [STATUS](STATUS.md)，代码定位见 [INDEX](INDEX.md)，R01–R13 处置见 [修复记录](reviews/2026-11-01-remediation.md)。

## 项目与维护方向

离线 Windows x64 桌宠引擎，.NET 8 + WinForms + AntdUI。保留 Core/App 分层、单宿主与每实例一个分层窗口。本轮审查登记 R01–R13 均已实现修正并执行针对性检查；具体证据与未覆盖边界保留在修复记录，不能推广为所有 Windows 环境通过。

用户确认主要角色为 **Yimy（咿米），粉色头发的人形犬娘**。视觉优先对齐用户说明与现有咿米角色图；当前统一气泡已改为原创粉白犬耳 / 肉垫 / 蝴蝶结 / 金铃铛皮肤。[视觉依据、原画与提示词](YIMY_VISUAL_STYLE.md)是这部分的维护入口。

管理器是一本可翻的活页手账，五枚彩色书签在右侧。首页保留「欢迎回来！」与作者手绘原帧，粉色票根选择角色与数量，创建按钮位于票尾。单只快捷操作在桌宠上触发，全局命令集中在「更多操作」。界面维护从 [UI_DESIGN](UI_DESIGN.md) 进入，实际首页见 `docs/assets/ui-overview.png`。

M0–M4 仍是完整目标。图标分身、额外动作、完整事件调度、勿扰、实例重启恢复、社交等需求差距见 [原审查 §4](reviews/2026-11-01-project-review.md#4-需求覆盖与真实缺口)，不把缺陷修复等同于所有扩展已经实现。

## 接手时必须知道的当前行为

| 主题 | 当前实现与定位 |
| --- | --- |
| 启动 / 关闭 | 启动隐藏管理器并**自动创建一只默认角色（`咿米_Yimy`）**；托盘打开管理器，普通关闭隐藏回托盘，显式退出才结束宿主。首次启动默认角色为 `咿米_Yimy`，缺失时回退 `slime` / 首个可用角色 |
| 时间与诊断 | `RuntimeServices` 提供注入的单调时钟；物理 / 拖拽 / 轮询均使用它。日志仅写稳定操作码和异常类型，每份约 1 MiB、一份轮换、同类限频；帧循环故障暂停，单宠绘制故障与批量失败分别隔离 |
| 资源所有权 | 定义通过 DefinitionLease 共享；渲染窗口与预览必须持有 SurfaceLease，先释放 handle 再释放定义使用权。禁止拿到裸 surface 后丢弃 handle |
| 像素与缓存 | 最终缩放统一走 `PetLimits.EffectiveScale`，单边 ≤1024、总像素 ≤1,048,576；缓存像素 + alpha 预算 64 MiB。预算紧张保留上一帧并显示诊断，不代表整个进程内存上限 |
| 食物运动 | `PetSession.VirtualFood` 与物理同一个 Tick 推进；暂停时不推进。VirtualFoodSystem 只提供目标与消费，不写位置；PetEngine 遵守实例走动设置并按角色速度接近，不能直接在宿主另跑食物 Tick |
| 行为 | 行走上限统一 2000 px/s；发呆等待在 `idleSecondsMin`–`idleSecondsMax` 随机一次（默认 5–35 秒），自主行走受 `walkSecondsMin`–`walkSecondsMax` 限制（默认 3–20 秒）且到时回到发呆；跟随食物不受行走时长限制。全局缩放与实例覆盖的合成结果仍包含角色倍率和 DPI，超过最终像素预算会限制呈现大小 |
| 动画播放 | `character.json` 的 `animation.idleFrames` / `walkFrames` 覆盖默认序列；有 `walkStridePixels` 时按实际位移推进，否则按时间；`rendering.sampling` 控制最近邻 / 双三次。状态切换重置相位，Apex 至少 0.08 s |
| 设置 | `%LocalAppData%/YimyWalk/settings.json` + `.bak` / `.tmp`；只用合法主文件轮换备份。窗口落脚默认开启；全局设置与气泡总闸持久化，实例覆盖 / 位置 / 数量不持久化 |
| 外部与图标边界 | 外部反馈默认关闭，读取前台进程 ID，沿用 program_opened 台词组，实际语义是前台切换。食物是程序圆点，不读取 / 移动真实图标。气泡 / 食物整窗输入透明，也从宿主落脚与遮挡集合排除 |
| 气泡与直接点击 | BubbleRenderer 对嵌入 PNG 做九宫格缩放，BubbleWindow 按所在屏定位并被动置顶。轻点从 `[clicked]` 随机选句，替换上一条并遵守全局气泡开关。按住移动超过系统阈值才开始拖拽 |
| PNG 与角色 | Core 的 PngImage 只开放受限 PNG，采用 StbImageNext 1.0.0；ImageSharp 已从依赖图移除。三套随包角色仍为 1254×1254 / 单格 418×418，素材未改；cat 只作测试 fixture |
| 版本与构建 | 版本真源 Directory.Build.props = 0.3.2；构建、publish 与验包脚本从同一文件读取默认值。.sln 为 Core / App / Core.Tests / App.Tests / CharacterValidator 五个项目 |
| 界面文案 | 用户可见文字集中在 `UI/Pages/*.cs` 与 `UI/TrayIconHost.cs`；枚举转中文经 `UI/UiText.cs`。直接描述功能，统一「桌宠 / 设置 / 默认值 / 缩放 / 倾向」；不重复编辑器数值，保留真实错误、全局开关影响与单只设置不持久化说明。保存失败时任意页底部显示链接，点击进入设置重试，成功后隐藏 |
| 单只设置 | NumberOverrideEditor 统一五组数值的全局继承、百分比换算与静默刷新；切换目标不串值。恢复默认调用 AppHost.ResetPetOverrides，同时清除行为和缩放；喂食仅在发呆 / 走动可用，操作后立即重新采样，不能拿旧投影覆盖新状态 |
| 角色操作 | 页头刷新按角色 ID 保留当前预览选择与首行，缺失时才回退默认角色；点击设为默认才改变创建角色。列表同步核对显示名及默认标记 |
| 管理器与右键菜单 | CharacterPostcard 绘制首页，原帧控件复用缓存。PetContextMenu 在脚下展开透明底的按钮，右键同一只桌宠收起，宿主每帧跟随脚点。「详情」直接选中对应桌宠。桌宠详情保留固定操作栏，SettingRows 用于全局与单只设置，ThemedListView 统一列配置 |
| 手账绘制 | 书签按燕尾裁切，阴影由封面绘制。双向都固定在左侧装订，翻向后页收起当前页，返回前页展开目标页。折页期间真实控件移到封面裁剪范围外，结束后复位；见 [界面设计](UI_DESIGN.md) |
| 测试隔离 | 完整宿主 smoke 均从构造函数注入临时设置目录，日志也随之隔离；ManagerUiSmoke 不再反射替换已构造的 store。Windows App 测试有独立项目，CI 在 Ubuntu 跑 Core、Windows 跑 Core + App 并编译 smoke，不执行桌面验收 |

## 当前验证摘要

本轮实跑范围如下，完整命令和最终输出在 STATUS；修改代码后不能直接继承这些结论。

| 档位 | 结果 |
| --- | --- |
| ① 代码已实现 | 燕尾书签裁切、折页画面隔离、每页两处装饰 |
| ② 构建通过 | Release App 与桌面验收工具构建通过 |
| ③ Core 测试通过 | 本次 Core 188 / App 24 均通过，0 失败、0 跳过 |
| ④ Windows 桌面已验证 | 单屏 144 DPI 五页默认 / 最小窗口通过。真实输入 smoke 核对书签缺口、快速翻页时的桌面像素、键盘和桌宠互动。多屏与系统 DPI 切换未验证 |

**Windows 桌面未验证**：至少两块扩展显示器的矩阵、真实负坐标布局、物理拔插、睡眠唤醒、完整 OS DPI 组合和长时间资源趋势。UI 渲染的 96/120/144/192 DPI 像素计算不是操作系统 DPI 切换验收。短测试清空的 GDI 回落不等同于长期无泄漏。

## 下一次工作的入口

当前正式版为 [v0.3.2](https://github.com/mikufilck/YimyWalk/releases/tag/v0.3.2)，标签指向 589e10a；Windows x64 ZIP 与 SHA256SUMS.txt 已发布，非草稿、非预发布，当前 latest。完整摘要和远端证据见 STATUS，产物位于 `artifacts/release-0.3.2/`；旧预览仅供对照。后续修改应进入下一维护版本，不覆盖已发布标签或附件。组件维护继续复用 NumberOverrideEditor / SettingRows / UiLayout，保持简短文案与可爱布局。多屏等硬件验收具备条件时继续，不把 UNVERIFIED 改写为 PASS。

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
