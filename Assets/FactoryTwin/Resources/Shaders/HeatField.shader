// The heatmap, drawn as one sheet over the factory floor. It dims the floor and lays on it either a heat
// field around the machines, with drifting contours and ripples from the bad ones, or zones filled like a
// liquid to the share of their capacity. A bright ring sweeps outward as it arrives or changes.
Shader "Factory/HeatField"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }

        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            #define SPOTS 12
            #define ZONES 8

            // x, z, radius, heat from 0 (good) to 1 (bad).
            float4 _Spots[SPOTS];
            float _SpotOn[SPOTS];
            // Centre x, centre z, half width, half depth.
            float4 _Zones[ZONES];
            // Share filled, heat.
            float4 _ZoneInfo[ZONES];
            half4 _Good, _Warn, _Bad, _Glow;
            float4 _Origin;
            float _MaxRadius, _Reveal, _Sweep, _Alpha, _Blend;

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 ground : TEXCOORD0;
            };

            Varyings Vert(float4 position : POSITION)
            {
                Varyings output;
                output.position = TransformObjectToHClip(position.xyz);
                output.ground = TransformObjectToWorld(position.xyz).xz;
                return output;
            }

            half3 Ramp(float heat)
            {
                return heat < 0.5 ? lerp(_Good.rgb, _Warn.rgb, saturate(heat * 2.0))
                    : lerp(_Warn.rgb, _Bad.rgb, saturate(heat * 2.0 - 1.0));
            }

            void Machines(float2 p, out half3 color, out half alpha)
            {
                float sum = 0.0, heat = 0.0, cover = 0.0, ripple = 0.0;
                half3 rippleColor = _Bad.rgb;
                for (int i = 0; i < SPOTS; i++)
                {
                    float4 spot = _Spots[i];
                    float q = length(p - spot.xy) / max(spot.z, 0.01);
                    float weight = exp(-q * q * 1.5) * _SpotOn[i];
                    sum += weight * weight;
                    heat += weight * weight * spot.w;
                    cover = max(cover, weight);
                    float bad = saturate((spot.w - 0.55) / 0.45) * _SpotOn[i];
                    float phase = frac(_Time.y * 0.6 - q * 0.6 + i * 0.13);
                    ripple += bad * smoothstep(0.86, 0.99, phase) * (1.0 - smoothstep(0.99, 1.0, phase))
                        * exp(-q * q * 0.22);
                }

                color = Ramp(heat / max(sum, 1e-6));
                // Contours that creep outward from each source.
                float level = cover * 5.0 + _Time.y * 0.35;
                float contour = saturate(1.4 - abs(frac(level) - 0.5) / max(fwidth(level), 1e-4))
                    * smoothstep(0.08, 0.3, cover);
                float core = smoothstep(0.55, 1.0, cover);
                alpha = saturate(cover * 1.2) * 0.8 + contour * 0.3 + ripple * 0.8;
                color = color * (1.0 + contour * 0.9 + core * 0.35);
                color = lerp(color, rippleColor * 1.4, saturate(ripple));
                alpha = saturate(alpha);
            }

            void Zones(float2 p, out half3 color, out half alpha)
            {
                color = 0;
                alpha = 0;
                for (int i = 0; i < ZONES; i++)
                {
                    float4 zone = _Zones[i];
                    if (zone.z <= 0.0) continue;
                    float2 from = abs(p - zone.xy) - zone.zw + 0.6;
                    float edge = length(max(from, 0.0)) + min(max(from.x, from.y), 0.0) - 0.6;
                    if (edge > 0.6) continue;
                    float inside = smoothstep(0.04, -0.04, edge);
                    float along = p.x - (zone.x - zone.z);
                    float wave = sin(p.y * 1.3 + _Time.y * 2.2) * 0.22 + sin(p.y * 2.9 - _Time.y * 3.1) * 0.09;
                    float level = _ZoneInfo[i].x * zone.z * 2.0 + wave * step(_ZoneInfo[i].x, 0.995);
                    float filled = smoothstep(0.05, -0.05, along - level);
                    float crest = exp(-abs(along - level) * 5.0) * inside;
                    float stripes = smoothstep(0.35, 0.5, abs(frac((p.x + p.y) * 0.55 - _Time.y * 0.45) - 0.5));
                    float rim = exp(-abs(edge) * 9.0);
                    float amount = inside * lerp(0.12, 0.56 + stripes * 0.16, filled);
                    amount = saturate(max(amount, rim * 0.95) + crest * 0.7);
                    if (amount <= alpha) continue;
                    alpha = amount;
                    color = Ramp(_ZoneInfo[i].y) * (1.0 + crest * 1.2 + rim * 0.5);
                }
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = input.ground;
                float away = length(p - _Origin.xz);
                float front = _Reveal * _MaxRadius;
                float mask = smoothstep(front, front - 2.5, away);

                half3 machineColor, zoneColor;
                half machineAlpha, zoneAlpha;
                Machines(p, machineColor, machineAlpha);
                Zones(p, zoneColor, zoneAlpha);
                half3 heat = lerp(machineColor, zoneColor, _Blend);
                half heatAlpha = lerp(machineAlpha, zoneAlpha, _Blend);

                // A fine grid of dots gives the sheet a scanned look.
                float dots = smoothstep(0.1, 0.05, length(frac(p * 1.4) - 0.5));
                heat *= 1.0 + dots * 0.45;

                // The floor underneath is darkened so the colour stands out.
                half3 dim = half3(0.006, 0.012, 0.03);
                float dimAlpha = 0.55 + dots * 0.08;
                float alpha = heatAlpha + dimAlpha * (1.0 - heatAlpha);
                half3 color = (heat * heatAlpha + dim * dimAlpha * (1.0 - heatAlpha)) / max(alpha, 1e-4);
                alpha *= mask;

                // The leading edge of the arrival, and the pulse sent out on a change of layer.
                float arrive = exp(-abs(away - front) * 1.4) * saturate((1.15 - _Reveal) * 4.0);
                float pulse = exp(-abs(away - _Sweep * _MaxRadius) * 1.1) * saturate((1.0 - _Sweep) * 2.0);
                float ring = saturate(arrive + pulse * 0.7);
                color = lerp(color, _Glow.rgb, ring);
                alpha = max(alpha, ring * 0.85);
                return half4(color, alpha * _Alpha);
            }
            ENDHLSL
        }
    }
}
