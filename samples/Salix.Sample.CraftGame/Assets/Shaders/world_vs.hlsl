struct WorldVaryings { float4 position : SV_Position; float2 uv : TEXCOORD0; float light : TEXCOORD1; float depth : TEXCOORD2; };

cbuffer Camera : register(b0) { column_major float4x4 transform; };
WorldVaryings main(float3 position : POSITION, float2 uv : TEXCOORD0, float light : TEXCOORD1) {
    WorldVaryings result;
    result.position = mul(transform, float4(position, 1));
    result.uv = uv;
    result.light = light;
    result.depth = result.position.w;
    return result;
}
