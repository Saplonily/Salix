# 图形后端：OpenGL ES 3.0

[Salix.Graphics.OpenGLES30](../../src/Graphics/Salix.Graphics.OpenGLES30/) 只引用 `Salix`。它与[桌面 GL](graphics-opengl33.md) 共享 [OpenGLShared](../../src/Graphics/OpenGLShared/) 中的设备逻辑和枚举、[OpenGLNative](../../src/Graphics/OpenGLNative/) 中的原生绑定，`GL.ES.cs` 负责 ES 专用入口和扩展判断。程序包选择 `GlslEs300`，绑定槽、目标 Y 方向、深度约定和读回行序与桌面 GL 一致。

[OpenGLESShared](../../src/Graphics/OpenGLESShared/) 由 GLES 和 [WebGL 2](graphics-webgl2.md) 直接编译，提供下述纹理能力、上传转换、多采样 renderbuffer 和解析逻辑。窗口表面、呈现和扩展探测分别由后端实现。

## 上下文、窗口表面与呈现

`OpenGLES30GraphicsBackend` 通过 `IPlatformWindow.GetFeature<IOpenGLESPlatformContext>()` 获取上下文。平台负责创建并激活上下文、解析入口、设置交换间隔和交换缓冲；图形后端不直接调用 EGL。设备在上下文仍为当前上下文时释放，最后由平台特性解绑并销毁上下文。初始化失败也释放已取得的特性。

`OpenGLRenderingDeviceBackend.ES.cs` 在设备初始化和 `ResizeBackbuffer` 时检查默认绘制帧缓冲的 `GL_BACK` 颜色编码和 `GL_SAMPLE_BUFFERS`，随后恢复原绘制绑定。ES 按目标编码自动执行 sRGB 写入，不依赖 `GL_FRAMEBUFFER_SRGB`。替换窗口表面必须保持上下文并向宿主报告尺寸事件；即使尺寸相同也要触发检查，并在下一次呈现时重新设置交换间隔。

## 能力与纹理

`OpenGLRenderingDeviceBackend.Capabilities.cs` 分开处理采样、线性过滤、可渲染性、混合和解析。32 位浮点纹理线性过滤依赖 `OES_texture_float_linear`；R、RG、RGBA 浮点颜色附件需要 ES 3.2 或 `EXT_color_buffer_float`，混合还需要 `EXT_float_blend`。RGB32F 不作为颜色附件。BGRA8 上传和更新在 CPU 上转换为 RGBA8，保留原线性或 sRGB 编码。

线框模式不受支持。深度夹紧依赖 `EXT_depth_clamp`；独立混合和边界色寻址使用 ES 3.2 核心能力或相应 EXT/OES 扩展。独立混合的扩展路径按实际扩展选择带后缀的函数名，不能以入口地址非空推断驱动支持核心函数。

## 离屏多采样

`OpenGLRenderingDeviceBackend.Multisample.cs` 使用 `GL_RENDERBUFFER` 查询各内部格式的采样数列表，并核对实际分配的采样数。`OpenGLRenderbufferResource` 只作为附件使用，负责绑定与释放原生 renderbuffer。多采样颜色附件由 `glBlitFramebuffer` 解析至同格式、同尺寸的单采样目标。ES 要求第 `i` 个绘制缓冲只能对应 `COLOR_ATTACHMENTi` 或 `NONE`，因此仅启用目标附件的原始槽位，并在解析后恢复读写缓冲选择、裁剪和帧缓冲绑定。
