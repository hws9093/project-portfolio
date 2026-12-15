Shader "Spirit Ruins/Guardian Resonance"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _SpiritLight ("Spirit color and strength", Color) = (1,1,1,0)
        _Impact ("Contact texel and time", Vector) = (0,0,0,0)
        [MaterialToggle] PixelSnap ("Pixel snap", Float) = 0
        [HideInInspector] _RendererColor ("Renderer color", Color) = (1,1,1,1)
        [HideInInspector] _Flip ("Flip", Vector) = (1,1,1,1)
        [PerRendererData] _AlphaTex ("External alpha", 2D) = "white" {}
        [PerRendererData] _EnableExternalAlpha ("Enable external alpha", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
        Cull Off
        Lighting Off
        ZWrite Off
        Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma target 2.0
            #pragma vertex SpriteVert
            #pragma fragment ResonanceFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_local _ PIXELSNAP_ON
            #pragma multi_compile _ ETC1_EXTERNAL_ALPHA
            #include "UnitySprites.cginc"

            fixed4 _SpiritLight;
            float4 _Impact, _MainTex_TexelSize;
            fixed4 ResonanceFrag(v2f input) : SV_Target
            {
                fixed4 pixel = SampleSpriteTexture(input.texcoord);
                half3 palette = pixel.rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                    palette = LinearToGammaSpace(palette);
                #endif
                // Threshold the painted palette before sprite tint or hurt flashes.
                half highlight = smoothstep(0.46h, 0.75h, dot(palette, half3(0.2126h, 0.7152h, 0.0722h)));
                half value = max(pixel.r, max(pixel.g, pixel.b));
                pixel.rgb = lerp(pixel.rgb, _SpiritLight.rgb * (0.24h + value), highlight * _SpiritLight.a);
                // Paint the glint on the struck armor, aligned to its pixel grid.
                float age = saturate((_Time.y - _Impact.z) * 7.0);
                float2 offset = floor(input.texcoord * _MainTex_TexelSize.zw) - floor(_Impact.xy);
                float radius = abs(offset.x) + abs(offset.y) * 1.35;
                half glint = saturate(1.0 - abs(radius - age * 20.0) * 0.15);
                pixel.rgb = lerp(pixel.rgb, half3(1.0, 0.84, 0.60), glint * (1.0 - age) * (0.25 + highlight * 0.70) * _Impact.w);
                pixel *= input.color;
                pixel.rgb *= pixel.a;
                return pixel;
            }
            ENDCG
        }
    }
    Fallback "Sprites/Default"
}
