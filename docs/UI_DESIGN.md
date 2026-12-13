# 管理器界面约定

最近调整为 2026-12-02。管理器是一册活页手账，左边是金色装订环，右边是五枚彩色书签。点击书签跳到对应页，Ctrl+PageUp / Ctrl+PageDown 可以前后翻页。启用 Windows 菜单动画时，翻向后页会让当前页向左侧装订收起，返回前页则让前页从左侧装订处展开。首页保留作者手绘原帧和欢迎语，右边的票根选择角色和数量，齿孔下是「送到桌面」。[手账首页](assets/ui-overview.png)

实际桌宠上的右键入口参考了 [dsh-pet-indesktop](https://github.com/MerZlin/dsh-pet-indesktop)，桌面互动与手账式窗口各有用途的做法参考了 [PetDesktop](https://github.com/meyyy-G/pet-desktop)，角色预览与设置的关系参考了 [PixelPet](https://github.com/guscatalano/PixelPet#screenshots)。

组件审查与重构见 [UI-01–05](reviews/2026-11-03-ui-components.md)；重排后的 [桌宠详情](assets/ui-pets.png) 与 [角色页](assets/ui-characters.png) 均来自隔离测试的应用渲染。

## 文案与布局

- 首页保留一句“欢迎回来！”。不再叠加多句口号或长篇陪伴描述；按钮直接写动作，例如“创建桌宠”“投放食物”“刷新角色”。
- 每页保留一个主标题。仅在需要说明操作范围时添加说明，例如互动页的全局默认与单只设置关系；无说明时不预留高度。
- 参数名称保持一致：桌宠缩放、活跃度倍率、跳跃 / 攀爬 / 窗口跳跃倾向。说明只解释范围、影响或限制，不复述控件里已经显示的值。
- 左键轻点桌面上的咿米随机显示一句台词，按住并移动超出 Windows 的拖拽阈值才开始拖动。右键在脚下展开一排白色圆角按钮，再次右键同一只桌宠收起。按钮随桌宠移动，间隙透明并可点击穿透。靠近任务栏时，整排按钮保持居中并向上避让。可投放食物、切换走动、打开详情和移除。走动开关在全局允许走动时恢复为继承。
- 票根提供 1 / 10 / 50 / 100 数量选择，切换票根的角色会更新左侧预览。投放食物、暂停 / 继续、显示 / 隐藏和清空归入「更多操作」。脚下按钮与首页共用投放动作，每次在默认显示器工作区底部中央放一份。
- 待创建数量、运行诊断、保存错误与恢复提示按实际状态显示。保存失败时，任意页底部均显示可点击的提示，进入设置页查看错误并重试；成功后隐藏。真实损坏诊断不能当作冗余文案删除。

| 页面 | 内容 |
| --- | --- |
| 桌面 | 斜贴的角色照片加星光，粉色票根加骨头贴。一次创建用的角色选择独立于默认角色，投放食物 / 玩具球与批量命令在「更多操作」 |
| 桌宠 | 珊瑚色花名册配档案式详情，页角有名牌和骨头贴。详情显示饱腹或饥饿读数。五组数值用“跟随全局”开关 + 数值框，恢复默认 / 移除固定在详情底部 |
| 角色 | 淡紫相册用相框角固定预览，照片角落放底片和星光。支持静态/发呆/走路/跳跃动作预览、打开用户目录、导入 PNG/目录与按角色移除，刷新按角色 ID 保留预览 |
| 互动 | 两张错开的便签各有信封和爱心，分别承载开关（含角色间互动）和数值，保留总开关影响范围 |
| 设置 | 蓝色方格纸上的显示器旁有回形针和齿轮，提供缩放、显示器、窗口落脚、全屏自动收起、桌宠点击穿透、快捷指令栏与保存反馈 |

## 视觉与素材

手账外壳采用灰玫瑰色封面与暖色金属装订。五页各用不同的纸色和贴纸，交互控件沿用玫瑰粉强调色，骨头标识投放食物。胶带、邮戳、蝴蝶结、铃铛和其他装饰由程序绘制。食物沿用咿米原画的圆润轮廓、分层阴影与高光，三种图案轮换出现。

角色素材遵守作者手绘要求。首页与详情均通过 `CharacterFramePreview` 展示所选角色的原始 idle 第 0 帧；不生成或修改角色图。用户参考图未切图打包，未新增依赖或在线资源。

## 维护入口

- `UiTheme`：颜色、字体、间距与控件工厂；按钮在同一入口设置图标、可访问名称和移除样式。按钮的实际尺寸提供留白，AntdUI Padding 不用于扩大按钮。
- `JournalBook` / `JournalTurn`：书签窗口区域按燕尾轮廓裁切，投影由封面绘制。翻页先覆盖一张完整的旧页，再把实时控件移出可见区域，动画结束时恢复。连续翻页从完整页面开始。
- `JournalStyle` / `JournalNote`：每页配色、贴纸、胶带和便签纸。
- `CharacterPostcard`：绘制首页贴纸照片与双拼色票根，使用实际控件处理选择、创建和键盘焦点。
- `PetContextMenu`：脚下的右键按钮。宿主每帧用脚点和工作区调整位置，Windows 窗口区域只保留四个圆角按钮。动作按实例 ID 路由。托盘与全局菜单由 `CompanionMenuRenderer` 绘制。
- `UiCard`：列表详情面板的圆角与细边，使用原生 Padding 布局子控件。
- `UiMotifs`：内置 SVG 图标与代码绘制的小狗爪；`ThemedListView`：原生列表选择 / 键盘行为、列宽配置与表头配色。
- `SettingRows`：全局 / 单只共用的设置行，标签 / 说明 / 可选状态与编辑器分栏；不创建空说明行。
- `NumberOverrideEditor`：五组单只数值共用的组合控件，统一继承、显示换算与绑定；周期刷新不打断编辑，切换目标必须更新数值，绑定本身不写宿主。
- `UiLayout`：内容栈、流式操作行与列表 / 详情布局；避免各页手工复制分栏和逆序 Dock.Top。
- `ManagerPage`：按实际标题 / 说明高度布局。`ManagerForm.SelectPage` 在最终布局后重算滚动范围，避免初次窄宽度测量残留空滚动条。
- `ManagerChrome` / `CompanionMenuRenderer`：窗口操作与托盘菜单。Win32 声明仍集中于 NativeMethods，关闭回托盘。
- `CharacterFramePreview`：预览持有并释放 SurfaceLease；删除的装饰控件 `CompanionArt` 不再嵌入图标位图。

页面按需创建并缓存，可见时 200 ms 刷新。创建经宿主队列。全局设置、桌宠阵容和单只覆盖自动保存，启动时分批创建上次的桌宠。

## 验证入口

```powershell
.\.tools\dotnet\dotnet.exe build tools/ManagerUiSmoke/ManagerUiSmoke.csproj -c Release -p:Platform=x64
.\tools\ManagerUiSmoke\bin\x64\Release\net8.0-windows\ManagerUiSmoke.exe --visual-review --output artifacts/journal-left-binding-20261202
.\tools\ManagerUiSmoke\bin\x64\Release\net8.0-windows\ManagerUiSmoke.exe --live-preview
.\tools\ManagerUiSmoke\bin\x64\Release\net8.0-windows\ManagerUiSmoke.exe --baseline
.\tools\ManagerUiSmoke\bin\x64\Release\net8.0-windows\ManagerUiSmoke.exe
.\tools\ManagerUiSmoke\bin\x64\Release\net8.0-windows\ManagerUiSmoke.exe --preview-pixels
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/desktop-input-smoke.ps1
```

`--visual-review` 使用临时设置和角色目录，创建一只咿米后输出默认和最小尺寸的五页图、切换角色后的首页及折页图。启用动画时，还会核对角色页与互动页的完整画面，并对比双向翻页的中点帧。两者沿同一个左侧装订位置绘制。完整模式另验证票根创建、单只参数、角色刷新、清空、删除及保存失败重试。输入验收用真实鼠标和键盘核对燕尾裁切、快速翻页和页面切换期间的画面。

`--live-preview` 启动同一个应用宿主，使用临时设置与角色目录，生成一只咿米并打开管理器。使用托盘的「退出 YimyWalk」退出，随进程退出清理临时目录。

四档验收与硬件边界见 [STATUS](STATUS.md)。
