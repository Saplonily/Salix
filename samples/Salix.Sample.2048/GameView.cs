using System.Globalization;
using System.Numerics;
using Salix.Rendering;

namespace Salix.Sample2048;

internal sealed class GameView
{
    public const int DesignWidth = 480;
    public const int DesignHeight = 640;

    public const float DefaultScale = 1.5f;

    private const int CaptionSize = 24;
    private const int BodySize = 30;
    private const int HeadingSize = 45;
    private const int TileNumberSize = 60;
    private const int BoardTitleSize = 90;
    private const int MainTitleSize = 159;
    private const float NativeFontScale = 1 / DefaultScale;
    public static ReadOnlySpan<int> FontSizes => [CaptionSize, BodySize, HeadingSize, TileNumberSize, BoardTitleSize, MainTitleSize];

    private const int TileSize = 94;
    private const int TileGap = 8;
    private static readonly Box DesignBounds = new(0, 0, DesignWidth, DesignHeight);
    private static readonly Box BoardPanel = new(28, 110, 424, 424);
    private static readonly Box TitlePanel = new(52, 326, 376, 240);
    private static readonly Box Dialog = new(52, 200, 376, 240);
    private static readonly Vector4 Ink = Color(0x173637);
    private static readonly Vector4 Muted = Color(0x4E6867);
    private static readonly Vector4 White = Vector4.One;
    private static readonly Vector4 Scrim = Color(0x142C2F) with { W = 0.72f };
    private static readonly string[] TileSprites =
        ["tile2", "tile4", "tile8", "tile16", "tile32", "tile64", "tile128", "tile256", "tile512", "tile1024", "tile2048"];

    private readonly SpriteSet _sprites;
    private readonly IReadOnlyDictionary<int, BitmapFont> _fonts;

    public GameView(SpriteSet sprites, IReadOnlyDictionary<int, BitmapFont> fonts)
    {
        _sprites = sprites;
        _fonts = fonts;
    }

    public static Box ActionBounds(Scene scene) => scene switch
    {
        Scene.Title => new(160, 483, 160, 44),
        Scene.Playing => new(292, 557, 160, 44),
        _ => new(160, 348, 160, 44)
    };

    public void Draw(Canvas2D canvas, Scene scene, Board board, long bestScore, float spawnProgress, Vector2 pointer)
    {
        Art(canvas, "background", DesignBounds);
        if (scene == Scene.Title)
        {
            DrawTitle(canvas, pointer);
            return;
        }

        DrawGame(canvas, board, bestScore, spawnProgress);
        switch (scene)
        {
        case Scene.Playing:
            Button(canvas, scene, "New game", pointer);
            break;
        case Scene.Won:
            DrawDialog(canvas, scene, "You reached 2048!", "Keep merging to set a higher score.", "Keep playing", pointer);
            break;
        case Scene.GameOver:
            DrawDialog(canvas, scene, "No moves left", $"Final score: {Number(board.Score)}", "Play again", pointer);
            break;
        }
    }

    private void DrawTitle(Canvas2D canvas, Vector2 pointer)
    {
        ReadOnlySpan<int> preview = [2, 4, 8, 2048];
        for (int i = 0; i < preview.Length; i++)
        {
            Box tile = new(40 + i * (TileSize + TileGap), 187 + (i % 2) * 12, TileSize, TileSize);
            Art(canvas, TileSprite(preview[i]), tile);
            TileNumber(canvas, preview[i], tile);
        }

        Art(canvas, "dialog", TitlePanel);
        Center(canvas, "2048", new(0, 49, DesignWidth, 112), MainTitleSize, Ink);
        Center(canvas, "Join matching tiles", new(62, 352, 356, 45), HeadingSize, Ink);
        Center(canvas, "Slide the board to reach 2048.", new(62, 397, 356, 33), BodySize, Muted);
        Center(canvas, "Arrow keys or WASD", new(62, 428, 356, 31), BodySize, Muted);
        Button(canvas, Scene.Title, "Play", pointer);
    }

