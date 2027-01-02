# 浏览器宿主

[Salix.Browser](../../src/Hosts/Salix.Browser/) 在浏览器主线程上驱动 `Game`，使用页面已有的 Canvas 接收尺寸变化和输入。下面使用 [WebGL 2 后端](../../src/Graphics/Salix.Graphics.WebGL2/) 绘制画面。只运行游戏逻辑时也可显式选择 `DummyGraphicsBackend`。

## 运行 Skytrail

[Skytrail 浏览器入口](../../samples/Games/Skytrail/Browser/) 与桌面和 Android 共用[游戏代码](../../samples/Games/Skytrail/Shared/)，按 120 Hz 固定步长更新。使用 .NET 11 SDK 和 `wasm-tools` 工作负载，并将 `dxc` 和 `glslangValidator` 加入 `PATH`。在仓库根目录运行：

```powershell
dotnet run --project samples\Games\Skytrail\Browser -c Release --no-launch-profile
```

在支持 WebGL 2 的浏览器中打开终端显示的 `App url`。用左右方向键移动，空格跳跃；触屏设备可横屏使用左下摇杆和右下跳跃键。画布失焦后点按画布恢复键盘输入。完整操作见 [Skytrail 示例](../samples.md#skytrail)。

宿主通过 `SalixAssets="true"` 引用共享项目的资源清单，设置 `SalixEmbedAssets=true` 将图集、字体和 `GlslEs300` 着色器包嵌入入口程序集。[Program.cs](../../samples/Games/Skytrail/Browser/Program.cs) 使用 `EmbeddedResourceBlobSource` 从 `Content/` 前缀读取资源。运行 `dotnet publish samples\Games\Skytrail\Browser -c Release` 后，将 `artifacts\publish\Salix.Sample.Skytrail.Browser\release\wwwroot` 部署为静态站点，无需另行分发 `Content/` 目录。

## 创建入口

使用 .NET 11 SDK 和 `wasmbrowser` 模板（`wasm-experimental` 工作负载）。以下命令在仓库根目录执行：

```powershell
dotnet new wasmbrowser -o BrowserGame
dotnet add BrowserGame reference src\Hosts\Salix.Browser src\Graphics\Salix.Graphics.WebGL2
```

保留模板 `wwwroot/index.html` 的预加载、导入映射和模块脚本，将 `body` 内容换成可聚焦的画布。用 CSS 明确指定宽高，让布局独立于绘图缓冲的像素尺寸；不要给画布设置内边距或边框。`touch-action: none` 让画布内的触摸交给游戏处理。

```html
<canvas id="game" tabindex="0" style="display:block;width:100%;height:80vh;touch-action:none"></canvas>
```

将 `wwwroot/main.js` 的内容替换为：

```javascript
import { dotnet } from './_framework/dotnet.js';
const runtime = await dotnet.create();
await runtime.runMain();
```

将 `Program.cs` 的内容替换为：

```csharp
using Salix;
using Salix.Browser;
using Salix.Graphics.WebGL2;

WebGL2GraphicsBackend graphics = await WebGL2GraphicsBackend.CreateAsync();
await SalixBrowser.RunAsync("game", new BrowserGame(), builder => builder
    .UseGraphics(graphics)
    .ConfigureWindow(window => window.Title = "Click the canvas and press Space"));

sealed class BrowserGame : Game
{
    protected override void OnUpdate(in FrameTime time)
    {
        if (FrameInput.IsKeyPressed(KeyCode.Escape)) Exit();
    }

    protected override void OnRender(in FrameTime time)
    {
        ClearColor color = FrameInput.IsKeyDown(KeyCode.Space)
            ? new ClearColor(0.05f, 0.6f, 0.3f, 1)
            : new ClearColor(0.03f, 0.08f, 0.3f, 1);
        RenderingDevice.DrawListBeginForScreen(clearColor: color);
        RenderingDevice.DrawListEnd();
    }
}
```

运行 `dotnet run --project BrowserGame --no-launch-profile`，打开终端显示的 `App url`。点击蓝色画布后按住空格，画布变绿。发布时使用 `dotnet publish BrowserGame -c Release`，将发布输出下的整个 `wwwroot` 作为静态站点部署，保留 `_framework` 和 `_content`，为 `.wasm` 提供 `application/wasm` 类型。

## WebGL 2

- `CreateAsync()` 预加载绑定模块，宿主在启动游戏时初始化图形设备。会话期间保持 Canvas 元素及其 ID 不变，由后端独占 WebGL 状态。浏览器不支持 WebGL 2 或无法创建所需绘图缓冲时启动失败，不回退到 Dummy。
- 使用[内置 2D 绘制](../modules/rendering-2d.md)或包含 `GlslEs300` 变体的[着色器程序包](../modules/resources.md#着色器输出目标)。可选扩展和多采样支持按[设备能力](../modules/graphics.md#设备能力与纹理支持)查询。
- 默认后备缓冲按 sRGB 存储，清屏色和混合运算使用线性值。`UseSrgbBackbuffer = false` 时直接保存 Unorm 值。`CaptureBackbuffer` 在 `DrawListEnd` 后、宿主呈现前读取对应编码的 RGBA8 数据；画布本身不透明。
- `EnableDebugLayer` 在呈现时额外检查 WebGL 错误。检测到上下文丢失会抛出 `SalixBackendException` 并结束会话，不自动重建 GPU 资源。可刷新页面或用新的 Canvas 和游戏实例重新启动。

## 会话和输入

- `RunAsync` 的首个参数是 Canvas 的元素 ID，不带 `#`。宿主配置平台，调用方通过 `UseGraphics` 显式选择图形后端。页面可见且画布宽高都大于零时才会加载游戏。
- `requestAnimationFrame` 决定可用帧率。关闭垂直同步后，可以通过 `TargetFrameRate` 跳过部分显示节拍，不能超过浏览器提供的节拍频率。
- 页面隐藏、进入往返缓存或画布尺寸归零会暂停会话并清空输入；重新可用时恢复同一游戏，首帧步长为零。失焦只清除按住状态并应用 `UnfocusedMode`，不等于暂停。
- 窗口标题对应 `document.title`。画布布局和显示由页面控制，绘图缓冲随 CSS 尺寸和 `devicePixelRatio` 调整。`WindowOptions` 中的窗口大小、可见性、模式和高 DPI 开关不控制页面；不支持请求调整窗口大小、无边框全屏或相对鼠标捕获。
- 画布聚焦后接收物理键码、单个 Unicode 码位的按键文本、鼠标、滚轮、触摸和笔输入。指针坐标以画布左上角为原点，单位为绘图缓冲像素。取消接触不产生普通释放。浏览器保留的快捷键可能无法交给游戏，不提供 IME 组合输入。
- `Game.Exit()` 结束会话，不关闭标签页。宿主也可通过传入 `CancellationToken` 取消等待，取消会释放会话并抛出 `OperationCanceledException`。关闭页面时浏览器不保证执行完卸载回调。
