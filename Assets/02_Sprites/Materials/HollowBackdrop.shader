Shader "FlipFriends/Hollow Backdrop"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Scenery ("Scenery", 2D) = "black" {}
        _Aspect ("Scenery Aspect", Float) = 1.7777778
        _Brightness ("Brightness", Range(0,1)) = 0.65
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-100" "RenderType"="Transparent" }
        Cull Off ZWrite Off
        Pass
        {
            Tags { "LightMode"="Universal2D" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_Scenery);
            SAMPLER(sampler_Scenery);
            CBUFFER_START(UnityPerMaterial)
                float _Aspect;
                half _Brightness;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(float3 positionOS : POSITION)
            {
                Varyings output;
                // 화면 분할 시에도 각 카메라의 종횡비로 잘라내고 원근 이동량은 여백 안에 둔다.
                float2 clip = positionOS.xy * 2.0;
                output.positionCS = float4(clip, UNITY_RAW_FAR_CLIP_VALUE, 1);
                float ratio = unity_OrthoParams.x / (unity_OrthoParams.y * _Aspect);
                float2 span = min(float2(ratio, rcp(ratio)), 1.0) * 0.88;
                float2 pan = clamp(_WorldSpaceCameraPos.xy * 0.0015, -0.055, 0.055);
                output.uv = 0.5 + clip * float2(1, _ProjectionParams.x) * span * 0.5 + pan;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                return half4(SAMPLE_TEXTURE2D(_Scenery, sampler_Scenery, input.uv).rgb * _Brightness, 1);
            }
            ENDHLSL
        }
    }
}
