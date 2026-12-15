Shader "Spirit Ruins/Field Creature Palette"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        [PerRendererData] _Ember ("Ember palette", Float) = 0
        [HideInInspector] _RendererColor ("Renderer color", Color) = (1,1,1,1)
        [HideInInspector] _Flip ("Flip", Vector) = (1,1,1,1)
        [PerRendererData] _AlphaTex ("External alpha", 2D) = "white" {}
        [PerRendererData] _EnableExternalAlpha ("Enable external alpha", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="True" }
        Cull Off Lighting Off ZWrite Off
        Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex SpriteVert
            #pragma fragment CreatureFrag
            #pragma multi_compile_instancing
            #pragma multi_compile _ ETC1_EXTERNAL_ALPHA
            #include "UnitySprites.cginc"
            float _Ember;
            fixed4 CreatureFrag(v2f input) : SV_Target
            {
                fixed4 pixel = SampleSpriteTexture(input.texcoord);
                half3 rgb = pixel.rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                    rgb = LinearToGammaSpace(rgb);
                #endif
                if (_Ember > .5)
                {
                    // Leave the charcoal outline intact, then lift the orange planes of the body.
                    half lit = smoothstep(.20h, .53h, rgb.r);
                    rgb += half3(.24h, .20h, .075h) * lit;
                }
                else
                {
                    // A violet shadow separates the observatory creature from the gold collectibles.
                    half shadow = 1 - smoothstep(.52h, .91h, rgb.g);
                    rgb = lerp(rgb, rgb * half3(.77h, .84h, 1.20h) + half3(.01h, .005h, .13h), shadow);
                }
                rgb = saturate(rgb);
                #ifndef UNITY_COLORSPACE_GAMMA
                    rgb = GammaToLinearSpace(rgb);
                #endif
                pixel.rgb = rgb;
                pixel *= input.color;
                pixel.rgb *= pixel.a;
                return pixel;
            }
            ENDCG
        }
    }
    Fallback "Sprites/Default"
}
