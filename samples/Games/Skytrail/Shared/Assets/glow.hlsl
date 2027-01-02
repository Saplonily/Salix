#include <Salix/Sprite.hlsli>

cbuffer GlowComposite : register(b0)
{
    float BloomStrength;
    float Vignette;
    float Pulse;
};

Texture2D Bloom : register(t1);
SamplerState BloomSampler : register(s1);

float4 main(SpriteInput input) : SV_Target
{
    float4 scene = SampleSprite(input);
    float3 bloom = Bloom.Sample(BloomSampler, input.TexCoord).rgb;
    float2 centered = input.TexCoord * 2 - 1;
    float vignette = saturate(1 - Vignette * dot(centered * float2(0.82, 0.95), centered * float2(0.82, 0.95)));
    float3 color = scene.rgb + bloom * BloomStrength * (0.9 + 0.1 * Pulse);
    return float4(max(color * vignette, 0), scene.a);
}
