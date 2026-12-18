Shader "FlipFriends/Forest Mechanism"
{
    Properties
    {
        [PerRendererData] _MainTex ("Quad", 2D) = "white" {}
        _Art ("Art", 2D) = "white" {}
        _Region ("Width, height, columns, rows", Vector) = (1,1,32,32)
        _CenterStyle ("Atlas center, flag/rope/player switch/tassel/branch, fringe cleanup", Vector) = (0.5,0.5,0,0)
        _GreenKey ("Green key", Float) = 0
        [PerRendererData] _DropAspect ("Drop block width / height", Float) = 0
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
            TEXTURE2D(_Art);
            SAMPLER(sampler_Art);
            float _DropAspect;
            CBUFFER_START(UnityPerMaterial)
                float4 _Region;
                float4 _CenterStyle;
                half _GreenKey;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            Varyings Vert(float3 positionOS : POSITION, half4 color : COLOR)
            {
                SetUpSpriteInstanceProperties();
                Varyings o;
                o.positionCS = TransformObjectToHClip(positionOS);
                o.uv = positionOS.xy + 0.5;
                // 로프는 한 구간의 길이가 달라도 꼬임 한 칸이 정사각형이 되도록 반복한다.
                if (_CenterStyle.z == 2)
                    o.uv.y *= length(unity_ObjectToWorld._m01_m11_m21) / max(0.001, length(unity_ObjectToWorld._m00_m10_m20));
                o.color = color * unity_SpriteColor;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                if (_CenterStyle.z == 1)
                {
                    // 천 끝만 흔들고 판정 중심의 깃대와 받침은 고정한다.
                    float wave = sin(floor(_Time.y * 12) * 0.52 + i.uv.x * 7);
                    i.uv.y += wave * saturate(0.76 - i.uv.x) * 0.075;
                }
                if (_CenterStyle.z == 2) i.uv.y = frac(i.uv.y);
                if (_CenterStyle.z == 4)
                {
                    // 로프 술은 묶인 윗부분을 고정하고 끝만 흔든다. 로프마다 위상을 달리해 함께 움직이지 않게 한다.
                    float phase = unity_ObjectToWorld._m03 * 1.7;
                    float sway = sin(floor(_Time.y * 8) * 0.45 + phase);
                    float loose = saturate(0.62 - i.uv.y);
                    i.uv.x -= sway * loose * loose * 0.18;
                }
                // 낙하 발판 양끝의 금속 테두리 6도트는 고정하고 가운데 화살표만 반복한다.
                if (_DropAspect > 1)
                {
                    float edge = 6.0 / 32.0;
                    float x = i.uv.x * _DropAspect;
                    float span = _DropAspect - 2 * edge;
                    float count = round(span / (1 - 2 * edge));
                    i.uv.x = x < edge ? x : x >= _DropAspect - edge ? 1 - (_DropAspect - x)
                        : edge + frac((x - edge) * count / span) * (1 - 2 * edge);
                }
                // 원본의 도트 중앙을 읽어 축소 시 색상 키 가장자리의 번짐을 막는다.
                float2 uv = (floor(i.uv * _Region.zw) + 0.5) / _Region.zw;
                half3 art = SAMPLE_TEXTURE2D(_Art, sampler_Art, (uv - 0.5) * _Region.xy + _CenterStyle.xy).rgb;
                half key = _GreenKey > 0.5 ? art.g - max(art.r,art.b) : min(art.r,art.b) - art.g;
                clip(0.4 - key);
                // JPEG 원화의 색상 키 경계에 남은 자홍 번짐을 외곽선 색으로 덮는다. 켠 재질에만 적용한다.
                if (_CenterStyle.w > 0.5 && key > 0.12) art = half3(0.02, 0.15, 0.2);
                if (_CenterStyle.z == 5)
                {
                    // 나뭇가지 양끝은 도트 단위 체크무늬로 사라지며 어두워져 배경 숲에서 뻗어 나온 것처럼 보인다.
                    float2 cell = floor(i.uv * _Region.zw);
                    float edge = saturate(min(i.uv.x, 1 - i.uv.x) / 0.22);
                    float dither = (fmod(cell.x + cell.y, 2) * 2 + fmod(cell.y, 2) + 0.5) / 4;
                    clip(edge - dither * 0.9);
                    art *= lerp(0.4, 1, edge);
                }
                if (_CenterStyle.z == 3 && art.r > art.b)
                    art = art.bgr;
                if (_DropAspect > 0)
                {
                    // 흔들리는 동안 청록색 판도 붉게 물들여 작은 화면에서 경고가 보이게 한다.
                    half3 warning = art.r > art.g ? art * half3(1,0.52,0.32) : art.g * half3(1.5,0.22,0.15);
                    return half4(lerp(art, warning, saturate(1 - i.color.b)), i.color.a);
                }
                return half4(art * i.color.rgb, i.color.a);
            }
            ENDHLSL
        }
    }
}
