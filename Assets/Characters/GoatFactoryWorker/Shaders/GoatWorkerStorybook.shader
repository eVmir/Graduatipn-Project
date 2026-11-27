Shader "Crew/Goat Worker Storybook"
{
    Properties
    {
        _BaseColor ("Paint Color", Color) = (0.72,0.58,0.31,1)
        _ShadowColor ("Second Paint Tone", Color) = (0.51,0.42,0.26,1)
        _PaintLightDirection ("Illustration Light Direction", Vector) = (-0.55,0.85,-0.70,0)
        _LitThreshold ("Two Tone Threshold", Range(-1,1)) = 0.10
        [HideInInspector] _WalkPhase ("Walk Phase", Float) = 0
        [HideInInspector] _WalkAmount ("Walk Amount", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor;
            float4 _ShadowColor;
            float4 _PaintLightDirection;
            float _LitThreshold;
            float _WalkPhase;
            float _WalkAmount;
        CBUFFER_END
        float3 WalkPosition(float3 position)
        {
            float side = clamp(position.x / 0.065, -1.0, 1.0);
            float belowHip = saturate((1.02 - position.y) / 0.68);
            float weight = belowHip * belowHip * (3.0 - 2.0 * belowHip);
            float step = sin(_WalkPhase) * side;
            position.z += step * _WalkAmount * (1.02 - position.y) * weight;
            position.y += max(0.0, step) * _WalkAmount * 0.22 * weight;
            return position;
        }
        ENDHLSL
        Pass
        {
            Name "Two Tone Paint"
            Tags { "LightMode"="UniversalForward" }
            Cull Back ZWrite On
            HLSLPROGRAM
            #pragma vertex PaintVertex
            #pragma fragment PaintFragment
            struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; };
            struct Varyings { float4 positionCS:SV_POSITION; float3 normalWS:TEXCOORD0; };
            Varyings PaintVertex(Attributes v)
            {
                Varyings o;
                o.positionCS=TransformObjectToHClip(WalkPosition(v.positionOS.xyz));
                o.normalWS=TransformObjectToWorldNormal(v.normalOS);
                return o;
            }
            half4 PaintFragment(Varyings i):SV_Target
            {
                half light=dot(normalize(i.normalWS),normalize(_PaintLightDirection.xyz));
                return half4(lerp(_ShadowColor.rgb,_BaseColor.rgb,step(_LitThreshold,light)),1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull Back
            HLSLPROGRAM
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R Cull Back
            HLSLPROGRAM
            #pragma vertex DepthVertex
            #pragma fragment DepthFragment
            float4 DepthVertex(float4 positionOS:POSITION):SV_POSITION { return TransformObjectToHClip(WalkPosition(positionOS.xyz)); }
            half4 DepthFragment():SV_Target { return 0; }
            ENDHLSL
        }
    }
    FallBack Off
}
