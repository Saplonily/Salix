# 浏览器宿主

[Salix.Browser](../../src/Salix.Browser/) 在浏览器主线程上驱动 `Game`，使用页面已有的 Canvas 接收尺寸变化和输入。当前没有 WebGL 图形后端；下面的 `DummyGraphicsBackend` 可以运行游戏逻辑和渲染回调，但不会在画布上显示图像。

## 创建入口

使用 .NET 11 SDK 和 `wasmbrowser` 模板（`wasm-experimental` 工作负载）。以下命令在仓库根目录执行：

```powershell
dotnet new wasmbrowser -o BrowserGame
dotnet add BrowserGame reference src\Salix.Browser src\Salix.Graphics.Dummy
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
using Salix.Graphics.Dummy;

await SalixBrowser.RunAsync("game", new BrowserGame(), builder => builder
    .UseGraphics(new DummyGraphicsBackend())
    .ConfigureWindow(window => window.Title = "Click the canvas and press Space"));

sealed class BrowserGame : Game
{
    protected override void OnUpdate(in FrameTime time)
    {
        if (FrameInput.IsKeyPressed(KeyCode.Space))
            Window.Title = $"Frame {time.FrameCount}";
        if (FrameInput.IsKeyPressed(KeyCode.Escape)) Exit();
    }
}
```

运行 `dotnet run --project BrowserGame --no-launch-profile`，打开终端显示的 `App url`。点击画布后按空格，标签页标题会显示帧号。发布时使用 `dotnet publish BrowserGame -c Release`，将发布输出下的整个 `wwwroot` 作为静态站点部署，保留 `_framework` 和 `_content`，为 `.wasm` 提供 `application/wasm` 类型。

## 会话和输入

- `RunAsync` 的首个参数是 Canvas 的元素 ID，不带 `#`。宿主配置平台，调用方通过 `UseGraphics` 显式选择图形后端。页面可见且画布宽高都大于零时才会加载游戏。
- `requestAnimationFrame` 决定可用帧率。关闭垂直同步后，可以通过 `TargetFrameRate` 跳过部分显示节拍，不能超过浏览器提供的节拍频率。
- 页面隐藏、进入往返缓存或画布尺寸归零会暂停会话并清空输入；重新可用时恢复同一游戏，首帧步长为零。失焦只清除按住状态并应用 `UnfocusedMode`，不等于暂停。
- 窗口标题对应 `document.title`。画布布局和显示由页面控制，绘图缓冲随 CSS 尺寸和 `devicePixelRatio` 调整。`WindowOptions` 中的窗口大小、可见性、模式和高 DPI 开关不控制页面；不支持请求调整窗口大小、无边框全屏或相对鼠标捕获。
- 画布聚焦后接收物理键码、单个 Unicode 码位的按键文本、鼠标、滚轮、触摸和笔输入。指针坐标以画布左上角为原点，单位为绘图缓冲像素。取消接触不产生普通释放。浏览器保留的快捷键可能无法交给游戏，不提供 IME 组合输入。
- `Game.Exit()` 结束会话，不关闭标签页。宿主也可通过传入 `CancellationToken` 取消等待，取消会释放会话并抛出 `OperationCanceledException`。关闭页面时浏览器不保证执行完卸载回调。
