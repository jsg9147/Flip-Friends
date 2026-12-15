Shader "FlipFriends/Moss Cliff"
{
    Properties
    {
        [PerRendererData] _MainTex ("Shape", 2D) = "white" {}
        _Rock ("Basalt", 2D) = "white" {}
        _Moss ("Moss", 2D) = "white" {}
        [PerRendererData] _GridOrigin ("Grid Origin", Vector) = (0,0,0,0)
        [PerRendererData] _OneWay ("One Way", Float) = 0
        [PerRendererData] _Highlight ("Editor highlight, strength", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="True" }
        Cull Off ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            Tags { "LightMode"="Universal2D" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            TEXTURE2D(_Rock);
            SAMPLER(sampler_Rock);
            TEXTURE2D(_Moss);
            SAMPLER(sampler_Moss);
            float4 _GridOrigin;
            float _OneWay;
            half4 _Highlight;

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 grid : TEXCOORD1;
                half4 faces : COLOR;
            };

            Varyings Vert(float3 positionOS : POSITION, float2 uv : TEXCOORD0, half4 color : COLOR)
            {
                Varyings output;
                float3 world = TransformObjectToWorld(positionOS);
                output.positionCS = TransformWorldToHClip(world);
                output.grid = world.xy - _GridOrigin.xy;
                output.uv = uv;
                output.faces = color;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 shape = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                if (_OneWay > 0.5)
                {
                    half3 amber = lerp(half3(0.60, 0.23, 0.035), half3(1, 0.84, 0.30), shape.r);
                    return half4(lerp(amber, _Highlight.rgb, _Highlight.a), shape.a * input.faces.a);
                }
                // 카메라 줌과 무관하게 원본 16 PPU 격자에 고정한다.
                float2 p = (floor(input.grid * 16.0) + 0.5) / 16.0;
                half3 rock = SAMPLE_TEXTURE2D(_Rock, sampler_Rock, p / 8.0).rgb * 1.65;
                float y = frac(p.y);
                half3 moss = SAMPLE_TEXTURE2D(_Moss, sampler_Moss, float2(p.x / 10.0, y)).rgb;
                if (input.faces.b > 0.5)
                {
                    // 비정형 조각은 원본 스프라이트의 청록색 외곽선을 보존한다.
                    rock = lerp(rock, half3(0.10, 0.72, 0.51), step(0.15, shape.g - shape.r));
                }
                else
                {
                    // 정사각형 타일 모서리의 투명한 한 픽셀이 연속된 바닥에 틈을 만들지 않게 한다.
                    shape.a = 1;
                    if (input.faces.g > 0.5) rock *= 0.4 + 0.6 * saturate(y * 4);
                    if (input.faces.r > 0.5)
                    {
                        rock = lerp(rock, moss, smoothstep(0.015, 0.085, moss.g));
                        if (y > 0.9375) rock = max(rock, half3(0.53, 0.89, 0.10));
                    }
                }
                return half4(lerp(rock, _Highlight.rgb, _Highlight.a), shape.a * input.faces.a);
            }
            ENDHLSL
        }
    }
}
