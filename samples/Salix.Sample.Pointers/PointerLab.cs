using System.Drawing;
using System.Numerics;
using Salix.IO;
using Salix.Rendering;
using Salix.Resource;
using static Salix.Sample.Pointers.LabArt;

namespace Salix.Sample.Pointers;

public sealed class PointerLab : Game
{
    public const int FixedRate = 20;
    private static readonly string[] Tabs = ["Inspector", "Transform", "Controller", "Ink", "Gestures", "Timeline", "Playground"];
    private static readonly CanvasMaterial Smooth = CanvasMaterial.Default.WithSampler(SamplerState.LinearClamp);
    private readonly IBlobSource<string> _assets;
    private ContentManager<string> _content = null!;
    private Renderer2D _renderer = null!;
    private LabArt _art = null!;
    private LabPage _page = new PointerView();
    private int _selected;
    private ViewportLayout _layout;
    private Vector2 _size;
    private int _columns;
    private float _inset;
    private float _top;
    private bool _waitingForRelease;
    private long _events;
    private ulong _frameLimit;
    private ulong _renderedFrames;

    private RectangleF ResetButton => new(_size.X - 94, _inset + 10, 74, 40);
    private RectangleF Tab(int i)
    {
        int row = i / _columns;
        int count = Math.Min(_columns, Tabs.Length - row * _columns);
        float width = (_size.X - 32) / count;
        return new RectangleF(16 + i % _columns * width, _inset + 64 + row * 44, width, 44);
    }

    public PointerLab(IBlobSource<string> assets)
    {
        _assets = assets;
    }

    protected override void OnLoad()
    {
        _content = new(config => config.UseBitmapFonts(RenderingDevice, _assets));
        _art = new LabArt(_content.Load<BitmapFont>("ui"));
        _renderer = _content.Own(new Renderer2D(RenderingDevice));
        ulong.TryParse(Environment.GetEnvironmentVariable("SALIX_SAMPLE_FRAMES"), out _frameLimit);
        Layout(Window.ClientWidth, Window.ClientHeight);
    }

    protected override void OnResize(int width, int height) => Layout(width, height);

    private void Layout(int width, int height)
    {
        if (width <= 0 || height <= 0) return;
        float scale = MathF.Min(width / 460f, height / 640f);
        Vector2 size = Vector2.Round(new Vector2(width, height) / scale);
        _layout = ViewportLayout.Stretch((int)size.X, (int)size.Y, width, height);
        _columns = size.X < 800 ? 4 : Tabs.Length;
        _inset = size.Y > size.X ? 36 : 4;
        _top = _inset + 68 + 44 * ((Tabs.Length + _columns - 1) / _columns);
        Vector2 previous = _size;
        _size = new(size.X, size.Y - _top - _inset);
        if (previous != Vector2.Zero && previous != _size) SelectPage(_selected);
    }

    private void SelectPage(int index)
    {
        _page.Dispose();
        _selected = index;
        _page = index switch
        {
            0 => new PointerView(),
            1 => new TransformPage(_size),
            2 => new ControllerPage(),
            3 => new InkPage(),
            4 => new GesturesPage(),
            5 => new TimelinePage(),
            6 => new PlaygroundPage(_size, _art),
            _ => throw new ArgumentOutOfRangeException(nameof(index))
        };
        _events = 0;
        _waitingForRelease = true;
    }

    private int? Navigation(InputContext input)
    {
        if (input.IsKeyPressed(KeyCode.R)) return _selected;
        if (input.IsKeyPressed(KeyCode.Tab)) return (_selected + 1) % Tabs.Length;
        for (int i = 0; i < Tabs.Length; i++)
            if (input.IsKeyPressed(KeyCode.Digit1 + i)) return i;
        foreach (var contact in input.PointerContacts.Ended)
        {
            if (LabPage.Clicked(contact, ResetButton)) return _selected;
            for (int i = 0; i < Tabs.Length; i++)
                if (i != _selected && LabPage.Clicked(contact, Tab(i))) return i;
        }
        return null;
    }

    protected override void OnFixedUpdate(in FrameTime frameTime)
    {
        if (_page is TimelinePage timeline && !_waitingForRelease)
            timeline.RecordFixed(FixedInput);
    }

    protected override void OnUpdate(in FrameTime frameTime)
    {
        if (FrameInput.IsKeyPressed(KeyCode.Escape)) Exit();
        if (Window.ClientWidth <= 0 || Window.ClientHeight <= 0) return;
        var input = FrameInput.Transformed(_layout.InverseTransform);
        if (!_waitingForRelease && Navigation(input) is int index) SelectPage(index);
        if (_waitingForRelease)
        {
            // Do not deliver the tab press or contacts owned by the previous page to the new experiment.
            _waitingForRelease = input.PointerContacts.Active.Count != 0;
            DiscardPendingFixedInput();
            return;
        }
        _events += input.PointerEvents.Count;
        _page.Update(input.Transformed(Matrix3x2.CreateTranslation(0, -_top)), _size, (float)frameTime.DeltaSeconds);
    }

    protected override void OnRender(in FrameTime frameTime)
    {
        using RenderFrame frame = _renderer.BeginFrame(Window.ClientWidth, Window.ClientHeight);
        using RenderPass pass = frame.BeginPass(frame.Output, new ClearColor(0.005f, 0.009f, 0.022f, 1));
        Canvas2D canvas = pass.CreateCanvas(_layout).WithMaterial(Smooth);
        DrawHeader(canvas);
        _page.Draw(canvas.Translated(0, _top).Clipped(new RectangleF(0, 0, _size.X, _size.Y)), _size, _art);
        if (++_renderedFrames == _frameLimit) Exit();
    }

    private void DrawHeader(Canvas2D canvas)
    {
        float width = _size.X;
        for (int i = 0; i < 3; i++)
            canvas.Line(new(22 + 9 * i, _inset + 42), new(32 + 9 * i, _inset + 18), Palette[i], 5);
        _art.Label(canvas, "Pointer lab", 62, _inset + 12, 34, Vector4.One, width - 334);
        _art.Label(canvas, FrameInput.PointerContacts.Active.Count.ToString(), width - 254, _inset + 5, 25, Palette[0]);
        _art.Label(canvas, "ACTIVE", width - 254, _inset + 32, 15, Muted);
        _art.Label(canvas, _events.ToString(), width - 188, _inset + 5, 25, Vector4.One, 84);
        _art.Label(canvas, "EVENTS", width - 188, _inset + 32, 15, Muted);
        canvas.RectangleOutline(ResetButton, Rule, 2);
        _art.Label(canvas, "Reset", width - 57, _inset + 20, 20, Vector4.One, centered: true);
        for (int i = 0; i < Tabs.Length; i++)
        {
            var bounds = Tab(i);
            Vector4 accent = Palette[i];
            bool selected = _selected == i;
            canvas.Rectangle(bounds, selected ? accent with { W = 0.13f } : Panel);
            if (selected) canvas.Rectangle(new(bounds.Left, bounds.Bottom - 3), new(bounds.Width, 3), accent);
            _art.Label(canvas, Tabs[i], bounds.X + bounds.Width / 2, bounds.Top + 10, 22,
                selected ? accent : Muted, bounds.Width - 10, true);
        }
    }

    protected override void OnUnload()
    {
        _page.Dispose();
        _content?.Dispose();
    }
}
