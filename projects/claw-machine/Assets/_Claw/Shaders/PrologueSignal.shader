Shader "Claw/Prologue Signal"
{
    Properties
    {
        [PerRendererData] _MainTex ("Camera buffer", 2D) = "black" {}
        _SourceSize ("Buffer size and texel size", Vector) = (320,240,0.003125,0.004167)
        _SignalTime ("Time", Float) = 0
    }

    SubShader
    {
        Tags { "Queue"="Geometry" "RenderType"="Opaque" }
        Cull Off
        ZWrite On
        ZTest LEqual

        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _SourceSize;
            float _SignalTime;

            struct VertexInput
            {
                float4 position : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct FragmentInput
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            FragmentInput Vert(VertexInput input)
            {
                FragmentInput output;
                output.position = UnityObjectToClipPos(input.position);
                output.uv = input.uv;
                return output;
            }

            float Noise(float2 cell)
            {
                return frac(sin(dot(cell, float2(127.1, 311.7))) * 43758.5453);
            }

            float Bayer2(float2 cell)
            {
                return 2.0 * cell.x + 3.0 * cell.y - 4.0 * cell.x * cell.y;
            }

            float Bayer4(float2 cell)
            {
                cell = fmod(cell, 4.0);
                return (4.0 * Bayer2(fmod(cell, 2.0)) + Bayer2(floor(cell * 0.5)) + 0.5) / 16.0;
            }

            half4 Frag(FragmentInput input) : SV_Target
            {
                float2 cell = floor(input.uv * _SourceSize.xy);
                float scanY = cell.y * _SourceSize.w;
                float frame = floor(_SignalTime * 24.0);
                float drift = sin(scanY * 27.0 + _SignalTime * 2.8) * 0.28;
                float trackingLine = frac(_SignalTime * 0.16);
                drift += (1.0 - smoothstep(0.005, 0.034, abs(scanY - trackingLine))) * 0.7;

                float2 uv = (float2(cell.x + floor(drift + 0.5), cell.y) + 0.5) * _SourceSize.zw;
                float2 chroma = float2(_SourceSize.z, 0.0);
                float3 color = tex2D(_MainTex, uv).rgb;
                color.r = lerp(color.r, tex2D(_MainTex, uv + chroma).r, 0.12);
                color.b = lerp(color.b, tex2D(_MainTex, uv - chroma).b, 0.12);

                #ifndef UNITY_COLORSPACE_GAMMA
                color = LinearToGammaSpace(color);
                #endif

                float scan = fmod(cell.y, 2.0) * 0.042;
                float grain = (Noise(cell + frame * float2(5.3, 1.7)) - 0.5) * 0.040;
                color = saturate(color * (1.0 - scan) + grain);
                float dither = (Bayer4(cell) - 0.5) * 0.88;
                color = saturate(floor(color * 31.0 + 0.5 + dither) / 31.0);

                #ifndef UNITY_COLORSPACE_GAMMA
                color = GammaToLinearSpace(color);
                #endif

                return half4(color, 1.0);
            }
            ENDCG
        }
    }
    FallBack Off
}
