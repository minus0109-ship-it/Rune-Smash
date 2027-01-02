Shader "RuneSmash/GameLens" {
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
        // Tilt-shift for the new game: a sharp band through the subject, heavy blur in front of
        // and behind it, and a bright saturated grade like a photographed scale model.
        float4 _LensPlane;   // horizontal view direction (xz), plane offset, distance to full blur
        float4 _LensTarget;  // subject, radius kept sharp around it
        float4 _LensLineA, _LensLineB;   // optional sharp corridor (spear path), radius in A.w
        float4 _GameLens;    // blur radius as a share of screen height, edge blur, saturation, vignette
        half3 Scene(float2 uv){return SAMPLE_TEXTURE2D_X(_BlitTexture,sampler_LinearClamp,uv).rgb;}
        // How far out of focus the surface seen at this pixel is, 0 to 1.
        float Blur(float2 uv){
            float z=SampleSceneDepth(uv);
            #if !UNITY_REVERSED_Z
                z=lerp(UNITY_NEAR_CLIP_VALUE,1,z);
            #endif
            float3 pos=ComputeWorldSpacePosition(uv,z,UNITY_MATRIX_I_VP);
            float away=abs(dot(pos.xz,_LensPlane.xy)-_LensPlane.z);
            float coc=smoothstep(1.6,_LensPlane.w,away);
            // The top and bottom of the frame go soft even on flat ground seen from above,
            // but whatever stands in the focal band stays sharp to its full height.
            coc=max(coc,_GameLens.y*smoothstep(.2,.5,abs(uv.y-.5))*smoothstep(1.6,5,away));
            coc*=smoothstep(_LensTarget.w,_LensTarget.w*1.65,distance(_LensTarget.xyz,pos));
            if(_LensLineA.w>.01){
                float3 axis=_LensLineB.xyz-_LensLineA.xyz;
                float along=saturate(dot(pos-_LensLineA.xyz,axis)/max(dot(axis,axis),.001));
                float off=length(pos-_LensLineA.xyz-axis*along);
                coc*=smoothstep(_LensLineA.w,_LensLineA.w+3,off);
            }
            return coc;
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
            if(_Hole.w>0){
                float z=SampleSceneDepth(uv);
                #if !UNITY_REVERSED_Z
                    z=lerp(UNITY_NEAR_CLIP_VALUE,1,z);
                #endif
                uv=Bent(uv,ComputeWorldSpacePosition(uv,z,UNITY_MATRIX_I_VP));
            }
            half3 original=Scene(uv);
            float coc=Blur(uv);
            float3 col=original;
            if(coc>.03){
                float total=1;
                float2 disk=float2(.95,.31);
                float2 delta=float2(_ScreenParams.y/_ScreenParams.x,1)*(_GameLens.x*coc);
                [unroll]for(int j=0;j<32;j++){
                    float2 tap=uv+disk*delta*sqrt((j+.5)/32.0);
                    half3 s=Scene(tap);
                    // Bright spots keep more weight, as out-of-focus highlights do.
                    float weight=1+2.2*pow(saturate(max(s.r,s.g)),6);
                    // Sharp surfaces do not smear onto the soft ground around them.
                    weight*=saturate(Blur(tap)*5+.04);
                    col+=s*weight;total+=weight;
                    disk=mul(float2x2(-.73737,-.67549,.67549,-.73737),disk);
                }
                col/=total;
            }
            // Model-photo grade: lifted, saturated, a touch warm, gentle corner falloff.
            float luma=dot(col,float3(.25,.64,.11));
            col=lerp(luma.xxx,col,_GameLens.z);
            col=saturate((col-.03)*1.09);
            col=pow(col,float3(.93,.94,.97));
            col*=float3(1.03,1.0,.96);
            float2 corner=seen*2-1;
            col*=1-_GameLens.w*dot(corner,corner);
            return half4(col,1);
        }
        ENDHLSL
    }
 }
}
