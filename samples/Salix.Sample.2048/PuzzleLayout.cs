using System.Numerics;
using Salix.Rendering;

namespace Salix.Sample2048;

internal readonly struct PuzzleLayout
{
    public const int Width = 480;
    public const int MinimumHeight = 640;
    public const float DefaultScale = 1.5f;

    public ViewportLayout Viewport { get; }
    public Box Screen { get; }
    public bool Wide { get; }
    public float Height { get; }
    public Box Board { get; }
    public Box Logo { get; }
    public Box Score { get; }
    public Box Best { get; }
    public Box Restart { get; }
    public Box Hint { get; }
    public Box Progress { get; }
    public Box Dialog { get; }
    public Box TitleButton { get; }

    public PuzzleLayout(int width, int height, System.Drawing.Rectangle safeArea)
    {
        Wide = safeArea.Width >= safeArea.Height * 1.28f;
        int designWidth = Wide ? 840 : Width;
        int designHeight = Wide ? 500 : Math.Clamp((int)MathF.Round(safeArea.Height * (float)Width / safeArea.Width), MinimumHeight, 1100);
        Height = designHeight;
        Viewport = ViewportLayout.Fit(designWidth, designHeight, safeArea);
        Vector2 origin = Viewport.ToLogical(Vector2.Zero);
        Vector2 size = Viewport.ToLogical(new(width, height)) - origin;
        Screen = new(origin.X, origin.Y, size.X, size.Y);
        Dialog = Box.Centered(designWidth / 2f, Height / 2, 392, 264);
        TitleButton = Wide ? Box.Centered(620, 304, 296, 76) : Box.Centered(240, Height * 0.842f, 316, 81);

        if (Wide)
        {
            Board = new(390, 38, 424, 424);
            Logo = Box.Centered(195, 82, 274, 132);
            Score = new(26, 160, 164, 70);
            Progress = new(40, 264, 310, 48);
            Restart = Box.Centered(195, 382, 280, 72);
            Hint = Box.Centered(195, 445, 330, 28);
        }
        else if (Height < 760)
        {
            Board = new(28, 102 + (Height - MinimumHeight) * 0.42f, 424, 424);
            Logo = Box.Centered(102, Board.Y / 2, 154, 74);
            Score = Box.Centered(252, Board.Y / 2, 124, 60);
            float y = (Board.Bottom + Height) / 2;
            Restart = Box.Centered(347, y, 210, 58);
            Hint = Box.Centered(128, y, 200, 58);
        }
        else
        {
            float extra = Height - 760;
            Board = new(28, 194 + extra * 0.42f, 424, 424);
            Score = new(34, Board.Y - 84 - extra * 0.05f, 200, 70);
            float logoWidth = Math.Min(300, 210 + extra * 0.36f);
            Logo = Box.Centered(240, Score.Y / 2, logoWidth, logoWidth * 0.48f);
            float space = Height - Board.Bottom;
            if (Height >= 840)
            {
                Progress = Box.Centered(240, Board.Bottom + space * 0.24f, 360, 46);
            }
            Restart = Box.Centered(240, Board.Bottom + space * (Height >= 840 ? 0.59f : 0.39f), 284, 72);
            Hint = Box.Centered(240, Restart.Bottom + 22, 350, 28);
        }
        Best = Score with { X = Score.X + Score.Width + (Wide ? 10 : 12) };
    }

    public Box ActionBounds(Scene scene) => scene switch
    {
        Scene.Title => TitleButton,
        Scene.Playing => Restart,
        _ => Box.Centered(Dialog.Center.X, Dialog.Center.Y + 60, 280, 72)
    };
}
