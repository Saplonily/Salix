using System.Numerics;
using Salix.EC;
using Salix.Rendering;

namespace Salix.Sample.Skytrail;

internal sealed partial class Artwork
{
    private static readonly CanvasMaterial TextMaterial = new(SamplerState.LinearClamp, CanvasMaterial.Default.Blend);
    private static readonly Color Ink = Color.FromSrgb(0x201B42FF);
    private static readonly Color Lilac = Color.FromSrgb(0x817AB6FF);
    private static readonly Color Paper = Color.FromSrgb(0xFFF8DFFF);
    private static readonly Color Gold = Color.FromSrgb(0xFFD451FF);
    private static readonly Color Mint = Color.FromSrgb(0x8BFFCFFF);

    private readonly BitmapFont _font;
    private readonly Sprite _mapPanel;
    private readonly Sprite _mapRunner;
    private readonly Sprite _scorePanel;
    private readonly Sprite _footer;
    private readonly Sprite _keycap;
    private readonly Sprite _scoreStar;
    private readonly Sprite _shade;
    private readonly Sprite _pausedPanel;
    private readonly Sprite _clearPanel;

    public void Map(Canvas2D canvas, QueryView<Star> stars, Vector2 runner, Vector2 goal, bool ready)
    {
        Vector2 panel = new(Trail.ViewWidth - _mapPanel.Width - 12, 12);
        Vector2 padding = new(7, 4);
        Vector2 origin = panel + padding;
        Vector2 scale = (_mapPanel.Size - 2 * padding) / new Vector2(Trail.WorldWidth, Trail.WorldHeight);
        canvas.Sprite(_mapPanel, panel);
        foreach (Star star in stars)
        {
            if (star.Visible)
            {
                canvas.Sprite(_scoreStar, origin + star.Position * scale - new Vector2(4), new Vector2(8), Gold);
            }
        }
        Sprite flag = ready ? _readyFlagFrames[0] : _flagFrames[0];
        canvas.Sprite(flag, origin + goal * scale - new Vector2(0, 8), new Vector2(-8, 11), Color.White);
        canvas.Sprite(_mapRunner, origin + runner * scale - new Vector2(5, 6));
    }

    public void Hud(Canvas2D canvas, int stars, int total, string status, bool paused, bool finished, bool touchControls)
    {
        canvas.Sprite(_scorePanel, new Vector2(12, 12));
        Label(canvas, "SKYTRAIL", 26, 29, Paper, lineHeight: 28);
        Label(canvas, status, 169, 30, stars == total ? Mint : Gold, centered: true);
        for (int i = 0; i < total; i++)
        {
            canvas.Sprite(_scoreStar, new Vector2(30 + i * 20, 47), _scoreStar.Size, i < stars ? Gold : Lilac);
        }

        int footerTop = Trail.ViewHeight;
        if (!touchControls)
        {
            footerTop -= _footer.Height;
            canvas.Sprite(_footer, new Vector2(0, footerTop));
            float hintY = footerTop + _footer.Height * 0.5f;
            Hint(canvas, 16, hintY, "A D", "MOVE");
            Hint(canvas, 112, hintY, "SPACE", "JUMP");
            Hint(canvas, 232, hintY, "C", "RETURN");
            Hint(canvas, 340, hintY, "P", "PAUSE");
            Hint(canvas, 436, hintY, "R", "RESTART");
            Hint(canvas, 544, hintY, "ESC", "QUIT");
        }

        if (paused || finished)
        {
            canvas.Sprite(_shade, Vector2.Zero, new Vector2(Trail.ViewWidth, footerTop), Color.White);
            canvas.Sprite(finished ? _clearPanel : _pausedPanel, new Vector2(156, 116));
            Label(canvas, finished ? "TRAIL CLEAR" : "PAUSED", 320, 152, Paper, lineHeight: 40, centered: true);
            Label(canvas, finished ? "R RESTART" : "P RESUME", 320, 191, Mint, centered: true);
        }
    }

    public void FrameRates(Canvas2D canvas, string text)
    {
        float top = 16 + _scorePanel.Height;
        canvas.Rectangle(new(12, top), new(_scorePanel.Width, 22), Ink with { A = 0.92f });
        Label(canvas, text, 26, top + 11, Paper, lineHeight: 14);
    }

    public void TouchControls(Canvas2D canvas, TouchControlLayout layout, Vector2 stickOffset, bool jumpHeld)
    {
        Canvas2D stick = canvas.Translated(layout.StickCenter).Scaled(layout.Scale);
        stick.Circle(Vector2.Zero, TouchControlLayout.StickRadius, Ink with { A = 0.85f });
        stick.Ring(Vector2.Zero, TouchControlLayout.StickRadius, 2, Lilac);
        stick.Triangle(new(-33, 0), new(-25, -5), new(-25, 5), Paper);
        stick.Triangle(new(33, 0), new(25, 5), new(25, -5), Paper);
        stick.Circle(stickOffset, 12, Mint);

        Canvas2D jump = canvas.Translated(layout.JumpCenter).Scaled(layout.Scale);
        Color accent = jumpHeld ? Gold : Paper;
        jump.Circle(Vector2.Zero, TouchControlLayout.JumpRadius, Ink with { A = 0.9f });
        jump.Ring(Vector2.Zero, TouchControlLayout.JumpRadius, 2, accent);
        jump.Triangle(new(0, -19), new(10, -8), new(-10, -8), accent);
        jump.Rectangle(new(-3, -9), new(6, 11), accent);
        Label(jump, "JUMP", 0, 12, accent, centered: true);
    }

    private const float BodyLineHeight = 16;

    private void Hint(Canvas2D canvas, float x, float y, string keys, string action)
    {
        float width = MathF.Max(_keycap.Height, MathF.Ceiling(_font.Measure(keys, BodyLineHeight / _font.LineHeight).X) + 12);
        canvas.Sprite(_keycap, new Vector2(x, y - _keycap.Height * 0.5f), new Vector2(width, _keycap.Height), Color.White);
        Label(canvas, keys, x + width * 0.5f, y, Ink, centered: true);
        Label(canvas, action, x + width + 8, y, Paper);
    }

    private void Label(Canvas2D canvas, string text, float x, float y, Color tint, float lineHeight = BodyLineHeight,
        bool centered = false)
    {
        float scale = lineHeight / _font.LineHeight;
        if (centered)
        {
            x -= _font.Measure(text, scale).X * 0.5f;
        }
        canvas.Text(_font, text, new Vector2(x, y - lineHeight * 0.5f), tint, scale, material: TextMaterial);
    }

}
