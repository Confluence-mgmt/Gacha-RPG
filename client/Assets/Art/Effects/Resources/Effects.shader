// All effects of all elements (client/Assets/Game/Effects/README.md). Light is added to the picture, and only the dark and the stone of the earth take some of it away
// first: one blend for both, so all of them are one draw call. The painted pictures (T-160) are in the same meshes: a corner says from which atlas.
Shader "Game/Effects"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("How much, and how hot", 2D) = "black" {}
        [NoScaleOffset] _Page1 ("Painted 1", 2D) = "black" {}
        [NoScaleOffset] _Page2 ("Painted 2", 2D) = "black" {}
        [NoScaleOffset] _Page3 ("Painted 3", 2D) = "black" {}
        [NoScaleOffset] _Page4 ("Painted 4", 2D) = "black" {}
        [NoScaleOffset] _Lights ("Other lights for the painted ones", 2D) = "black" {}
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend One OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma target 3.0
            #include "UnityCG.cginc"

            sampler2D _MainTex, _Page1, _Page2, _Page3, _Page4, _Lights;

            struct Corner
            {
                float4 place : POSITION;
                half4 tint : COLOR;      // of the element, linear; a: how strong. Painted: a: how much of its light is left
                float4 where : TEXCOORD0; // xy: in the atlas, z: how white, w: how much it covers
                float2 painted : TEXCOORD1; // x: from which atlas, 0 is none, y: in which light, below 0 as it is painted
            };

            struct Point
            {
                float4 place : SV_POSITION;
                half4 tint : COLOR;
                float2 uv : TEXCOORD0;
                half3 hot : TEXCOORD1;
                half cover : TEXCOORD2;
                half4 painted : TEXCOORD3; // as above, z: how much of the burning rim is there, w: of the rest
            };

            Point Vertex(Corner corner)
            {
                Point made;
                made.place = UnityObjectToClipPos(corner.place);
                made.tint = half4(corner.tint.rgb * corner.tint.a, corner.tint.a);
                made.uv = corner.where.xy;
                made.hot = lerp(corner.tint.rgb, half3(1, 1, 1), .65) * corner.where.z;
                made.cover = corner.where.w;
                made.painted = half4(corner.painted, corner.where.zw);
                return made;
            }

            // PaintedBook and Tools~/painted.py have the same steps and lights in numbers. The first quarter of the alpha is the soft edge of the picture, the rest is what the storm shows there:
            // up to .7 how light, and above it the thin bright edge. Tint a: so much of its light is left. Fire gets darker from pale over orange to red, and stays closed; water, stone and light get a deeper tone of their own color (rows from 6 on).
            half4 Painted(Point here)
            {
                float4 at = float4(here.uv, 0, 0);
                half4 color;
                UNITY_BRANCH
                if (here.painted.x < 1.5) color = tex2Dlod(_Page1, at);
                else if (here.painted.x < 2.5) color = tex2Dlod(_Page2, at);
                else if (here.painted.x < 3.5) color = tex2Dlod(_Page3, at);
                else color = tex2Dlod(_Page4, at);
                half soft = saturate(color.a * 4), depth = saturate((color.a - .25) / .75);
                half light = dot(pow(max(color.rgb, .0001), .4545), half3(.35, .45, .2));
                half rim = smoothstep(.34, .46, light) * (1 - smoothstep(.74, .86, light));
                UNITY_BRANCH
                if (here.painted.y > -.5)
                {
                    half isStorm = step(abs(frac(here.painted.y / 3) - .3333), .1); // the second of each three rows
                    half edge = saturate((depth - .7) / .3) * isStorm;
                    half step_ = lerp(saturate(light), saturate(depth / .7), isStorm);
                    half4 other = tex2Dlod(_Lights, float4((step_ * 63 + .5) / 64, (here.painted.y + .5) / 18, 0, 0));
                    color.rgb = lerp(other.rgb, half3(1, .71, .21), edge);
                }
                const half3 seen = half3(.2126, .7152, .0722);
                half blue = color.b * pow(here.tint.a, 4), all = dot(color.rgb, seen) * here.tint.a;
                half green = max((all - seen.x * color.r - seen.z * blue) / seen.y, .04 * color.r);
                half3 cooler = lerp(half3(color.r, green, blue), pow(max(color.rgb, .0001), 2.6 - 1.6 * here.tint.a), step(5.5, here.painted.y));
                color.rgb = lerp(cooler * all / max(dot(cooler, seen), .0001), color.rgb, step(.999, here.tint.a));
                half there = min(.97, lerp(here.painted.w, here.painted.z, rim));
                return half4(color.rgb * (there * (1.8 - .8 * there)), there) * soft;
            }

            // .85: EffectSheet.HidesAtMost. Above, .97: EffectSheet.PaintedHidesAtMost. A test compares them.
            half4 Fragment(Point here) : SV_Target
            {
                half2 shape = tex2D(_MainTex, here.uv).rg;
                if (here.painted.x > .5) return Painted(here);
                return half4((here.tint.rgb * shape.r) + (here.hot * shape.g), min(.85, shape.r * here.cover));
            }
            ENDCG
        }
    }
}
