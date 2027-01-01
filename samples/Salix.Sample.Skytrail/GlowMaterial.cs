using System.Numerics;
using Salix.Rendering;

namespace Salix.Sample.Skytrail;

internal sealed class GlowMaterial
{
    private readonly CanvasMaterial _material;
    private readonly CanvasParameters _parameters;
    private readonly CanvasParameter<float> _bloomStrength;
    private readonly CanvasParameter<float> _vignette;
    private readonly CanvasParameter<float> _pulse;
    private readonly CanvasParameter<Texture2D> _bloom;
    private readonly CanvasMaterial _blurMaterial;
    private readonly CanvasParameters _blurParameters;
    private readonly CanvasParameter<Vector2> _blurDirection;

    public GlowMaterial(CanvasShader shader, CanvasShader blurShader)
    {
        _material = CanvasMaterial.Default.WithShader(shader).WithSampler("Bloom", SamplerState.LinearClamp);
        _parameters = shader.CreateParameters();
        _bloomStrength = _parameters.Get<float>("BloomStrength");
        _vignette = _parameters.Get<float>("Vignette");
        _pulse = _parameters.Get<float>("Pulse");
        _bloom = _parameters.Get<Texture2D>("Bloom");

        _blurMaterial = CanvasMaterial.Default.WithShader(blurShader).WithSampler(SamplerState.LinearClamp);
        _blurParameters = blurShader.CreateParameters();
        _blurParameters.Set("TexelSize", new Vector2(1f / Trail.ViewWidth, 1f / Trail.ViewHeight));
        _blurDirection = _blurParameters.Get<Vector2>("Direction");
    }

    public Canvas2D Blur(Canvas2D canvas, bool horizontal)
    {
        _blurDirection.Value = horizontal ? Vector2.UnitX : Vector2.UnitY;
        return canvas.WithMaterial(_blurMaterial, _blurParameters);
    }

    public Canvas2D Bind(Canvas2D canvas, float time, Texture2D bloom)
    {
        float pulse = 0.5f + 0.5f * MathF.Sin(time * 1.6f);
        _bloomStrength.Value = 0.24f + pulse * 0.04f;
        _vignette.Value = 0.08f;
        _pulse.Value = pulse;
        _bloom.Value = bloom;
        return canvas.WithMaterial(_material, _parameters);
    }
}
