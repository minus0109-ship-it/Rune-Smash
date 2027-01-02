// A burning rock: dark fused crust, and heat that shows in the cracks, on the side that meets the air
// and on broken faces. Lit and developed like the rest of a photographic board.
Shader "RuneSmash/PhotoMeteor" {
    Properties { _Grain("Noise",2D)="gray"{} _Heat("Heat",Float)=1 _Size("Radius",Float)=1 _Way("Way it flies",Vector)=(0,0,0,0) }
    SubShader {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Cull Off
        HLSLINCLUDE
        #pragma target 3.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float4 _Grain_ST,_Way;
        float _Heat,_Size;
        CBUFFER_END
        ENDHLSL
        Pass {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            TEXTURE2D(_Grain);SAMPLER(sampler_Grain);
            float4 _SunLight,_SkyLight;float _Exposure;
            struct Varyings {float4 clip:SV_POSITION;float3 pos:TEXCOORD0;float4 rock:TEXCOORD1;float3 normal:TEXCOORD2;float3 form:TEXCOORD3;};
            Varyings vert(float3 p:POSITION,float3 n:NORMAL,float4 rock:TEXCOORD0){
                Varyings o;o.pos=TransformObjectToWorld(p);o.clip=TransformWorldToHClip(o.pos);o.rock=rock;
                o.normal=TransformObjectToWorldNormal(n);o.form=n;return o;
            }
            float4 Tri(float3 p,float3 w){
                return SAMPLE_TEXTURE2D(_Grain,sampler_Grain,p.zy)*w.x+SAMPLE_TEXTURE2D(_Grain,sampler_Grain,p.xz)*w.y+SAMPLE_TEXTURE2D(_Grain,sampler_Grain,p.xy)*w.z;
            }
            half4 frag(Varyings v,bool front:SV_IsFrontFace):SV_Target {
                float3 n=normalize(v.normal),m=v.rock.xyz/_Size,w=pow(abs(normalize(v.form)),4);w/=w.x+w.y+w.z;
                if(!front)n=-n;
                float4 a=Tri(m*.42,w),b=Tri(m*1.5+.37,w);
                float h=a.g*.4+a.b*.3+b.g*.2+b.b*.1;
                // Lean of the height field, taken from the screen.
                float3 dx=ddx(v.pos),dy=ddy(v.pos),r1=cross(dy,n),r2=cross(n,dx);float det=dot(dx,r1);
                float3 g=(ddx(h)*r1+ddy(h)*r2)*sign(det)/max(abs(det),1e-9);
                float3 k=normalize(n-g*_Size*.55);
                float3 dir=normalize(_WorldSpaceCameraPos-v.pos);
                Light sun=GetMainLight(TransformWorldToShadowCoord(v.pos));
                float lit=lerp(sun.shadowAttenuation,1,GetMainLightShadowFade(v.pos));
                float inside=v.rock.w;
                float3 tone=lerp(float3(.052,.047,.044),float3(.11,.085,.068),inside)*(.55+.9*h);
                tone=lerp(tone,float3(.15,.12,.10),smoothstep(.56,.72,a.r)*.5*(1-inside));
                float3 col=tone*(_SunLight.rgb*saturate(dot(k,sun.direction))*lit+_SkyLight.rgb*(.55+.45*k.y)+_SunLight.rgb*.06);
                float3 half_=normalize(sun.direction+dir);
                col+=_SunLight.rgb*lit*pow(saturate(dot(k,half_)),26)*.10*(1-inside);
                // Veins: where the noise crosses its middle the crust is thin.
                float vein=1-smoothstep(.0,.085,abs(a.g-.5+(b.b-.5)*.22));
                float2 air=float2(saturate(dot(n,_Way.xyz)),0);
                float glow=_Heat*(inside*lerp(smoothstep(.38,.74,a.g*.55+b.g*.45)*1.15,.5+.5*h,saturate(_Heat*2.6-1.6))+(1-inside)*(vein*.52+air.x*air.x*(.34+.5*b.g)));
                glow=saturate(glow-.05);
                col+=float3(8.5,3.0*glow,.8*glow*glow)*glow*glow;
                col=max(0,col*_Exposure);
                col=saturate((col*(2.51*col+.03))/(col*(2.43*col+.59)+.14));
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
            float4 vert(float3 p:POSITION,float3 n:NORMAL):SV_POSITION {
                float4 c=TransformWorldToHClip(ApplyShadowBias(TransformObjectToWorld(p),TransformObjectToWorldNormal(n),_LightDirection));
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
            float4 vert(float3 p:POSITION):SV_POSITION {return TransformObjectToHClip(p);}
            half4 frag():SV_Target {return 0;}
            ENDHLSL
        }
    }
}
