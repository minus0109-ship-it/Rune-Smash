// Golden chains that hold time still. A chain runs out from its first link, and bursts link by link.
Shader "RuneSmash/TimeChain" {
    Properties { _Grow("How far it has run",Float)=0 _Burst("Burst",Range(0,1))=0 _Hot("Stored force",Range(0,1))=0 }
    SubShader {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Cull Off
        HLSLINCLUDE
        #pragma target 3.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float _Grow,_Burst,_Hot;
        CBUFFER_END
        // at: middle of the link, how far along it lies. odd: its own chance.
        float3 Placed(float3 p,float4 at,float4 odd){
            float show=saturate((_Grow-at.w)*1.5);
            float3 from=p-at.xyz;
            float3 w=at.xyz+from*show*(1-_Burst*_Burst);
            float t=_Burst*.9;
            w+=(odd.xyz-float3(.5,.3,.5))*9*t*(1-.45*t)+float3(0,-4.9*t*t,0);
            return TransformObjectToWorld(w);
        }
        ENDHLSL
        Pass {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 _SunLight;float _Exposure;
            struct Varyings {float4 clip:SV_POSITION;float3 pos:TEXCOORD0;float3 normal:TEXCOORD1;float along:TEXCOORD2;};
            Varyings vert(float3 p:POSITION,float3 n:NORMAL,float4 at:TEXCOORD0,float4 odd:TEXCOORD1){
                Varyings o;o.pos=Placed(p,at,odd);o.clip=TransformWorldToHClip(o.pos);o.normal=TransformObjectToWorldNormal(n);o.along=at.w;return o;
            }
            half4 frag(Varyings v):SV_Target {
                float3 n=normalize(v.normal),dir=normalize(_WorldSpaceCameraPos-v.pos);
                if(dot(n,dir)<0)n=-n;
                Light sun=GetMainLight();
                float ndv=saturate(dot(n,dir)),rim=pow(1-ndv,2);
                float3 gold=lerp(float3(1,.74,.10),float3(1,.22,.03),_Hot);
                // Light runs along it.
                float run=pow(.5+.5*sin(v.along*1.1-_Time.y*7),6);
                float weak=.92+.08*sin(_Time.y*3);
                float3 col=gold*(1.5+.9*saturate(dot(n,sun.direction))+run*1.6+rim*1.9)*weak;
                col+=pow(saturate(dot(n,normalize(dir+sun.direction))),40)*2.5;
                col=lerp(col,float3(6,5,3),_Burst*(1-_Burst)*2);
                col*=.55;col=saturate((col*(2.51*col+.03))/(col*(2.43*col+.59)+.14));
                return half4(pow(col,1/2.2),1);
            }
            ENDHLSL
        }
        Pass {
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float3 _LightDirection;
            float4 vert(float3 p:POSITION,float3 n:NORMAL,float4 at:TEXCOORD0,float4 odd:TEXCOORD1):SV_POSITION {
                float4 c=TransformWorldToHClip(ApplyShadowBias(Placed(p,at,odd),TransformObjectToWorldNormal(n),_LightDirection));
                #if UNITY_REVERSED_Z
                c.z=min(c.z,UNITY_NEAR_CLIP_VALUE*c.w);
                #else
                c.z=max(c.z,UNITY_NEAR_CLIP_VALUE*c.w);
                #endif
                return c;
            }
            half4 frag():SV_Target {return 0;}
            ENDHLSL
        }
        Pass {
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert(float3 p:POSITION,float4 at:TEXCOORD0,float4 odd:TEXCOORD1):SV_POSITION {return TransformWorldToHClip(Placed(p,at,odd));}
            half4 frag():SV_Target {return 0;}
            ENDHLSL
        }
    }
}
