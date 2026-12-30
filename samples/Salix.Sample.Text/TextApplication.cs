using Salix.Actions;
using Salix.Rendering;
using Salix.Resource;

namespace Salix.Sample.Text;

internal sealed class TextApplication : IGameApplication
{
    internal const int DesignWidth = 960;
    internal const int DesignHeight = 500;

    private ContentManager<string>? _content;
    private TextShowcase? _showcase;
    private Renderer2D? _renderer;
    private readonly InputActions _controls = new();
    private readonly ButtonAction _pause;
    private readonly ButtonAction _replay;
    private readonly ButtonAction _guides;
    private readonly ButtonAction _exit;
    private bool _paused;
    private bool _showGuides;
    private double _seconds = 2.5;
    private ulong _frameLimit;
    private ulong _renderedFrames;

    public TextApplication()
    {
        _pause = _controls.Add(new ButtonAction(KeyCode.Space));
        _replay = _controls.Add(new ButtonAction(KeyCode.R));
        _guides = _controls.Add(new ButtonAction(KeyCode.G));
        _exit = _controls.Add(new ButtonAction(KeyCode.Escape));
    }

    public void OnLoad(SalixContext context)
    {
        FileSystemBlobSource assets = new(Path.Combine(AppContext.BaseDirectory, "Content"));
        _content = new(config => config.UseBitmapFonts(context.RenderingDevice, assets));
        _showcase = new TextShowcase(_content.Load<BitmapFont>("ui"), _content.Load<BitmapFont>("headline"));
        _renderer = _content.Own(new Renderer2D(context.RenderingDevice));
        ulong.TryParse(Environment.GetEnvironmentVariable("SALIX_SAMPLE_FRAMES"), out _frameLimit);
    }

    public void OnFixedUpdate(SalixContext context, in FrameTime frameTime) { }

    public void OnUpdate(SalixContext context, in FrameTime frameTime)
    {
        _controls.Update(context.FrameInput);
        if (_pause.Pressed) _paused = !_paused;
        if (_guides.Pressed) _showGuides = !_showGuides;
        if (_replay.Pressed)
        {
            _seconds = 0;
            _paused = false;
        }
        else if (!_paused)
        {
            _seconds = (_seconds + frameTime.DeltaSeconds) % TextShowcase.Duration;
        }

        if (_exit.Pressed || (_frameLimit > 0 && _renderedFrames >= _frameLimit))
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

        ViewportLayout layout = ViewportLayout.Fit(DesignWidth, DesignHeight, width, height);
        using RenderFrame frame = _renderer!.BeginFrame(width, height);
        using RenderPass pass = frame.BeginPass(frame.Output, new ClearColor(0.006f, 0.008f, 0.021f, 1));
        _showcase!.Draw(pass.CreateCanvas(layout), (float)_seconds, _paused, _showGuides);
        _renderedFrames++;
    }

    public void OnResize(SalixContext context, int width, int height) { }

    public void OnUnload(SalixContext context) => _content?.Dispose();
}

