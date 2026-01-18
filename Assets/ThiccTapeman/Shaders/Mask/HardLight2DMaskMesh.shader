Shader "Hidden/ThiccTapeman/HardLight2DMaskMesh"
{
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
                float2 toPoint = i.worldPos.xy - _LightPos.xy;
                float dist = length(toPoint);
                float mask;
                if (_HardMask > 0.5)
                {
                    mask = dist <= _OuterRadius ? 1.0 : 0.0;
                }
                else
                {
                    float denom = max(_OuterRadius - _InnerRadius, 0.0001);
                    float t = saturate((dist - _InnerRadius) / denom);
                    float radial = 1.0 - t;
                    float eased = smoothstep(0.0, 1.0, radial);
                    float blended = lerp(radial, eased, saturate(_FalloffIntensity));
                    float exponent = max(_FalloffExponent, 0.001);
                    mask = pow(blended, exponent) * max(_FalloffBoost, 0.0);
                }
                if (_UseAngle > 0.5)
                {
                    float2 dir = normalize(toPoint);
                    float angle = acos(saturate(dot(dir, _LightDir)));
                    float halfInner = radians(_InnerAngle * 0.5);
                    float halfOuter = radians(_OuterAngle * 0.5);
                    float angDenom = max(halfOuter - halfInner, 0.0001);
                    float angT = saturate((angle - halfInner) / angDenom);
                    float angular = 1.0 - angT;
                    mask *= angular;
                }
                mask *= i.color.a;
                mask = saturate(mask * _Intensity);
                return fixed4(mask, mask, mask, mask);
            }
            ENDCG
        }
    }
    Fallback Off
}
