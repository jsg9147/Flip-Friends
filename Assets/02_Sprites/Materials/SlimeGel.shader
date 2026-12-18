Shader "FlipFriends/Slime Gel"
{
    Properties
    {
        [PerRendererData] _MainTex ("Body", 2D) = "white" {}
        [PerRendererData] _HighlightHeight ("Highlight height", Float) = 0.62
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" "DisableBatching"="True" }
        Cull Off ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Pass
        {
            Tags { "LightMode"="Universal2D" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            float _HighlightHeight;

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 local : TEXCOORD1;
                half4 color : COLOR;
            };

            Varyings Vert(float3 positionOS : POSITION, float2 uv : TEXCOORD0, half4 color : COLOR)
            {
                SetUpSpriteInstanceProperties();
                Varyings o;
                o.positionCS = TransformObjectToHClip(UnityFlipSprite(positionOS, unity_SpriteProps.xy));
                o.local = positionOS.xy + 0.5;
                o.uv = uv;
                o.color = color * unity_SpriteColor;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half4 shape = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                // 기존 눈은 몸색으로 채우고 원본의 반투명 외곽선과 실루엣은 유지한다.
                float2 p = (floor(i.local * 16) + 0.5) / 16;
                half shade = shape.r < 0.08 ? 1 : shape.r;
                half3 gel = lerp(i.color.rgb, 1, 0.08) * (p.y < 0.23 ? 0.62 : 1);
                gel = lerp(gel, 1, p.y > _HighlightHeight - 0.05 ? 0.20 : 0);
                float2 d = (p - float2(0.36, _HighlightHeight)) * float2(1, 1.6);
                if (dot(d,d) < 0.009 && shade > 0.8) gel = lerp(gel, 1, 0.77);
                gel *= shade;
                return half4(gel, shape.a * i.color.a);
            }
            ENDHLSL
        }
    }
}
