Shader "DeadSignal/DriveDashboard"
{
    Properties
    {
        [HideInInspector] _Readings ("Speed, remaining distance, turn, lateral offset", Vector) = (0,0,0,0)
        [HideInInspector] _SpeedScale ("Speed scale limit (km/h)", Float) = 90
        [HideInInspector] _GpsSignalLost ("GPS signal lost", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Readings;
                float4 _Road[9];
                float _SpeedScale;
                float _GpsSignalLost;
            CBUFFER_END

            static const uint Glyphs[11] = { 488162862u, 146935950u, 487657759u, 1008141870u, 73747426u, 1057949230u, 487540270u, 1041305864u, 488064558u, 488160302u, 599447089u };
            static const uint SpeedDigits[10] = { 63u, 6u, 91u, 79u, 102u, 109u, 125u, 7u, 127u, 111u };

            struct Attributes { float4 position : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.position = TransformObjectToHClip(input.position.xyz);
                output.uv = input.uv;
                return output;
            }

            float Glyph(float2 uv, int character)
            {
                if (any(uv < 0) || any(uv >= 1)) return 0;
                int2 cell = int2(uv * float2(5,6));
                return (Glyphs[character] >> (cell.y * 5 + (4 - cell.x))) & 1u;
            }

            float Number(float2 uv, int number, int slots)
            {
                if (uv.x < 0 || uv.x >= slots) return 0;
                int slot = (int)uv.x;
                int shift = slots - slot - 1;
                int divisor = shift == 3 ? 1000 : shift == 2 ? 100 : shift == 1 ? 10 : 1;
                if (shift > 0 && number < divisor) return 0;
                return Glyph(float2(frac(uv.x) * 1.18, uv.y), (number / divisor) % 10);
            }

            float Segment(float2 p, float2 a, float2 b)
            {
                float2 span = b - a;
                return length(p - a - span * saturate(dot(p-a, span) / max(dot(span, span), 0.000001)));
            }

            float Stroke(float distance, float radius)
            {
                return 1 - smoothstep(radius * 0.7, radius * 1.35, distance);
            }

            float DisplayStroke(float distance, float radius)
            {
                float feather = max(fwidth(distance) * 0.7, 0.001);
                return 1 - smoothstep(radius - feather, radius + feather, distance);
            }

            float QuestionMark(float2 p)
            {
                float2 hook = p - float2(0,0.095);
                float angle = atan2(hook.x, hook.y);
                float arc = abs(length(hook) - 0.079);
                arc = lerp(arc, 1, step(angle, -1.42) + step(2.42, angle));
                float curl = Segment(p, float2(0.052,0.036), float2(0,-0.009));
                float stem = Segment(p, float2(0,-0.009), float2(0,-0.058));
                float dotDist = length(p - float2(0,-0.136));
                return DisplayStroke(min(min(arc, curl), min(stem, dotDist)), 0.019);
            }

            float3 LostGps(float2 panel, float road, float tear)
            {
                float2 p = panel - float2(0.56 + tear * 0.34, 0.015);
                float marks = max(QuestionMark(p), max(QuestionMark(p - float2(0.245,0)),
                    QuestionMark(p + float2(0.245,0))));
                float breakup = step(0.24, abs(tear));
                float stripes = 0.42 + 0.58 * step(0.52, frac(panel.y * 22 + _Time.y * 1.7));
                float route = Stroke(road, 0.026) * stripes * (0.25 + 0.16 * breakup);
                float band = Stroke(abs(panel.y - frac(_Time.y * 0.68) + 0.5), 0.021);
                return float3(0.009, 0.013, 0.025) + float3(0.13,0.37,0.53) * (route + band * 0.13) +
                    float3(0.93,0.51,0.26) * marks * (0.76 - 0.16 * breakup);
            }

            float SpeedNumber(float2 p, int speed)
            {
                const float advance = 0.295;
                int count = speed >= 100 ? 3 : speed >= 10 ? 2 : 1;
                float slot = p.x / advance + count * 0.5;
                if (slot < 0 || slot >= count || abs(p.y) > 0.22) return 0;
                int exponent = count - 1 - (int)slot;
                int divisor = exponent == 2 ? 100 : exponent == 1 ? 10 : 1;
                int digit = (speed / divisor) % 10;
                p.x = (frac(slot) - 0.5) * advance;

                if (digit == 1)
                {
                    float stem = Segment(p, float2(0,-0.165), float2(0,0.165));
                    float hook = Segment(p, float2(-0.06,0.115), float2(0,0.165));
                    return DisplayStroke(min(stem, hook), 0.026);
                }

                uint segments = SpeedDigits[digit];
                float2 topLeft = float2(-0.096,0.165);
                float2 topRight = float2(0.096,0.165);
                float2 middleLeft = float2(-0.096,0);
                float2 middleRight = float2(0.096,0);
                float2 bottomLeft = float2(-0.096,-0.165);
                float2 bottomRight = float2(0.096,-0.165);
                float strokeDistance = 1;
                if ((segments & 1u) != 0u) strokeDistance = min(strokeDistance, Segment(p, topLeft, topRight));
                if ((segments & 2u) != 0u) strokeDistance = min(strokeDistance, Segment(p, topRight, middleRight));
                if ((segments & 4u) != 0u) strokeDistance = min(strokeDistance, Segment(p, middleRight, bottomRight));
                if ((segments & 8u) != 0u) strokeDistance = min(strokeDistance, Segment(p, bottomLeft, bottomRight));
                if ((segments & 16u) != 0u) strokeDistance = min(strokeDistance, Segment(p, middleLeft, bottomLeft));
                if ((segments & 32u) != 0u) strokeDistance = min(strokeDistance, Segment(p, topLeft, middleLeft));
                if ((segments & 64u) != 0u) strokeDistance = min(strokeDistance, Segment(p, middleLeft, middleRight));
                return DisplayStroke(strokeDistance, 0.026);
            }

            float SpeedUnits(float2 p)
            {
                // KM/H, formed with the same antialiased strokes as the numerals.
                float2 k = p + float2(0.155,0);
                float strokeDistance = Segment(k, float2(-0.034,-0.038), float2(-0.034,0.038));
                strokeDistance = min(strokeDistance, Segment(k, float2(-0.034,0), float2(0.031,0.038)));
                strokeDistance = min(strokeDistance, Segment(k, float2(-0.015,0.011), float2(0.031,-0.038)));

                float2 m = p + float2(0.050,0);
                strokeDistance = min(strokeDistance, Segment(m, float2(-0.034,-0.038), float2(-0.034,0.038)));
                strokeDistance = min(strokeDistance, Segment(m, float2(0.034,-0.038), float2(0.034,0.038)));
                strokeDistance = min(strokeDistance, Segment(m, float2(-0.034,0.038), float2(0,-0.005)));
                strokeDistance = min(strokeDistance, Segment(m, float2(0.034,0.038), float2(0,-0.005)));

                float2 slash = p - float2(0.050,0);
                strokeDistance = min(strokeDistance, Segment(slash, float2(-0.022,-0.043), float2(0.022,0.043)));

                float2 h = p - float2(0.155,0);
                strokeDistance = min(strokeDistance, Segment(h, float2(-0.032,-0.038), float2(-0.032,0.038)));
                strokeDistance = min(strokeDistance, Segment(h, float2(0.032,-0.038), float2(0.032,0.038)));
                strokeDistance = min(strokeDistance, Segment(h, float2(-0.032,0), float2(0.032,0)));
                return DisplayStroke(strokeDistance, 0.007);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                float2 panel = float2((frac(uv.x * 2) - 0.5) * 2.6, uv.y - 0.5);
                float3 background = float3(0.006, 0.013, 0.022);
                float3 ink = float3(0.68, 0.86, 1.0);
                float3 blue = float3(0.06, 0.54, 0.8);

                if (uv.x < 0.5)
                {
                    float2 cluster = panel + float2(0.035,0);
                    int speed = clamp((int)_Readings.x, 0, 999);
                    float numerals = SpeedNumber(cluster - float2(0,0.15), speed);
                    float units = SpeedUnits(cluster - float2(0,-0.125));

                    float2 start = float2(-0.62,-0.255);
                    float2 end = float2(0.62,-0.255);
                    float scale = DisplayStroke(Segment(cluster, start, end), 0.009);
                    float2 pointer = lerp(start, end, saturate(_Readings.x / max(_SpeedScale, 1.0)));
                    float fill = speed > 0 ? DisplayStroke(Segment(cluster, start, pointer), 0.01) : 0;
                    return half4(background + ink * (numerals * 0.88 + units * 0.45) +
                        blue * (scale * 0.16 + fill * 0.72), 1);
                }

                bool lostGps = _GpsSignalLost > 0.5;
                float tear = 0;
                if (lostGps)
                {
                    float frame = floor(_Time.y * 6);
                    float band = floor((panel.y + 0.5) * 13);
                    float noise = frac(sin(band * 28.41 + frame * 19.15) * 4619.18);
                    tear = (noise - 0.5) * 0.85 * step(0.58, abs(sin(frame * 1.37)));
                }
                float2 mapPanel = panel + float2(tear,0);
                float road = 10;
                [unroll]
                for (int i = 1; i < 9; i++)
                    road = min(road, Segment(mapPanel, _Road[i-1].xy, _Road[i].xy));

                if (lostGps)
                    return half4(LostGps(panel, road, tear), 1);

                float2 player = panel - (_Road[0].xy + float2(_Readings.w,0));
                float marker = step(abs(player.x), 0.045) * step(abs(player.y), 0.052) *
                    step(player.y + abs(player.x) * 1.45, 0.052) * step(-0.055, player.y);
                // An upward chevron makes the vehicle direction readable at a glance.
                marker = Stroke(min(Segment(player, float2(-0.05,-0.035), float2(0,0.045)),
                    Segment(player, float2(0,0.045), float2(0.05,-0.035))), 0.02) + marker * 0.48;
                float destination = step(0.01, _Readings.y) * step(_Readings.y, 104.0) *
                    Stroke(abs(length(panel - _Road[8].xy) - 0.045), 0.013);

                float2 p = panel - float2(0.68, 0.105);
                float direction = _Readings.z;
                float turnArrow;
                if (direction > 1.5)
                {
                    turnArrow = Stroke(abs(length(p) - 0.11), 0.027) +
                        Stroke(Segment(p, float2(-0.055,0), float2(0.055,0)), 0.018);
                }
                else
                {
                    float2 axis = abs(direction) < 0.5 ? float2(0,1) : float2(direction,0);
                    float2 tip = abs(direction) < 0.5 ? float2(0,0.14) : float2(direction*0.17,0.06);
                    float2 elbow = abs(direction) < 0.5 ? float2(0,-0.13) : float2(0,0.06);
                    float2 perpendicular = float2(-axis.y,axis.x);
                    float arrowDist = min(Segment(p, float2(0,-0.14), elbow), Segment(p, elbow, tip));
                    arrowDist = min(arrowDist, Segment(p, tip, tip - axis*0.09 + perpendicular*0.065));
                    arrowDist = min(arrowDist, Segment(p, tip, tip - axis*0.09 - perpendicular*0.065));
                    turnArrow = Stroke(arrowDist, 0.023);
                }
                float distance = Number((panel - float2(0.27, -0.335)) / float2(0.16,0.16),
                    clamp((int)_Readings.y, 0, 9999), 4);
                float units = Glyph((panel - float2(0.96,-0.335)) / float2(0.13,0.13), 10);
                float grid = Stroke(abs(panel.x - 0.08), 0.006) * step(abs(panel.y), 0.38) * 0.18;
                float3 route = blue * (Stroke(road, 0.105) * 0.14 + Stroke(road, 0.021) * 0.88);
                return half4(background + route + ink * saturate(marker + distance * 0.66 + units * 0.48) +
                    blue * (grid + turnArrow * 0.87) + float3(0.95, 0.61, 0.22) * destination, 1);
            }
            ENDHLSL
        }
    }
}
