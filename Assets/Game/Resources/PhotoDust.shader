// Dust and smoke of a photographic board: soft spots that fly, slow down, swell and thin out from a
// clock. Lit by the same sun and sky as the street. Drawn over the finished photograph, so it
// repeats the blur of the lens by losing detail where the lens is out of focus.
Shader "RuneSmash/PhotoDust" {
    Properties { _Grain("Noise",2D)="gray"{} }
    SubShader {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass {
            Tags { "LightMode"="UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off ZTest LEqual Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            TEXTURE2D(_Grain);SAMPLER(sampler_Grain);
            float _Clock,_Exposure,_Metre;
            float4 _SunLight,_SkyLight,_LensPlane,_LensTarget;
            struct Varyings {
                float4 clip:SV_POSITION;
                float2 at:TEXCOORD0;
                float3 pos:TEXCOORD1;
                float4 look:TEXCOORD2;    // seed, heat left, cover, size
                float3 light:TEXCOORD3;   // share of sun at three depths of the spot
                float age:TEXCOORD4;
                half4 tone:COLOR;
            };
            Varyings vert(float3 corner:POSITION,float4 centre:TEXCOORD0,float4 go:TEXCOORD1,float4 grow:TEXCOORD2,float4 look:TEXCOORD3,half4 tone:COLOR){
                Varyings o=(Varyings)0;
                float t=_Clock-centre.w,age=t/go.w;
                o.at=corner.xy;o.tone=tone;o.age=age;
                if(t<0||age>=1){o.clip=float4(0,0,-9,1);return o;}
                float slow=(1-exp(-grow.w*t))/grow.w;
                float3 p=centre.xyz+go.xyz*slow+float3(.10,grow.z,.05)*t;
                float size=lerp(grow.x,grow.y,1-exp(-2.6*t/sqrt(go.w)))*(1+.25*age);
                p.y=max(p.y,size*.18);
                float3 right=UNITY_MATRIX_V[0].xyz,up=UNITY_MATRIX_V[1].xyz;
                o.pos=p+(right*corner.x+up*corner.y)*size;
                o.clip=TransformWorldToHClip(o.pos);
                // In quickly, out slowly; thinner as it swells.
                float cover=look.z*smoothstep(0,.05,t)*pow(saturate(1-age),1.15);
                o.look=float4(look.x,look.y*exp(-t*4.2),cover,size);
                Light sun=GetMainLight();
                #if defined(_MAIN_LIGHT_SHADOWS)||defined(_MAIN_LIGHT_SHADOWS_CASCADE)
                for(int i=0;i<3;i++){
                    float3 q=p+up*size*(i-1)*.55;
                    o.light[i]=lerp(MainLightRealtimeShadow(TransformWorldToShadowCoord(q)),1,GetMainLightShadowFade(q));
                }
                #else
                o.light=1;
                #endif
                return o;
            }
            float3 Lin(float3 c){return c*c*(.25+.75*c);}
            half4 frag(Varyings v):SV_Target {
                float2 q=v.at;float r=dot(q,q);
                if(r>1)discard;
                float away=abs(dot(v.pos.xz,_LensPlane.xy)-_LensPlane.z);
                float soft=saturate((away-_LensTarget.w)/max(.01,_LensPlane.w));
                float turn=v.look.x*6.28+v.age*(v.look.x-.5)*1.6,s,c;sincos(turn,s,c);
                float2 uv=float2(q.x*c-q.y*s,q.x*s+q.y*c)*.34+v.look.x*float2(7.3,3.1);
                float churn=v.age*.12;
                float4 a=SAMPLE_TEXTURE2D(_Grain,sampler_Grain,uv+float2(churn,-churn)),b=SAMPLE_TEXTURE2D(_Grain,sampler_Grain,uv*.53-churn+.4);
                float n=a.r*.25+a.g*.34+b.g*.26+a.b*.15*(1-soft);
                float lump=lerp(n,.5,soft*.5);
                // Billows: the noise eats into the rim more than the middle, more so with age.
                float body=1-r;
                float cover=smoothstep(0,.55+.3*soft,body*1.25+(lump-.5)*(1.5+v.age)-.28-v.age*.18)*v.look.z;
                // Fades out against whatever it touches.
                float scene=LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(v.clip)),_ZBufferParams),mine=v.clip.w;
                cover*=saturate((scene-mine)/(v.look.w*.45)+.04);
                if(cover<.004)discard;
                float3 right=UNITY_MATRIX_V[0].xyz,up=UNITY_MATRIX_V[1].xyz,back=UNITY_MATRIX_V[2].xyz;
                float2 bump=q+(float2(a.g,b.b)-.5)*1.1*(1-.5*soft);
                float3 normal=normalize(right*bump.x+up*bump.y+back*sqrt(max(.08,1-dot(bump,bump))));
                Light sun=GetMainLight();
                float h=q.y*.5+.5,lit=h<.5?lerp(v.light.x,v.light.y,h*2):lerp(v.light.y,v.light.z,h*2-1);
                float wrap=saturate(dot(normal,sun.direction)*.62+.38);
                float3 tone=Lin(v.tone.rgb);
                float3 col=tone*(_SunLight.rgb*wrap*lit*.85+_SkyLight.rgb*(.5+.3*normal.y)+_SunLight.rgb*.07);
                // Fire, white to red as it cools, seen through gaps in the soot.
                float heat=saturate(v.look.y*(1.25-r*.6)*(.5+lump)*1.3-.16);
                col+=float3(9,3.1*heat,.9*heat*heat)*heat*heat;
                col*=_Exposure;
                col=saturate((col*(2.51*col+.03))/(col*(2.43*col+.59)+.14));
                col=pow(col,1/2.2);
                return half4(col*cover,cover);
            }
            ENDHLSL
        }
    }
}
