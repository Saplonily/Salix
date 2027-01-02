struct WorldVaryings { float4 position : SV_Position; float2 uv : TEXCOORD0; float light : TEXCOORD1; float depth : TEXCOORD2; };

Texture2D tiles : register(t0);
SamplerState tileSampler : register(s0);
float4 main(WorldVaryings input) : SV_Target {
    float3 surface = tiles.Sample(tileSampler, input.uv).rgb * input.light;
    return float4(lerp(surface, float3(0.44, 0.67, 0.88), smoothstep(18.0, 65.0, input.depth)), 1);
}
