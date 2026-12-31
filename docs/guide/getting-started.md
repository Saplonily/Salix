# 快速上手

本文介绍如何创建 Salix 桌面项目、配置宿主并绘制第一个 2D 画面。

## 环境要求

- .NET 10 SDK（仓库固定 `net10.0`，见 [Directory.Build.props](../../Directory.Build.props)）。
- Windows：内置 Win32 窗口，默认使用 DirectX 11，可切换为 OpenGL 3.3。
- Linux：需要安装 `libx11-6` 与 `libgl1`（Ubuntu/Debian：`sudo apt install libx11-6 libgl1`）。
- 显卡驱动：OpenGL 后端需要支持 OpenGL 3.3 Core Profile；DirectX 11 在无硬件加速时回退至 WARP。

## 引用程序集

桌面项目引用 `Salix.Desktop` 即可获得核心库与内置平台、图形后端，再按需要添加可选模块，例如 2D 绘制模块 `Salix.Rendering`：

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
  </PropertyGroup>
  <ItemGroup>
    <ProjectReference Include="..\..\src\Salix.Desktop\Salix.Desktop.csproj" />
    <ProjectReference Include="..\..\src\Salix.Rendering\Salix.Rendering.csproj" />
  </ItemGroup>
</Project>
```

可选模块按需添加：场景与实体组件使用 `Salix.EC` / `Salix.EC.2D`，语义输入使用 `Salix.Actions`，[计时与缓动](../modules/gameplay.md)使用 `Salix.Gameplay`，二维碰撞使用 `Salix.Collision2D`，音频使用 `Salix.Audio.MiniAudio` / `Salix.Audio.Dummy`。

## 启动宿主

`Program.cs` 负责配置窗口、图形与循环选项，并运行游戏实例。普通发布、裁剪和 Native AOT 共用同一入口。

```csharp
using Salix;

internal static class Program
{
    public static void Main()
    {
        using SalixApplication application = SalixDesktop.CreateBuilder()
            .ConfigureWindow(window =>
            {
                window.Title = "My Salix App";
                window.Width = 960;
                window.Height = 600;
            })
            .ConfigureGraphics(graphics => graphics.VerticalSync = VerticalSyncMode.On)
            .ConfigureLoop(loop => loop.FixedUpdateRate = 60.0)
            .Build();

        application.Run(new MyGame());
    }
}
```

`SalixDesktop.CreateBuilder()` 在 Windows 上默认选择 Win32 + DirectX 11，在 Linux 上选择 X11 + OpenGL 3.3。可通过环境变量 `SALIX_GRAPHICS=OpenGL33` 切换图形后端，或通过 `SALIX_HEADLESS=1` 启用无窗口模式。显式传入自定义后端的方法见 [平台与后端](../modules/backends.md)。

## 实现 `IGameApplication`

`SalixApplication` 管理窗口、图形设备、输入与主循环；应用通过实现 `IGameApplication` 的六个回调参与生命周期。

```csharp
using Salix;

internal sealed class MyGame : IGameApplication
{
    public void OnLoad(SalixContext context)
    {
    }

    public void OnFixedUpdate(SalixContext context, in FrameTime frameTime)
    {
    }

    public void OnUpdate(SalixContext context, in FrameTime frameTime)
    {
        if (context.FrameInput.IsKeyPressed(KeyCode.Escape))
        {
            context.Exit();
        }
    }

    public void OnRender(SalixContext context, in FrameTime frameTime)
    {
        int width = context.Window.ClientWidth;
        int height = context.Window.ClientHeight;
        if (width <= 0 || height <= 0)
        {
            return;
        }

        RenderingDevice device = context.RenderingDevice;
        long drawList = device.DrawListBeginForScreen(0, new ClearColor(0.05f, 0.07f, 0.09f, 1.0f));
        device.DrawListSetViewport(drawList, 0, 0, width, height);
        // 在此处记录绘制命令
        device.DrawListEnd();
    }

    public void OnResize(SalixContext context, int width, int height)
    {
    }

    public void OnUnload(SalixContext context)
    {
    }
}
```

几点基本约定：

- 宿主在 `OnRender` 返回后执行 `Present`，应用不自行呈现。
- 窗口刚创建或最小化时客户区宽高可能为 `0`，`OnRender` 应提前返回。
- 即使 `OnLoad` 中途抛出异常，`OnUnload` 仍会被调用，资源字段建议使用可空类型并配合 `?.Dispose()`。

## 第一个 2D 画面

绘制精灵、纯色几何与文字可直接使用 `Salix.Rendering` 的 `Renderer2D`：

```csharp
using System.Numerics;
using Salix;
using Salix.Rendering;

internal sealed class MyGame : IGameApplication
{
    private Renderer2D? _renderer;

    public void OnLoad(SalixContext context)
    {
        _renderer = new Renderer2D(context.RenderingDevice);
    }

    public void OnFixedUpdate(SalixContext context, in FrameTime frameTime)
    {
    }

    public void OnUpdate(SalixContext context, in FrameTime frameTime)
    {
        if (context.FrameInput.IsKeyPressed(KeyCode.Escape))
        {
            context.Exit();
        }
    }

    public void OnRender(SalixContext context, in FrameTime frameTime)
    {
        int width = context.Window.ClientWidth;
        int height = context.Window.ClientHeight;
        if (width <= 0 || height <= 0 || _renderer is null)
        {
            return;
        }

        using RenderFrame frame = _renderer.BeginFrame(width, height);
        using RenderPass pass = frame.BeginPass(frame.Output, new ClearColor(0.05f, 0.07f, 0.09f, 1.0f));
        Canvas2D canvas = pass.CreateCanvas();
        canvas.Rectangle(new Vector2(80, 80), new Vector2(120, 80), new Vector4(0.2f, 0.8f, 1, 1));
    }

    public void OnResize(SalixContext context, int width, int height)
    {
    }

    public void OnUnload(SalixContext context)
    {
        _renderer?.Dispose();
    }
}
```

`RenderFrame` 与 `RenderPass` 通过 `using` 结束作用域，退出时提交最后一批绘制并结束 DrawList。`Canvas2D` 仅在其所属 Pass 内有效，不应保存到跨帧字段。

## 后续阅读

- 回调顺序、固定步长与资源释放：[生命周期与循环](lifecycle-and-loop.md)
- 输入窗口、事件流与动作绑定：[输入与操作](input.md)
- 精灵、字体、离屏目标与后处理：[2D 绘制与字体](../modules/rendering-2d.md)
- 运行时加载与构建期资源管线：[资源与素材构建](../modules/resources.md)
- 完整示例：[示例导览](../samples.md)