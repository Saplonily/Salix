using System.Globalization;
using System.Numerics;
using Salix.Gameplay;
using Salix.Rendering;

namespace Salix.Sample2048;

internal sealed class GameView
{
    public static ReadOnlySpan<int> FontSizes => [24, 30, 45, 60, 90, 159];

    private const int TileSize = 94;
    private const float SlideTime = 0.105f;
    private static readonly CanvasMaterial Smooth = CanvasMaterial.Default.WithSampler(SamplerState.LinearClamp);
    private static readonly Vector4 Ink = Color(0x104B51);
    private static readonly Vector4 Muted = Color(0x36716D);
    private static readonly Vector4 Mint = Color(0xCAEFDB);
    private static readonly Vector4 Gold = Color(0xFFDB56);
    private static readonly Vector4 Scrim = Color(0x042332) with { W = 0.72f };
    private static readonly string[] TileSprites =
        ["tile2", "tile4", "tile8", "tile16", "tile32", "tile64", "tile128", "tile256", "tile512", "tile1024", "tile2048"];

    private readonly SpriteSet _sprites;
    private readonly IReadOnlyDictionary<int, BitmapFont> _fonts;
    private Timeline _idle = new(3.2f, PlaybackMode.Loop);
    private Timeline _turn = new(SlideTime + 0.16f);
    private Tween _arrival = new(0.32f, Ease.BackOut);
    private Tween _press = new(0.105f, Ease.SineInOut);
    private Tween _hover = new(0.14f, Ease.QuadOut);
    private Timeline _burst = new(0.36f);
    private Box _activated;

    public GameView(SpriteSet sprites, IReadOnlyDictionary<int, BitmapFont> fonts)
    {
        _sprites = sprites;
        _fonts = fonts;
        _idle.Start();
        _arrival.Start();
    }

    public void Update(float dt, bool held, bool hovered)
    {
        if (held) _press.PlayForward();
        else _press.PlayBackward();
        if (hovered) _hover.PlayForward();
        else _hover.PlayBackward();
        _press.Update(dt);
        _hover.Update(dt);
        _turn.Update(dt);
        _arrival.Update(dt);
        _idle.Update(dt);
        _burst.Update(dt);
    }

    public void Activate(Box button)
    {
        _activated = button;
        _burst.Start();
    }

    public void Enter(Scene previous, Scene scene)
    {
        _arrival.Start();
        if (scene == Scene.Playing) _turn.Stop();
        if (previous == scene) _press.Start(reverse: true);
        else
        {
            _press.Stop();
            _hover.Stop();
        }
    }

    public void StartMove() => _turn.Start();

    public void Draw(Canvas2D canvas, in PuzzleLayout layout, Scene scene, Board board, long bestScore)
    {
        canvas = canvas.WithMaterial(Smooth);
        Art(canvas, layout.Wide ? "landscape" : "background", layout.Screen);
        if (scene == Scene.Title)
        {
            DrawTitle(canvas, layout);
        }
        else
        {
            DrawGame(canvas, layout, board, bestScore, scene == Scene.Playing);
            if (scene != Scene.Playing) DrawDialog(canvas, layout, scene, board.Score);
        }
        if (_burst.IsRunning) DrawBurst(canvas);
    }

    private void DrawTitle(Canvas2D canvas, in PuzzleLayout layout)
    {
        float h = layout.Height;
        float x = layout.Wide ? 211 : 240;
        float logoWidth = layout.Wide ? 362 : Math.Min(400, h * 0.49f);
        float angle = _idle.Progress * MathF.Tau;
        Box logo = Box.Centered(x, layout.Wide ? 110 : h * 0.183f, logoWidth, logoWidth * 0.48f);
        Art(canvas.Translated(0, (_arrival.Eased - 1) * 68), "logo", logo);

        float scale = layout.Wide ? 0.92f : Math.Min(1.06f, h / 830);
        Canvas2D island = canvas.Translated(x, layout.Wide ? 375 : h * 0.51f).Scaled(scale);
        Art(island, "island", new(-200, -66, 400, 132));
        for (int side = -1; side <= 1; side += 2)
        {
            float wave = MathF.Sin(angle * 2 + side * 0.8f);
            Box tile = Box.Centered(73 * side, -91 + 8 * wave, 130, 136);
            island.Sprite(_sprites["friend"], tile.Position, tile.Size, Vector4.One, side * (0.15f + 0.04f * wave), tile.Center);
            float size = 31 + 9 * wave;
            Art(island, "spark", Box.Centered(168 * side, -138 - 20 * side, size, size));
            Art(island, "spark", Box.Centered(184 * side, -106 - 20 * side, 16, 16));
        }

        float cx = layout.TitleButton.Center.X;
        float cy = layout.Wide ? 202 : h * 0.674f;
        if (layout.Wide) Art(canvas, "dialog", Box.Centered(cx, 250, 392, 264));
        Center(canvas, "Join matching tiles", Box.Centered(cx, cy, 370, 50), 60, 46, layout.Wide ? Ink : Vector4.One, 1.2f);
        string hint = OperatingSystem.IsAndroid() ? "Swipe in any direction to reach 2048." : "Use the arrow keys or WASD to reach 2048.";
        Center(canvas, hint, Box.Centered(cx, cy + 36, 360, 30), 45, 29, layout.Wide ? Muted : Mint);
        Button(canvas, layout.TitleButton, "Play", "play");
    }

