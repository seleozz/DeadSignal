Shader "DeadSignal/MonitorDisplay"
{
    Properties
    {
        _DisplayTexture ("Display", 2D) = "black" {}
        _PanelAspect ("Panel aspect ratio", Float) = 1.777778
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_DisplayTexture);
            SAMPLER(sampler_DisplayTexture);
            CBUFFER_START(UnityPerMaterial)
                float _PanelAspect;
                float4 _DisplayTexture_TexelSize;
            CBUFFER_END

            struct Attributes { float4 position : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.position = TransformObjectToHClip(input.position.xyz);
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float sourceAspect = _DisplayTexture_TexelSize.z / _DisplayTexture_TexelSize.w;
                float2 fit = float2(max(1, _PanelAspect / sourceAspect), max(1, sourceAspect / _PanelAspect));
                float2 uv = (input.uv - 0.5) * fit + 0.5;
                if (any(uv < 0) || any(uv > 1)) return half4(0, 0, 0, 1);
                return half4(SAMPLE_TEXTURE2D(_DisplayTexture, sampler_DisplayTexture, uv).rgb, 1);
            }
            ENDHLSL
        }
    }
}
