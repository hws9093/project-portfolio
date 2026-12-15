cbuffer TransformBuffer : register(b0)
{
    row_major float4x4 gWorldViewProjection;
    row_major float4x4 gWorld;
    float4 gLightDirection;
};

struct VSInput
{
    float3 position : POSITION;
    float3 normal : NORMAL;
    float4 color : COLOR;
};

struct VSOutput
{
    float4 position : SV_POSITION;
    float3 normal : NORMAL;
    float4 color : COLOR;
};

VSOutput main(VSInput input)
{
    VSOutput output;

    // The CPU sends row-major World/View/Projection matrices.
    // The vertex position is transformed from model space to clip space.
    output.position = mul(float4(input.position, 1.0f), gWorldViewProjection);
    output.normal = normalize(mul(float4(input.normal, 0.0f), gWorld).xyz);
    output.color = input.color;

    return output;
}

