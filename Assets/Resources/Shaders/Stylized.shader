Shader "CB/Stylized"
{
    Properties
    {
        [MainColor] _BaseColor ("Color", Color) = (1,1,1,1)
        [MainTexture] _BaseMap ("Texture", 2D) = "white" {}
        [HDR] _EmissionColor ("Emission", Color) = (0,0,0,0)
        _Gloss ("Gloss", Range(0,1)) = 0.3
        _Rim ("Rim", Range(0,1)) = 0.25
        _UseVertexColor ("Use Vertex Color", Float) = 0
        _Cull ("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor; float4 _BaseMap_ST; half4 _EmissionColor; half _Gloss; half _Rim; half _UseVertexColor;
        CBUFFER_END
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            struct A { float4 pos : POSITION; float3 n : NORMAL; half4 col : COLOR; float2 uv : TEXCOORD0; };
            struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; float3 n : TEXCOORD1; half4 col : COLOR; float fog : TEXCOORD2; float2 uv : TEXCOORD3; };
            V vert(A i)
            {
                V o; float3 p = i.pos.xyz; o.uv = TRANSFORM_TEX(i.uv, _BaseMap);
                o.ws = TransformObjectToWorld(p); o.cs = TransformWorldToHClip(o.ws);
                o.n = TransformObjectToWorldNormal(i.n); o.col = i.col; o.fog = ComputeFogFactor(o.cs.z); return o;
            }
            half4 frag(V i) : SV_Target
            {
                float3 n = any(isnan(i.n)) || dot(i.n, i.n) < 1e-8 ? float3(0, 1, 0) : normalize(i.n);
                float3 v = normalize(GetWorldSpaceViewDir(i.ws));
                Light l = GetMainLight(TransformWorldToShadowCoord(i.ws));
                half3 albedo = _BaseColor.rgb * SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * lerp(half3(1,1,1), i.col.rgb, _UseVertexColor);
                half ndl = saturate(dot(n, l.direction) * 0.8 + 0.2);
                half atten = l.shadowAttenuation * l.distanceAttenuation;
                half3 diffuse = albedo * l.color * ndl * atten;
                half3 ambient = albedo * SampleSH(n);
                float3 h = normalize(l.direction + v);
                half spec = pow(saturate(dot(n, h)), lerp(8, 96, _Gloss)) * _Gloss * 0.5 * atten;
                half rim = pow(1 - saturate(dot(n, v)), 3) * _Rim;
                half3 c = diffuse + ambient + spec * l.color + rim * SampleSH(float3(0,1,0)) + _EmissionColor.rgb;
                c = any(isnan(c)) ? albedo * 0.5 : min(c, 8.0);
                return half4(MixFog(c, i.fog), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ColorMask 0 Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            struct A { float4 pos : POSITION; float3 n : NORMAL; };
            float4 vert(A i) : SV_POSITION
            {
                float3 ws = TransformObjectToWorld(i.pos.xyz);
                float4 cs = TransformWorldToHClip(ApplyShadowBias(ws, TransformObjectToWorldNormal(i.n), _LightDirection));
                #if UNITY_REVERSED_Z
                cs.z = min(cs.z, UNITY_NEAR_CLIP_VALUE);
                #else
                cs.z = max(cs.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return cs;
            }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert(float4 pos : POSITION) : SV_POSITION { return TransformObjectToHClip(pos.xyz); }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
