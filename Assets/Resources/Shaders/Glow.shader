Shader "CB/Glow"
{
    // Additive unlit glow. _Shape: 0 plain, 1 soft disc/ring (uv radial), 2 vertical beam fade, 3 soft particle dot.
    Properties
    {
        [HDR] _BaseColor ("Color", Color) = (1,1,1,1)
        _Shape ("Shape", Float) = 0
        _RingWidth ("Ring Width", Float) = 0.15
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Blend SrcAlpha One
        ZWrite Off Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial) half4 _BaseColor; float _Shape; float _RingWidth; CBUFFER_END
            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; half4 col : COLOR; };
            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; half4 col : COLOR; float fog : TEXCOORD1; };
            V vert(A i) { V o; o.cs = TransformObjectToHClip(i.pos.xyz); o.uv = i.uv; o.col = i.col; o.fog = ComputeFogFactor(o.cs.z); return o; }
            half4 frag(V i) : SV_Target
            {
                half a = 1;
                float r = length(i.uv - 0.5) * 2;
                if (_Shape > 0.5 && _Shape < 1.5) a = smoothstep(1, 1 - _RingWidth, r) * (0.25 + 0.75 * smoothstep(1 - _RingWidth * 2.5, 1 - _RingWidth * 0.5, r));
                else if (_Shape > 1.5 && _Shape < 2.5) a = saturate(1 - i.uv.y) * (1 - abs(i.uv.x - 0.5) * 2);
                else if (_Shape > 2.5) a = pow(saturate(1 - r), 2);
                half4 c = _BaseColor * i.col; c.a *= a;
                c.rgb = MixFogColor(c.rgb, 0, i.fog);
                return c;
            }
            ENDHLSL
        }
    }
}
