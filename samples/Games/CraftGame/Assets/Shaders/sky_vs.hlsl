struct SkyVaryings { float4 position : SV_Position; float3 ray : TEXCOORD0; };

cbuffer Camera : register(b0) { column_major float4x4 clipToDirection; };
SkyVaryings main(uint id : SV_VertexID) {
    const float2 corners[3] = { float2(-1, -1), float2(3, -1), float2(-1, 3) };
    SkyVaryings result;
    result.position = float4(corners[id], 1, 1);
    result.ray = mul(clipToDirection, result.position).xyz;
    return result;
}
