# 管理器界面约定

最近调整：2026-12-01。首页以咿米的手绘原帧为中心，暖白背景、粉色背板和桌沿构成场景。五页导航移到窗口底部，首页保留一句简短的欢迎语。当前首页见 [实际渲染图](assets/ui-overview.png)。

组件审查与重构见 [UI-01–05](reviews/2026-11-03-ui-components.md)；重排后的 [桌宠详情](assets/ui-pets.png) 与 [角色页](assets/ui-characters.png) 均来自隔离测试的应用渲染。

## 文案与布局

- 首页保留一句“欢迎回来！”。不再叠加多句口号或长篇陪伴描述；按钮直接写动作，例如“创建桌宠”“投放食物”“刷新角色”。
- 每页保留一个主标题。仅在需要说明操作范围时添加说明，例如互动页的全局默认与单只设置关系；无说明时不预留高度。
- 参数名称保持一致：桌宠缩放、活跃度倍率、跳跃 / 攀爬 / 窗口跳跃倾向。说明只解释范围、影响或限制，不复述控件里已经显示的值。
- 点击首页角色原帧或下方「互动」，可展开单只操作。角色存在时固定其 ID，移除后折叠操作并重新选取对象。喂食使用实际宠物响应，走动开关修改该宠物的走动覆盖，恢复时在全局允许走动的情形下恢复继承。
- 桌沿保留实况桌宠数量和创建按钮，展开后选择 1 / 10 / 50 / 100。批量喂食、投放食物、暂停 / 继续、显示 / 隐藏和清空归入「更多操作」。桌宠与角色页保留列表和详情。
- 待创建数量、运行诊断、保存错误与恢复提示按实际状态显示。保存失败时，任意页底部均显示可点击的提示，进入设置页查看错误并重试；成功后隐藏。真实损坏诊断不能当作冗余文案删除。

| 页面 | 内容 |
| --- | --- |
| 桌面 | 左侧欢迎语、名字和状态，角色原帧立在桌沿上；点击展开单只互动，桌沿承载创建抽屉及全局操作入口 |
| 桌宠 | 左侧列表，右侧横向角色 / 状态区与统一参数行；五组数值用“跟随全局”开关 + 数值框。喂食 / 恢复默认 / 移除固定在详情底部，恢复默认同时重置缩放 |
| 角色 | 左侧名称 / ID / 默认角色列表；页头刷新，右侧名称、预览与设为默认。刷新保留正在预览的角色，不自动把预览当作默认设置 |
| 互动 | 开关与数值两栏，不再嵌套分组卡片；总开关影响全部桌宠的说明保留 |
| 设置 | 缩放、显示器、窗口落脚直接排成设置行，下方显示保存状态及必要诊断 |

## 视觉与素材

桌面采用暖白 `#FFF9F2`、浅粉 `#FFEDF4` 和奶杏桌沿 `#F8E0D5`。主操作 `#BE5881`，正文 `#5B4151`，次要文字 `#8B7181`。虚线沿桌沿延伸到共用导航，狗爪标识互动与创建，骨头标识喂食。

角色素材遵守作者手绘要求。首页与详情均通过 `CharacterFramePreview` 展示所选角色的原始 idle 第 0 帧；不生成或修改角色图。用户参考图未切图打包，未新增依赖或在线资源。

## 维护入口

- `UiTheme`：颜色、字体、间距与控件工厂；按钮在同一入口设置图标、可访问名称和移除样式。按钮的实际尺寸提供留白，AntdUI Padding 不用于扩大按钮。
- `TabletopScene`：绘制渐变、角色背板和桌沿。主页仍以原生控件管理交互与键盘焦点。
- `UiCard`：列表详情面板的圆角与细边，使用原生 Padding 布局子控件。
- `UiMotifs`：内置 SVG 图标与代码绘制的小狗爪；`ThemedListView`：原生列表选择 / 键盘行为、列宽配置与表头配色。
- `SettingRows`：全局 / 单只共用的设置行，标签 / 说明 / 可选状态与编辑器分栏；不创建空说明行。
- `NumberOverrideEditor`：五组单只数值共用的组合控件，统一继承、显示换算与绑定；周期刷新不打断编辑，切换目标必须更新数值，绑定本身不写宿主。
- `UiLayout`：内容栈、流式操作行与列表 / 详情布局；避免各页手工复制分栏和逆序 Dock.Top。
- `ManagerPage`：按实际标题 / 说明高度布局。`ManagerForm.SelectPage` 在最终布局后重算滚动范围，避免初次窄宽度测量残留空滚动条。
- `ManagerChrome` / `CompanionMenuRenderer`：窗口操作与托盘菜单。Win32 声明仍集中于 NativeMethods，关闭回托盘。
- `CharacterFramePreview`：预览持有并释放 SurfaceLease；删除的装饰控件 `CompanionArt` 不再嵌入图标位图。

页面按需创建并缓存，可见时 200 ms 刷新。创建仍经宿主队列；全局设置自动保存，单只覆盖只在本次运行生效。Core、角色格式与设置 schema 未变。

## 验证入口

```powershell
.\.tools\dotnet\dotnet.exe build tools/ManagerUiSmoke/ManagerUiSmoke.csproj -c Release -p:Platform=x64
.\tools\ManagerUiSmoke\bin\x64\Release\net8.0-windows\ManagerUiSmoke.exe --visual-review --output artifacts/tabletop-20261201
.\tools\ManagerUiSmoke\bin\x64\Release\net8.0-windows\ManagerUiSmoke.exe --live-preview
.\tools\ManagerUiSmoke\bin\x64\Release\net8.0-windows\ManagerUiSmoke.exe --baseline
.\tools\ManagerUiSmoke\bin\x64\Release\net8.0-windows\ManagerUiSmoke.exe
.\tools\ManagerUiSmoke\bin\x64\Release\net8.0-windows\ManagerUiSmoke.exe --preview-pixels
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/desktop-input-smoke.ps1
```

`--visual-review` 使用临时设置和角色目录，创建一只咿米后输出五页图及首页展开状态，检查默认 / 最小尺寸与窗口操作。`--output` 可指定产物目录，默认 `artifacts/ui-review`。完整模式另验证创建抽屉、单只参数、刷新、清空、删除及保存失败重试。产物只截取应用自身。

`--live-preview` 启动同一个应用宿主，使用临时设置与角色目录，生成一只咿米并打开管理器。使用托盘的「退出 YimyWalk」退出，随进程退出清理临时目录。

本次单屏 2560×1600、144 DPI / 150% 下检查默认客户区 1680×1140 与最小窗口 1440×960，并独立执行真实鼠标拖动 / 缩放和完整 input smoke。截图不替代输入验收，多屏与 OS DPI 切换仍未验证。0.3.2 发布状态与最新四档结果见 [STATUS](STATUS.md)，旧 0.3.1 预览仅作对照。
