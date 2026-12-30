#include <Salix/Sprite.hlsli>

Texture2D Overlay : register(t1);
SamplerState OverlaySampler : register(s1);

cbuffer Parameters : register(b0)
{
    float Amount;
    float2 Offset;
    int Mode;
    float3 Tint;
    float Opacity;
    float4 Gain;
};

float4 main(SpriteInput input) : SV_Target
{
    float4 other = Overlay.Sample(OverlaySampler, input.TexCoord + Offset);
    float4 color = lerp(SampleSprite(input), other, Amount);
    return Mode == 1 ? color * float4(Tint, 1) * Opacity * Gain : 0;
}
