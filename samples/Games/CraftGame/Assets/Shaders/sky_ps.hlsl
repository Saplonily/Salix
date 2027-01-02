struct SkyVaryings { float4 position : SV_Position; float3 ray : TEXCOORD0; };

TextureCube sky : register(t0);
SamplerState skySampler : register(s0);
float4 main(SkyVaryings input) : SV_Target { return sky.Sample(skySampler, input.ray); }
