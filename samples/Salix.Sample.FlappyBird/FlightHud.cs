using System.Numerics;
using Salix.Rendering;
using static Salix.Sample.FlappyBird.FlightScene;

namespace Salix.Sample.FlappyBird;

internal sealed class FlightHud : FlightEntity
{
    private static readonly Vector4 Shadow = new(0.02f, 0.05f, 0.09f, 0.55f);
    private static readonly Vector4 Overlay = new(0.02f, 0.05f, 0.09f, 0.55f);
    private static readonly CanvasMaterial FontMaterial = new(SamplerState.LinearClamp, CanvasMaterial.Default.Blend);

    public override void Draw(Canvas2D canvas)
    {
        switch (Flight.State)
        {
        case GameState.Ready:
            DrawText(canvas, "SALIX FLAPPY", DesignWidth * 0.5f, 232f, 60f);
            DrawText(canvas, "SPACE OR CLICK", DesignWidth * 0.5f, 556f, 36f);
            break;

        case GameState.Playing:
            DrawText(canvas, Flight.Score.ToString(), DesignWidth * 0.5f, 48f, 84f);
            break;

        case GameState.GameOver:
            canvas.Rectangle(new(62f, 226f, DesignWidth - 124f, 300f), Overlay);
            DrawText(canvas, "GAME OVER", DesignWidth * 0.5f, 252f, 60f);
            DrawText(canvas, $"SCORE {Flight.Score}", DesignWidth * 0.5f, 336f, 36f);
            DrawText(canvas, $"BEST {Flight.BestScore}", DesignWidth * 0.5f, 388f, 36f);

            if (Flight.RenderTime % 1.0f < 0.6f)
            {
                DrawText(canvas, "PRESS SPACE", DesignWidth * 0.5f, 462f, 36f);
            }

            break;
        }
    }

    private void DrawText(Canvas2D canvas, string text, float centerX, float top, float lineHeight)
    {
        BitmapFont font = Art.Font;
        float scale = lineHeight / font.LineHeight;
        Vector2 position = new(centerX - font.Measure(text, scale).X * 0.5f, top);
        float shadowOffset = lineHeight * 0.08f;
        canvas.Text(font, text, position + new Vector2(shadowOffset), Shadow, scale, FontMaterial);
        canvas.Text(font, text, position, White, scale, FontMaterial);
    }
}
