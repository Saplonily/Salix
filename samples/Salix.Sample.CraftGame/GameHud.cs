using System.Drawing;
using System.Numerics;
using Salix.Rendering;
using Salix.Resource;

namespace Salix.Sample.CraftGame;

internal sealed class GameHud : IDisposable
{
    private static readonly Vector4 Text = new(0.92f, 0.96f, 0.95f, 1);
    private static readonly Vector4 Muted = new(0.58f, 0.70f, 0.66f, 1);
    private static readonly Vector4 Dark = new(0.015f, 0.025f, 0.023f, 0.88f);
    private static readonly Vector4 Accent = new(0.46f, 0.76f, 0.23f, 1);
    private static readonly string[] BlockNames = ["GRASS", "DIRT", "COBBLESTONE"];
    private static readonly int[] Tiles = [BlockTiles.GrassTop, BlockTiles.Dirt, BlockTiles.Stone];
    private static readonly string[] ShortcutLabels = ["1", "2", "3"];
    private readonly string _controls;

    private readonly Texture2D _tiles;
    private readonly BitmapFont _font;

    public GameHud(RenderingDevice device, Texture2D tiles, bool keyboardLook = false)
    {
        _tiles = tiles;
        _controls = keyboardLook ? "WASD Move   SPACE Jump   ARROWS Look   Q Break   E Place   ESC Pause"
            : "WASD Move   SPACE Jump   LMB Break   RMB Place   ESC Pause";
        var assets = new EmbeddedResourceBlobSource(typeof(GameHud).Assembly, "Content/");
        _font = new BitmapFontLoader(device).Load("ui", assets.BitmapFontParts());
    }

    private readonly record struct Layout(float Scale, Vector2 Size)
    {
        public Vector2 Center => Size * 0.5f;
        public RectangleF Button(int index) => new(Center.X - 116, Center.Y + 18 + index * 55, 232, 44);

        public static Layout ForSize(int width, int height)
        {
            var pixels = new Vector2(width, height);
            float scale = MathF.Min(1.6f, MathF.Min(width / 670f, height / 420f));
            return new Layout(scale, pixels / scale);
        }
    }

    public int HoveredButton(int width, int height, Vector2 mouse)
    {
        if (width <= 0 || height <= 0)
        {
            return -1;
        }

        Layout layout = Layout.ForSize(width, height);
        Vector2 point = mouse / layout.Scale;
        return layout.Button(0).Contains(point.X, point.Y) ? 0 : layout.Button(1).Contains(point.X, point.Y) ? 1 : -1;
    }

    public void Draw(Canvas2D canvas, int width, int height, Vector2 mouse, Screen screen, int selected, bool targeting)
    {
        Layout layout = Layout.ForSize(width, height);
        canvas = canvas.Scaled(layout.Scale);
        if (screen != Screen.Playing)
        {
            DrawMenu(canvas, layout, screen, HoveredButton(width, height, mouse));
        }
        else
        {
            DrawPlayHud(canvas, layout, selected, targeting);
        }
    }

    private void DrawMenu(Canvas2D canvas, Layout layout, Screen screen, int hover)
    {
        Vector2 center = layout.Center;
        canvas.Rectangle(Vector2.Zero, layout.Size, new Vector4(0.015f, 0.032f, 0.024f, 0.49f));
        canvas.Rectangle(new(center.X - 170, center.Y - 115, 340, 254), Dark);
        canvas.Rectangle(new(center.X - 170, center.Y - 115, 340, 3), Accent);
        CenterText(canvas, screen == Screen.Title ? "CraftGame" : "Paused", center.X, center.Y - 84, Text, 1.45f);
        Button(canvas, layout.Button(0), screen == Screen.Title ? "Start" : "Resume", primary: true, hover == 0);
        Button(canvas, layout.Button(1), screen == Screen.Title ? "Quit" : "Main menu", primary: false, hover == 1);
    }

    private void DrawPlayHud(Canvas2D canvas, Layout layout, int selected, bool targeting)
    {
        Vector2 c = layout.Center;
        Vector4 reticle = targeting ? Accent : Text;
        canvas.Rectangle(new(c.X - 9, c.Y - 2, 18, 4), Dark);
        canvas.Rectangle(new(c.X - 2, c.Y - 9, 4, 18), Dark);
        canvas.Rectangle(new(c.X - 7, c.Y - 1, 14, 2), reticle);
        canvas.Rectangle(new(c.X - 1, c.Y - 7, 2, 14), reticle);

        float y = layout.Size.Y - 89;
        canvas.Rectangle(new(c.X - 88, y - 26, 176, 23), Dark);
        CenterText(canvas, BlockNames[selected], c.X, y - 26, Text, 0.49f);
        for (int i = 0; i < Tiles.Length; i++)
        {
            float x = c.X - 83 + i * 57;
            canvas.Rectangle(new(x, y, 52, 52), i == selected ? Accent : new Vector4(0.18f, 0.23f, 0.21f, 1));
            canvas.Rectangle(new(x + 2, y + 2, 48, 48), Dark);
            canvas.Sprite(_tiles, new Vector2(x + 10, y + 10), new Vector2(32), Vector4.One, BlockTiles.Region(Tiles[i]));
            canvas.Text(_font, ShortcutLabels[i], new Vector2(x + 5, y + 2), Text, 0.45f);
        }

        const float hintScale = 0.43f;
        float hintWidth = _font.Measure(_controls, hintScale).X + 22;
        canvas.Rectangle(new(c.X - hintWidth * 0.5f, layout.Size.Y - 30, hintWidth, 22), Dark);
        CenterText(canvas, _controls, c.X, layout.Size.Y - 29, Muted, hintScale);
    }

    private void Button(Canvas2D canvas, RectangleF box, string text, bool primary, bool hovered)
    {
        Vector4 fill = primary ? (hovered ? new Vector4(0.62f, 0.88f, 0.35f, 1) : Accent)
            : (hovered ? new Vector4(0.14f, 0.24f, 0.18f, 1) : new Vector4(0.075f, 0.12f, 0.10f, 1));
        canvas.Rectangle(box, fill);
        CenterText(canvas, text, box.X + box.Width * 0.5f, box.Y + (box.Height - _font.LineHeight * 0.67f) * 0.5f,
            primary ? new Vector4(0.018f, 0.035f, 0.012f, 1) : Text, 0.67f);
    }

    private void CenterText(Canvas2D canvas, string text, float x, float y, Vector4 tint, float scale) =>
        canvas.Text(_font, text, new Vector2(x - _font.Measure(text, scale).X * 0.5f, y), tint, scale);

    public void Dispose() => _font.Dispose();
}
