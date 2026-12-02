Shader "DeadSignal/DesktopWallpaper"
{
    Properties { [PerRendererData] _MainTex ("Texture", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="False" }
        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings vert(appdata_img input)
            {
                Varyings output;
                output.position = UnityObjectToClipPos(input.vertex);
                output.uv = input.texcoord;
                return output;
            }

            float3 Ribbon(float distance, float3 hue, float strength)
            {
                float core = exp(-abs(distance) * 930);
                float halo = exp(-abs(distance) * 75);
                float tail = exp(-abs(distance) * (distance > 0 ? 13 : 39));
                float contour = pow(saturate(0.5 + 0.5 * cos(distance * 290)), 24);
                return hue * strength * (0.50 * core + 0.36 * halo + 0.21 * tail + 0.13 * contour * tail);
            }

            float4 frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                float x = uv.x;
                float y = uv.y;
                float3 color = float3(0.017, 0.022, 0.052);
                color += float3(0.066, 0.013, 0.115) * exp(-3.2 * length(uv - float2(0.83, 0.70)));
                color += float3(0.009, 0.047, 0.086) * exp(-5 * length(uv - float2(0.27, 0.54)));

                float left = 0.43 + 0.48 * x + 3.2 * x * x * x + 0.055 * sin(16 * x - 0.5);
                float upper = left + 0.27 - 0.07 * sin(6 * x);
                color += Ribbon(y - upper, float3(0.02, 0.90, 1.0), 0.78);
                color += Ribbon(y - left, lerp(float3(0.36, 0.06, 0.95), float3(0.02, 0.74, 1.0), smoothstep(0, 0.39, x)), 0.61);

                float right = 0.06 + 0.29 * smoothstep(0.34, 0.83, x) + 0.058 * sin(13 * x - 0.6);
                float3 edge = lerp(float3(0.62, 0.06, 0.92), float3(0.02, 0.84, 1.0), smoothstep(0.26, 0.73, x));
                edge = lerp(edge, float3(0.78, 0.07, 0.92), smoothstep(0.81, 1.0, x));
                color += Ribbon(right - y, edge, 0.84);
                color += Ribbon(right - y - 0.085 * smoothstep(0.28, 0.7, x), edge, 0.48);

                float sweep = 0.94 - 0.38 * smoothstep(0.17, 0.62, 1 - x) + 0.05 * sin(x * 12);
                float contours = pow(saturate(0.5 + 0.5 * cos((y - sweep) * 275)), 20);
                color += float3(0.11, 0.039, 0.24) * contours * exp(-abs(y - sweep) * 25) * smoothstep(0.46, 0.88, x);

                #ifndef UNITY_COLORSPACE_GAMMA
                color = GammaToLinearSpace(saturate(color));
                #endif
                return float4(saturate(color), 1);
            }
            ENDCG
        }
    }
}
