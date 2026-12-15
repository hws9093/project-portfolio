Shader "Claw/Prologue Flashlight Beam"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }

        Pass
        {
            // Draw the back of the proxy and integrate only the volume in front of scene depth.
            Cull Front
            ZWrite Off
            ZTest Always
            Blend SrcAlpha One
            ColorMask RGB

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            struct VertexInput
            {
                float3 positionOS : POSITION;
            };

            struct FragmentInput
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };

            FragmentInput Vert(VertexInput input)
            {
                FragmentInput output;
                output.positionWS = TransformObjectToWorld(input.positionOS);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                return output;
            }

            half4 Frag(FragmentInput input) : SV_Target
            {
                float3 originWS = GetCameraPositionWS();
                float3 toBack = input.positionWS - originWS;
                float backDistance = length(toBack);
                float3 rayWS = toBack / max(backDistance, 0.0001);
                float3 origin = TransformWorldToObject(originWS);
                float3 ray = (TransformWorldToObject(input.positionWS) - origin) / max(backDistance, 0.0001);
                if (ray.z <= 0.0001) return 0;

                float sceneEyeDepth = LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(input.positionCS)), _ZBufferParams);
                float eyeDepthPerMeter = -TransformWorldToViewDir(rayWS, false).z;
                float start = max(0.0, (-0.5 - origin.z) / ray.z);
                float end = min(backDistance, sceneEyeDepth / max(eyeDepthPerMeter, 0.0001));
                if (end <= start) return 0;
                float stepSize = (end - start) / 10.0;

                float density = 0.0;
                [unroll]
                for (int sampleIndex = 0; sampleIndex < 10; sampleIndex++)
                {
                    float3 p = origin + ray * (start + (sampleIndex + 0.5) * stepSize);
                    float t = saturate(p.z + 0.5);
                    float radial = length(p.xy) / max(0.5 * t, 0.015);
                    float crossSection = 1.0 - smoothstep(0.25, 1.0, radial);
                    float taper = smoothstep(0.015, 0.14, t) * (1.0 - smoothstep(0.25, 1.0, t));
                    density += crossSection * taper;
                }

                return half4(0.63, 0.74, 0.89, min(0.028, density * stepSize * 0.012));
            }
            ENDHLSL
        }
    }
    FallBack Off
}
