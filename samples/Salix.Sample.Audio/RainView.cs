using System.Numerics;
using Salix.Audio;
using Salix.Rendering;

namespace Salix.Sample.Audio;

internal sealed class RainView
{
    private static readonly Vector4 Ink = new(0.005f, 0.012f, 0.029f, 1);
    private static readonly Vector4 Sky = new(0.055f, 0.15f, 0.26f, 1);
    private static readonly Vector4 Sea = new(0.012f, 0.04f, 0.083f, 1);
    private static readonly Vector4 Mist = new(0.43f, 0.59f, 0.72f, 1);
    private static readonly Vector4 Aqua = new(0.2f, 0.88f, 0.92f, 1);
    private static readonly Vector4 Gold = new(1, 0.59f, 0.21f, 1);
    private static readonly CanvasMaterial Smooth = CanvasMaterial.Default.WithSampler(SamplerState.LinearClamp);
    private readonly BitmapFont _font;

    internal RainView(BitmapFont font) => _font = font;

    internal void Draw(Canvas2D canvas, RainMix mix, float seconds, bool paused)
    {
        DrawHarbor(canvas, seconds);
        Ripple(canvas, mix.LastDrop, 323, Aqua);
        Ripple(canvas, mix.LastStep, 356, Gold);
        bool indoors = mix.Indoors.IsActive;
        if (indoors)
        {
            canvas.Rectangle(new(0, 0), new(960, 384), new Vector4(0.11f, 0.045f, 0.013f, 0.35f));
            for (int x = 0; x < 960; x += 316) canvas.Rectangle(new(x, 0), new(12, 384), Ink);
            canvas.Rectangle(new(0, 374), new(960, 10), Ink);
        }

        canvas = canvas.WithMaterial(Smooth);
        canvas.Text(_font, "SALIX    /    AUDIO", new(40, 29), Aqua, 20 / _font.LineHeight);
        canvas.Text(_font, "Night rain", new(38, 48), scale: 62 / _font.LineHeight);
        canvas.Text(_font, paused ? "PAUSED" : indoors ? "INDOORS" : "OUTDOORS", new(40, 119),
            indoors || paused ? Gold : Mist, 22 / _font.LineHeight);

        canvas.Rectangle(new(0, 384), new(960, 156), Ink);
        Meter(40, "WEATHER", (int)MathF.Round(mix.Weather.Volume * 10), 10, "STREAM", Aqua);
        Meter(348, "DROPS", mix.Drops.VoiceCount, mix.Drops.MaxVoices, "RANDOM", Aqua);
        Meter(656, "STEPS", mix.Steps.VoiceCount, mix.Steps.MaxVoices, "SHUFFLE", Gold);
        canvas.Line(new(40, 477), new(920, 477), Sea);
        Key(40, "CLICK", "Drop");
        Key(186, "A / D", "Step");
        Key(306, "UP / DOWN", "Weather");
        Key(532, "SPACE", "Indoor mix");
        Key(732, "P", paused ? "Resume" : "Pause");
        Key(845, "ESC", "Exit");

        void Meter(int x, string label, int count, int max, string mode, Vector4 tint)
        {
            canvas.Text(_font, label, new(x, 404), tint, 24 / _font.LineHeight);
            canvas.Text(_font, mode, new(x + 178, 406), Mist, 20 / _font.LineHeight);
            float width = 268f / max;
            for (int i = 0; i < max; i++)
                canvas.Rectangle(new(x + width * i, 442), new(width - 4, 8), i < count ? tint : Sea);
        }

        void Key(float x, string key, string action)
        {
            var pen = canvas.CreateTextPen(_font, new(x, 494), 21 / _font.LineHeight);
            pen.Write(key, Aqua);
            pen.Write("  ");
            pen.Write(action, Mist);
        }
    }

    private static void DrawHarbor(Canvas2D canvas, float seconds)
    {
        for (int row = 0; row < 72; row++)
            canvas.Rectangle(new(0, row * 4), new(960, 4), Vector4.Lerp(Ink, Sky, row / 72f));
        for (int y = -36; y <= 36; y += 2)
        {
            float half = MathF.Sqrt(36 * 36 - y * y);
            canvas.Rectangle(new(723 - half, 102 + y), new(half * 2, 2), Mist);
        }
        for (int i = 0; i < 24; i++)
        {
            int x = i * 41;
            int top = 160 + (i * 67 + 13) % 99;
            canvas.Rectangle(new(x, top), new(40, 288 - top), i % 3 == 0 ? Ink : Sea);
            for (int y = top + 8; y < 282; y += 11)
            {
                int column = (i + y) % 5;
                if (column < 3) canvas.Rectangle(new(x + 6 + column * 10, y), new(5, 3), y % 3 == 0 ? Gold : Sky);
            }
        }
        canvas.Rectangle(new(0, 288), new(960, 96), Sea);
        for (int i = 0; i < 115; i++)
        {
            float x = i * 373 % 960 + 5 * MathF.Sin(seconds * 2 + i);
            float y = 290 + (i * i * 13 + i * 37) % 93;
            canvas.Rectangle(new(x, y), new(6 + i % 22, 2), Math.Abs(x - 723) < 42 ? Mist : Sky);
        }
        for (int i = 0; i < 180; i++)
        {
            float y = (i * 79 + seconds * (275 + i % 7 * 39)) % 395 - 14;
            float x = i * 307 % 1000 - y * 0.12f;
            canvas.Line(new(x, y), new(x - 1.5f, y + 12), new Vector4(0.4f, 0.8f, 1, 0.24f));
        }
    }

    private static void Ripple(Canvas2D canvas, AudioVoice voice, float y, Vector4 tint)
    {
        if (!voice.IsValid) return;
        float progress = Math.Min(1, (float)voice.Position.TotalSeconds / 0.46f);
        float x = (voice.Pan + 1) * RainApplication.Width / 2;
        tint.W *= 1 - progress;
        Vector2 radius = new(10 + 80 * progress, 2 + 12 * progress);
        Vector2 previous = new(x + radius.X, y);
        for (int i = 1; i <= 32; i++)
        {
            var (sin, cos) = MathF.SinCos(i * MathF.Tau / 32);
            Vector2 point = new(x + cos * radius.X, y + sin * radius.Y);
            canvas.Line(previous, point, tint, 2);
            previous = point;
        }
    }
}
