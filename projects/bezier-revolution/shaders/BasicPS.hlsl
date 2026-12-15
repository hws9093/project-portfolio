cbuffer TransformBuffer : register(b0)
{
    row_major float4x4 gWorldViewProjection;
    row_major float4x4 gWorld;
    float4 gLightDirection;
};

struct PSInput
{
    float4 position : SV_POSITION;
    float3 normal : NORMAL;
    float4 color : COLOR;
};

float4 main(PSInput input) : SV_TARGET
{
    const float3 normal = normalize(input.normal);
    const float3 lightDirection = normalize(gLightDirection.xyz);

    const float diffuse = saturate(dot(normal, lightDirection));
    const float ambient = 0.28f;

    const float3 finalColor = input.color.rgb * (ambient + diffuse * 0.72f);
    return float4(finalColor, input.color.a);
}

