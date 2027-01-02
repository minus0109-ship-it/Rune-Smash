// The camera of a photographic board: dark seams where surfaces meet, a tilted focal plane with
// round out-of-focus spots gathered in linear light, and a print's grade.
Shader "RuneSmash/PhotoLens" {
 SubShader {
    Tags { "RenderPipeline"="UniversalPipeline" }
    Pass {
        ZTest Always ZWrite Off Cull Off
        HLSLPROGRAM
        #pragma vertex Vert
        #pragma fragment Frag
        #pragma target 3.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
        float4 _LensPlane;   // horizontal view direction (xz), plane offset, distance to full blur
        float4 _LensTarget;  // subject, half depth of the sharp band
        float4 _LensLineA, _LensLineB;   // spear path kept sharp, radius in A.w
        float4 _GameLens;    // blur radius as a share of screen height, seam strength, saturation, vignette
        float _Metre;
        float3 Lin(float3 c){return c*c*(.25+.75*c);}
        float3 Scene(float2 uv){return Lin(SAMPLE_TEXTURE2D_X(_BlitTexture,sampler_LinearClamp,uv).rgb);}
        float3 Place(float2 uv){
            float z=SampleSceneDepth(uv);
            #if !UNITY_REVERSED_Z
                z=lerp(UNITY_NEAR_CLIP_VALUE,1,z);
            #endif
            return ComputeWorldSpacePosition(uv,z,UNITY_MATRIX_I_VP);
        }
        // Signed: in front of the focal plane below 0, behind it above. 1 is fully soft.
        float Soft(float3 pos){
            // The plane leans back with the lens, so tall houses in the band stay sharp to the top.
            float away=dot(pos.xz,_LensPlane.xy)-_LensPlane.z;
            float s=saturate((abs(away)-_LensTarget.w)/_LensPlane.w);
            s=s*(1.35-.35*s);
            float3 line_=_LensLineB.xyz-_LensLineA.xyz;
            if(_LensLineA.w>0){
                float t=saturate(dot(pos-_LensLineA.xyz,line_)/max(.001,dot(line_,line_)));
                s*=smoothstep(_LensLineA.w*.7,_LensLineA.w*1.4,distance(pos,_LensLineA.xyz+line_*t));
            }
            return away<0?-s:s;
        }
        // Seams: how much of the near surroundings stands in front of this surface.
        float Seam(float2 uv,float3 p){
            float2 e=_BlitTexture_TexelSize.xy*1.5;
            float3 a=Place(uv+float2(e.x,0))-p,b=p-Place(uv-float2(e.x,0)),c=Place(uv+float2(0,e.y))-p,d=p-Place(uv-float2(0,e.y));
            float3 h=dot(a,a)<dot(b,b)?a:b,v=dot(c,c)<dot(d,d)?c:d;
            float3 n=normalize(cross(v,h));
            if(dot(n,_WorldSpaceCameraPos-p)<0)n=-n;
            float dist=distance(_WorldSpaceCameraPos,p),sum=0;
            float2 disk=float2(.8,.6);
            [unroll]for(int j=0;j<9;j++){
                float r=(j+.6)/9;
                float2 off=disk*r*1.7*_Metre*UNITY_MATRIX_P._m11/dist*.5;
                off.x*=_ScreenParams.y/_ScreenParams.x;
                float3 q=Place(uv+off)-p;
                float l=dot(q,q);
                sum+=max(0,dot(q,n)-.05*_Metre)/(l+.02*_Metre*_Metre)*saturate(1-l/(6*_Metre*_Metre));
                disk=mul(float2x2(-.73737,-.67549,.67549,-.73737),disk);
            }
            return saturate(1-_GameLens.y*sum*_Metre/9);
        }
        float4 _Hole;        // a black hole: where, and the radius nothing returns from
        // Where the light that arrives here really comes from: things behind it are pushed outwards.
        float2 Bent(float2 uv,float3 p){
            if(_Hole.w<=0)return uv;
            float3 to=p-_WorldSpaceCameraPos,o=_WorldSpaceCameraPos-_Hole.xyz;float far=length(to);float3 d=to/far;
            float near=-dot(o,d);float3 m=o+d*near;float b=length(m)/_Hole.w;
            if(b>15||far<near)return uv;
            float in_=b-7.5/max(b,1.2)*smoothstep(15,7,b);
            float3 c=_Hole.xyz+m;
            // More and more the farther behind it a thing stands, so what runs past it is not torn.
            float2 from=saturate(uv+(ComputeNormalizedDeviceCoordinates(_Hole.xyz+m*in_/max(b,.01),UNITY_MATRIX_VP)-ComputeNormalizedDeviceCoordinates(c,UNITY_MATRIX_VP))*smoothstep(0,5*_Hole.w,far-near));
            // Nothing in front of it lends its picture to what is behind.
            float z=SampleSceneDepth(from);
            #if !UNITY_REVERSED_Z
                z=lerp(UNITY_NEAR_CLIP_VALUE,1,z);
            #endif
            return dot(ComputeWorldSpacePosition(from,z,UNITY_MATRIX_I_VP)-_WorldSpaceCameraPos,d)<near?uv:from;
        }
        half4 Frag(Varyings input):SV_Target {
            float2 uv=input.texcoord,seen=uv;
            float3 p=Place(uv);
            if(_Hole.w>0){uv=Bent(uv,p);p=Place(uv);}
            float mine=Soft(p),size=abs(mine);
            float3 col=Scene(uv);
            float seam=lerp(Seam(uv,p),1,saturate(size*.6));
            float total=1,lift=0;
            float2 aspect=float2(_ScreenParams.y/_ScreenParams.x,1)*_GameLens.x;
            float2 disk=float2(.95,.31);
            // Sharp places still look a little way around for soft things in front of them.
            float reach=max(size,.35*saturate(1+mine*50));
            float3 own=col;
            [branch]if(reach>.02){
                [unroll]for(int j=0;j<30;j++){
                    float r=sqrt((j+.5)/30.0);
                    float2 tap=uv+disk*aspect*reach*r;
                    float3 s=Scene(tap);
                    float other=Soft(Place(tap)),spread=other<0?-other:min(other,size);
                    float w=saturate((spread-reach*r*.85)*12+saturate(size*50));
                    // What lies behind and is sharp does not bleed over; bright points keep their weight.
                    // A sharp place keeps its own colour wherever no soft thing in front covers it.
                    if(size<.02)s=lerp(own,s,w),w=1;
                    else w=max(w,.02)*(1+5*pow(saturate(max(s.r,max(s.g,s.b))),5));
                    col+=s*w;total+=w;
                    disk=mul(float2x2(-.73737,-.67549,.67549,-.73737),disk);
                }
                col/=total;
            }
            col*=lerp(float3(seam,seam,seam),pow(seam,float3(.82,.92,1)),.6);
            float luma=dot(col,float3(.24,.66,.10));
            col=max(0,lerp(luma.xxx,col,_GameLens.z));
            col=pow(col,1/2.12);
            // Print: a touch more contrast, cool shade and warm light.
            col=saturate(col);
            col=lerp(col,col*col*(3-2*col),.22);
            col+=float3(-.008,-.001,.012)*(1-col)*(1-col);
            float2 corner=seen*2-1;
            col*=1-_GameLens.w*dot(corner,corner);
            // Grain keeps smooth areas from banding.
            float g=frac(52.9829189*frac(dot(input.positionCS.xy,float2(.06711056,.00583715))));
            return half4(col+(g-.5)*.012,1);
        }
        ENDHLSL
    }
 }
}
