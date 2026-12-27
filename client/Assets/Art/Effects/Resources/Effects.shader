// All effects of all elements (client/Assets/Game/Effects/README.md). Light is added to the picture, and only the dark and the stone of the earth take some of it away
// first: one blend for both, so all of them are one draw call.
Shader "Game/Effects"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("How much, and how hot", 2D) = "black" {}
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
            #pragma target 2.0
            #include "UnityCG.cginc"

            sampler2D _MainTex;

            struct Corner
            {
                float4 place : POSITION;
                half4 tint : COLOR;      // of the element, linear; a: how strong
                float4 where : TEXCOORD0; // xy: in the atlas, z: how white, w: how much it covers
            };

            struct Point
            {
                float4 place : SV_POSITION;
                half4 tint : COLOR;
                float2 uv : TEXCOORD0;
                half3 hot : TEXCOORD1;
                half cover : TEXCOORD2;
            };

            Point Vertex(Corner corner)
            {
                Point made;
                made.place = UnityObjectToClipPos(corner.place);
                made.tint = half4(corner.tint.rgb * corner.tint.a, corner.tint.a);
                made.uv = corner.where.xy;
                made.hot = lerp(corner.tint.rgb, half3(1, 1, 1), .65) * corner.where.z;
                made.cover = corner.where.w;
                return made;
            }

            // .85: EffectSheet.HidesAtMost. A test compares the two.
            half4 Fragment(Point here) : SV_Target
            {
                half2 shape = tex2D(_MainTex, here.uv).rg;
                return half4((here.tint.rgb * shape.r) + (here.hot * shape.g), min(.85, shape.r * here.cover));
            }
            ENDCG
        }
    }
}
