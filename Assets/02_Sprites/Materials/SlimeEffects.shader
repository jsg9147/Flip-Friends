Shader "FlipFriends/Slime Effects"
{
    Properties
    {
        [PerRendererData] _MainTex ("Silhouette", 2D) = "white" {}
        _Atlas ("Dust, impact, heart, sparkle", 2D) = "white" {}
        [PerRendererData] _Cell ("Atlas cell, negative for trail", Float) = 0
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
            TEXTURE2D(_Atlas);
            SAMPLER(sampler_Atlas);
            float _Cell;

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            Varyings Vert(float3 positionOS : POSITION, float2 uv : TEXCOORD0, half4 color : COLOR)
            {
                SetUpSpriteInstanceProperties();
                Varyings o;
                o.positionCS = TransformObjectToHClip(UnityFlipSprite(positionOS, unity_SpriteProps.xy));
                o.uv = _Cell < 0 ? uv : positionOS.xy + 0.5;
                o.color = color * unity_SpriteColor;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                if (_Cell < 0)
                {
                    // 잔상에 눈과 입이 겹쳐 보이지 않도록 몸체의 윤곽만 남긴다.
                    half alpha = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).a;
                    return half4(i.color.rgb, i.color.a * alpha);
                }
                float2 cell = float2(fmod(_Cell, 2), 1 - floor(_Cell * 0.5));
                float2 pixel = (floor(i.uv * 24) + 0.5) / 24;
                float2 uv = (cell + (pixel - 0.5) * 0.75 + 0.5) * 0.5;
                half3 ink = SAMPLE_TEXTURE2D(_Atlas, sampler_Atlas, uv).rgb;
                clip(0.4 - (min(ink.r, ink.b) - ink.g));
                return half4(ink * i.color.rgb, i.color.a);
            }
            ENDHLSL
        }
    }
}