    private void DrawGame(Canvas2D canvas, Board board, long bestScore, float spawnProgress)
    {
        Box score = new(190, 32, 126, 58);
        Box best = new(326, 32, 126, 58);
        Art(canvas, "card", score);
        Art(canvas, "card", best);
        Art(canvas, "board", BoardPanel);

        for (int row = 0; row < Board.Size; row++)
        {
            for (int column = 0; column < Board.Size; column++)
            {
                int value = board[row, column];
                Box cell = Cell(row, column);
                if (value == 0)
                {
                    Art(canvas, "slot", cell);
                }
                else
                {
                    Box tile = TileBounds(board, row, column, spawnProgress);
                    if (tile != cell)
                    {
                        Art(canvas, "slot", cell);
                    }

                    Art(canvas, TileSprite(value), tile);
                }
            }
        }

        Text(canvas, "2048", new(28, 31), BoardTitleSize, Ink);
        Score(canvas, "SCORE", board.Score, score);
        Score(canvas, "BEST", bestScore, best);
        Text(canvas, "Arrow keys / WASD", new(28, 559), BodySize, Ink);
        Text(canvas, "R  New game     Esc  Quit", new(28, 583), CaptionSize, Muted);
        for (int row = 0; row < Board.Size; row++)
        {
            for (int column = 0; column < Board.Size; column++)
            {
                if (board[row, column] is > 0 and var value)
                {
                    TileNumber(canvas, value, TileBounds(board, row, column, spawnProgress));
                }
            }
        }
    }

    private void DrawDialog(Canvas2D canvas, Scene scene, string title, string description, string action, Vector2 pointer)
    {
        canvas.Rectangle(DesignBounds.Position, DesignBounds.Size, Scrim);
        Art(canvas, "dialog", Dialog);
        Center(canvas, title, new(58, 237, 364, 57), TileNumberSize, Ink);
        Center(canvas, description, new(68, 295, 344, 36), BodySize, Muted);
        Button(canvas, scene, action, pointer);
    }

    private void Button(Canvas2D canvas, Scene scene, string label, Vector2 pointer)
    {
        Box bounds = ActionBounds(scene);
        Art(canvas, bounds.Contains(pointer) ? "buttonHover" : "button", bounds);
        Center(canvas, label, bounds, BodySize, White);
    }

    private void Score(Canvas2D canvas, string label, long value, Box bounds)
    {
        Center(canvas, label, new(bounds.X, bounds.Y + 5, bounds.Width, 20), CaptionSize, Muted);
        Center(canvas, Number(value), new(bounds.X + 8, bounds.Y + 23, bounds.Width - 16, 30), HeadingSize, Ink);
    }

    private void TileNumber(Canvas2D canvas, int value, Box tile)
    {
        float scale = tile.Width / TileSize;
        Center(canvas, Number(value), tile.Inset(6 * scale), TileNumberSize, value <= 4 ? Ink : White, scale);
    }

    private static Box Cell(int row, int column)
        => new(BoardPanel.X + 12 + column * (TileSize + TileGap), BoardPanel.Y + 12 + row * (TileSize + TileGap), TileSize, TileSize);

    private static Box TileBounds(Board board, int row, int column, float spawnProgress)
    {
        Box cell = Cell(row, column);
        return board.LastSpawn == (row, column) ? cell.Inset(13 * spawnProgress * spawnProgress) : cell;
    }

    private static string TileSprite(int value)
    {
        int index = BitOperations.Log2((uint)value) - 1;
        return index < TileSprites.Length ? TileSprites[index] : "tileHigh";
    }

    private static string Number(long value) => value.ToString(CultureInfo.InvariantCulture);

    private void Art(Canvas2D canvas, string name, Box box)
        => canvas.Sprite(_sprites[name], box.Position, box.Size, White);

    private void Text(Canvas2D canvas, string text, Vector2 position, int fontSize, Vector4 color)
        => canvas.Text(_fonts[fontSize], text, position, color, NativeFontScale);

    private void Center(Canvas2D canvas, string text, Box box, int fontSize, Vector4 color, float animationScale = 1)
    {
        BitmapFont font = _fonts[fontSize];
        Vector2 size = font.Measure(text);
        // Static labels map one atlas texel to one screen pixel at the default window size.
        float scale = MathF.Min(NativeFontScale * animationScale, box.Width / size.X);
        canvas.Text(font, text, box.Position + (box.Size - size * scale) * 0.5f, color, scale);
    }

    private static Vector4 Color(uint rgb)
    {
        static float Linear(uint channel)
        {
            float srgb = (channel & 255) / 255f;
            return srgb <= 0.04045f ? srgb / 12.92f : MathF.Pow((srgb + 0.055f) / 1.055f, 2.4f);
        }

        return new(Linear(rgb >> 16), Linear(rgb >> 8), Linear(rgb), 1);
    }
}
