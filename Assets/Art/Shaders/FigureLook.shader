// Hero HQ battle figures (03 Architecture 8.11, F7): Unity's default UI shader plus two numbers.
//   _Fill 1  paints every visible pixel in the Image's colour: the figure's silhouette, for the glow, aim and acting rims.
//   _Grey    0 to 1 toward the grey of "can't pick this hero" (0.5 = dimmed, as the placeholder's colours are).
//   _Desat   0 to 1 toward the picture's own grey (no colour, same lightness): the result screen's fallen faces (B82).
//   BEND     (keyword, card 111) the picture breathes: _BendTex marks what moves (red chest, green braid, blue the coat's back,
//            alpha its front), _Rise lifts the chest and _Sway slides the four sideways, in px of the picture.
// With all three at 0 it looks exactly like the default UI material.
Shader "HeroHQ/FigureLook"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15

        _Fill ("Silhouette (0 or 1)", Range(0, 1)) = 0
        _Grey ("Toward grey", Range(0, 1)) = 0
        _Desat ("Colour removed", Range(0, 1)) = 0
        [NoScaleOffset] _BendTex ("What bends", 2D) = "black" {}
        _Rise ("Chest up, px", Float) = 0
        _Sway ("Sideways, px (chest, braid, coat back, coat front)", Vector) = (0,0,0,0)
        // [Gamma]: the same number the UI's vertex colours use (BattleView.Grey), not converted for the linear colour space.
        [Gamma] _GreyColor ("Grey", Color) = (0.353, 0.380, 0.439, 1)
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
        }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "Default"
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0
            #pragma multi_compile_local _ BEND

            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            struct appdata_t
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 texcoord : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float2 texcoord : TEXCOORD0;
                float4 worldPosition : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            fixed4 _Color;
            fixed4 _TextureSampleAdd;
            float4 _ClipRect;
            float4 _MainTex_ST;
            half _Fill;
            half _Grey;
            half _Desat;
            fixed4 _GreyColor;
            sampler2D _BendTex;
            float4 _MainTex_TexelSize;
            float _Rise;
            float4 _Sway;

            v2f vert(appdata_t v)
            {
                v2f OUT;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.worldPosition = v.vertex;
                OUT.vertex = UnityObjectToClipPos(OUT.worldPosition);
                OUT.texcoord = TRANSFORM_TEX(v.texcoord, _MainTex);
                OUT.color = v.color * _Color;
                return OUT;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                float2 uv = IN.texcoord;
            #ifdef BEND
                float4 bend = tex2D(_BendTex, uv);
                uv -= float2(dot(bend, _Sway), bend.r * _Rise) * _MainTex_TexelSize.xy;
            #endif
                half4 sample = tex2D(_MainTex, uv) + _TextureSampleAdd;
                half4 color = sample * IN.color;
                color.rgb = lerp(color.rgb, IN.color.rgb, _Fill);        // silhouette: the tint everywhere the picture is visible
                color.rgb = lerp(color.rgb, _GreyColor.rgb, _Grey);     // dimmed: toward grey
                color.rgb = lerp(color.rgb, dot(color.rgb, half3(0.2126, 0.7152, 0.0722)), _Desat);   // greyed: colour out
                color.a *= UnityGet2DClipping(IN.worldPosition.xy, _ClipRect);
                return color;
            }
            ENDCG
        }
    }
}
