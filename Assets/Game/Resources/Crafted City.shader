Shader "RuneSmash/Crafted City" {
    SubShader {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        HLSLINCLUDE
        #pragma target 3.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        ENDHLSL
        Pass {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            struct Varyings {
                float4 clip:SV_POSITION;
                float3 pos:TEXCOORD0;
                float4 stock:TEXCOORD1;
                half3 normal:TEXCOORD2;
                half3 turn:TEXCOORD3;   // normal in the model, which the pattern follows
                half3 dye:COLOR;
            };
            Varyings vert(float3 p:POSITION,float3 n:NORMAL,float4 stock:TEXCOORD0,half4 dye:COLOR){
                Varyings o;
                o.pos=TransformObjectToWorld(p);
                o.clip=TransformWorldToHClip(o.pos);
                o.normal=TransformObjectToWorldNormal(n);
                o.stock=stock;o.turn=n;
                #ifdef UNITY_COLORSPACE_GAMMA
                o.dye=dye.rgb;
                #else
                o.dye=SRGBToLinear(dye.rgb);
                #endif
                return o;
            }
            float rnd(float2 x){
                float3 p=frac(x.xyx*.1031);p+=dot(p,p.yzx+33.33);
                return frac((p.x+p.y)*p.z);
            }
            float mottle(float2 x){
                float2 i=floor(x),f=frac(x);f=f*f*(3-2*f);
                return lerp(lerp(rnd(i),rnd(i+float2(1,0)),f.x),lerp(rnd(i+float2(0,1)),rnd(i+1),f.x),f.y);
            }
            half4 frag(Varyings v):SV_Target {
                float3 n=normalize(v.normal),dir=GetWorldSpaceNormalizeViewDir(v.pos),p=v.stock.xyz;
                int kind=(int)(v.stock.w+.5);
                bool level=abs(n.y)>.8;
                float2 uv=level?p.xz:abs(n.z)>abs(n.x)?p.xy:p.zy;
                float3 m=v.turn;
                uv=abs(m.y)>.8?p.xz:abs(m.z)>abs(m.x)?p.xy:p.zy;
                float3 paint=v.dye;
                float shine=.04;
                float cloud=mottle(v.pos.xz*.9+v.pos.y*.7)-.5,fine=mottle(v.pos.xz*5+v.pos.y*4)-.5;
                if(kind==1)paint*=1+cloud*.12+fine*.07;
                else if(kind==2||kind==8){
                    float2 b=uv*(kind==2?float2(1.9,3.6):float2(1.1,1.1));
                    float aa=max(fwidth(b.x),fwidth(b.y));
                    b.x+=frac(floor(b.y)*.5);
                    float2 e=min(frac(b),1-frac(b));
                    float near=1-smoothstep(.25,.7,aa);
                    float joint=1-smoothstep(.03,.07+aa,min(e.x*.6,e.y));
                    float depth=kind==2?.24:.09;
                    paint*=1+near*((rnd(floor(b))-.5)*depth*.8-joint*depth)+cloud*.13+fine*.05;
                }else if(kind==4){
                    bool side=abs(v.turn.x)>abs(v.turn.z);
                    float2 b=float2(side?p.z:p.x,level?(side?p.x:p.z):p.y*1.6)*float2(4.2,3.4);
                    float aa=max(fwidth(b.x),fwidth(b.y)),near=1-smoothstep(.25,.75,aa);
                    b.x+=frac(floor(b.y)*.5);
                    float2 c=frac(b);
                    paint*=1+near*((rnd(floor(b))-.5)*.3-.32*smoothstep(.72,1,abs(c.x*2-1))-.2*(1-smoothstep(0,.22,c.y)))+cloud*.2;
                    shine=.1;
                }else if(kind==3)paint*=.94+.2*mottle(uv*float2(1.5,9))+cloud*.1;
                else if(kind==5)paint*=.92+cloud*.42+fine*.3;
                else if(kind==6)paint*=1+cloud*.16+fine*.14;
                else if(kind==7)paint*=.9+(mottle(v.pos.xz*3.4+v.pos.y*3.1)-.5)*.55+.16*n.y;
                else if(kind==9){
                    float2 w=v.pos.xz;
                    float wave=mottle(w*float2(.55,1.5)+_Time.y*float2(.12,.2))*.6+mottle(w*float2(2.1,4.6)-_Time.y*.3)*.4;
                    paint*=.82+wave*.36;
                    paint+=float3(.3,.36,.36)*smoothstep(.71,.84,wave);
                    shine=.4;
                }else if(kind==10){
                    float3 r=reflect(-dir,n);
                    paint=lerp(paint,float3(.62,.78,.9),saturate(.12+.5*pow(1-saturate(dot(n,dir)),2)+.16*r.y));
                    shine=.9;
                }else if(kind==11)shine=.5;
                Light sun=GetMainLight(TransformWorldToShadowCoord(v.pos));
                float lit=sun.shadowAttenuation,ndl=saturate(dot(n,sun.direction));
                if(kind==12)ndl=max(ndl,.55);   // sails and awnings let light through
                float3 fill=lerp(float3(.44,.39,.345),float3(.53,.56,.61),n.y*.5+.5);
                float3 col=paint*(fill+ndl*lit*float3(1,.91,.78)*.7);
                col+=float3(1,.93,.78)*pow(saturate(dot(n,normalize(sun.direction+dir))),26)*shine*lit;
                float depth=-TransformWorldToView(v.pos).z;
                float mist=saturate(depth*unity_FogParams.z+unity_FogParams.w);
                return half4(lerp(unity_FogColor.rgb,col,mist),1);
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
