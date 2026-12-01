Shader "CB/Glass"
{
    // Transparent glass with fresnel edges, a sharp highlight and optional inner glow.
    Properties
    {
        [MainColor] _BaseColor ("Tint", Color) = (0.9,0.95,1,0.25)
        [HDR] _EmissionColor ("Glow", Color) = (0,0,0,0)
        _Fresnel ("Fresnel", Range(0,4)) = 1.2
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial) half4 _BaseColor; half4 _EmissionColor; half _Fresnel; CBUFFER_END
            struct A { float4 pos : POSITION; float3 n : NORMAL; };
            struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; float3 n : TEXCOORD1; };
            V vert(A i) { V o; o.ws = TransformObjectToWorld(i.pos.xyz); o.cs = TransformWorldToHClip(o.ws); o.n = TransformObjectToWorldNormal(i.n); return o; }
            half4 frag(V i) : SV_Target
            {
                float3 n = normalize(i.n);
                float3 v = normalize(GetWorldSpaceViewDir(i.ws));
                Light l = GetMainLight();
                half f = pow(1 - saturate(dot(n, v)), 2.5) * _Fresnel;
                half spec = pow(saturate(dot(n, normalize(l.direction + v))), 120) * 2;
                half3 c = _BaseColor.rgb * (0.4 + f) + spec * l.color + _EmissionColor.rgb;
                half a = saturate(_BaseColor.a + f * 0.6 + spec + max(_EmissionColor.r, max(_EmissionColor.g, _EmissionColor.b)) * 0.3);
                return half4(c, a);
            }
            ENDHLSL
        }
    }
}
