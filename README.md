# YimyWalk · 咿米桌宠

[English](README.en.md)

离线 Windows 桌宠。让咿米在桌面上走动、跳上窗沿，或从托盘打开她的活页手账，管理桌上的角色与互动。

**[下载 Windows x64 便携版](https://github.com/mikufilck/YimyWalk/releases/latest)** · [版本记录](RELEASE_NOTES.md) · [制作角色](docs/CHARACTER_FORMAT.md)

![YimyWalk 的活页手账首页，左侧是咿米原画，右侧是选择角色和数量的粉色票根](docs/assets/ui-overview.png)

## 开始使用

1. 从发布页下载 `yimywalk-v*-win-x64.zip`，完整解压。包内自带运行时。
2. 双击 `YimyWalk.exe`。首次启动会送一只咿米到桌面。以后启动会恢复角色、数量和单只设置。
3. 点击任务栏通知区域的 YimyWalk 图标打开手账。要结束程序，从托盘菜单选择「退出 YimyWalk」。

**维护支持范围为 1.0.0 及以上版本。**

## 和咿米互动

| 操作 | 桌面反馈 |
| --- | --- |
| 左键轻点 | 咿米随机说一句话。 |
| 按住拖动 | 拎起桌宠，放手后回到桌面。快速松手可以抛出。 |
| 右键点桌宠 | 在脚下展开跟随角色的菜单，可投放食物、切换走动、查看详情或移除。再次右键收起。 |
| 投放食物 | 桌面底部中央落下一份。附近未饱腹的桌宠可以认领。 |

手账的五枚书签通往桌面、桌宠、角色、互动设置和设置页。首页可一次送多只角色到桌面，每只的缩放、走动和活跃度可以单独调整。需要暂时清静时，可从托盘隐藏桌宠，或在设置页打开「全屏时自动收起桌宠」。

程序默认离线运行，无需账号或管理员权限。桌宠阵容及设置存放在 `%LocalAppData%\YimyWalk`。

## 带上自己的角色

把一张 **3×3 透明 PNG** 放到 `Characters/<角色目录>/sprite.png`，然后在手账的「角色」页点「刷新角色」。九格依次是三张待机、三张朝右的走路帧，以及起跳、滞空和下落。角色可以另外提供 `character.json` 调整动画和移动，也可以用 `dialogue.txt` 写台词。包内附有咿米彩色版、线稿版和 slime。 [角色格式与校验](docs/CHARACTER_FORMAT.md) · [作者模板](examples/character-template/README.md)

## 工程与开发

YimyWalk 自有的运行架构分为两层。`YimyWalk.Core` 负责加载角色、推进物理与状态机，以及食物和对话规则。`YimyWalk.App` 负责 Windows 输入、透明渲染、托盘和手账。一个宿主管理所有桌宠，每只拥有自己的状态和透明窗口，同角色共享资源。项目在 `mikufilck/YimyWalk` 独立维护及发布，Git 历史保留了早期 YimyWalk 的贡献。 [架构说明](docs/ARCHITECTURE.md) · [仓库索引](docs/INDEX.md)

在 Windows x64 上构建需要 .NET 8 SDK。工作区脚本会按照 `global.json` 安装本地 SDK，构建脚本使用仓库版本号并运行测试。

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/bootstrap-dotnet.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/publish-yimywalk.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/test-release-package.ps1 -Path artifacts/publish/yimywalk-win-x64
```

欢迎把改动提交到本仓库。涉及桌面行为的改动，请写明程序版本、Windows 版本、显示器缩放和复现步骤。 [Pull Requests](https://github.com/mikufilck/YimyWalk/pulls) · [测试方法](docs/TESTING.md) · [实测记录](docs/STATUS.md)

发现安全漏洞时，请使用私下报告入口。 [安全政策](.github/SECURITY.md)

## 非商业许可

源码公开供非商业使用、学习和修改。**商业使用、出售、收费分发或商业捆绑须事先取得相应权利人的书面授权。** 项目条款覆盖有权许可的部分。早期贡献、咿米及其他角色素材、标识和第三方依赖按各自来源与授权处理。 [项目使用条款](LICENSE.md) · [来源与第三方声明](THIRD_PARTY_NOTICES.md)

**咿米彩色版和线稿版原画由 YimyWalk 官方软件包提供。** 转载原图、发布改图或转发含原画的便携包，须另行取得原画权利人的授权。分享软件可转发 [官方发布页](https://github.com/mikufilck/YimyWalk/releases)。
