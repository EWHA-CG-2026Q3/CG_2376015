// Final_HalfLambert.shader
// 기말 프로젝트 — ⑤ 조명 2: 비에 젖은 돌 셰이더 (Half Lambert + Normal Map + Occlusion Map)
//
// 툰 셰이더(⑤ 조명 1)는 밝기를 2~3단계로 "끊었다"면, 이 셰이더는 밝기를 "부드럽게 감쌈"
// 수업 셰이더에서 바꾸거나 더한 계산
//   1) 확산광: Phong의 max(0, N·L) 대신 Half Lambert
//        half = N·L × 0.5 + 0.5  (−1~1 → 0~1),  diffuse = half²
//      빛 반대쪽도 0이 되지 않아, 비 오는 흐린 저녁에 돌계단의 어두운 면이 새까맣게 꺼지지 않음
//   2) 밝은 면과 어두운 면에 다른 색: 어두운 면은 비 오는 하늘색(_DarkColor), 밝은 면은 빛의 색
//   3) Normal Map: 탄젠트 공간(T, B, N)으로 픽셀마다 normal을 돌로 울퉁불퉁하게 바꾼 뒤 위 계산에 씀
//   4) Occlusion Map: 돌 틈(오목한 곳)은 빛과 주변광을 덜 받음
//   5) 젖은 반사광(Blinn-Phong): _Wetness가 클수록 하이라이트가 작고 또렷 (비에 젖은 돌의 반짝임)
//   6) 창문·초롱 Point Light도 Half Lambert로 받음, 데칼(발자국)이 표면 색에 섞임
Shader "CG/Final_HalfLambert"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        _BaseMap ("Base Map", 2D) = "white" {}
        [Normal] _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Strength", Range(0, 2)) = 1
        _OcclusionMap ("Occlusion Map", 2D) = "white" {}
        _OcclusionStrength ("Occlusion Strength", Range(0, 1)) = 1
        _DarkColor ("Dark Side Color (어두운 면 색)", Color) = (0.42, 0.47, 0.62, 1)
        _Wetness ("Wetness (젖은 정도)", Range(0, 1)) = 0.6
        _SpecStrength ("Specular Strength", Range(0, 1)) = 0.35
        _AmbientStrength ("Ambient Strength", Range(0, 1)) = 0.35
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _DBUFFER_MRT1 _DBUFFER_MRT2 _DBUFFER_MRT3
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DBuffer.hlsl"

            float4 _BaseColor;
            sampler2D _BaseMap;
            float4 _BaseMap_ST;
            sampler2D _BumpMap;
            float _BumpScale;
            sampler2D _OcclusionMap;
            float _OcclusionStrength;
            float4 _DarkColor;
            float _Wetness;
            float _SpecStrength;
            float _AmbientStrength;

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;                     // 메시의 탄젠트 (RecalculateTangents로 만든 값)
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float4 tangentWS  : TEXCOORD2;                   // xyz = 탄젠트, w = 바이탄젠트 방향 부호
                float2 uv         : TEXCOORD3;
                float  fogFactor  : TEXCOORD4;
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS   = TransformObjectToWorldNormal(input.normalOS);
                o.tangentWS  = float4(TransformObjectToWorldDir(input.tangentOS.xyz), input.tangentOS.w * GetOddNegativeScale());
                o.uv         = input.uv * _BaseMap_ST.xy + _BaseMap_ST.zw;
                o.fogFactor  = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            // Half Lambert: N·L을 0~1로 옮긴 뒤 제곱 → 빛 반대쪽도 부드럽게 어두워짐
            float HalfLambert(float3 N, float3 L)
            {
                float h = dot(N, L) * 0.5 + 0.5;
                return h * h;
            }

            float4 frag(Varyings input) : SV_Target
            {
                // ── Normal Map: 탄젠트 공간 → 월드 공간 ──
                float3 n  = normalize(input.normalWS);
                float3 t  = normalize(input.tangentWS.xyz);
                float3 b  = cross(n, t) * input.tangentWS.w;
                float3 nTS = UnpackNormalScale(tex2D(_BumpMap, input.uv), _BumpScale);
                float3 N  = normalize(nTS.x * t + nTS.y * b + nTS.z * n);
                float3 V  = normalize(GetCameraPositionWS() - input.positionWS);

                float3 albedo = _BaseColor.rgb * tex2D(_BaseMap, input.uv).rgb;
                float  ao = lerp(1.0, tex2D(_OcclusionMap, input.uv).g, _OcclusionStrength);

                // 데칼(발자국): DBuffer에 그려진 색을 표면 색에 섞음
            #if defined(_DBUFFER)
                half3 dSpec = 0; half3 dN = N; half dMetal = 0; half dOcc = 1; half dSmooth = 0;
                half3 dAlbedo = albedo;
                ApplyDecal(input.positionCS, dAlbedo, dSpec, dN, dMetal, dOcc, dSmooth);
                albedo = dAlbedo;
            #endif

                // ── 주 조명 ──
                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                float3 L = mainLight.direction;
                float shadow = lerp(0.35, 1.0, mainLight.shadowAttenuation);       // 그림자 속도 완전히 꺼지지 않게
                float diffuse = HalfLambert(N, L) * shadow * ao;

                // 어두운 면 = 표면 색 × 비 오는 하늘색, 밝은 면 = 표면 색 × 빛의 색
                float3 color = albedo * lerp(_DarkColor.rgb, mainLight.color, diffuse);

                // 주변광 (Light Probe/하늘), 돌 틈은 덜 받음
                color += albedo * SampleSH(N) * _AmbientStrength * ao;

                // 젖은 반사광 (Blinn-Phong): 젖을수록 지수가 커져 작고 또렷한 하이라이트
                float3 H = normalize(L + V);
                float shininess = lerp(16.0, 256.0, _Wetness);
                float spec = pow(max(0, dot(N, H)), shininess) * mainLight.shadowAttenuation;
                color += mainLight.color * spec * _SpecStrength * _Wetness * ao;

                // ── 추가 조명: 창문·초롱 Point Light도 Half Lambert로 ──
            #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                uint pixelLightCount = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(pixelLightCount)
                    Light light = GetAdditionalLight(lightIndex, input.positionWS);
                    float atten = light.distanceAttenuation * light.shadowAttenuation;
                    color += albedo * light.color * HalfLambert(N, light.direction) * atten * ao;
                    float3 h2 = normalize(light.direction + V);
                    color += light.color * pow(max(0, dot(N, h2)), shininess) * atten * _SpecStrength * _Wetness;
                LIGHT_LOOP_END
            #endif

                color = MixFog(color, input.fogFactor);
                return float4(color, 1);
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/SHADOWCASTER"
        UsePass "Universal Render Pipeline/Lit/DEPTHONLY"
        UsePass "Universal Render Pipeline/Lit/DEPTHNORMALS"
    }
}
