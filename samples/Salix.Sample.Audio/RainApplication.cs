using Salix.Actions;
using Salix.Audio;
using Salix.Audio.Dummy;
using Salix.Audio.MiniAudio;
using Salix.Rendering;
using Salix.Resource;

namespace Salix.Sample.Audio;

internal sealed class RainApplication : IGameApplication
{
    internal const int Width = 960;
    internal const int Height = 540;

    private readonly InputActions _controls = new();
    private readonly ButtonAction _drop;
    private readonly ButtonAction _left;
    private readonly ButtonAction _right;
    private readonly ButtonAction _louder;
    private readonly ButtonAction _softer;
    private readonly ButtonAction _indoors;
    private readonly ButtonAction _pause;
    private readonly ButtonAction _exit;
    private DummyAudioBackend? _clock;
    private AudioServer _audio = null!;
    private ContentManager<string> _content = null!;
    private Renderer2D _renderer = null!;
    private RainMix _mix = null!;
    private RainView _view = null!;
    private ulong _frameLimit;
    private double _seconds;
    private double _nextDrop;

    internal RainApplication()
    {
        _drop = _controls.Add(new ButtonAction(MouseButton.Left));
        _left = _controls.Add(new ButtonAction(KeyCode.A));
        _right = _controls.Add(new ButtonAction(KeyCode.D));
        _louder = _controls.Add(new ButtonAction(KeyCode.Up));
        _softer = _controls.Add(new ButtonAction(KeyCode.Down));
        _indoors = _controls.Add(new ButtonAction(KeyCode.Space));
        _pause = _controls.Add(new ButtonAction(KeyCode.P));
        _exit = _controls.Add(new ButtonAction(KeyCode.Escape));
    }

    public void OnLoad(SalixContext context)
    {
        if (Environment.GetEnvironmentVariable("SALIX_HEADLESS") == "1") _clock = new DummyAudioBackend();
        _audio = new AudioServer(_clock is null ? new MiniAudioBackend() : _clock);
        FileSystemBlobSource assets = new(Path.Combine(AppContext.BaseDirectory, "Content"));
        _content = new(config =>
        {
            config.UseAudio(_audio, assets);
            config.UseBitmapFonts(context.RenderingDevice, assets);
        });
        _mix = new RainMix(_audio, _content);
        _renderer = _content.Own(new Renderer2D(context.RenderingDevice));
        _view = new RainView(_content.Load<BitmapFont>("ui"));
        ulong.TryParse(Environment.GetEnvironmentVariable("SALIX_SAMPLE_FRAMES"), out _frameLimit);
    }

    public void OnUpdate(SalixContext context, in FrameTime frameTime)
    {
        _clock?.Advance(TimeSpan.FromSeconds(frameTime.DeltaSeconds));
        _audio.Update();
        _controls.Update(context.FrameInput);
        if (_exit.Pressed) context.Exit();
        if (_pause.Pressed)
        {
            if (_audio.Master.IsPaused) _audio.Master.Resume();
            else _audio.Master.Pause();
        }
        if (_audio.Master.IsPaused) return;

        if (_indoors.Pressed) _mix.ToggleIndoors();
        int change = _louder.PressCount - _softer.PressCount;
        if (change != 0)
        {
            float volume = Math.Clamp(_mix.Weather.Volume + change * 0.1f, 0, 1);
            _mix.Weather.SetVolume(volume, TimeSpan.FromMilliseconds(100));
        }
        if (_left.Pressed) _mix.Step(-0.65f);
        if (_right.Pressed) _mix.Step(0.65f);

        _seconds += frameTime.DeltaSeconds;
        if (_drop.Pressed && context.Window.ClientWidth > 0 && context.Window.ClientHeight > 0 &&
            Layout(context).TryToLogical(context.FrameInput.MousePosition, out var point))
        {
            _mix.Drop(Math.Clamp(2 * point.X / Width - 1, -1, 1));
            _nextDrop = _seconds + 1;
        }
        else if (_seconds >= _nextDrop)
        {
            _mix.Drop(Random.Shared.NextSingle() * 1.8f - 0.9f);
            _nextDrop = _seconds + 0.6 + Random.Shared.NextDouble() * 1.5;
        }
    }

    private static ViewportLayout Layout(SalixContext context) =>
        ViewportLayout.Fit(Width, Height, context.Window.ClientWidth, context.Window.ClientHeight);

    public void OnRender(SalixContext context, in FrameTime frameTime)
    {
        using var frame = _renderer.BeginFrame(context.Window.ClientWidth, context.Window.ClientHeight);
        using var pass = frame.BeginPass(frame.Output, new ClearColor(0.004f, 0.008f, 0.02f, 1));
        _view.Draw(pass.CreateCanvas(Layout(context)), _mix, (float)_seconds, _audio.Master.IsPaused);
        if (_frameLimit > 0 && frameTime.FrameCount + 1 >= _frameLimit) context.Exit();
    }

    public void OnFixedUpdate(SalixContext context, in FrameTime frameTime) { }
    public void OnResize(SalixContext context, int width, int height) { }

    public void OnUnload(SalixContext context)
    {
        try { _content?.Dispose(); }
        finally { _audio?.Dispose(); }
    }
}
