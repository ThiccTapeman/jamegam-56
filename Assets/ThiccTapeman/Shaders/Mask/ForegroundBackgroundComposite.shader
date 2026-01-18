Shader "UI/ForegroundBackgroundComposite"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _ForegroundTex ("Foreground", 2D) = "white" {}
        _BackgroundTex ("Background", 2D) = "black" {}
        _MaskTex ("Mask", 2D) = "black" {}
        _InvertMask ("Invert Mask", Float) = 0
        _MaskGamma ("Mask Gamma", Float) = 1
        _MaskThreshold ("Mask Threshold", Range(0,1)) = 0
        _MaskSoftness ("Mask Softness", Range(0,1)) = 0
        _Color ("Tint", Color) = (1,1,1,1)
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "RenderType"="Transparent"
            "IgnoreProjector"="True"
            "CanUseSpriteAtlas"="True"
        }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            sampler2D _MainTex;
            sampler2D _ForegroundTex;
            sampler2D _BackgroundTex;
            sampler2D _MaskTex;
            float4 _MainTex_ST;
            fixed4 _Color;
            float _InvertMask;
            float _MaskGamma;
            float _MaskThreshold;
            float _MaskSoftness;

            v2f vert (appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.color = v.color * _Color;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed mask = tex2D(_MaskTex, i.uv).r;
                if (_InvertMask > 0.5)
                {
                    mask = 1.0h - mask;
                }
                mask = saturate(mask);
                if (abs(_MaskGamma - 1.0) > 0.001)
                {
                    mask = pow(mask, max(_MaskGamma, 0.001));
                }
                if (_MaskThreshold > 0.0)
                {
                    if (_MaskSoftness > 0.0)
                    {
                        float lo = _MaskThreshold - _MaskSoftness;
                        float hi = _MaskThreshold + _MaskSoftness;
                        mask = smoothstep(lo, hi, mask);
                    }
                    else
                    {
                        mask = step(_MaskThreshold, mask);
                    }
                }
                fixed4 fg = tex2D(_ForegroundTex, i.uv) * i.color;
                fixed4 bg = tex2D(_BackgroundTex, i.uv);
                fixed4 col = lerp(fg, bg, mask);
                col.a = 1.0h;
                return col;
            }
            ENDCG
        }
    }
}
