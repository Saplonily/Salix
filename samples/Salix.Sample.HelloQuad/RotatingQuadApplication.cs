using System.Numerics;
using Salix;
using Salix.Actions;
using Salix.Rendering;

namespace Salix.Sample.HelloQuad;

/// <summary>Draws a rotating checkerboard texture with <see cref="Renderer2D"/>.</summary>
internal sealed class RotatingQuadApplication : Game
{
    internal const int DesignWidth = 1280;
    internal const int DesignHeight = 720;

    private const int CheckerboardSize = 8;

    private Texture2D _texture = null!;
    private Renderer2D _renderer = null!;
    private readonly InputActions _controls = new();
    private readonly ButtonAction _exit;
    private readonly ButtonAction _fullscreen;
    private readonly ButtonAction _vsync;

    private ulong _frameLimit;
    private ulong _renderedFrames;

    public RotatingQuadApplication()
    {
        _exit = _controls.Add(new ButtonAction(KeyCode.Escape));
        _fullscreen = _controls.Add(new ButtonAction(KeyCode.F11));
        _vsync = _controls.Add(new ButtonAction(KeyCode.V));
    }

    protected override void OnLoad()
    {
        RenderingDevice device = RenderingDevice;

        _texture = new Texture2D(device, CheckerboardSize, CheckerboardSize, DataFormat.R8G8B8A8Srgb, BuildCheckerboard());
        _renderer = new Renderer2D(device);

        if (ulong.TryParse(Environment.GetEnvironmentVariable("SALIX_SAMPLE_FRAMES"), out ulong frameLimit))
        {
            _frameLimit = frameLimit;
        }
    }

    protected override void OnUpdate(in FrameTime frameTime)
    {
        _controls.Update(FrameInput);
        if (_exit.Pressed || (_frameLimit > 0 && _renderedFrames >= _frameLimit))
        {
            Exit();
            return;
        }

        if (_fullscreen.Pressed && Window.CanChangeMode)
        {
            Window.TrySetMode(Window.Mode == WindowMode.Windowed
                ? WindowMode.BorderlessFullscreen
                : WindowMode.Windowed);
        }

        if (_vsync.Pressed)
        {
            Context.VerticalSync = Context.VerticalSync == VerticalSyncMode.Off ? VerticalSyncMode.On : VerticalSyncMode.Off;
            Window.Title = Context.VerticalSync == VerticalSyncMode.Off ? "Salix · Hello Quad · 120 FPS cap" : "Salix · Hello Quad · VSync";
        }
    }

    protected override void OnRender(in FrameTime frameTime)
    {
        int width = Window.ClientWidth;
        int height = Window.ClientHeight;

        if (width <= 0 || height <= 0)
        {
            return;
        }

        ViewportLayout layout = ViewportLayout.Fit(DesignWidth, DesignHeight, width, height);
        Vector2 center = new(DesignWidth * 0.5f, DesignHeight * 0.5f);
        const float side = DesignHeight * 0.5f;
        // The quad starts with its first texture row at the bottom and rotates counterclockwise.
        Vector2 size = new(side, -side);
        float rotation = -(float)(frameTime.TotalSeconds * 1.2);

        using RenderFrame frame = _renderer.BeginFrame(width, height);
        using RenderPass pass = frame.BeginPass(frame.Output, new ClearColor(0.06f, 0.07f, 0.09f, 1.0f));
        Canvas2D canvas = pass.CreateCanvas(layout);
        canvas.Sprite(_texture, center - size * 0.5f, size, Vector4.One, rotation: rotation, pivot: center);

        _renderedFrames++;
    }

    protected override void OnUnload()
    {
        _renderer?.Dispose();
        _texture?.Dispose();
    }

    private static byte[] BuildCheckerboard()
    {
        byte[] pixels = new byte[CheckerboardSize * CheckerboardSize * 4];

        for (int y = 0; y < CheckerboardSize; y++)
        {
            for (int x = 0; x < CheckerboardSize; x++)
            {
                bool light = ((x ^ y) & 1) == 0;
                int offset = (y * CheckerboardSize + x) * 4;

                pixels[offset + 0] = light ? (byte)230 : (byte)60;
                pixels[offset + 1] = light ? (byte)230 : (byte)70;
                pixels[offset + 2] = light ? (byte)230 : (byte)120;
                pixels[offset + 3] = 255;
            }
        }

        return pixels;
    }
}
