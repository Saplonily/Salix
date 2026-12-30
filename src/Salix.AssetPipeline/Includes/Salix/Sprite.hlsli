#ifndef SALIX_SPRITE_HLSLI
#define SALIX_SPRITE_HLSLI

struct SpriteInput
{
    float4 Position : SV_Position;
    float2 TexCoord : TEXCOORD0;
    float4 Color : COLOR0;
};

Texture2D SpriteTexture : register(t0);
SamplerState SpriteSampler : register(s0);

float4 SampleSprite(SpriteInput input)
{
    return SpriteTexture.Sample(SpriteSampler, input.TexCoord) * input.Color;
}

#endif
