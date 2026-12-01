# 咿米语言气泡

## 角色依据与设计范围

现版于 2026-12-02 按咿米原画重新绘制。领口的金铃与蝴蝶结在左上角组成一个挂饰，右下角的两道弧线取自裙边，浅蓝点呼应眼睛。框线用柔和的莓棕色，带轻微不对称，短尾朝向桌宠。正文保留奶白底与深莓色字。

这是 App 的默认气泡。形状和装饰均由程序绘制，视觉参考为用户提供的角色原稿与气泡参考图。上一版的素材记录见 [历史提示词](artwork/yimy-bubble-prompt.txt)。

## 原画与运行时

- [`BubbleRenderer`](../src/YimyWalk.App/Rendering/BubbleRenderer.cs) 按文字测量结果绘制曲线轮廓及透明留白。弧线和装饰按逻辑尺寸绘制，再按 DPI 缩放。
- 文字独立渲染，采用系统 `Microsoft YaHei UI`、13.5 逻辑像素粗体，按宠物窗口 DPI 缩放；不烘焙台词到图片。支持换行，极长台词超出当前工作区时末尾省略，防止窗口溢出。
- `BubbleWindow` 使用 `LayeredWindowRenderer` 逐像素呈现。每个气泡拥有并释放自己的位图，所在屏 DPI 或工作区大小变化才重建。
- 保留整窗点击穿透与不激活；在宠物所在屏的工作区中定位，横向/顶部越界时钳制，保留负坐标。屏幕顶部空间不足时会与宠物区域重叠，不保证始终完全在宠物上方。

## 复核入口

`scripts/test-yimywalk.ps1` 包含气泡的 Alpha、固定边角、四档渲染 DPI、长台词和负坐标定位测试。这些测试不代替真实多屏验收。

```powershell
.\.tools\dotnet\dotnet.exe build tools/ManagerUiSmoke/ManagerUiSmoke.csproj -c Release -p:Platform=x64
.\tools\ManagerUiSmoke\bin\x64\Release\net8.0-windows\ManagerUiSmoke.exe --bubble-skin
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/desktop-input-smoke.ps1
```

`--bubble-skin` 在 `artifacts/1.0-features-20261202/bubble/` 输出原生渲染效果图和 DPI 样张。真实桌面截图只取工具创建的纯色背景窗口，核对透明角、奶白正文区和焦点。输入 smoke 还验证跨进程点击穿透、骨头专属台词和进食动作。

实际命令、四档状态和未验证边界见 [STATUS 最新条目](STATUS.md)。
