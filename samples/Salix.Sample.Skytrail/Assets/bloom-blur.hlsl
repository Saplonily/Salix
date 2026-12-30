#include <Salix/Sprite.hlsli>

cbuffer BloomBlur : register(b0)
{
    float2 TexelSize;
    float2 Direction;
};

float3 SampleBlur(float2 uv)
{
    return SpriteTexture.Sample(SpriteSampler, uv).rgb;
}

float4 main(SpriteInput input) : SV_Target
{
    float2 step = TexelSize * Direction;
    float3 color = SampleBlur(input.TexCoord) * 0.227027;
    color += SampleBlur(input.TexCoord + step * 1.384615) * 0.316216;
    color += SampleBlur(input.TexCoord - step * 1.384615) * 0.316216;
    color += SampleBlur(input.TexCoord + step * 3.230769) * 0.070270;
    color += SampleBlur(input.TexCoord - step * 3.230769) * 0.070270;
    return float4(color, 1);
}
