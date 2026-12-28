// A hero on the path of his sheet (ticket T-159). As Game/Figures: every pixel of the art has the same size on every phone (R75). And when a drawing is
// stretched, or coat and hair hang behind, whole pixels are doubled, left out or moved: Motion/Logic/Play/BodyPixels.cs has the tests, change both.
Shader "Game/Motion"
{
    Properties
    {
        [PerRendererData] _MainTex ("Art", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        [HideInInspector] _RendererColor ("RendererColor", Color) = (1, 1, 1, 1)
        [HideInInspector] _Flip ("Flip", Vector) = (1, 1, 1, 1)
        [PerRendererData] _Shape ("Rows and columns to one of the art, and the soles in the atlas", Vector) = (1, 1, 0, 0)
        [PerRendererData] _Sway ("Pixels that coat and hair hang behind", Float) = 0
        [PerRendererData] _Glow ("A color as in a picture, and how much of it", Vector) = (0, 0, 0, 0)
        [PerRendererData] _Adds ("1: only light, nothing is covered", Float) = 0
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
            float4 _Shape, _Glow;
            float _Sway, _Adds;

            float2 Where(float2 pixel, float2 size)
            {
                float2 whole = max(1, ceil(size));
                float2 middle = floor(pixel) + .5;
                float2 aside = pixel - middle;
                float2 pure = .5 - .5 / whole;
                return middle + (aside - min(pure, max(-pure, aside))) * whole;
            }

            float Clamp(float share) { return saturate(share); }
            float Round(float value) { return round(value); }
            float Max(float a, float b) { return max(a, b); }

            float Behind(float x, float y, float sway)
            {
                float hair = Clamp((103 - y) / 10) * Clamp((y - 59) / 12);
                float coat = Clamp((45 - y) / 8) * Clamp((y - 9) / 8);
                float end = Clamp((x - 6) / 22);
                return Round(sway * end * Max(hair * .75, coat));
            }

            // The colors of the film: Motion/Logic/Play/BodyLight.cs. There they mix as in a picture, here on the glass light is added up.
            static const float Ground = .22;
            float3 Power(float3 value, float by) { return pow(abs(value), by); }
            float3 Light(float3 film) { return film * (film * (film * .305306 + .682171) + .0125229); }
            float3 Film(float3 light) { return max(1.055 * Power(light, .4166667) - .055, 0); }
            float3 Mixed(float3 art, float3 glow, float mix) { return Film(art) + (glow - Film(art)) * mix; }
            float3 Added(float3 film, float alpha) { return Light(Ground + film * alpha) - Light(Ground); }

            // One pixel of the stretched picture, by its number from the soles. Asked in the middle of a pixel of the art, where every filter says the same.
            float4 Read(float2 pixel)
            {
                float2 at = floor((pixel + .5) / _Shape.xy);
                at.x -= Behind(at.x, at.y, _Sway);
                at = clamp(at + _Shape.zw, 0, _MainTex_TexelSize.zw - 1);
                float4 art = tex2Dlod(_MainTex, float4((at + .5) * _MainTex_TexelSize.xy, 0, 0));
                art.rgb *= art.a;
                return art;
            }

            float4 Fragment(v2f here) : SV_Target
            {
                float2 pixel = (here.texcoord * _MainTex_TexelSize.zw - _Shape.zw) * _Shape.xy;
                float2 right = ddx(pixel), up = ddy(pixel);
                float2 size = 1 / max(.0001, sqrt(right * right + up * up));
                float2 between = Where(pixel, size) - .5;
                float2 first = floor(between);
                float2 part = between - first;
                float4 low = lerp(Read(first), Read(first + float2(1, 0)), part.x);
                float4 high = lerp(Read(first + float2(0, 1)), Read(first + float2(1, 1)), part.x);
                float4 art = lerp(low, high, part.y);
                float3 film = Mixed(art.rgb / max(art.a, .0001), _Glow.rgb, _Glow.a);
                float3 covers = (_Glow.a > 0 ? Light(film) * art.a : art.rgb) * here.color.a; // without a color each pixel is that of the art
                art.rgb = _Adds > 0 ? Added(film, here.color.a) * art.a : covers;
                art.a *= here.color.a * (1 - _Adds);
                return art;
            }
            ENDCG
        }
    }
}
