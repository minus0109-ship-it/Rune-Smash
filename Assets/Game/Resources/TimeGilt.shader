// The gold that lies on a building while time stands still for it. When one of those
// chained together is struck, bright cracks show on the others where the blow will reach them.
Shader "RuneSmash/TimeGilt" {
    Properties { _Grain("Noise",2D)="gray"{} _Grow("Risen",Float)=1 _Hot("Stored force",Range(0,1))=0 _Span("Height",Float)=10 }
    SubShader {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-10" }
        Pass {
            Tags { "LightMode"="UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off ZTest LEqual Cull Back
            Offset -1,-1
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_Grain);SAMPLER(sampler_Grain);
            CBUFFER_START(UnityPerMaterial)
            float4 _Grain_ST;float _Grow,_Hot,_Span;
            CBUFFER_END
            float4 _Blows[16];float _BlowCount;
            struct Varyings {float4 clip:SV_POSITION;float3 pos:TEXCOORD0;float3 normal:TEXCOORD1;};
            Varyings vert(float3 p:POSITION,float3 n:NORMAL){
                Varyings o;o.pos=TransformObjectToWorld(p);o.clip=TransformWorldToHClip(o.pos);o.normal=TransformObjectToWorldNormal(n);return o;
            }
            float4 Tri(float3 p,float3 w){
                return SAMPLE_TEXTURE2D(_Grain,sampler_Grain,p.zy)*w.x+SAMPLE_TEXTURE2D(_Grain,sampler_Grain,p.xz)*w.y+SAMPLE_TEXTURE2D(_Grain,sampler_Grain,p.xy)*w.z;
            }
            half4 frag(Varyings v):SV_Target {
                float3 n=normalize(v.normal),dir=normalize(_WorldSpaceCameraPos-v.pos),w=pow(abs(n),4);w/=w.x+w.y+w.z;
                float top=_Grow*_Span*1.15-v.pos.y;
                if(top<0)discard;
                float4 a=Tri(v.pos*.055,w),b=Tri(v.pos*.21+_Time.y*.01,w);
                float rim=pow(1-saturate(dot(n,dir)),2.2);
                float weak=.92+.08*sin(_Time.y*3);
                // A slow ripple of light climbs it, broken up by the noise.
                float wave=pow(.5+.5*sin(v.pos.y*6.2832/(_Span*.34)-_Time.y*1.7+a.g*5),10);
                float edge=exp(-top*5/_Span*4)*step(_Grow,1.3);
                float3 gold=lerp(float3(1,.80,.22),float3(1,.36,.08),_Hot);
                float much=(.27+.34*rim+.25*wave)*weak+edge*.7;
                float cover=.30*weak+.15*rim;
                float3 col=gold*much;
                // Cracks round each blow.
                float crack=0,near=0;
                for(int i=0;i<(int)_BlowCount;i++){
                    float d=distance(v.pos,_Blows[i].xyz)/max(.1,_Blows[i].w);
                    near=max(near,saturate(1.15-d));
                }
                [branch]if(near>0){
                    float line1=abs(a.b-.5+(b.b-.5)*.3),line2=abs(b.g-.5);
                    crack=(1-smoothstep(.0,.035+.05*near,line1))+.6*(1-smoothstep(0,.04,line2));
                    crack=saturate(crack)*smoothstep(0,.45,near)*(.8+.2*sin(_Time.y*8));
                    col+=float3(1,.86,.55)*crack+gold*near*near*.28;
                }
                return half4(saturate(col),saturate(cover+crack*.5));
            }
            ENDHLSL
        }
    }
}
