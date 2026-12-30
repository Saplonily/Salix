#include <Salix/Sprite.hlsli>

SpriteInput Vertex(float2 position : POSITION0, float2 uv : TEXCOORD0, float4 color : COLOR0)
{
    SpriteInput output;
    output.Position = float4(position, 0, 1);
    output.TexCoord = uv;
    output.Color = color.bgra;
    return output;
}

float4 Fragment(SpriteInput input) : SV_Target
{
    return SampleSprite(input);
}
