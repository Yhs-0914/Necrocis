Shader "Hidden/Necrocis/ParasiticBombRipple"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D_X(_SceneCopy);
            TEXTURE2D(_PoseTexture);
            float4 _PoseUV;
            // Effect radius, normalized front radius, displacement strength, opacity.
            float4 _Wave;

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 plane : TEXCOORD0;
                float liftUV : TEXCOORD1;
            };

            Varyings Vert(uint id : SV_VertexID)
            {
                const float2 vertices[6] = {
                    float2(-1,-1), float2(1,-1), float2(1,1),
                    float2(-1,-1), float2(1,1), float2(-1,1)
                };
                Varyings o;
                o.plane = vertices[id];
                o.positionCS = TransformObjectToHClip(float3(o.plane * _Wave.x, 0));
                o.liftUV = abs(UNITY_MATRIX_P._m11) * _Wave.x * (2.5 / 205.0) / o.positionCS.w;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 uv = i.positionCS.xy / _ScaledScreenParams.xy;
                // Plane +Y is up the field. Derive the texture direction from the rasterized
                // plane, since URP can flip the intermediate target independently of the GPU API.
                float upUV = sign(ddy(uv.y) * ddy(i.plane.y));
                float distanceBehindFront = _Wave.y - length(i.plane);
                float shift = -upUV * i.liftUV * _Wave.z;
                float2 poseUV = i.plane * _PoseUV.xy + _PoseUV.zw;
                float2 sourcePoseUV = poseUV + ddy(poseUV) * (shift / ddy(uv.y));
                clip(min(distanceBehindFront, 14.0 / 205.0 - distanceBehindFront));
                // The membrane is drawn on top of the lifted ground in the authored animation.
                // Keep both its own pixels and their displaced copies out of this background pass.
                half coverage = max(SAMPLE_TEXTURE2D(_PoseTexture, sampler_PointClamp, poseUV).a,
                                    SAMPLE_TEXTURE2D(_PoseTexture, sampler_PointClamp, sourcePoseUV).a);
                clip(.05 - coverage);
                uv.y += shift;
                return half4(SAMPLE_TEXTURE2D_X(_SceneCopy, sampler_LinearClamp, saturate(uv)).rgb, _Wave.w);
            }
            ENDHLSL
        }
    }
}
