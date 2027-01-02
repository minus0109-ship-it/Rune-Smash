// A black hole seen through its own pull. Every ray of sight is bent step by step as light is near such a
// mass; where it crosses the disk of glowing matter it gathers light, and where it falls in there is none.
// Lengths inside are in units of the radius nothing returns from.
Shader "RuneSmash/BlackHole" {
    Properties { _Grain("Noise",2D)="gray"{} _Size("Radius",Float)=1 _Axis("Axis of the disk",Vector)=(0,1,0,0) _Show("How far it has opened",Range(0,1))=1 }
    SubShader {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+20" }
        Pass {
            Tags { "LightMode"="UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off ZTest Always Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            TEXTURE2D(_Grain);SAMPLER(sampler_Grain);
            float _Clock;
            CBUFFER_START(UnityPerMaterial)
            float4 _Grain_ST,_Axis;
            float _Size,_Show;
            CBUFFER_END
            static const float Wide=15, In=2.7, Out=8.4;
            struct Varyings {float4 clip:SV_POSITION;float3 pos:TEXCOORD0;};
            Varyings vert(float3 p:POSITION){
                float3 c=TransformObjectToWorld(float3(0,0,0));
                float3 back=normalize(_WorldSpaceCameraPos-c),right=normalize(cross(float3(0,1,0),back)),up=cross(back,right);
                Varyings o;o.pos=c+(right*p.x+up*p.y)*_Size*Wide;o.clip=TransformWorldToHClip(o.pos);return o;
            }
            // Light of the disk at this place on it, and how much it covers.
            float4 Disk(float3 q,float3 u,float3 w){
                float r=length(q);
                if(r<In||r>Out)return 0;
                float turn=atan2(dot(q,w),dot(q,u)),k=(r-In)/(Out-In);
                // The inner rings go round faster, so the streaks wind up; two layers take turns to hide it.
                float spin=5.2/pow(r,1.5),n=0;
                for(int i=0;i<2;i++){
                    float phase=frac(_Clock*.16+i*.5),a=turn-spin*(phase*6.2+i*3.1);
                    float2 uv=float2(r*.13+i*.37,a/6.2832*2);
                    float2 fine=float2(r*.34+i*.2,a/6.2832);
                    n+=(SAMPLE_TEXTURE2D_LOD(_Grain,sampler_Grain,uv,0).g*.5+SAMPLE_TEXTURE2D_LOD(_Grain,sampler_Grain,fine,1).g*.5)*(1-abs(phase*2-1));
                }
                float edge=smoothstep(0,.06,k)*pow(saturate(1-k),1.5);
                float much=edge*smoothstep(.16,.72,n+.34*(1-k));
                float3 hot=lerp(float3(1.0,.96,.93),float3(1.0,.66,.40),smoothstep(.15,1,k));
                return float4(hot*much*lerp(1.7,.75,k),saturate(much*1.4));
            }
            half4 frag(Varyings v):SV_Target {
                float3 c=TransformObjectToWorld(float3(0,0,0));
                float3 d=normalize(v.pos-_WorldSpaceCameraPos),o=(_WorldSpaceCameraPos-c)/_Size;
                float near=-dot(o,d);float3 m=o+d*near;float b=length(m);
                if(b>Wide*.97)discard;
                float3 n=normalize(_Axis.xyz),u=normalize(cross(n,abs(n.y)>.9?float3(1,0,0):float3(0,1,0))),w=cross(n,u);
                float3 p=m-d*sqrt(max(0,Wide*Wide-b*b)),go=d;
                float3 h=cross(p,go);float h2=dot(h,h);
                float3 light=0;float left=1;bool fell=false;
                [loop]for(int i=0;i<110;i++){
                    float r2=dot(p,p),r=sqrt(r2);
                    if(r<1){fell=true;break;}
                    if(r>Wide*1.02&&dot(p,go)>0)break;
                    float dt=clamp(r*.11,.06,1.1);
                    go+=-1.5*h2*p/(r2*r2*r)*dt;
                    float3 to=p+go*dt;
                    float s=dot(p,n),e=dot(to,n);
                    if(s*e<0){
                        float4 disk=Disk(lerp(p,to,s/(s-e)),u,w);
                        light+=left*disk.rgb;left*=1-disk.a*.85;
                        if(left<.02)break;
                    }
                    p=to;
                }
                float cover=fell?1:1-left;
                // The thin ring of light that went round before it got away.
                light+=float3(1,.97,.94)*1.5*exp(-pow((b-2.66)/.07,2));
                // Glare, and around it the day goes dim.
                float off=max(0,b-2.6);
                float glare=exp(-off*.62)*(b>2.6?1:exp(-(2.6-b)*5));
                light+=float3(.50,.66,1)*.34*glare+float3(1,.93,.85)*.12*glare*glare;
                float rim=saturate((Wide*.97-b)/(Wide*.6));
                float dim=.62*rim*rim*(3-2*rim);
                cover=1-(1-cover)*(1-dim);
                // What stands well in front of it hides it.
                float scene=LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(v.clip)),_ZBufferParams);
                float front=saturate((scene-v.clip.w)/(_Size*2)+1.6);
                light=saturate((light*(2.51*light+.03))/(light*(2.43*light+.59)+.14));
                light=pow(light,1/2.2)*saturate(rim*2.2);
                float show=front*smoothstep(0,.25,_Show);
                return half4(light*show,saturate(cover)*show);
            }
            ENDHLSL
        }
    }
}
