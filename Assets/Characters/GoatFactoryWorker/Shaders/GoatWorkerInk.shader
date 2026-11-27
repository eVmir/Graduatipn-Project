Shader "Crew/Goat Worker Ink"
{
    Properties
    {
        _InkColor ("Outline Pigment", Color) = (0.161,0.169,0.169,1)
        _OutlineWidth ("Outline Width in Model Units", Range(0,0.02)) = 0.0047
        [HideInInspector] _WalkPhase ("Walk Phase", Float) = 0
        [HideInInspector] _WalkAmount ("Walk Amount", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "Inverted Hull Ink"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Front ZWrite On
            HLSLPROGRAM
            #pragma vertex InkVertex
            #pragma fragment InkFragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _InkColor;
                float _OutlineWidth;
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
            struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; float4 color:COLOR; };
            float4 InkVertex(Attributes v):SV_POSITION
            {
                return TransformObjectToHClip(WalkPosition(v.positionOS.xyz+normalize(v.normalOS)*_OutlineWidth*v.color.a));
            }
            half4 InkFragment():SV_Target { return _InkColor; }
            ENDHLSL
        }
    }
    FallBack Off
}