    private void DrawGame(Canvas2D canvas, in PuzzleLayout layout, Board board, long bestScore, bool playing)
    {
        Art(canvas, "logo", layout.Logo);
        Score(canvas, layout.Score, "score", "SCORE", board.Score);
        Score(canvas, layout.Best, "crown", "BEST", bestScore);
        Art(canvas, "board", layout.Board);
        DrawTiles(canvas.Translated(layout.Board.Position), board);
        if (layout.Progress.Width > 0) DrawProgress(canvas, layout.Progress, board.HighestTile);
        if (!playing) return;

        Button(canvas, layout.Restart, "New game", "restart");
        if (OperatingSystem.IsAndroid())
        {
            Center(canvas, "Swipe to move", layout.Hint, 45, 28, Mint);
        }
        else
        {
            bool compact = layout.Hint.Height > 30;
            string hint = compact ? "Arrows or WASD\nR  Restart     Esc  Quit" : "Arrows / WASD     R  Restart     Esc  Quit";
            Center(canvas, hint, layout.Hint, 30, 23, Mint);
        }
    }

    private void DrawTiles(Canvas2D canvas, Board board)
    {
        for (int row = 0; row < Board.Size; row++)
        {
            for (int column = 0; column < Board.Size; column++)
                Art(canvas, "slot", Cell((row, column)));
        }

        if (_turn.IsRunning && _turn.Position < SlideTime)
        {
            float t = Ease.QuadOut(_turn.Position / SlideTime);
            foreach (Board.TileMove move in board.LastMove)
            {
                Vector2 pos = Vector2.Lerp(Cell(move.From).Position, Cell(move.To).Position, t);
                Tile(canvas, move.Value, new(pos.X, pos.Y, TileSize, TileSize));
            }
            return;
        }

        float pop = _turn.IsRunning ? (_turn.Position - SlideTime) / (_turn.Duration - SlideTime) : 1;
        for (int row = 0; row < Board.Size; row++)
        {
            for (int column = 0; column < Board.Size; column++)
            {
                int value = board[row, column];
                if (value == 0) continue;
                float scale = 1;
                if (_turn.IsRunning)
                {
                    if (board.LastSpawn == (row, column))
                        scale = float.Lerp(0.45f, 1, Ease.BackOut(pop));
                    else if (WasMerged(board, row, column))
                        scale += 0.10f * float.SinPi(pop);
                }
                else if (board.LastMove.IsEmpty)
                {
                    scale = float.Lerp(0.35f, 1, _arrival.Eased);
                }
                Tile(canvas, value, Cell((row, column)).Inset((1 - scale) * TileSize * 0.5f));
            }
        }
    }

    private static bool WasMerged(Board board, int row, int column)
    {
        foreach (Board.TileMove move in board.LastMove)
            if (move.To == (row, column)) return move.Value != board[row, column];
        return false;
    }

    private static Box Cell((int Row, int Column) cell)
        => new(12 + cell.Column * (TileSize + 8), 12 + cell.Row * (TileSize + 8), TileSize, TileSize);

    private void Tile(Canvas2D canvas, int value, Box tile)
    {
        int index = BitOperations.Log2((uint)value) - 1;
        if (index < TileSprites.Length)
        {
            Art(canvas, TileSprites[index], tile);
            return;
        }

        Art(canvas, "tileHigh", tile);
        float scale = tile.Width / TileSize;
        Center(canvas.Translated(0, -3 * scale), Number(value), tile.Inset(6 * scale), 159, 62 * scale, Ink, scale);
    }

