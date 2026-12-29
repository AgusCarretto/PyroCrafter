// Three colours chosen by hand, because Unity's procedural sky turns green when the sun is low.
Shader "PyroCrafter/Gradient Sky"
{
    Properties
    {
        _Top ("Top", Color) = (0.2, 0.45, 0.85, 1)
        _Horizon ("Horizon", Color) = (0.75, 0.86, 0.95, 1)
        _Ground ("Below the horizon", Color) = (0.6, 0.66, 0.7, 1)
        _Stars ("Stars", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Top;
                half4 _Horizon;
                half4 _Ground;
                half _Stars;
            CBUFFER_END

            struct Attributes
            {
                float4 position : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                float3 direction : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.position = TransformObjectToHClip(input.position.xyz);
                output.direction = input.position.xyz;
                return output;
            }

            float3 Hash(float3 cell)
            {
                cell = frac(cell * float3(0.1031, 0.1030, 0.0973));
                cell += dot(cell, cell.yxz + 33.33);
                return frac((cell.xxy + cell.yxx) * cell.zyx);
            }

            // At most one star per cell of a grid that surrounds the player.
            half StarAt(float3 direction)
            {
                float3 position = direction * 60.0;
                float3 cell = floor(position);
                float3 random = Hash(cell);
                float3 star = normalize(cell + 0.25 + random * 0.5) * 60.0;
                half size = lerp(0.06, 0.13, random.z);
                half shine = 1.0 - smoothstep(size * 0.3, size, distance(position, star));
                return shine * step(0.86, random.x) * lerp(0.35, 1.0, random.y);
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float3 direction = normalize(input.direction);
                half height = saturate(direction.y);
                half3 color = lerp(_Horizon.rgb, _Top.rgb, 1.0 - pow(1.0 - height, 3.0));

                // One light plays the sun and the moon, so its colour already tells them apart.
                Light light = GetMainLight();
                half facing = saturate(dot(direction, light.direction));
                half3 shine = light.color;
                color += shine * (pow(facing, 12.0) * 0.07 + pow(facing, 160.0) * 0.16);
                color += shine * smoothstep(0.99935, 0.99965, facing) * 5.0;

                color += StarAt(direction) * _Stars * smoothstep(0.03, 0.3, direction.y);
                color = lerp(color, _Ground.rgb, smoothstep(0.0, 0.03, -direction.y));
                return half4(color, 1.0);
            }
            ENDHLSL
        }
    }
}
