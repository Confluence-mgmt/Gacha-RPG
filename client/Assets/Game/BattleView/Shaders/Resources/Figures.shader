// The figures of the fight: every pixel of the art has the same size on every phone (ruling R75, ticket T-137). The steps are those of
// BattleView/Logic/PixelFilter.cs, which has the tests: change both.
Shader "Game/Figures"
{
    Properties
    {
        [PerRendererData] _MainTex ("Art", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        [HideInInspector] _RendererColor ("RendererColor", Color) = (1, 1, 1, 1)
        [HideInInspector] _Flip ("Flip", Vector) = (1, 1, 1, 1)
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" "CanUseSpriteAtlas" = "True" }
        Cull Off
        Lighting Off
        ZWrite Off
        Blend One OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex SpriteVert
            #pragma fragment Fragment
            #pragma target 3.0
            #pragma multi_compile_instancing
            #include "UnitySprites.cginc"

            float4 _MainTex_TexelSize; // 1 / width, 1 / height, width, height

            float2 Where(float2 pixel, float2 size)
            {
                float2 whole = max(1, ceil(size - .01));
                float2 middle = floor(pixel) + .5;
                float2 aside = pixel - middle;
                float2 pure = .5 - .5 / whole;
                return middle + (aside - min(pure, max(-pure, aside))) * whole;
            }

            // One pixel of the art, by its number. Asked in its middle, where every filter of the texture says the same. Solid colors count by how solid they are.
            float4 Read(float2 pixel)
            {
                float2 at = clamp(pixel, 0, _MainTex_TexelSize.zw - 1);
                float4 art = tex2Dlod(_MainTex, float4((at + .5) * _MainTex_TexelSize.xy, 0, 0));
                art.rgb *= art.a;
                return art;
            }

            float4 Fragment(v2f here) : SV_Target
            {
                float2 pixel = here.texcoord * _MainTex_TexelSize.zw;
                float2 right = ddx(pixel), up = ddy(pixel);
                float2 size = 1 / max(.0001, sqrt(right * right + up * up));
                float2 between = Where(pixel, size) - .5;
                float2 first = floor(between); // once, so that no rounding reads the pixel after the next
                float2 part = between - first;
                float4 low = lerp(Read(first), Read(first + float2(1, 0)), part.x);
                float4 high = lerp(Read(first + float2(0, 1)), Read(first + float2(1, 1)), part.x);
                float4 art = lerp(low, high, part.y);
                art.rgb *= here.color.rgb * here.color.a;
                art.a *= here.color.a;
                return art;
            }
            ENDCG
        }
    }
}
