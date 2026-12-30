struct SpriteOutput
{
    float4 position : SV_Position;
    float2 texCoord : TEXCOORD0;
    float4 color : COLOR0;
};

SpriteOutput main(float2 position : POSITION0, float2 texCoord : TEXCOORD0, float4 color : COLOR0)
{
    SpriteOutput output;
    output.position = float4(position, 0.0, 1.0);
    output.texCoord = texCoord;
    output.color = color;
    return output;
}
