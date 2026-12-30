# 已知边界与后续计划

以下列出当前尚未实现或受限于现有契约的已知边界。

## 图形与平台

- **窗口后备缓冲单采样**：两个图形后端的窗口交换链均为单采样；MSAA 需先渲染至离屏多采样目标再执行 `ResolveColorTo`。
- **自动 mip 生成**：暂无 `glGenerateMipmap` / `GenerateMips`，mipmap 数据需逐级提供。
- **着色器报错行号**：运行时转译关闭了 `EmitLineDirectives`，GLSL / HLSL 编译错误仅报告转译后行号。
- **计算着色器与写掩码**：暂无公开的颜色写掩码、Storage Buffer、UAV 绑定与 Dispatch API（DirectX 11 仅保留 `Storage` 纹理创建标志）。
- **单窗口、单线程**：多窗口或多线程渲染需先调整核心契约并同步各后端。
- **平台能力缺口**：Win32 未处理 `WM_DPICHANGED`；Linux 缺乏原生 Wayland、EGL 与显示器级 DPI；双端均缺乏 IME、剪贴板、光标形状与手柄。macOS 后端尚未实现。
- **非 Windows 计时器精度**：`WaitUntil` 的精度提升目前仅在 Windows 上调用 `timeBeginPeriod(1)`。

## 2D 绘制与资源

- **图集子区域硬件平铺**：越界 UV 仅重复整张纹理，区域平铺需逐块提交并配合 `Clipped`。
- **静态位图字体**：字号、字形与字符范围均在构建期固定，运行时仅查询烘焙表，不支持整形、连字、双向排版或自动换行。
- **圆与自定义 Mesh**：`Salix.Rendering` 当前仅提供精灵与纯色直边几何（矩形、描边、线段、三角形、凸四边形）。
- **通用 UI 层**：按钮、弹层、布局与命中测试保留在 `samples/Salix.Sample.2048`，待多个示例出现复用需求时再评估提取。
- **资源热重载**：当前不支持热重载，修改素材后需重新构建并重启应用。