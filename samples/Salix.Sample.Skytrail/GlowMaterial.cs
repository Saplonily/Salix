using System.Numerics;
using Salix.Rendering;

namespace Salix.Sample.Skytrail;

internal sealed class GlowMaterial
{
    private readonly Material2D _material;
    private readonly MaterialParameters _parameters;
    private readonly MaterialParameter<float> _bloomStrength;
    private readonly MaterialParameter<float> _vignette;
    private readonly MaterialParameter<float> _pulse;
    private readonly MaterialParameter<Texture2D> _bloom;
    private readonly Material2D _blurMaterial;
    private readonly MaterialParameters _blurParameters;
    private readonly MaterialParameter<Vector2> _blurDirection;

    public GlowMaterial(Shader2D shader, Shader2D blurShader)
    {
        _material = Material2D.Default.WithShader(shader).WithSampler("Bloom", SamplerState.LinearClamp);
        _parameters = _material.CreateParameters();
        _bloomStrength = _parameters.Get<float>("BloomStrength");
        _vignette = _parameters.Get<float>("Vignette");
        _pulse = _parameters.Get<float>("Pulse");
        _bloom = _parameters.Get<Texture2D>("Bloom");

        _blurMaterial = Material2D.Default.WithShader(blurShader).WithSampler(SamplerState.LinearClamp);
        _blurParameters = _blurMaterial.CreateParameters();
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
