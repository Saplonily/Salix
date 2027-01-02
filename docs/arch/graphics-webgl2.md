# 图形后端：WebGL 2

[Salix.Graphics.WebGL2](../../src/Graphics/Salix.Graphics.WebGL2/) 面向 `net11.0`，只引用 `Salix`，不加入桌面解决方案。应用在[浏览器宿主](../guide/browser.md)启动前调用 `WebGL2GraphicsBackend.CreateAsync()` 加载 JavaScript 模块。`Initialize` 通过 `IBrowserCanvas` 获取画布 ID，在浏览器主线程创建 WebGL 2 上下文。窗口和尺寸观察归平台所有，不使用 EGL 或原生地址。

## 共享设备与绑定

- [OpenGLShared](../../src/Graphics/OpenGLShared/) 提供资源表、DrawList、着色器绑定、坐标约定和 GL 枚举。[OpenGLESShared](../../src/Graphics/OpenGLESShared/) 提供 [ES 设备能力、纹理上传与 MSAA](graphics-opengles30.md#能力与纹理)。着色器选用 `GlslEs300`。
- `GL.Commands.cs` 通过同步 `JSImport` 调用 `wwwroot` 中的 WebGL 命令。每个上下文独立管理对象和 uniform 位置的整数句柄。释放程序时同时释放其位置。批量数据只在调用期间固定，JavaScript 每次从当前 .NET 运行时取得堆视图，不跨内存增长缓存视图。
- WebGL 根据首次绑定区分索引缓冲和其他缓冲。在默认 VAO 上先绑定并解绑 `ELEMENT_ARRAY_BUFFER`，再通过 `COPY_WRITE_BUFFER` 分配或更新，不改变游戏 VAO 的索引绑定。
- 线框与边界色寻址不可用。深度夹紧、独立混合、各向异性以及浮点过滤、渲染、混合均按实际启用的扩展报告。解析按内置格式查询 renderbuffer 采样数。

## 后备缓冲与呈现

`OpenGLRenderingDeviceBackend.WebGL.cs` 在创建和缩放时检查 Canvas 绘图缓冲的尺寸、单采样和 `LINEAR` 写入编码。页面的 sRGB 显示色彩空间不代表 GPU 会执行 sRGB 写入。游戏的屏幕目标使用内部 `SRGB8_ALPHA8` 或 `RGBA8` 颜色纹理和 `DEPTH24_STENCIL8` 深度模板纹理，保持屏幕朝向。`CaptureBackbuffer` 读取内部颜色值并按顶行在前返回，保留 Alpha。

`Present` 向不透明 Canvas 绘制全屏三角形。逐像素读取 sRGB 纹理时 GPU 已解码，片元着色器将 RGB 重新编码到 sRGB；Unorm 直接输出。呈现不继承游戏的裁剪、混合或深度模板测试。浏览器负责合成，不调用交换缓冲。上下文丢失会终止会话，不重用旧资源。
