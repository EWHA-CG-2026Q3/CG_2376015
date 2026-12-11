// Final_Toon.shader
// 기말 프로젝트 — ⑤ 조명: 우리가 직접 쓴 툰 셰이더
//
// 수업에서 만든 셰이더들을 한 셰이더로 모음 (S23 과제 5처럼 Pass를 나눠 합침)
//   S20_Toon_Finish        → 확산광을 단계로 끊기 (_ToonSteps)
//   S20_Outline_Finish     → 부풀린 뒷면으로 외곽선 (Pass ②)
//   S20_PhongStep10        → 반사광은 Blinn-Phong (N·H)
//   S20_Rim_Finish         → 윤곽 빛 (_RimColor, _RimPower)
//   S20_Mirror_Finish      → 주변 비치기 (_EnvCube, _Reflectivity, _Roughness)
//   S20_VertexColor_Finish → 정점 색 (연꽃잎 그라데이션)
//   S17·S18 텍스처, S20_Water_Finish → _BaseMap + Tiling/Offset + 시간에 따라 흐르는 UV (_Flow)
//   S16_MyCoal             → 발광 (_EmissionColor, Bloom으로 번짐)
//   S20_Rim_Finish의 UsePass → 그림자 드리우기
//
// 중간 발표 코멘트로 바꾼 것
//   - "명암이 단계로 끊기지 않고 부드러운 그라데이션처럼 보인다" → 2~3단, 마지막 단계가 1(완전히 밝음)이 되게
//   - "우산 아래 토끼 머리가 회색 — 그림자인지 털색인지 모르겠다" → 그림자를 받아 툰 단계에 넣고,
//     어두운 단계는 회색 대신 푸른 보라(_ShadowTint)로 칠함
Shader "CG/Final_Toon"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (0.8, 0.8, 0.8, 1)
        _BaseMap ("Base Map", 2D) = "white" {}                    // S17: 텍스처 칸 (Tiling, Offset은 S18)
        [Enum(Mesh UV,0,Object XZ,1,World XZ,2)] _UVMode ("UV Mode", Float) = 0   // UV가 없는 메시는 위에서 내려다본 위치를 UV로
        _Flow ("Flow", Vector) = (0, 0, 0, 0)                     // S20 Water: 흐르는 방향과 속도 (x, y)
        _Cutoff ("Alpha Cutoff", Range(0, 1)) = 0                 // 텍스처의 투명한 부분 잘라 내기 (나뭇잎 모양)
        _VertexColorAmount ("Vertex Color Amount", Range(0, 1)) = 0   // S20 VertexColor: 1이면 정점 색을 씀
        _ShadowTint ("Shadow Tint (그늘 색 = 표면 색 x 이 색)", Color) = (0.66, 0.68, 0.92, 1)
        _ToonSteps ("Toon Steps", Range(2, 4)) = 3                // S20 Toon: 명암을 몇 단계로 끊을지
        _SpecularColor ("Specular Color", Color) = (1, 1, 1, 1)
        _Shininess ("Shininess", Range(1, 1024)) = 128            // Blinn-Phong: Phong(32)과 비슷한 크기가 되도록 4배 (S20 Step10)
        _SpecStrength ("Specular Strength", Range(0, 1)) = 0.2
        [HDR] _RimColor ("Rim Color", Color) = (0, 0, 0, 1)       // S20 Rim: 윤곽의 색 (검정이면 끔)
        _RimPower ("Rim Power", Range(0.5, 8)) = 3                // 클수록 고리가 얇아짐
        _AddLightStrength ("Point Light Strength", Range(0, 3)) = 1
        [HDR] _EmissionColor ("Emission", Color) = (0, 0, 0, 1)   // S16: 스스로 빛나는 색
        _EnvCube ("Environment Cubemap", Cube) = "" {}            // S20 Mirror: 비칠 주변 (Reflection Probe로 구운 큐브맵)
        _Reflectivity ("Reflectivity", Range(0, 1)) = 0           // 0이면 툰, 1이면 거울
        _Roughness ("Roughness", Range(0, 1)) = 0                  // 0이면 또렷, 클수록 흐릿
        _OutlineColor ("Outline Color", Color) = (0.2, 0.15, 0.15, 1)
        _OutlineWidth ("Outline Width (0 = 끔)", Range(0, 0.05)) = 0.01
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull (Off = 양면)", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }

        // ① 툰 조명
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            // 그림자 받기, Point Light(추가 조명), 안개를 쓰기 위한 표시
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _DBUFFER_MRT1 _DBUFFER_MRT2 _DBUFFER_MRT3   // 데칼(발자국)을 읽기 위한 표시
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DBuffer.hlsl"

            float4 _BaseColor;
            sampler2D _BaseMap;
            float4 _BaseMap_ST;                                  // 재질의 Tiling(xy)과 Offset(zw)
            float _UVMode;
            float4 _Flow;
            float _Cutoff;
            float _VertexColorAmount;
            float4 _ShadowTint;
            float _ToonSteps;
            float4 _SpecularColor;
            float _Shininess;
            float _SpecStrength;
            float4 _RimColor;
            float _RimPower;
            float _AddLightStrength;
            float4 _EmissionColor;
            TEXTURECUBE(_EnvCube);                               // S20 Mirror: 큐브맵 텍스처
            SAMPLER(sampler_EnvCube);
            float _Reflectivity;
            float _Roughness;

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 color      : COLOR;                       // 정점 색 (S20 VertexColor)
                float2 uv         : TEXCOORD0;                   // 메시의 UV0 (S17)
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float4 color      : TEXCOORD2;
                float2 uv         : TEXCOORD3;
                float  fogFactor  : TEXCOORD4;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS   = TransformObjectToWorldNormal(input.normalOS);
                output.color      = input.color;

                // UV 정하기: 메시의 UV / 물체 기준 위치(x, z) / 월드 위치(x, z)
                // 중간에 만든 메시(연잎, 웅덩이)는 UV가 없어서, 위에서 내려다본 위치를 UV로 씀 (S26 UV의 World Space와 같은 생각)
                float2 uv = input.uv;
                if (_UVMode > 1.5)      uv = output.positionWS.xz;
                else if (_UVMode > 0.5) uv = input.positionOS.xz;
                output.uv = uv * _BaseMap_ST.xy + _BaseMap_ST.zw;   // Tiling과 Offset (S18)

                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            // 0~1 밝기를 _ToonSteps 단계로 끊음 (S20 Toon)
            // S20은 floor(d × n) ÷ n 이라 3단계면 0, 0.33, 0.67 → 가장 밝은 단계가 1이 안 됨
            // 여기서는 n단계를 0 ~ 1에 고르게 놓음: 3단계면 0, 0.5, 1
            float ToonStep(float d)
            {
                float n = max(2.0, round(_ToonSteps));
                float band = min(floor(d * n), n - 1.0);
                return band / (n - 1.0);
            }

            float4 frag(Varyings input) : SV_Target
            {
                float3 N = normalize(input.normalWS);
                float3 V = normalize(GetCameraPositionWS() - input.positionWS);   // 카메라가 있는 쪽

                // ── 표면 색: Base Color x 텍스처 x 정점 색 ─────────────
                // S20 Water: 시간에 따라 UV를 밀어 줌. 1을 넘으면 Repeat로 처음부터 다시 읽음 (S18)
                float2 p = input.uv + _Time.y * _Flow.xy;
                float4 tex = tex2D(_BaseMap, p);
                clip(tex.a - _Cutoff);                           // 텍스처가 투명한 곳은 그리지 않음 (나뭇잎 모양)
                float3 albedo = _BaseColor.rgb * tex.rgb * lerp(float3(1, 1, 1), input.color.rgb, _VertexColorAmount);

                // 데칼(젖은 발자국): URP가 DBuffer에 그려 둔 데칼 색을 표면 색에 섞음 (툰 단계 계산 전에)
            #if defined(_DBUFFER)
                half3 dSpec = 0; half3 dN = N; half dMetal = 0; half dOcc = 1; half dSmooth = 0;
                half3 dAlbedo = albedo;
                ApplyDecal(input.positionCS, dAlbedo, dSpec, dN, dMetal, dOcc, dSmooth);
                albedo = dAlbedo;
            #endif

                // ── 주 조명 (해) ───────────────────────────────
                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord);     // 그림자 정보까지 함께 받음
                float3 L = mainLight.direction;                  // 빛이 있는 쪽
                float3 H = normalize(L + V);                     // Blinn-Phong: 빛이 있는 쪽과 카메라가 있는 쪽의 한가운데

                float diffuse = max(0, dot(N, L)) * mainLight.shadowAttenuation;  // 그림자 속이면 0
                float band = ToonStep(diffuse);                                    // 0, 0.5, 1 같은 단계

                // 어두운 단계 = 표면 색 x 그늘 색(푸른 보라), 밝은 단계 = 표면 색 x 햇빛 색
                float3 color = albedo * lerp(_ShadowTint.rgb, mainLight.color, band);

                // 반사광 (Blinn-Phong): 일정 밝기를 넘으면 딱 한 단계로 (툰 스타일의 동그란 하이라이트)
                float specular = pow(max(0, dot(N, H)), _Shininess) * mainLight.shadowAttenuation;
                color += _SpecularColor.rgb * step(0.5, specular) * _SpecStrength * mainLight.color;

                // ── 추가 조명: 창문·초롱의 Point Light ────────────
            #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;              // 조명 반복문(LIGHT_LOOP)이 쓰는 값
                inputData.positionWS = input.positionWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                uint pixelLightCount = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(pixelLightCount)
                    Light light = GetAdditionalLight(lightIndex, input.positionWS);
                    float d = max(0, dot(N, light.direction)) * light.distanceAttenuation * light.shadowAttenuation;
                    color += albedo * light.color * ToonStep(saturate(d)) * _AddLightStrength;
                LIGHT_LOOP_END
            #endif

                // ── 윤곽 빛 (S20 Rim): 윤곽일수록 1. 툰처럼 한 단계로 끊음 ──
                float rim = pow(saturate(1 - dot(N, V)), _RimPower);
                color += _RimColor.rgb * step(0.5, rim);

                // ── 주변 비치기 (S20 Mirror): 시선이 튕겨 나가는 방향의 주변 색을 큐브맵에서 읽음 ──
                float3 viewReflect = reflect(-V, N);
                float3 env = SAMPLE_TEXTURECUBE_LOD(_EnvCube, sampler_EnvCube, viewReflect, _Roughness * 6).rgb;
                color = lerp(color, env, _Reflectivity);

                color += _EmissionColor.rgb;                     // 스스로 빛나는 색 (Bloom으로 번짐)
                color = MixFog(color, input.fogFactor);
                return float4(color, 1);
            }
            ENDHLSL
        }

        // ② 외곽선: 정점을 normal 방향으로 밀어 부풀린 뒷면만 한 가지 색으로 (S20 Outline)
        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "SRPDefaultUnlit" }    // URP가 UniversalForward와 함께 그려 주는 Pass
            Cull Front                                   // 앞면은 그리지 않고 뒷면만 그림

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float4 _OutlineColor;
            float _OutlineWidth;

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float  fogFactor  : TEXCOORD0;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                float3 pushed = input.positionOS + normalize(input.normalOS) * _OutlineWidth;   // normal 방향으로 밀어 부풀림
                output.positionCS = TransformObjectToHClip(pushed);
                // 굵기가 0인 재질(눈, 입처럼 얇은 부품)은 외곽선을 그리지 않음
                if (_OutlineWidth <= 0.00001) output.positionCS = float4(0, 0, 0, 0);
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            float4 frag(Varyings input) : SV_Target
            {
                return float4(MixFog(_OutlineColor.rgb, input.fogFactor), 1);   // 외곽선 색 하나
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/SHADOWCASTER"    // 그림자 드리우기 (S20 Rim, Mirror와 같음)
        UsePass "Universal Render Pipeline/Lit/DEPTHONLY"       // 깊이 (안개, SSAO가 씀)
        UsePass "Universal Render Pipeline/Lit/DEPTHNORMALS"    // 깊이 + normal (SSAO가 씀)
    }
}
