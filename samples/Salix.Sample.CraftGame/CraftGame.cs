using System.Numerics;
using Salix.Actions;
using Salix.Rendering;

namespace Salix.Sample.CraftGame;

internal sealed class CraftGame : IGameApplication
{
    private const float LookSensitivity = 0.0025f;
    private const float KeyboardLookSpeed = 1.75f;
    private readonly bool _keyboardLook;
    private bool CanPlay(IPlatformWindow window) => window.IsFocused && (_keyboardLook || window.IsCursorCaptured);
    private static readonly BlockType[] Hotbar = [BlockType.Grass, BlockType.Dirt, BlockType.Stone];
    private readonly CraftFrameControls _frameControls = new();
    private readonly CraftFixedControls _fixedControls = new();

    private VoxelWorld _world = new();
    private Player _player = null!;
    private Texture2D? _tiles;
    private WorldRenderer? _renderer;
    private SkyRenderer? _sky;
    private GameHud? _hud;
    private Renderer2D? _hudRenderer;
    private Screen _screen = Screen.Title;
    private Vector3 _previousEye;
    private bool _jumpQueued;
    private int _selected;
    private readonly ulong _frameLimit = ulong.TryParse(Environment.GetEnvironmentVariable("SALIX_SAMPLE_FRAMES"), out ulong frames) ? frames : 0;

    public CraftGame(bool keyboardLook = false)
    {
        _keyboardLook = keyboardLook;
    }

    public void OnLoad(SalixContext context)
    {
        _tiles = BlockTiles.Create(context.RenderingDevice);
        _renderer = new WorldRenderer(context.RenderingDevice, _tiles);
        _sky = new SkyRenderer(context.RenderingDevice);
        _hud = new GameHud(context.RenderingDevice, _tiles, _keyboardLook);
        _hudRenderer = new Renderer2D(context.RenderingDevice);
        ResetPlayer();
        _renderer.Rebuild(_world);
    }

    public void OnFixedUpdate(SalixContext context, in FrameTime frameTime)
    {
        _fixedControls.Update(context.FixedInput);
        if (_screen != Screen.Playing || !CanPlay(context.Window) || _fixedControls.Exit.Pressed)
        {
            return;
        }

        if (_keyboardLook)
        {
            float step = KeyboardLookSpeed * (float)frameTime.DeltaSeconds;
            Vector2 look = _fixedControls.Look.Value;
            _player.Look(look.X * step, look.Y * step);
        }

        Vector2 direction = _fixedControls.Move.Value;
        _previousEye = _player.EyePosition;
        _player.Update(_world, (float)frameTime.DeltaSeconds, direction, _jumpQueued);
        _jumpQueued = false;
        // Do not interpolate across a fall respawn.
        if (Vector3.DistanceSquared(_previousEye, _player.EyePosition) > 1)
        {
            _previousEye = _player.EyePosition;
        }
    }

    public void OnUpdate(SalixContext context, in FrameTime frameTime)
    {
        InputContext input = context.FrameInput;
        _frameControls.Update(input);
        bool escape = _frameControls.Exit.Pressed;
        if (_screen == Screen.Playing)
        {
            if (escape || !CanPlay(context.Window))
            {
                ChangeScreen(context, Screen.Paused);
                return;
            }

            UpdatePlaying(context);
            return;
        }

        if (!context.Window.IsFocused)
        {
            return;
        }

        int button = _frameControls.PrimaryClick.Pressed
            ? _hud!.HoveredButton(context.Window.ClientWidth, context.Window.ClientHeight, input.MousePosition)
            : -1;
        bool confirm = button == 0 || _frameControls.Confirm.Pressed;
        if (_screen == Screen.Title)
        {
            if (button == 1 || escape)
            {
                context.Exit();
            }
            else if (confirm)
            {
                ChangeScreen(context, Screen.Playing);
            }
        }
        else if (button == 1)
        {
            _world = new VoxelWorld();
            ResetPlayer();
            _renderer!.Rebuild(_world);
            ChangeScreen(context, Screen.Title);
        }
        else if (confirm || escape)
        {
            ChangeScreen(context, Screen.Playing);
        }
    }

