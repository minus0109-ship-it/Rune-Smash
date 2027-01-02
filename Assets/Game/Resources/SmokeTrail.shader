// A streak of smoke left along a path that is known from the start. Every place on it has the moment it
// is laid; from then on it swells, drifts and thins out from a clock, so nothing is moved per frame.
Shader "RuneSmash/SmokeTrail" {
    Properties { _Grain("Noise",2D)="gray"{} _End("Laid up to",Float)=1000000 _Tone("Smoke",Color)=(1,1,1,1) _Form("Thin, wide, life, heat",Vector)=(.1,.5,3,1) }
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            TEXTURE2D(_Grain);SAMPLER(sampler_Grain);
            float _Clock,_Exposure;
            float4 _SunLight,_SkyLight;
            CBUFFER_START(UnityPerMaterial)
            float4 _Grain_ST,_Tone,_Form;
            float _End;
            CBUFFER_END
            struct Varyings {float4 clip:SV_POSITION;float3 at:TEXCOORD0;float3 pos:TEXCOORD1;float3 side:TEXCOORD2;float2 more:TEXCOORD3;};
            // way: where it heads, and when this place is laid. at: side, length from the start, seed.
            Varyings vert(float3 p:POSITION,float4 way:TEXCOORD0,float3 at:TEXCOORD1){
                Varyings o;
                float t=max(0,_Clock-way.w);
                float size=lerp(_Form.x,_Form.y,1-exp(-t*1.5))*lerp(.35,1,smoothstep(0,.1,t));
                // The air tugs at it a little more the longer it hangs there.
                float s=at.y/max(.01,_Form.y);
                float3 tug=float3(sin(s*.9+at.z*6.3),sin(s*1.3+at.z*17),sin(s*1.1+at.z*29))+.5*float3(sin(s*2.3+at.z*11),sin(s*2.9+at.z*5),sin(s*2.6+at.z*23));
                p+=tug*_Form.y*.3*(1-exp(-t*.8))+float3(.10,.06,.05)*t*_Form.y*1.6;
                float3 eye=normalize(_WorldSpaceCameraPos-p),across=cross(way.xyz,eye);
                float l=length(across);across=l>.02?across/l:UNITY_MATRIX_V[0].xyz;
                // Seen end on, it is as broad as it is long.
                o.side=across;o.pos=p+across*at.x*size;o.clip=TransformWorldToHClip(o.pos);
                o.at=float3(at.x,s,way.w);o.more=float2(at.z,size);
                return o;
            }
            float3 Lin(float3 c){return c*c*(.25+.75*c);}
            half4 frag(Varyings v):SV_Target {
                float t=_Clock-v.at.z,age=t/_Form.z;
                if(t<0||age>=1||v.at.z>_End)discard;
                float x=v.at.x;
                float2 uv=float2(v.at.y*.16+v.more.x*7,x*.13+v.more.x*3-t*.02);
                float4 a=SAMPLE_TEXTURE2D(_Grain,sampler_Grain,uv),b=SAMPLE_TEXTURE2D(_Grain,sampler_Grain,uv*.47+.3);
                float n=a.g*.45+b.g*.3+a.b*.25;
                float body=1-x*x;
                float cover=smoothstep(0,.5,body*1.25+(n-.5)*(.7+2.2*age)-.18-.3*age)*_Tone.a*pow(saturate(1-age),1.1);
                float scene=LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(v.clip)),_ZBufferParams);
                cover*=saturate((scene-v.clip.w)/(v.more.y*.6)+.1);
                if(cover<.004)discard;
                float bump=clamp(x+(a.b-.5)*.9,-.97,.97);
                float3 normal=normalize(v.side*bump+normalize(_WorldSpaceCameraPos-v.pos)*sqrt(1-bump*bump));
                Light sun=GetMainLight();
                float wrap=saturate(dot(normal,sun.direction)*.6+.4);
                float3 tone=Lin(_Tone.rgb);
                float3 col=tone*(_SunLight.rgb*wrap+_SkyLight.rgb*(.55+.3*normal.y)+_SunLight.rgb*.08);
                float heat=saturate(_Form.w*exp(-t*7)*(.6+.8*body)*(.7+.6*n));
                col+=float3(9,3.4*heat,1.1*heat*heat)*heat*heat;
                col*=_Exposure;
                col=saturate((col*(2.51*col+.03))/(col*(2.43*col+.59)+.14));
                return half4(pow(col,1/2.2)*cover,cover);
            }
            ENDHLSL
        }
    }
}
