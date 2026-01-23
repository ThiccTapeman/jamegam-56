Shader "Hidden/ThiccTapeman/HardLight2DMaskMesh"
{
    Properties
    {
        _PixelateEdges ("Pixelate Edges", Float) = 0
        _PixelateSteps ("Pixelate Steps", Range(2, 64)) = 8
        _PixelateStrength ("Pixelate Strength", Range(0, 1)) = 1
        _PixelateFalloff ("Pixelate Falloff", Float) = 0
        _FalloffSteps ("Falloff Steps", Range(2, 32)) = 8
        _PixelateWorld ("Pixelate World Grid", Float) = 0
        _WorldPixelSize ("World Pixel Size", Range(0.01, 2)) = 0.1
        _EdgeFade ("Edge Fade", Range(0, 1)) = 0
        _EdgeFadeWidth ("Edge Fade Width", Range(0.001, 5)) = 0.25
        _EdgeFadeAngle ("Edge Fade Angle", Range(0.1, 90)) = 10
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        ZWrite Off
        ZTest Always
        Cull Off
        Blend One One

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float4 _LightPos;
            float _InnerRadius;
            float _OuterRadius;
            float2 _LightDir;
            float _InnerAngle;
            float _OuterAngle;
            float _UseAngle;
            float _HardMask;
            float _Intensity;
            float _FalloffIntensity;
            float _FalloffExponent;
            float _FalloffBoost;
            float _PixelateEdges;
            float _PixelateSteps;
            float _PixelateStrength;
            float _PixelateFalloff;
            float _FalloffSteps;
            float _PixelateWorld;
            float _WorldPixelSize;
            float _EdgeFade;
            float _EdgeFadeWidth;
            float _EdgeFadeAngle;

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float3 worldPos : TEXCOORD0;
                float4 color : COLOR;
            };

            v2f vert (appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.color = v.color;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float2 worldPos = i.worldPos.xy;
                if (_PixelateWorld > 0.5)
                {
                    float size = max(_WorldPixelSize, 0.0001);
                    worldPos = floor(worldPos / size + 0.5) * size;
                }
                float2 toPoint = worldPos - _LightPos.xy;
                float dist = length(toPoint);
                float radialMask;
                if (_HardMask > 0.5)
                {
                    radialMask = dist <= _OuterRadius ? 1.0 : 0.0;
                }
                else
                {
                    float denom = max(_OuterRadius - _InnerRadius, 0.0001);
                    float t = saturate((dist - _InnerRadius) / denom);
                    float radial = 1.0 - t;
                    float eased = smoothstep(0.0, 1.0, radial);
                    float blended = lerp(radial, eased, saturate(_FalloffIntensity));
                    float exponent = max(_FalloffExponent, 0.001);
                    radialMask = pow(blended, exponent) * max(_FalloffBoost, 0.0);
                }

                float angleMask = 1.0;
                float angleEdgeMask = 1.0;
                if (_UseAngle > 0.5)
                {
                    float2 dir = normalize(toPoint);
                    float angle = acos(saturate(dot(dir, _LightDir)));
                    float halfInner = radians(_InnerAngle * 0.5);
                    float halfOuter = radians(_OuterAngle * 0.5);
                    float angDenom = max(halfOuter - halfInner, 0.0001);
                    float angT = saturate((angle - halfInner) / angDenom);
                    angleMask = 1.0 - angT;
                    if (_EdgeFade > 0.001)
                    {
                        float edgeAngle = radians(max(_EdgeFadeAngle, 0.1));
                        float angEdge = saturate((halfOuter - angle) / edgeAngle);
                        angleEdgeMask = lerp(1.0, angEdge, saturate(_EdgeFade));
                    }
                }

                float radialEdgeMask = 1.0;
                if (_EdgeFade > 0.001)
                {
                    float edgeW = max(_EdgeFadeWidth, 0.0001);
                    float radialEdge = saturate((_OuterRadius - dist) / edgeW);
                    radialEdgeMask = lerp(1.0, radialEdge, saturate(_EdgeFade));
                }

                if (_PixelateFalloff > 0.5 && _HardMask < 0.5)
                {
                    float steps = max(_FalloffSteps, 2.0);
                    radialMask = floor(radialMask * steps) / steps;
                }

                float mask = radialMask * angleMask * angleEdgeMask * radialEdgeMask;
                if (_PixelateEdges > 0.5)
                {
                    float steps = max(_PixelateSteps, 2.0);
                    float quant = floor(mask * steps) / steps;
                    mask = lerp(mask, quant, saturate(_PixelateStrength));
                }

                float falloffAlpha = i.color.a;
                if (_PixelateFalloff > 0.5 && _HardMask > 0.5)
                {
                    float steps = max(_FalloffSteps, 2.0);
                    falloffAlpha = floor(falloffAlpha * steps) / steps;
                }
                mask *= falloffAlpha;
                mask = saturate(mask * _Intensity);
                return fixed4(mask, mask, mask, mask);
            }
            ENDCG
        }
    }
    Fallback Off
}