    public void OnRender(SalixContext context, in FrameTime frameTime)
    {
        int width = context.Window.ClientWidth;
        int height = context.Window.ClientHeight;
        RenderingDevice device = context.RenderingDevice;
        Vector3 eye = _screen == Screen.Playing
            ? Vector3.Lerp(_previousEye, _player.EyePosition, frameTime.InterpolationAlpha)
            : _player.EyePosition;
        Vector3 forward = _player.Forward;
        if (_screen == Screen.Title)
        {
            eye = _player.Position + new Vector3(-8, 9, -13);
            forward = Vector3.Normalize(new Vector3(0.15f, -0.13f, 1));
        }

        bool targeting = _screen == Screen.Playing && _world.Raycast(_player.EyePosition, _player.Forward, Player.Reach).HasValue;
        Matrix4x4 view = Matrix4x4.CreateLookToLeftHanded(eye, forward, Vector3.UnitY);
        Matrix4x4 projection = Matrix4x4.CreatePerspectiveFieldOfViewLeftHanded(MathF.PI / 3, (float)width / height, 0.05f, 90);
        long drawList = device.DrawListBeginForScreen(clearColor: new ClearColor(0, 0, 0, 1));
        device.DrawListSetViewport(drawList, 0, 0, width, height);
        _sky!.Draw(drawList, view, projection);
        _renderer!.Draw(drawList, view * projection);
        device.DrawListEnd();
        using (RenderFrame frame = _hudRenderer!.BeginFrame(width, height))
        using (RenderPass pass = frame.BeginPass(frame.Output, RenderPassOptions.Load))
        {
            _hud!.Draw(pass.CreateCanvas(), width, height, context.Input.MousePosition, _screen, _selected, targeting);
        }
        if (_frameLimit > 0 && frameTime.FrameCount + 1 >= _frameLimit)
        {
            context.Exit();
        }
    }

    public void OnResize(SalixContext context, int width, int height) { }

    public void OnUnload(SalixContext context)
    {
        _hudRenderer?.Dispose();
        _hud?.Dispose();
        _sky?.Dispose();
        _renderer?.Dispose();
        _tiles?.Dispose();
    }

    private void UpdatePlaying(SalixContext context)
    {
        Input input = context.Input;
        if (!_keyboardLook)
        {
            Vector2 motion = input.RelativeMouseDelta * LookSensitivity;
            _player.Look(motion.X, -motion.Y);
        }

        _jumpQueued |= _frameControls.Jump.Pressed;
        for (int i = 0; i < Hotbar.Length; i++)
        {
            if (_frameControls.Hotbar[i].Pressed)
            {
                _selected = i;
            }
        }

        bool breakBlock = _frameControls.PrimaryClick.Pressed || (_keyboardLook && _frameControls.BreakBlock.Pressed);
        bool placeBlock = _frameControls.SecondaryClick.Pressed || (_keyboardLook && _frameControls.PlaceBlock.Pressed);
        bool edited = breakBlock ? _player.TryBreakBlock(_world)
            : placeBlock && _player.TryPlaceBlock(_world, Hotbar[_selected]);
        if (edited)
        {
            _renderer!.Rebuild(_world);
        }
    }

    private void ChangeScreen(SalixContext context, Screen next)
    {
        if (!_keyboardLook)
        {
            context.Window.SetCursorCaptured(next == Screen.Playing);
        }

        if (next != Screen.Playing || CanPlay(context.Window))
        {
            _screen = next;
            _jumpQueued = false;
            _previousEye = _player.EyePosition;
        }
    }

    private void ResetPlayer()
    {
        _player = new Player(_world);
        _player.Look(0, -0.22f);
        _previousEye = _player.EyePosition;
        _selected = 0;
    }
}
