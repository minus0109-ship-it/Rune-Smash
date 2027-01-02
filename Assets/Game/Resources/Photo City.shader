// Surfaces of a photographic board. All light is worked out in linear light and developed like a
// photograph at the end, whatever colour space the project uses. Lengths in patterns are real metres.
Shader "RuneSmash/Photo City" {
    Properties {
        _Looks("Colour",2DArray)=""{}
        _Forms("Slope and roughness",2DArray)=""{}
        _Leaves("Leaves",2D)="white"{}
        _Cover("Smooth edges of holes",Float)=0
        _Core("Inside of a wall",Float)=0
    }
    SubShader {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Cull Off
        HLSLINCLUDE
        #pragma target 3.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        TEXTURE2D_ARRAY(_Looks);SAMPLER(sampler_Looks);
        TEXTURE2D_ARRAY(_Forms);SAMPLER(sampler_Forms);
        TEXTURE2D(_Leaves);SAMPLER(sampler_Leaves);
        CBUFFER_START(UnityPerMaterial)
        float4 _Leaves_ST;
        float _Core,_Cover;
        CBUFFER_END
        float _Metre;   // game units to one real metre
        // Small bits of a collapse: their flight is a throw from start, rests where it ends, hops once.
        float _Clock;
        float4 _Sinks[6];float _SinkCount;   // ground that has dropped: where, how wide, how far
        void Fly(inout float3 p,inout float3 n,float4 start,float4 flight,float4 tumble){
            float t=_Clock-start.w,f=clamp(t,0,flight.w),hop=saturate((t-flight.w)/.28);
            float a=length(tumble.xyz)*f,s,c;float3 k=normalize(tumble.xyz+1e-5);
            a=lerp(a,round(a/6.2832)*6.2832,smoothstep(0,1,hop));
            sincos(a,s,c);
            p=p*c+cross(k,p)*s+k*dot(k,p)*(1-c);n=n*c+cross(k,n)*s+k*dot(k,n)*(1-c);
            p=p*step(0,t)+start.xyz+flight.xyz*f+float3(0,-4.905*f*f+tumble.w*4*hop*(1-hop),0);
            // Bits that lay on the street before it gave way go down with it.
            float3 end=start.xyz+flight.xyz*flight.w;end.y-=4.905*flight.w*flight.w;
            if(abs(unity_ObjectToWorld._m03)+abs(unity_ObjectToWorld._m13)+abs(unity_ObjectToWorld._m23)<1e-4)for(int i=0;i<(int)_SinkCount;i++){
                float r=length(end.xz-_Sinks[i].xy)/_Sinks[i].z;
                if(r<.97&&end.y>-.15&&end.y<.5)p.y-=_Sinks[i].w*(.36+.64*(1-r*r))*1.08;
            }
        }
        // Share of a railing that is solid: upright bars between a foot and a hand rail, or a solid panel.
        float Lace(float4 f,float2 w,float sort){
            float bar=abs(frac(f.x/.115)-.5)*.115,a=saturate((.5*.115-.011-bar)/w.x*-1+.5);
            a=lerp(a,.24,saturate(w.x/.115*1.4-.4));
            float rail=max(saturate((f.y-f.w+.05)/w.y+.5),saturate((.075-abs(f.y-.06))/w.y*.5+.1)*.6);
            if(sort>.5&&sort<1.5){ // ironwork with rings along the foot and a belly band
                float2 c=float2(abs(frac(f.x/.23)-.5)*.23,f.y-.2);
                float ring=saturate((.014-abs(length(c)-.085))/w.x+.5);
                a=max(a,lerp(ring,.3,saturate(w.x*9))*step(f.y,.32));
            }
            return saturate(max(a,rail));
        }
        ENDHLSL
        Pass {
            Tags { "LightMode"="UniversalForward" }
            AlphaToMask [_Cover]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local_vertex _ _FLYING
            #pragma multi_compile_local_fragment _ _THIN
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            TEXTURE3D(_Sky);SAMPLER(sampler_Sky);   // how much open sky each place sees
            float4 _SkyFoot,_SkySpan;
            float4 _SunLight,_SkyLight;             // linear light
            float4 _Haze;                           // colour, strength per unit
            float _Exposure;
            float4 _Ember;float _EmberReach;         // a burning rock: where, how hot, how far it lights
            float4 _Fallen[12];float _FallenCount;   // where dust has settled: xz, reach, how thick
            struct Varyings {
                float4 clip:SV_POSITION;
                float3 pos:TEXCOORD0;
                float4 stock:TEXCOORD1;
                float3 normal:TEXCOORD2;
                float3 form:TEXCOORD3;   // normal in the model, which the patterns follow
                float4 face:TEXCOORD4;
                half4 dye:COLOR;
            };
            float3 Lin(float3 c){return c*(c*(c*.305306011+.682171111)+.012522878);}
            Varyings vert(float3 p:POSITION,float3 n:NORMAL,float4 stock:TEXCOORD0,float4 face:TEXCOORD1,half4 dye:COLOR
                #ifdef _FLYING
                ,float4 start:TEXCOORD2,float4 flight:TEXCOORD3,float4 tumble:TEXCOORD4
                #endif
                ){
                Varyings o;
                float3 form=n;
                #ifdef _FLYING
                Fly(p,n,start,flight,tumble);
                #endif
                o.pos=TransformObjectToWorld(p);o.clip=TransformWorldToHClip(o.pos);
                o.normal=TransformObjectToWorldNormal(n);o.form=form;
                o.stock=float4(stock.xyz/_Metre,stock.w);o.face=face;
                o.dye=half4(Lin(dye.rgb),dye.a);
                return o;
            }
            float rnd(float2 x){float3 p=frac(x.xyx*.1031);p+=dot(p,p.yzx+33.33);return frac((p.x+p.y)*p.z);}
            float mottle(float2 x){
                float2 i=floor(x),f=frac(x);f=f*f*(3-2*f);
                return lerp(lerp(rnd(i),rnd(i+float2(1,0)),f.x),lerp(rnd(i+float2(0,1)),rnd(i+1),f.x),f.y);
            }
            float cloud(float2 x){return mottle(x)*.55+mottle(x*2.3+7.1)*.3+mottle(x*5.1+3.7)*.15;}
            float soft(float edge,float x,float w){return saturate((x-edge)/max(w,1e-4)+.5);}
            // Average colour of each surface picture, in linear light, to lay a dye over its grain.
            static const float3 mean[13]={float3(.68,.653,.63),float3(.521,.515,.47),float3(.515,.52,.495),float3(.482,.482,.482),float3(.188,.188,.188),
                float3(.26,.252,.231),float3(.692,.456,.268),float3(.236,.145,.088),float3(.345,.172,.105),float3(.275,.105,.057),float3(.3,.113,.066),float3(.213,.198,.161),float3(.255,.193,.082)};
            // Screen derivatives, taken once outside every branch.
            static float2 uvx,uvy,facex,facey,uvw,facew;
            struct Coat {float3 tone;float rough,metal,glow,hole;float2 tilt;};
            // Lays one picture of the pack. size: metres one copy covers.
            void Lay(inout Coat c,float2 uv,int layer,float size,float3 dye,float bond,float relief){
                float2 q=uv/size;
                float3 t=Lin(SAMPLE_TEXTURE2D_ARRAY_GRAD(_Looks,sampler_Looks,q,layer,uvx/size,uvy/size).rgb),f=SAMPLE_TEXTURE2D_ARRAY_GRAD(_Forms,sampler_Forms,q,layer,uvx/size,uvy/size).rgb;
                c.tone=lerp(t,dye*t/mean[layer],bond);
                c.tilt=(f.xy*2-1)*relief;c.rough=f.z;
            }
            // The sky as seen in a reflection: bright rim, deep top, and what stands below the horizon.
            float3 Heaven(float3 r,float open){
                float up=r.y;
                float3 sky=_SkyLight.rgb*lerp(float3(1.75,1.5,1.25),float3(.62,.8,1.1),saturate(up*1.6));
                float3 town=_SunLight.rgb*float3(.075,.062,.048)+_SkyLight.rgb*.16;
                return lerp(town,sky,smoothstep(-.06,.16,up-(1-open)*.55));
            }
            float3 Env(float3 F0,float rough,float ndv){
                float4 r=rough*float4(-1,-.0275,-.572,.022)+float4(1,.0425,1.04,-.04);
                float a=min(r.x*r.x,exp2(-9.28*ndv))*r.x+r.y;float2 k=float2(-1.04,1.04)*a+r.zw;
                return F0*k.x+k.y;
            }
            static const float3 limestone=float3(.56,.485,.375);
            static float2 wall;   // along and up the wall, in metres, for what is drawn round an opening
            // Squared stone in courses, each block its own shade, washed dark by rain from above.
            void Courses(inout Coat c,float2 uv,float3 dye){
                Lay(c,uv,3,2.9,dye,1,.5);
                float2 g=uv/float2(1.05,.46);float row=floor(g.y);g.x+=frac(row*.5)+rnd(row.xx)*.3;
                float2 cell=floor(g),e=abs(frac(g)-.5),w=uvw/float2(1.05,.46);
                float joint=max(1-soft(.022,.5-e.x,w.x),1-soft(.045,.5-e.y,w.y))*saturate(1.3-max(w.x,w.y)*1.6);
                float shade=rnd(cell);
                c.tone*=(.9+.2*lerp(shade,.5,saturate(max(w.x,w.y)*1.2-.2)))*(1-.32*joint);
                float rain=mottle(float2(uv.x*.9,uv.y*.05))*.6+mottle(float2(uv.x*3.1,uv.y*.13)+7)*.4,cloudy=cloud(uv*.11+3);
                c.tone*=lerp(.97,.5,smoothstep(.4,.8,rain))*(.8+.34*cloudy);
                c.rough=.88;
            }
            // Openings in a church of stone: 8 slanted louvres of a bell tower, 9 a tall window with its tracery and
            // coloured glass, 10 the three-cornered windows of the middle towers. The face is stone round them.
            void Hewn(inout Coat c,inout float lit,inout float open,float4 f,float3 v,float3 sun,float3 dye,int sort,float luck,out float gloss){
                float2 p=f.xy,px=facew;gloss=0;
                float wide=f.z/2,tall=f.w;
                Courses(c,wall,dye);
                float deep=sort==8?.55:sort==9?.5:.4;
                // Half the width of the hole at a height.
                #define HOLE(y) (sort==10?max(0,(wide-.06)*(1-(y)/(tall-.05))):sort==9?(wide-.1)*sqrt(saturate(1-pow(saturate((y)/(tall-.1)),4))):(wide-.03)*sqrt(saturate(1-pow(saturate((y)/(tall-.06)),9))))
                float rim=HOLE(p.y)-abs(p.x),in_=min(soft(0,rim,px.x+px.y*(sort==10?wide/tall:.25)),soft(.05,p.y,px.y));
                float lip=saturate(1-abs(rim+.09)/.1)*step(rim,0);
                c.tone*=.94+.2*lip*saturate(1-px.x*3);
                if(in_<=0)return;
                float2 run=v.xy/max(-v.z,.08),q=p+run*deep;
                float hole=HOLE(q.y)-abs(q.x);
                bool back=hole>0&&q.y>.05;
                float2 shade=q+sun.xy/max(sun.z,.05)*deep;
                float sunny=sun.z>.03?soft(0,HOLE(shade.y)-abs(shade.x),.08)*step(.05,shade.y):0;
                float3 tone;float rough=.85,shine=0,l=lit,o=open;
                if(sort==8){
                    // Stone blades that lean outward, one over another, and dark between them.
                    float gap=.62,a=p.y/gap,k=frac(a),w=px.y/gap;
                    float blade=saturate((.5-abs(k-.3)*1.25)/max(w,.12)+.5);
                    blade=lerp(blade,.55,saturate(w*1.6-.4));
                    tone=lerp(dye*.035,dye*(.62+.5*k),blade);l*=lerp(0,sunny*.35+.65,blade)*(rim>.14?1:.45);o*=lerp(.25,.8,blade);
                }else if(!back){
                    // The side of the hole.
                    float3 side=float3(-sign(run.x),0,0);if(run.y<0&&abs(run.y)>abs(run.x)*.6)side=float3(0,1,0);
                    tone=dye*.95;l*=saturate(dot(side,sun))/max(sun.z,.15)*.9;l=min(l,1.2)*lit;o*=.6;
                }else if(sort==9){
                    float bars=max(1,round(wide/.75)),gx=abs(frac((q.x/wide*.5+.5)*bars)-.5)*2*wide/bars;
                    float rows=max(1,round(tall/2.1)),gy=abs(frac(q.y/tall*rows)-.5)*tall/rows;
                    float stone=max(soft(wide/bars-.1,gx,px.x),soft(tall/rows/2-.08,gy,px.y));
                    float2 eye=float2(frac((q.x/wide*.5+.5)*bars)-.5,frac(q.y/tall*rows)-.5)*float2(2*wide/bars,tall/rows);
                    float r=length(eye);stone=max(stone,soft(.2,r,px.x)*(1-soft(.12,r,px.x)));
                    float2 bit=floor(q*float2(3.1,2.6)+luck*9);float h=rnd(bit);
                    float3 warm=.5+.5*cos(6.28*(h*.35+luck*.5+float3(0,.33,.67)));
                    float3 glass=float3(.02,.024,.03)+warm*warm*.022;
                    tone=lerp(glass,dye*.9,stone);shine=1-stone;rough=lerp(.08,.85,stone);l*=sunny;o*=.8;
                }else{
                    float e=min(hole,q.y);float stone=1-soft(.1,e,px.x);
                    stone=max(stone,1-soft(.05,abs(q.x),px.x));
                    tone=lerp(float3(.03,.036,.045),dye*.9,stone);shine=1-stone;rough=lerp(.06,.85,stone);l*=sunny;o*=.85;
                }
                c.tone=lerp(c.tone,tone,in_);c.rough=lerp(c.rough,rough,in_);c.tilt*=1-in_;lit=lerp(lit,l,in_);open=lerp(open,o,in_);gloss=shine*in_;
            }
            // A window, shop or door drawn as an opening with real depth behind one flat face.
            // v: view ray and sun: light in the face's own axes (right, up, out).
            void Opening(inout Coat c,inout float lit,inout float open,float4 f,float3 v,float3 sun,float3 dye,float code,float2 seat,out float gloss){
                int sort=(int)(code/16+.001);float luck=frac(code/16)+.5/16;
                if(sort>=8){Hewn(c,lit,open,f,v,sun,dye,sort,rnd(seat+code),gloss);return;}
                float luck2=rnd(seat+code),luck3=rnd(seat.yx*1.7+code+3.1);
                float2 p=f.xy,px=facew;
                float edge=sort==4||sort==5?.07:sort==3?.05:sort==7?.1:.17;
                float2 half_=float2(f.z/2-edge,f.w-edge);
                gloss=0;
                float inx=half_.x-abs(p.x),iny=half_.y-p.y,inside=min(soft(0,inx,px.x),soft(0,iny,px.y));
                float3 stone=limestone*(.9+.25*luck2);
                // The moulded surround.
                float lip=min(inx,iny);
                c.tone=lerp(c.tone,stone*(1+.18*soft(-edge*.5,lip,px.x)),.999);c.rough=.8;
                if(sort==3||sort==4||sort==5)c.tone=sort==3?float3(.55,.54,.5):float3(.16,.15,.14);
                if(inside<=0)return;
                float deep=sort==3?.14:sort==4?.3:sort==5?.12:.3;
                float2 run=v.xy/max(-v.z,.08);
                float2 q=p+run*deep;
                // Where the ray meets a side of the opening before the back.
                float tx=(half_.x-p.x*sign(run.x+1e-5))/max(abs(run.x),1e-4),ty=run.y>0?(half_.y-p.y)/max(run.y,1e-4):p.y/max(-run.y,1e-4);
                float t=min(tx,ty);
                float3 tone;float rough=.7,glow=0,shine=0,dark=1;
                float at=min(t,deep);
                float2 hit=p+run*at;
                // Sunlight that comes in through the opening reaches this far back.
                float2 back=hit+sun.xy/max(sun.z,.03)*at;
                float in_=sun.z>.02?min(soft(0,half_.x-abs(back.x),.05),soft(0,half_.y-back.y,.05)):0;
                if(t<deep){
                    tone=stone*.95;
                    float3 side=tx<ty?float3(-sign(run.x),0,0):float3(0,-sign(run.y),0);
                    float face=saturate(dot(side,sun));
                    lit*=in_*face/max(saturate(sun.z),.05);
                    open*=side.y>.5?.9:.55;
                }else{
                    lit*=in_;open*=.72;
                    float2 w=px*1.2;
                    float a=q.x/half_.x,wide=half_.x*2,tall=half_.y;
                    float side=abs(q.x);
                    float3 wood=dye,pale=float3(.62,.6,.55);
                    float3 room=lerp(float3(.012,.013,.016),float3(.05,.04,.03),luck3*luck3);
                    float cloth=luck2>.45?soft(.15+.5*luck3,side/half_.x,.05):0;
                    room=lerp(room,float3(.42,.4,.36)*(.75+.25*sin(q.x*42)*saturate(1-w.x*20)),cloth*.8);
                    if(luck3>.93){room+=float3(.5,.3,.12);glow=.35;}
                    float frame;
                    if(sort==4){
                        // Shop: sign band, glass, things on show.
                        float bays=max(1,round(wide/1.7));
                        float gx=abs(frac((q.x/wide+.5)*bays)-.5)*wide/bays;
                        frame=max(soft(wide/bays/2-.045,gx,w.x),max(soft(tall-.78,q.y,w.y),1-soft(.32,q.y,w.y)));
                        float shelf=mottle(float2(q.x*2.3,q.y*3.1)+code*3)*mottle(q*7+code);
                        float3 goods=.5+.5*cos(6.28*(rnd(floor(q*float2(2.2,2.6))+code)+float3(0,.33,.67)));goods=lerp(dot(goods,1/3.).xxx,goods,.3);
                        room=float3(.05,.043,.035)+goods*shelf*.22+float3(.5,.37,.22)*soft(tall*.62,q.y,.5)*.35*step(.35,luck2);
                        glow=.18;
                        float band=soft(tall-.68,q.y,w.y);
                        float2 g=float2(q.x*3.4,(q.y-tall+.38)/.34);
                        float word=step(abs(q.x),wide*.3)*step(abs(g.y),.5)*step(.22,frac(g.x))*step(.42,rnd(floor(float2(g.x*3,g.y*3+1.5))+code));
                        wood=lerp(float3(.03,.03,.032),lerp(dye,luck2>.5?float3(.8,.78,.7):float3(.03,.03,.03),word*saturate(1.6-w.x*12)),band);
                    }else if(sort==5){
                        // Rolled steel shutter, often sprayed.
                        frame=1;float s=q.y/.085;
                        wood=dye*(.82+.3*lerp(abs(frac(s)-.5)*2,.5,saturate(w.y/.085*2-.3)));
                        float spray=smoothstep(.52,.6,mottle(q*1.3+code*5))*step(q.y,tall*.72);
                        wood=lerp(wood,Lin(.42+.2*cos(6.28*(luck2+mottle(q*.8+code)*.3+float3(0,.3,.6)))),spray*.75*step(.4,luck3));
                        rough=.5;
                    }else if(sort==6){
                        // Street door: two leaves with glazed tops under a fanlight.
                        float leaf=abs(side-half_.x*.5)/half_.x;
                        float glazed=step(leaf,.32)*step(.9,q.y)*step(q.y,tall-.25)*step(.07,abs(q.y-(tall-.85)));
                        frame=1-glazed;wood=dye*(1-.45*(1-soft(.02,side,w.x))-.25*step(abs(leaf-.36),.03)*saturate(1-w.x*9));
                    }else if(sort==7){
                        // Glazed gallery on a back wall.
                        float2 n=max(1,round(float2(wide/.55,tall/.7)));
                        float2 g=abs(frac(float2(q.x/wide+.5,q.y/tall)*n)-.5)*float2(wide,tall)/n;
                        float2 m=soft(float2(wide,tall)/n/2-.035,g,w);
                        frame=max(max(m.x,m.y),1-soft(.75,q.y,w.y));wood=lerp(pale,dye,.35);
                    }else{
                        // Balcony door or window, two leaves, with its blinds.
                        float leafs=sort==3?max(2,round(wide/1.1)):2;
                        float gx=abs(frac((q.x/wide+.5)*leafs)-.5)*wide/leafs;
                        float sash=sort==3?.03:.055;
                        frame=max(soft(wide/leafs/2-sash,gx,w.x),soft(tall-.07,q.y,w.y));
                        frame=max(frame,1-soft(.09,q.y,w.y));
                        if(sort!=3)frame=max(frame,1-soft(.035,abs(q.y-tall*.76),w.y));
                        wood=sort==3?float3(.3,.3,.3)+.3*step(.5,luck2):lerp(pale,dye,step(.45,luck2));
                        float blind=0;float3 slat=dye;
                        if(sort==1){
                            // Folding louvred shutters stand at both sides, or are pulled to.
                            float cover=luck<.3?.96:luck<.55?.5:.27;
                            blind=soft(1-cover,side/half_.x,w.x/half_.x);
                            float s=q.y/.07;slat=dye*(.72+.5*lerp(frac(s),.5,saturate(w.y/.07*1.6-.3)));
                            slat*=1-.5*(1-soft(.012,abs(frac(side/(half_.x*.25))-.5)*half_.x*.25,w.x))*saturate(1-w.x*9);
                        }else{
                            // Roller blind, down to anywhere.
                            float drop=luck<.25?.95:luck<.6?.15+luck3*.55:.1;
                            blind=soft(tall*(1-drop),q.y,w.y);
                            float s=q.y/.055;slat=dye*(.84+.28*lerp(abs(frac(s)-.5)*2,.5,saturate(w.y/.055*1.6-.3)));
                        }
                        wood=lerp(wood,slat,blind);frame=max(frame,blind);
                        room*=1-blind;
                    }
                    frame=saturate(frame);
                    tone=lerp(room,wood,frame);shine=1-frame;glow*=1-frame;
                    rough=lerp(.06,rough,frame);
                }
                c.tone=lerp(c.tone,tone,inside);c.rough=lerp(c.rough,rough,inside);c.glow=glow*inside;gloss=shine*inside;
            }
            // A cut house is not solid inside. From the cut, look into the rooms behind it: floors every
            // storey, walls a few metres apart. go: view ray in the model. Returns how deep the ray went.
            float Rooms(inout Coat c,float3 p,float3 go,float3 m,out float3 turn){
                static const float3 size=float3(4.3,3.4,3.9),wall=float3(.16,.34,.16);
                float3 g=(p-float3(1.1,4.6,.7))/size,cell=floor(g),f=(g-cell)*size;
                turn=m;
                float3 shell=max(wall*.5-f,f-size+wall*.5);
                // A wall cut along its own length would fill the whole cut; such walls are left out.
                if(abs(m.x)>.93)shell.x=-1;if(abs(m.z)>.93)shell.z=-1;if(abs(m.y)>.93)shell.y=-1;
                if(max(shell.x,max(shell.y,shell.z))>0){
                    if(shell.y>0)c.tone=float3(.36,.35,.33)*(.8+.3*mottle(p.xz*3+p.y));
                    return 0;
                }
                float3 d=abs(go)+1e-4,far=(go>0?size-wall*.5-f:f-wall*.5)/d;
                float t=max(0,min(far.x,min(far.y,far.z)));
                float3 hit=p+go*t;
                float luck=rnd(cell.xz+cell.y*7.3);
                float3 paint=Lin(lerp(float3(.84,.81,.75),.7+.11*cos(6.28*(luck+float3(0,.3,.55))),.55));
                c.tilt=0;c.rough=.85;
                if(t==far.y){
                    turn=float3(0,-sign(go.y),0);
                    if(go.y<0){
                        // Floor boards or patterned cement tiles.
                        float2 k=hit.xz/(luck>.5?float2(.12,1.9):float2(.4,.4));
                        float s=rnd(floor(k));
                        c.tone=luck>.5?float3(.22,.14,.085)*(.75+.5*s):lerp(float3(.33,.29,.24),float3(.2,.12,.09),step(.5,frac((floor(k.x)+floor(k.y))*.5)))*(.85+.3*s);
                    }else c.tone=float3(.62,.6,.56);
                }else{
                    turn=t==far.x?float3(-sign(go.x),0,0):float3(0,0,-sign(go.z));
                    float along=t==far.x?hit.z:hit.x,y=frac((hit.y-4.6)/3.4)*3.4;
                    c.tone=paint*(.88+.2*mottle(float2(along,y)*1.7));
                    // Skirting, and a door in some walls.
                    if(y<.3)c.tone=float3(.5,.47,.42);
                    float2 door=float2(frac(along/(t==far.x?3.9:4.3)+luck)*4-2,y-.17);
                    if(rnd(cell.zy+cell.x*3.1)>.4&&abs(door.x)<.5&&door.y<2.1)c.tone=abs(door.x)<.42&&door.y<2.02?float3(.16,.1,.06):float3(.55,.52,.47);
                }
                return t;
            }
            float3 Develop(float3 x){
                // Film-like curve: open mid tones, deep but not crushed shadows, soft shoulder.
                x*=_Exposure;
                x=max(0,x);
                float3 y=saturate((x*(2.51*x+.03))/(x*(2.43*x+.59)+.14));
                return pow(y,1/2.2);
            }
            half4 frag(Varyings v,bool front:SV_IsFrontFace):SV_Target {
                float3 dir=GetWorldSpaceNormalizeViewDir(v.pos),p=v.stock.xyz;
                int kind=(int)(v.stock.w+.5);
                float3 n=normalize(v.normal),m=normalize(v.form);
                bool inner=_Core>.5,leafy=kind==14;
                // Axes of the surface: patterns run along the wall and up it, or along x and z on the flat.
                bool flat_=abs(m.y)>.72;
                float3 right=flat_?float3(1,0,0):normalize(float3(-m.z,0,m.x)),up=flat_?float3(0,0,1):normalize(cross(m,right));
                if(!flat_&&up.y<0)up=-up;
                float2 uv=float2(dot(p,right),flat_?p.z:p.y/max(.3,abs(up.y)));
                wall=uv;uvx=ddx(uv);uvy=ddy(uv);uvw=max(abs(uvx)+abs(uvy),1e-4);facex=ddx(v.face.xy);facey=ddy(v.face.xy);facew=max(abs(facex)+abs(facey),1e-4);
                float3 stepx=ddx(v.pos),stepy=ddy(v.pos);
                float3 wr=normalize(TransformObjectToWorldDir(right)),wu=normalize(TransformObjectToWorldDir(up));
                Coat c;c.tone=v.dye.rgb;c.rough=.75;c.metal=0;c.glow=0;c.hole=1;c.tilt=0;
                float code=floor(v.dye.a*255+.5);
                float3 dye=v.dye.rgb;
                float3 cell=saturate((v.pos+n*.35*_Metre*2-_SkyFoot.xyz)*_SkySpan.xyz);
                float open=SAMPLE_TEXTURE3D_LOD(_Sky,sampler_Sky,cell.xzy,0).r;
                Light sun=GetMainLight(TransformWorldToShadowCoord(v.pos));
                float fade=GetMainLightShadowFade(v.pos);
                float lit=lerp(sun.shadowAttenuation,1,fade),gloss=0,soak=0;
                float dirt=cloud(float2(uv.x*.35,uv.y*.16)+floor(dot(m.xz,float2(3,7))));
                float deep=0;float3 inward=m;
                if(inner||kind==28){
                    Lay(c,uv,7,2.2,1,0,.9);c.tone=lerp(c.tone*1.5,float3(.42,.36,.29),smoothstep(.5,.62,cloud(uv*.9))*.75);
                    // Squared stone has nothing inside but stone.
                    if(inner&&(kind==29||kind==30))c.tone=lerp(c.tone,dye*(.5+.6*cloud(uv*2.3)),.8);
                    else if(inner){if(_Core<1.5){
                        deep=Rooms(c,p,normalize(TransformWorldToObjectDir(-dir)),m,inward);
                        if(deep>0){n=normalize(TransformObjectToWorldDir(inward));open*=.25+.75*exp(-deep*.38);lit*=step(.02,dot(m,TransformWorldToObjectDir(sun.direction)));}
                    }}
                    // Broken masonry takes some of the colour of what it came from, and a coat of dust.
                    else c.tone=lerp(c.tone,dye*(.55+.7*cloud(uv*2.3)),.55);
                }else if(kind==1||kind==21){
                    // Rendered wall, rain-streaked below ledges and grimy near the street.
                    Lay(c,uv,kind==21?1:rnd(floor(dye.rg*91))>.5?0:2,3.1,dye,1,.55);
                    float streak=mottle(float2(uv.x*1.1,uv.y*.09))*mottle(float2(uv.x*4.3,uv.y*.25));
                    float grime=saturate(.62*streak+.5*(dirt-.35)+.22*exp(-p.y*.28));
                    c.tone*=lerp(1,float3(.56,.52,.48),saturate(grime*(kind==21?1.25:.8)));
                }else if(kind==2){
                    Lay(c,uv,6,2.6,dye,1,.8);c.tone*=.82+.34*dirt;
                    c.tone*=lerp(1,float3(.62,.58,.54),saturate(exp(-p.y*1.1)*.6));
                }else if(kind==29)Courses(c,uv,dye);
                else if(kind==30){
                    // Broken glazed tiles set in mortar.
                    float2 g=uv*3.4;float2 k=floor(g+.35*float2(mottle(g*.7),mottle(g*.7+9)));float far=saturate(max(uvw.x,uvw.y)*3.4-.3);
                    c.tone=lerp(dot(dye,float3(.3,.6,.1)).xxx,dye,.72)*.72*lerp(.72+.5*rnd(k),.95,far);c.rough=.35;gloss=.3;
                }else if(kind==20){Lay(c,uv,8,2.05,dye,1,.9);c.tone*=.74+.5*dirt;}
                else if(kind==4){
                    Lay(c,abs(m.x)>abs(m.z)?uv.yx:uv,9,2.4,dye,.55,1);c.tone*=.7+.6*dirt;
                }else if(kind==8){
                    Lay(c,uv,5,1.6,dye,1,.4);
                    c.tone*=.88+.2*cloud(p.xz*.3)-.07*smoothstep(.6,.8,cloud(p.xz*.9+4));
                }else if(kind==22){Lay(c,uv,10,1.68,dye,.92,.7);c.tone=lerp(c.tone,float3(.2,.185,.165),.6*smoothstep(.42,.72,cloud(p.xz*.33+5)));c.tone*=.7+.5*cloud(p.xz*.4+1)+.12*mottle(p.xz*3);}
                else if(kind==23){Lay(c,uv,11,1.5,dye,.8,1);c.tone*=.75+.5*cloud(p.xz*.5);}
                else if(kind==25){Lay(c,uv,3,3.4,dye,1,.6);c.tone*=.72+.5*dirt;}
                else if(kind==24||kind==16){
                    // Roadway: worn wheel tracks, patches, sealed cracks and oil.
                    Lay(c,uv,4,2.3,dye,1,.9);
                    float big=cloud(p.xz*.16),patch_=rnd(floor(p.xz*float2(.09,.13)+.31));
                    float worn=.84+.34*big;
                    if(patch_>.8)worn*=patch_>.9?.9:1.07;
                    float crack=abs(mottle(p.xz*.33+9)-.5)+.06*mottle(p.xz*3);
                    worn*=1-.13*(1-smoothstep(.004,.05,crack-.02));
                    worn*=1-.3*smoothstep(.66,.8,cloud(p.xz*.8+2));
                    if(kind==24)c.tone*=worn;
                    else{
                        float gone=smoothstep(.60,.74,cloud(p.xz*2.1+3)*.75+mottle(p.xz*9)*.3);
                        c.tone=lerp(dye*(.82+.25*big),float3(.06,.06,.062)*worn,gone*.75);c.tilt*=.3;
                    }
                    c.rough=.86;
                }else if(kind==5){c.tone*=.6+.8*cloud(p.xz*1.3);c.rough=.95;}
                else if(kind==3){c.tone*=.8+.35*mottle(uv*float2(2,12));c.rough=.6;}
                else if(kind==15){Lay(c,float2(atan2(m.z,m.x)*.5,p.y),12,1.4,dye,.8,.8);c.tone*=.8+.6*smoothstep(.4,.6,cloud(float2(m.x+m.z,p.y*1.6)*1.3));}
                else if(kind==12){c.tone*=.9+.2*mottle(uv*3);soak=.35;c.rough=.9;}
                else if(kind==11){c.metal=.6;c.rough=.42;c.tone*=.8+.3*dirt;}
                else if(kind==10){c.tone=dye*.12;c.rough=.06;gloss=1;}
                else if(kind==17){c.rough=.5;gloss=.55;}
                else if(kind==18){c.rough=.3;gloss=.3;c.glow=max(dye.r,max(dye.g,dye.b))>.55&&dye.g>.4?.05:.5;}
                else if(kind==13){c.hole=Lace(v.face,facew,floor(code/16));c.rough=.5;c.metal=.3;}
                else if(kind==14){
                    float4 leaf=SAMPLE_TEXTURE2D_GRAD(_Leaves,sampler_Leaves,v.face.xy,facex,facey);
                    c.hole=saturate((leaf.a-.42)*3.2+.5);
                    {float3 g=Lin(leaf.rgb);g=lerp(dot(g,float3(.3,.6,.1)).xxx,g,.3);c.tone=g*lerp(dot(dye,float3(.3,.6,.1)).xxx,dye,.55)*5.2;}c.rough=.6;soak=.55;open*=v.face.z;
                    lit*=saturate(v.face.z*1.5-.1);
                }else [branch]if(kind==26){
                    float3 wn=n;
                    // The face's own right and up: the ways its coordinates grow, however it has fallen.
                    float3 r1=cross(stepy,wn),r2=cross(wn,stepx);float s=dot(stepx,r1)<0?-1:1;
                    float3 tr=s*(r1*facex.x+r2*facey.x),tu=s*(r1*facex.y+r2*facey.y);
                    tr*=rsqrt(max(dot(tr,tr),1e-20));tu*=rsqrt(max(dot(tu,tu),1e-20));
                    float3 see=float3(dot(-dir,tr),dot(-dir,tu),dot(-dir,wn)),beam=float3(dot(sun.direction,tr),dot(sun.direction,tu),dot(sun.direction,wn));
                    Opening(c,lit,open,v.face,see,beam,dye,code,round((v.stock.w-26)*2000).xx,gloss);
                }else if(kind==27){
                    // Far houses: rows of windows worked out from the height alone.
                    c.rough=.85;
                    if(!flat_){
                        float2 g=float2(uv.x/2.9,(uv.y-4.4)/3.4);
                        float2 e=abs(frac(g)-.5);float2 w=uvw/float2(2.9,3.4);
                        float win=saturate((.19-e.x)/w.x+.5)*saturate((.34-e.y)/w.y+.5);
                        win=lerp(win,.26,saturate(max(w.x,w.y)*1.5-.5))*step(0,g.y+.5);
                        float k=rnd(floor(g)+floor(dye.rg*37));
                        c.tone*=.75+.5*dirt;
                        float ledge=1-smoothstep(.03,.06+w.y,abs(frac(g.y)-.12));
                        c.tone=lerp(c.tone*(1+.12*ledge),k>.6?dye*.5:float3(.035,.04,.045),win*.85);
                    }else c.tone*=.6+.75*cloud(p.xz*.35);
                }
                #ifdef _THIN
                if(c.hole<.02)discard;
                #endif
                // Dust that came down after a collapse: on everything that faces up, thinning outward.
                if(_FallenCount>0&&n.y>-.2){
                    float coat=0;
                    for(int i=0;i<(int)_FallenCount;i++){
                        float2 far=v.pos.xz-_Fallen[i].xy;
                        coat=max(coat,_Fallen[i].w*saturate(1.25-dot(far,far)/(_Fallen[i].z*_Fallen[i].z)*1.25));
                    }
                    if(coat>.005){
                        float2 q=v.pos.xz/_Metre;
                        float thick=saturate(coat*(.15+.85*saturate(n.y*1.3))*1.25-.95*(mottle(q*.45)*.5+mottle(q*1.7)*.5)+.12);
                        c.tone=lerp(c.tone,float3(.33,.29,.235)*(.86+.28*mottle(q*6.3)),thick*.72);
                        gloss*=1-thick*.9;c.metal*=1-thick;c.rough=lerp(c.rough,.95,thick);
                    }
                }
                float3 b=normalize(n+wr*c.tilt.x+wu*c.tilt.y);
                if(!leafy&&dot(n,dir)<0&&kind==13)b=-b;
                float nl=saturate(dot(b,sun.direction));
                if(soak>0)nl=max(nl,lerp(0,saturate(.45+.55*dot(b,sun.direction)),soak)*(leafy?1:.7));
                if(leafy)nl+=.55*pow(saturate(dot(-dir,sun.direction)),3);
                // Light from the sky, and light the sunny street throws back up.
                float3 fill=_SkyLight.rgb*(open*1.25+.12)*(.5+.5*b.y*.8+.1)+(_SunLight.rgb*float3(.105,.09,.07)*(.35+.65*open)+_SkyLight.rgb*.09)*(.75-.45*b.y);
                float3 light=_SunLight.rgb*nl*lit+fill;
                [branch]if(_Ember.w>0){
                    float3 to=_Ember.xyz-v.pos;float d2=dot(to,to)/(_EmberReach*_EmberReach);
                    light+=float3(4.6,1.5,.34)*_Ember.w*saturate(dot(b,to)*rsqrt(dot(to,to)+1e-4)*.75+.25)/(.35+d2*d2*.25+d2);
                }
                float3 base=c.tone*(1-c.metal);
                float3 col=base*light;
                float ndv=saturate(dot(b,dir))+1e-3;
                float3 F0=lerp(.04,c.tone,c.metal);
                float3 r=reflect(-dir,b);
                col+=Env(F0,c.rough,ndv)*Heaven(r,open)*(open*.7+.1)*(1-c.rough*.7);
                float3 h=normalize(sun.direction+dir);
                float a2=pow(max(c.rough,.16),4),d=saturate(dot(b,h));d=d*d*(a2-1)+1;
                col+=_SunLight.rgb*lit*saturate(dot(b,sun.direction))*min(a2/(3.14*d*d),60)*(F0+(1-F0)*pow(1-saturate(dot(h,dir)),5))*.25/max(.1,ndv);
                if(gloss>0){
                    // A clear coat: window glass and car lacquer.
                    float3 rr=reflect(-dir,n);
                    float fr=.045+.955*pow(1-saturate(dot(n,dir)),5);
                    col=col*(1-fr*gloss)+Heaven(rr,min(1,open+.25))*fr*gloss*1.25;
                    float s=pow(saturate(dot(n,h)),900);
                    col+=_SunLight.rgb*lit*s*gloss*5;
                }
                col+=c.tone*c.glow*_SunLight.r*.5;
                float far=-TransformWorldToView(v.pos).z;
                float veil=1-exp(-max(0,far-_Haze.w)*_SunLight.w);
                col=lerp(col,_Haze.rgb,veil);
                return half4(Develop(col),c.hole);
            }
            ENDHLSL
        }
        Pass {
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local_vertex _ _FLYING
            #pragma multi_compile_local_fragment _ _THIN
            float3 _LightDirection;
            struct V {float4 clip:SV_POSITION;float4 face:TEXCOORD0;float kind:TEXCOORD1;};
            V vert(float3 p:POSITION,float3 n:NORMAL,float4 stock:TEXCOORD0,float4 face:TEXCOORD1
                #ifdef _FLYING
                ,float4 start:TEXCOORD2,float4 flight:TEXCOORD3,float4 tumble:TEXCOORD4
                #endif
                ){
                V o;
                #ifdef _FLYING
                Fly(p,n,start,flight,tumble);
                #endif
                float3 w=TransformObjectToWorld(p),wn=TransformObjectToWorldNormal(n);
                if(stock.w>12.5&&stock.w<14.5)wn=0;
                float4 c=TransformWorldToHClip(ApplyShadowBias(w,wn,_LightDirection));
                #if UNITY_REVERSED_Z
                c.z=min(c.z,UNITY_NEAR_CLIP_VALUE*c.w);
                #else
                c.z=max(c.z,UNITY_NEAR_CLIP_VALUE*c.w);
                #endif
                o.clip=c;o.face=face;o.kind=stock.w;
                return o;
            }
            half4 frag(V v):SV_Target {
                #ifdef _THIN
                if(v.kind>13.5&&v.kind<14.5)clip(SAMPLE_TEXTURE2D(_Leaves,sampler_Leaves,v.face.xy).a-.45);
                else if(v.kind>12.5&&v.kind<13.5){uint2 i=(uint2)v.clip.xy;clip(v.face.y>v.face.w-.12||((i.x+i.y*2)%3)==0?1:-1);}
                #endif
                return 0;
            }
            ENDHLSL
        }
        Pass {
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local_vertex _ _FLYING
            #pragma multi_compile_local_fragment _ _THIN
            struct V {float4 clip:SV_POSITION;float4 face:TEXCOORD0;float kind:TEXCOORD1;};
            V vert(float3 p:POSITION,float4 stock:TEXCOORD0,float4 face:TEXCOORD1
                #ifdef _FLYING
                ,float4 start:TEXCOORD2,float4 flight:TEXCOORD3,float4 tumble:TEXCOORD4
                #endif
                ){V o;
                #ifdef _FLYING
                float3 n=float3(0,1,0);Fly(p,n,start,flight,tumble);
                #endif
                o.clip=TransformObjectToHClip(p);o.face=face;o.kind=stock.w;return o;}
            half4 frag(V v):SV_Target {
                #ifdef _THIN
                if(v.kind>13.5&&v.kind<14.5)clip(SAMPLE_TEXTURE2D(_Leaves,sampler_Leaves,v.face.xy).a-.42);
                else if(v.kind>12.5&&v.kind<13.5)clip(Lace(v.face,max(fwidth(v.face.xy),1e-4),0)-.5);
                #endif
                return 0;
            }
            ENDHLSL
        }
    }
}
