Texture2D u_texture : register(t0);
SamplerState u_sampler : register(s0);

float4 main(float4 position : SV_Position, float2 texCoord : TEXCOORD0, float4 color : COLOR0) : SV_Target
{
    return u_texture.Sample(u_sampler, texCoord) * color;
}
