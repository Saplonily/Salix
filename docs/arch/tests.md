# 测试

五个测试项目均采用 MSTest + Microsoft.Testing.Platform（根目录 `global.json` 配置），命令见 [构建与运行](../build-and-run.md#测试)。

| 项目 | 范围 | 环境 |
| --- | --- | --- |
| `tests/Salix.Tests` | 宿主循环与生命周期、输入双窗口、`Salix.Actions`、`Salix.Gameplay` 计时与缓动、EC、二维碰撞、`RenderingDevice` 转发、句柄释放、桌面后端选择，以及 `Salix.Rendering` 在 fake 设备上的 CPU 行为 | 无 GPU |
| `tests/Salix.Tests.Resources` | Blob 源、内存与文件存储、原子写入、穿越防护、Overlay / MapKeys、`ContentManager` / `ResourceCache`、PNG 解码、预乘 Alpha、图集 sidecar 解析、着色器加载 | 无 GPU |
| `tests/Salix.Tests.AssetPipeline` | 资源项目导入、展开、图集排版、增量指纹、产物列表与失败路径 | 临时目录，无 GPU |
| `tests/Salix.Tests.Audio` | `DummyAudioBackend` 逻辑测试与 `MiniAudioBackend.CreateOffline` 原生离线混音 | 无需声卡（原生用例需 Windows 或 Linux x64/arm64） |
| `tests/Salix.Tests.Graphics` | 真实后端隐藏窗口渲染：参考图比对、窗口缩放重建、属性断言、MRT/MSAA/模板/立方体贴图/Canvas 材质/位图字体 | Windows 或 Linux（X11/GLX），需可用驱动、`dxc` 和 `glslangValidator` |

## 主要测试机制

- **宿主测试**：`tests/Salix.Tests/TestDoubles` 提供 fake 平台、图形、设备与 `RecordingGame`，配合 `HostHarness` 按确定帧数与事件序列驱动公开 API，不在生产代码中加入测试钩子。
- **Android 宿主测试**：`Salix.Tests` 直接编译不依赖 Android API 的 `AndroidGameSession.cs` 和 `AndroidSafeArea.cs`，验证暂停、Surface 替换、上下文释放后的重启、软件限帧、返回请求的会话隔离和安全区域坐标换算。原生窗口、系统返回与 EGL 绑定需要另用 [Android 示例](../guide/android.md) 验证。
- **浏览器宿主测试**：`Salix.Tests` 直接编译 `BrowserGameSession.cs`，用模拟显示节拍验证挂起恢复、固定步余量、限帧和退出。Canvas 和 DOM 事件需要在浏览器中验证。
- **渲染 CPU 测试**：`Salix.Tests` 复用同一 fake 设备验证 `Canvas2D` 合批、裁剪、材质快照、`BitmapFont` 排版及 `VertexPositionTextureColor` 的 32 字节 ABI。
- **音频测试**：`AudioServerTests` 通过 `DummyAudioBackend` 手动推进时钟测试状态机、Cue 洗牌与并发上限；`StreamingTests` 通过离线 MiniAudio 与运行时生成的 WAV 校验混音采样、快照、淡变、循环与播放中卸载。
- **视觉测试**：`BackendCases` 枚举当前平台后端，`GraphicsEnvironment` 在 Linux 未设置 `DISPLAY` 时跳过原生测试（设置 `DISPLAY` 后连接失败或渲染不符直接判负）。`TestShaders` 按 HLSL 阶段组合调用资源管线并缓存程序包，各后端从同一包加载。每个场景绘制两帧要求零差异，并运行 `AssertLayout` 语义探针防止错误参考图通过。
- **参考图与属性断言**：桌面后端共用同一参考图（逐通道容差 + 差异像素比例），仅在 Windows 上通过 `SALIX_UPDATE_REFERENCE=1` 由 DirectX 11 重新生成。涉及实现差异的行为（剔除绕序、索引格式与图元类型、sRGB/Unorm 格式、模板操作、NDC `[0, 1]` 裁剪、Uniform 顺序、DrawList 状态校验）采用属性断言验证。
- **OpenGL ES**：`SALIX_TEST_GLES=1` 启用 `OpenGLES30Tests`。`EglTestWindow` 用线性 Pbuffer 提供 ES 窗口特性，验证必需入口缺失时的诊断与清理、颜色编码不匹配、跨目标绘制、BGRA 上传和更新、按格式查询 MSAA 与指定 MRT 槽位的颜色解析。

## 尚未覆盖

- 无显示环境的 CI 无法运行原生图形测试（Dummy 后端不验证成像）。
- Win32 / Linux 的完整原生消息映射、IME、剪贴板、DPI 变化与 WGL / GLX 错误路径尚缺专门自动化测试。
- 线与点图元的光栅化规则在 OpenGL 与 Direct3D 间不一致，暂无参考图。
- 深度/模板与任意纹理子资源的原始读回不在当前 `Framebuffer.ReadColor` 契约内（已覆盖拒绝行为测试）。