    private void DrawProgress(Canvas2D canvas, Box box, int highest)
    {
        Center(canvas, $"Top tile: {Number(highest)}", new(box.X, box.Y, 118, 26), 45, 26, Vector4.One, 0.5f);
        Center(canvas, highest >= Board.WinningTile ? "Goal reached!" : "Goal: 2048",
            new(box.X + box.Width - 118, box.Y, 118, 26), 45, 26, Gold, 0.5f);
        int steps = BitOperations.Log2(Board.WinningTile);
        float width = (box.Width + 4) / steps;
        for (int i = 0; i < steps; i++)
        {
            Vector4 tint = highest >= (2 << i) ? Gold : Mint with { W = 0.26f };
            canvas.Sprite(_sprites["dash"], new(box.X + width * i, box.Y + 34), new(width - 4, 8), tint);
        }
    }

    private void DrawDialog(Canvas2D canvas, in PuzzleLayout layout, Scene scene, long score)
    {
        bool won = scene == Scene.Won;
        Box box = layout.Dialog;
        canvas.Rectangle(layout.Screen.Position, layout.Screen.Size, Scrim with { W = Scrim.W * Ease.QuadOut(_arrival.Progress) });
        canvas = canvas.WithOpacity(Ease.QuadIn(_arrival.Progress))
            .Transformed(Matrix3x2.CreateScale(float.Lerp(0.8f, 1, _arrival.Eased), box.Center));
        Art(canvas, "dialog", box);
        Art(canvas, won ? "crown" : "score", Box.Centered(box.Center.X, box.Y, 72, 72));
        Center(canvas, won ? "You reached 2048!" : "No moves left", new(box.X + 18, box.Y + 44, 356, 56), 60, 47, Ink, 1);
        Center(canvas, won ? "Keep merging to set a higher score." : $"Final score: {Number(score)}",
            new(box.X + 24, box.Y + 104, 344, 34), 45, 30, Muted);
        Button(canvas, layout.ActionBounds(scene), won ? "Keep playing" : "Play again", won ? "play" : "restart");
    }

    private void Button(Canvas2D canvas, Box bounds, string label, string icon)
    {
        float scale = 1 + 0.025f * _hover.Eased - 0.07f * _press.Eased;
        canvas = canvas.Translated(0, 4 * _press.Eased).Transformed(Matrix3x2.CreateScale(scale, bounds.Center));
        Art(canvas, "button", bounds);
        float height = bounds.Height;
        float size = height * 0.53f;
        float iconSize = height * 0.43f;
        float textWidth = _fonts[60].Measure(label, size / 60).X;
        float y = bounds.Center.Y - height * 0.05f;
        Art(canvas, icon, Box.Centered(bounds.Center.X - (textWidth + 10) / 2, y, iconSize, iconSize));
        Center(canvas, label, Box.Centered(bounds.Center.X + (iconSize + 10) / 2, y, bounds.Width - iconSize - 36, height),
            60, size, Ink, 1.2f);
    }

    private void DrawBurst(Canvas2D canvas)
    {
        float t = Ease.CubicOut(_burst.Progress);
        canvas = canvas.WithOpacity(1 - _burst.Progress);
        for (int i = 0; i < 8; i++)
        {
            float a = (i + 0.5f) * MathF.Tau / 8;
            Vector2 offset = new Vector2(MathF.Cos(a), MathF.Sin(a)) * (_activated.Size / 2 + new Vector2(55 * t));
            float size = 24 - 12 * _burst.Progress;
            Vector2 point = _activated.Center + offset;
            Art(canvas, "spark", Box.Centered(point.X, point.Y, size, size));
        }
    }

    private void Score(Canvas2D canvas, Box bounds, string icon, string label, long value)
    {
        Art(canvas, "card", bounds);
        float size = bounds.Width * 0.22f;
        Art(canvas, icon, Box.Centered(bounds.X + size * 0.86f, bounds.Center.Y - 2, size, size));
        float x = bounds.Center.X + size * 0.56f;
        float width = bounds.Width - size * 1.7f;
        Center(canvas, label, Box.Centered(x, bounds.Center.Y - 17, width, 21), 24, 20, Muted, 0.45f);
        Center(canvas, Number(value), Box.Centered(x, bounds.Center.Y + 9, width, 35), 90, 40, Ink, 1);
    }

    private static string Number(long value) => value.ToString(CultureInfo.InvariantCulture);

    private void Art(Canvas2D canvas, string name, Box box)
        => canvas.Sprite(_sprites[name], box.Position, box.Size, Vector4.One);

    private void Center(Canvas2D canvas, string text, Box box, int fontSize, float height, Vector4 color, float weight = 0)
    {
        BitmapFont font = _fonts[fontSize];
        Vector2 size = font.Measure(text);
        float scale = MathF.Min(height / fontSize, box.Width / size.X);
        Vector2 position = box.Center - size * scale * 0.5f;
        canvas.Text(font, text, position, color, scale);
        if (weight > 0) canvas.Text(font, text, position + new Vector2(weight, 0), color, scale);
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
