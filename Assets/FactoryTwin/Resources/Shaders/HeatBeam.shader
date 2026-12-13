// A column of light standing over a machine the heatmap picks out, with bands rising through it.
Shader "Factory/HeatBeam"
{
    Properties
    {
        _Color ("Colour", Color) = (1, 0.3, 0.3, 1)
        _Strength ("Strength", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+1" }

        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Strength;
            CBUFFER_END

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(float4 position : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings output;
                output.position = TransformObjectToHClip(position.xyz);
                output.uv = uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float height = input.uv.y;
                float fade = pow(saturate(1.0 - height), 1.2);
                float band = smoothstep(0.3, 0.5, abs(frac(height * 4.0 - _Time.y * 1.1) - 0.5));
                float streak = 0.75 + 0.25 * sin(input.uv.x * 75.4 + _Time.y * 2.0);
                float base = exp(-height * 18.0);
                float alpha = saturate(fade * (0.3 + band * 0.6) * streak + base * 0.8) * _Strength;
                return half4(_Color.rgb * (1.0 + band * 0.6 + base), alpha);
            }
            ENDHLSL
        }
    }
}
