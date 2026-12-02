Shader "DeadSignal/LockScreenWallpaper"
{
    Properties { [PerRendererData] _MainTex ("Texture", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="False" }
        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            struct Attributes { float4 vertex : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; float alpha : COLOR; };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.position = UnityObjectToClipPos(input.vertex);
                output.uv = input.uv;
                output.alpha = input.color.a;
                return output;
            }

            // Use the surrounding wallpaper behind the artwork's baked labels, which are drawn separately in the UI.
            float3 CoverLabel(float3 wallpaper, float2 uv, float2 lower, float2 upper)
            {
                float2 feather = float2(0.022, 0.027);
                float2 mask = smoothstep(lower - feather, lower, uv) * (1 - smoothstep(upper, upper + feather, uv));
                float left = lower.x - feather.x;
                float right = upper.x + feather.x;
                float3 leftColor = tex2D(_MainTex, float2(left, uv.y)).rgb;
                float3 rightColor = tex2D(_MainTex, float2(right, uv.y)).rgb;
                float3 background = lerp(leftColor, rightColor, smoothstep(left, right, uv.x));
                return lerp(wallpaper, background, mask.x * mask.y);
            }

            float3 CoverPrompt(float3 wallpaper, float2 uv, float2 lower, float2 upper)
            {
                float2 feather = float2(0.012, 0.012);
                float2 mask = smoothstep(lower - feather, lower, uv) * (1 - smoothstep(upper, upper + feather, uv));
                float bottom = lower.y - feather.y;
                float top = upper.y + feather.y;
                // Sample along the diagonal wave so the glow continues through the old text area.
                float diagonal = 0.82 * smoothstep(0.52, 0.69, uv.x);
                float3 below = tex2D(_MainTex, float2(uv.x + (bottom - uv.y) * diagonal, bottom)).rgb;
                float3 above = tex2D(_MainTex, float2(uv.x + (top - uv.y) * diagonal, top)).rgb;
                return lerp(wallpaper, lerp(below, above, smoothstep(bottom, top, uv.y)), mask.x * mask.y);
            }

            float4 frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                float3 wallpaper = tex2D(_MainTex, uv).rgb;
                wallpaper = CoverLabel(wallpaper, uv, float2(0.424, 0.310), float2(0.620, 0.511));
                wallpaper = CoverPrompt(wallpaper, uv, float2(0.395, 0.190), float2(0.682, 0.217));
                wallpaper = CoverPrompt(wallpaper, uv, float2(0.363, 0.171), float2(0.391, 0.237));
                return float4(wallpaper, input.alpha);
            }
            ENDCG
        }
    }
}
