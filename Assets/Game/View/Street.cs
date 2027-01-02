using UnityEngine;

namespace RuneSmash.Game {
    // Ready-made things of a photographic board, where sizes are true to life: windows and
    // railings as single faces the shader gives depth to, trees, vehicles and people.
    public sealed partial class Mason {
        // Game units to one real metre on the board being built. 0: a painted board.
        public static float metre;
        Vector3 home;   // where the part stands in its building, so patterns run on across parts
        const int Pane=26, Lace=13, Leaf=14;
        int pass;       // trees: 0 wood, 1 leaves
        static Material photo, photoCore, photoThin, photoRubble;
        static Material Photo=>photo?photo:photo=Developed(0);
        static Material PhotoCore=>photoCore?photoCore:photoCore=Developed(1);
        static Material PhotoRubble=>photoRubble?photoRubble:photoRubble=Developed(2);
        static Material PhotoThin{get{
            if(!photoThin){photoThin=Developed(0);photoThin.name="Photo city thin";photoThin.EnableKeyword("_THIN");photoThin.SetFloat("_Cover",1);photoThin.renderQueue=2450;}
            return photoThin;
        }}
        static Texture2DArray looks, forms;
        const int Layers=13;
        static Material Developed(float core){
            var m=new Material(Resources.Load<Shader>("Photo City")){name=core>0?"Photo city core":"Photo city"};
            if(!looks){looks=Stack("look");forms=Stack("form");}
            m.SetTexture("_Looks",looks);m.SetTexture("_Forms",forms);
            m.SetTexture("_Leaves",Resources.Load<Texture2D>("Real/leaves"));
            m.SetFloat("_Core",core);
            return m;
        }
        static Texture2DArray Stack(string what){
            Texture2DArray all=null;
            for(int i=0;i<Layers;i++){
                var one=Resources.Load<Texture2D>($"Real/{i:00}_{what}");
                if(!all)all=new Texture2DArray(one.width,one.height,Layers,one.format,true,true){name=what,anisoLevel=4,filterMode=FilterMode.Trilinear,wrapMode=TextureWrapMode.Repeat};
                for(int m=0;m<all.mipmapCount;m++)Graphics.CopyTexture(one,0,m,all,i,m);
                Resources.UnloadAsset(one);
            }
            return all;
        }

        static float Chance(int seed){seed=(seed^61)^(seed>>16);seed*=9;seed^=seed>>4;seed*=0x27d4eb2d;seed^=seed>>15;return (seed&0xffff)/65536f;}
        static int Seed(Vector3 p)=>Mathf.RoundToInt(p.x*731)*73856093^Mathf.RoundToInt(p.y*733)*19349663^Mathf.RoundToInt(p.z*739)*83492791;
        void Vertex(Vector3 p,Vector3 n,int kind,Color32 dye,Vector4 face){
            points.Add(p);normals.Add(n);stock.Add(new Vector4(p.x+home.x,p.y+home.y,p.z+home.z,kind));dyes.Add(dye);faces.Add(face);
        }
        // One flat face seen from the side n points to. The face carries real metres from the middle of its foot.
        void Face(Vector3 foot,Vector3 right,Vector3 up,Vector3 n,float w,float h,int kind,Color32 dye,float luck=0){
            int at=points.Count;
            float rw=w/metre,rh=h/metre;
            Vertex(foot-right*w/2,n,kind,dye,new Vector4(-rw/2,0,rw,rh));Vertex(foot+right*w/2,n,kind,dye,new Vector4(rw/2,0,rw,rh));
            Vertex(foot+right*w/2+up*h,n,kind,dye,new Vector4(rw/2,rh,rw,rh));Vertex(foot-right*w/2+up*h,n,kind,dye,new Vector4(-rw/2,rh,rw,rh));
            // Each window carries its own luck in the fraction of its kind.
            if(luck>0)for(int i=at;i<at+4;i++){var s=stock[i];s.w=kind+Mathf.Floor(luck*800)/2000;stock[i]=s;}
            bool turned=Vector3.Dot(Vector3.Cross(right*w+up*h,up*h-right*w),n)<0;
            order.Add(at);order.Add(at+(turned?2:1));order.Add(at+(turned?1:2));
            order.Add(at);order.Add(at+(turned?3:2));order.Add(at+(turned?2:3));
        }
        // True when the detail was one of these. A face looks along its own +z.
        bool Prop(DetailDef d,Vector3 at,Vector3 du,Vector3 dv,int nu,int nv,Color32 dye){
            if(d.shape is not("pane" or "lace" or "tree" or "car" or "person" or "block"))return false;
            var size=V(d.size,Vector3.one);
            var turn=Quaternion.Euler(V(d.turn));
            for(int j=0;j<nv;j++)for(int i=0;i<nu;i++){
                var p=at+du*i+dv*j;
                int seed=Seed(p+home);
                switch(d.shape){
                    case "pane":
                        // Sort of window in the high half of alpha, its own chance in the low half.
                        dye.a=(byte)(Mathf.Clamp(d.sides,0,15)*16+(int)(Chance(seed)*16));
                        Face(p,turn*Vector3.left,turn*Vector3.up,turn*Vector3.forward,size.x,size.y,Pane,dye,Chance(seed+1));break;
                    case "lace":
                        dye.a=(byte)(Mathf.Clamp(d.sides,0,15)*16);
                        Face(p,turn*Vector3.left,Vector3.up,turn*Vector3.forward,size.x,size.y,Lace,dye);break;
                    case "block":Block(p,d,size.y,dye,Kind(d.material));break;
                    case "tree":Tree(p,size,seed,dye,d.sides);break;
                    case "car":Car(Matrix4x4.TRS(p,turn,Vector3.one*metre),size/metre,d.sides,dye,seed);break;
                    case "person":Person(Matrix4x4.TRS(p,turn,Vector3.one*metre),seed,dye);break;
                }
            }
            return true;
        }

        // An upright solid over any outline; cells holds the triangles of its top.
        void Block(Vector3 foot,DetailDef d,float h,Color32 dye,int kind){
            int n=d.plan.Length/2;
            Vector3 P(int i,float y)=>foot+new Vector3(d.plan[i*2],y,d.plan[i*2+1]);
            for(int i=0;i<n;i++){
                Vector3 a=P(i,0),b=P((i+1)%n,0),up=Vector3.up*h;
                var inside=(a+b)/2+up/2-new Vector3(b.z-a.z,0,a.x-b.x).normalized;
                Tri(a,b,b+up,inside,dye,kind);Tri(a,b+up,a+up,inside,dye,kind);
            }
            for(int i=0;i+2<d.cells.Length;i+=3)Tri(P(d.cells[i],h),P(d.cells[i+1],h),P(d.cells[i+2],h),foot+Vector3.down*99,dye,kind);
        }

        static readonly Vector2[] octagon=Plan("cylinder",Vector3.one,8,null), dodecagon=Plan("cylinder",Vector3.one,12,null);
        static Vector2[] Sized(Vector2[] plan,float x,float z){
            var own=new Vector2[plan.Length];
            for(int i=0;i<own.Length;i++)own[i]=new Vector2(plan[i].x*x,plan[i].y*z);
            return own;
        }
        void Limb(Vector3 a,Vector3 b,float ra,float rb,Color32 dye,int kind){
            var to=Matrix4x4.TRS((a+b)/2,Quaternion.FromToRotation(Vector3.up,b-a),Vector3.one);
            Prism(to,Sized(octagon,ra*2,ra*2),(b-a).magnitude,new[]{rb/ra,rb/ra},null,dye,kind);
        }
        // A street tree: size is crown width, full height. Leaf cards are lit as one rounded crown.
        void Tree(Vector3 foot,Vector3 size,int seed,Color32 dye,int cards){
            float R(int k)=>Chance(seed+k*7919);
            float wide=size.x/2,tall=size.y,u=metre;
            var bark=new Color32(150,140,118,255);
            var lean=new Vector3(R(1)-.5f,0,R(2)-.5f)*.5f*u;
            var fork=foot+Vector3.up*tall*.36f+lean;
            if(pass==0)Limb(foot,fork,.17f*u,.11f*u,bark,15);
            var middle=foot+Vector3.up*tall*.66f+lean*1.5f;
            float high=tall*.35f;
            int arms=5;
            for(int i=0;i<arms;i++){
                float a=(i+R(10+i)*.7f)*Mathf.PI*2/arms;
                var tip=middle+new Vector3(Mathf.Cos(a)*wide*.62f,high*(R(20+i)*.9f-.25f),Mathf.Sin(a)*wide*.62f);
                if(pass==0)Limb(fork,tip,.075f*u,.025f*u,bark,15);
            }
            if(pass==0)return;
            if(cards<=0)cards=110;
            for(int i=0;i<cards;i++){
                float a=R(100+i*5)*Mathf.PI*2,b=Mathf.Asin(R(101+i*5)*1.75f-.75f),r=.5f+.5f*Mathf.Sqrt(R(102+i*5));
                // The crown is a few lobes rather than one ball.
                r*=.8f+.2f*Mathf.Sin(a*3+R(3)*6)*Mathf.Cos(b*2);
                var way=new Vector3(Mathf.Cos(a)*Mathf.Cos(b),Mathf.Sin(b),Mathf.Sin(a)*Mathf.Cos(b));
                var c=middle+Vector3.Scale(way,new Vector3(wide,high,wide))*r;
                float s=(1.15f+R(103+i*5)*.75f)*u*(size.x/(6*u)*.35f+.65f);
                var turn=Quaternion.LookRotation(way+new Vector3(R(104+i*5)-.5f,R(105+i*5)*.6f,R(106+i*5)-.5f)*1.3f,Vector3.up)*Quaternion.Euler(0,0,R(107+i*5)*360);
                var n=(way+Vector3.up*.35f).normalized;
                // Deep and low leaves see less of the sky.
                float open=Mathf.Clamp01(.42f+.5f*r*(.6f+.4f*way.y)+(R(108+i*5)-.5f)*.2f);
                int at=points.Count;
                Vector3 x=turn*Vector3.right*s/2,y=turn*Vector3.up*s/2;
                Vertex(c-x-y,n,Leaf,dye,new Vector4(0,0,open,0));Vertex(c+x-y,n,Leaf,dye,new Vector4(1,0,open,0));
                Vertex(c+x+y,n,Leaf,dye,new Vector4(1,1,open,0));Vertex(c-x+y,n,Leaf,dye,new Vector4(0,1,open,0));
                order.Add(at);order.Add(at+1);order.Add(at+2);order.Add(at);order.Add(at+2);order.Add(at+3);
            }
        }

        // A closed skin over rings of points, lit smoothly except where a ring is doubled.
        void Loft(Matrix4x4 to,Vector3[][] rings,System.Func<int,int,(Color32,int)> look){
            int n=rings[0].Length;
            var at=new Vector3[rings.Length][];
            for(int i=0;i<rings.Length;i++){at[i]=new Vector3[n];for(int j=0;j<n;j++)at[i][j]=to.MultiplyPoint3x4(rings[i][j]);}
            var mid=Vector3.zero;foreach(var r in at)foreach(var p in r)mid+=p/(rings.Length*n);
            Vector3 Out(Vector3 a,Vector3 b,Vector3 c,Vector3 d){
                var v=Vector3.Cross(c-a,d-b);if(Vector3.Dot(v,(a+b+c+d)/4-mid)<0)v=-v;return v.normalized;
            }
            var flat=new Vector3[rings.Length-1,n];
            for(int i=0;i+1<rings.Length;i++)for(int j=0;j<n;j++){int k=(j+1)%n;flat[i,j]=Out(at[i][j],at[i][k],at[i+1][k],at[i+1][j]);}
            Vector3 Smooth(int i,int j,Vector3 own){
                var v=own;
                for(int a=-1;a<=0;a++)for(int b=-1;b<=0;b++){
                    int x=i+a,y=(j+b+n)%n;
                    if(x<0||x>=rings.Length-1)continue;
                    if(Vector3.Dot(flat[x,y],own)>.72f)v+=flat[x,y];
                }
                return v.normalized;
            }
            for(int i=0;i+1<rings.Length;i++)for(int j=0;j<n;j++){
                int k=(j+1)%n,start=points.Count;var f=flat[i,j];
                var (dye,kind)=look(i,j);
                Vertex(at[i][j],Smooth(i,j,f),kind,dye,default);Vertex(at[i][k],Smooth(i,k,f),kind,dye,default);
                Vertex(at[i+1][k],Smooth(i+1,k,f),kind,dye,default);Vertex(at[i+1][j],Smooth(i+1,j,f),kind,dye,default);
                bool turned=Vector3.Dot(Vector3.Cross(at[i][k]-at[i][j],at[i+1][k]-at[i][j]),f)<0;
                order.Add(start);order.Add(start+(turned?2:1));order.Add(start+(turned?1:2));
                order.Add(start);order.Add(start+(turned?3:2));order.Add(start+(turned?2:3));
            }
            for(int end=0;end<2;end++){
                var r=at[end==0?0:rings.Length-1];var (dye,kind)=look(end==0?-1:rings.Length-1,0);
                for(int j=2;j<n;j++)Tri(r[0],r[j-1],r[j],mid,dye,kind);
            }
        }
        // Real metres; the vehicle looks along +z and stands on y 0.
        // 0 hatchback, 1 saloon, 2 tall car, 3 van, 4 taxi, 5 bus, 6 lorry, 7 motorcycle
        void Car(Matrix4x4 to,Vector3 size,int sort,Color32 dye,int seed){
            float w=size.x/2,h=size.y,l=size.z/2;
            Color32 black=new(20,21,23,255),glass=new(26,32,37,255),grey=new(120,122,124,255),white=new(235,238,240,255),red=new(150,12,10,255),yellow=new(246,190,20,255);
            void Bit(Vector3 at,Vector3 s,Color32 c,int kind)=>Prism(to*Matrix4x4.Translate(at),Plan("box",s,0,null),s.y,null,null,c,kind);
            void Wheel(float x,float z,float r,float wide){
                var turn=to*Matrix4x4.TRS(new Vector3(x,r,z),Quaternion.Euler(0,0,90),Vector3.one);
                Prism(turn,Sized(dodecagon,r*2,r*2),wide,null,null,black,0);
                Prism(turn,Sized(dodecagon,r*1.25f,r*1.25f),wide+.02f,null,null,grey,11);
            }
            if(sort==7){
                Wheel(0,l*.68f,.3f,.13f);Wheel(0,-l*.68f,.3f,.16f);
                Bit(new Vector3(0,.55f,-.1f),new Vector3(.34f,.42f,l*1.05f),dye,17);
                Bit(new Vector3(0,.84f,-.3f),new Vector3(.3f,.12f,.75f),black,0);
                Bit(new Vector3(0,.8f,l*.5f),new Vector3(.4f,.62f,.16f),dye,17);
                Bit(new Vector3(0,1.08f,l*.46f),new Vector3(.66f,.05f,.06f),black,11);
                if(Chance(seed+5)>.5f)Bit(new Vector3(0,1.02f,-l*.72f),new Vector3(.42f,.32f,.4f),black,17);
                return;
            }
            if(sort==5||sort==6||sort==3){
                float foot=sort==3?.28f:.35f,wheel=sort==3?.34f:.48f;
                Vector3[] Ring(float z,float top,float wide){
                    float r=.16f,x=w*wide;
                    return new[]{new Vector3(-x,foot,z),new(x,foot,z),new(x,top*.5f,z),new(x*.985f,top-r,z),new(x*.93f,top-.03f,z),new(x*.7f,top,z),new(-x*.7f,top,z),new(-x*.93f,top-.03f,z),new(-x*.985f,top-r,z),new(-x,top*.5f,z)};
                }
                if(sort==3){
                    Loft(to,new[]{Ring(-l,h*.97f,.98f),Ring(-l+.1f,h,1),Ring(l*.42f,h,1),Ring(l*.62f,h*.95f,.97f),Ring(l*.8f,h*.58f,.97f),Ring(l*.97f,h*.48f,.93f),Ring(l,h*.4f,.9f)},
                        (i,j)=>(i==3&&j>=2&&j<=8?glass:dye,i==3&&j>=2&&j<=8?10:17));
                    foreach(int s in new[]{-1,1})Bit(new Vector3(s*w*.975f,h*.68f,l*.3f),new Vector3(.06f,h*.24f,l*.34f),glass,10);
                }else if(sort==5){
                    // City bus: glass band all round, roof units.
                    Loft(to,new[]{Ring(-l,h*.98f,.97f),Ring(-l+.15f,h,1),Ring(l-.3f,h,1),Ring(l,h*.97f,.95f)},(i,j)=>(j==4||j==5||j==6?white:dye,17));
                    foreach(int s in new[]{-1,1})Bit(new Vector3(s*w*.985f,h*.6f,0),new Vector3(.08f,h*.34f,l*1.9f),glass,10);
                    Bit(new Vector3(0,h*.56f,l),new Vector3(w*1.75f,h*.5f,.06f),glass,10);Bit(new Vector3(0,h*.66f,-l),new Vector3(w*1.6f,h*.26f,.06f),glass,10);
                    Bit(new Vector3(0,h+.12f,-l*.35f),new Vector3(w*1.3f,.24f,2.4f),white,0);Bit(new Vector3(0,h+.09f,l*.4f),new Vector3(w*1.2f,.18f,1.6f),grey,0);
                    Bit(new Vector3(0,h*.89f,l+.02f),new Vector3(w*1.2f,.26f,.05f),new Color32(255,150,40,255),18);
                }else{
                    Loft(to,new[]{Ring(l*.58f,h*.72f,.9f),Ring(l*.62f,h*.78f,.93f),Ring(l*.86f,h*.76f,.93f),Ring(l*.98f,h*.44f,.93f),Ring(l,h*.36f,.9f)},(i,j)=>(i==2&&j>=2&&j<=8?glass:dye,i==2&&j>=2&&j<=8?10:17));
                    foreach(int s in new[]{-1,1})Bit(new Vector3(s*w*.91f,h*.56f,l*.74f),new Vector3(.06f,h*.2f,l*.2f),glass,10);
                    Bit(new Vector3(0,h*.56f,-l*.22f),new Vector3(w*2,h*.86f,l*1.52f),white,0);Bit(new Vector3(0,.5f,-l*.1f),new Vector3(w*1.5f,.3f,l*1.7f),black,0);
                }
                foreach(int s in new[]{-1,1}){
                    Wheel(s*(w-.13f),l*.66f,wheel,.26f);Wheel(s*(w-.13f),-l*.6f,wheel,.26f);
                    Bit(new Vector3(s*w*.74f,h*.24f+.1f,l),new Vector3(.3f,.16f,.08f),white,18);Bit(new Vector3(s*w*.84f,h*.3f,-l),new Vector3(.14f,.34f,.08f),red,18);
                }
                return;
            }
            bool taxi=sort==4,tail=sort==0||sort==2;
            float belt=h*(sort==2?.6f:.62f),hood=h*(sort==2?.58f:.55f),sill=.24f;
            Color32 body=taxi?black:dye;
            // Lower body, back to front.
            Vector3[] Hull(float z,float wide,float top,float low){
                float x=w*wide;
                return new[]{new Vector3(-x*.9f,low,z),new(x*.9f,low,z),new(x,low+.16f,z),new(x,top*.66f,z),new(x*.965f,top-.05f,z),new(x*.84f,top,z),new(-x*.84f,top,z),new(-x*.965f,top-.05f,z),new(-x,top*.66f,z),new(-x,low+.16f,z)};
            }
            float boot=tail?belt*1.02f:belt*.97f;
            var hull=new[]{Hull(-l,.84f,boot*.78f,sill+.14f),Hull(-l+.09f,.93f,boot*.94f,sill+.03f),Hull(-l*.72f,1,boot,sill),Hull(-l*.3f,1,belt,sill),Hull(l*.08f,1,belt,sill),Hull(l*.42f,1,hood*1.06f,sill),
                Hull(l*.78f,.97f,hood*.97f,sill),Hull(l*.94f,.88f,hood*.82f,sill+.02f),Hull(l,.74f,hood*.62f,sill+.1f)};
            Loft(to,hull,(i,j)=>(taxi&&(i==3||i==2)&&(j>=2&&j<=3||j>=7&&j<=8)?yellow:j==0?black:body,j==0?0:17));
            // Cabin: glass all round under a painted roof.
            float back=tail?-l*.9f:-l*.62f,rear=tail?-l*.66f:-l*.34f,front=l*.14f,screen=l*.46f,low=belt-.04f;
            Vector3[] Cabin(float y,float wide,float z0,float z1){
                float x=w*wide,r=.1f;
                return new[]{new Vector3(-x+r,y,z0),new(x-r,y,z0),new(x,y,z0+r),new(x,y,(z0+z1)/2),new(x,y,z1-r),new(x-r,y,z1),new(-x+r,y,z1),new(-x,y,z1-r),new(-x,y,(z0+z1)/2),new(-x,y,z0+r)};
            }
            Loft(to,new[]{Cabin(low,.93f,back,screen),Cabin(h*.93f,.77f,rear-.03f,front+.05f),Cabin(h*.985f,.7f,rear+.06f,front-.06f),Cabin(h,.52f,rear+.25f,front-.25f)},(i,j)=>i==0?(glass,10):(body,17));
            foreach(int s in new[]{-1,1}){
                // Pillars.
                foreach(float k in new[]{0f,1f,2f}){
                    float zl=Mathf.Lerp(back+.1f,screen-.1f,k/2),zh=Mathf.Lerp(rear+.03f,front-.03f,k/2);
                    Vector3 a=to.MultiplyPoint3x4(new Vector3(s*w*.935f,low,zl)),b=to.MultiplyPoint3x4(new Vector3(s*w*.775f,h*.94f,zh));
                    Limb(a,b,.035f*metre,.035f*metre,body,17);
                }
                float r=sort==2?.35f:.32f;
                Wheel(s*(w-.1f),l*.62f,r,.22f);Wheel(s*(w-.1f),-l*.6f,r,.22f);
                Bit(new Vector3(s*w*.66f,hood*.76f,l*.955f),new Vector3(.36f,.13f,.12f),white,18);
                Bit(new Vector3(s*w*.74f,boot*.76f,-l*.985f),new Vector3(.3f,.15f,.1f),red,18);
                Bit(new Vector3(s*(w+.07f),belt+.03f,l*.33f),new Vector3(.16f,.12f,.1f),body,17);
            }
            Bit(new Vector3(0,hood*.5f,l*.985f),new Vector3(w*1.05f,.16f,.06f),black,0);
            Bit(new Vector3(0,boot*.55f,-l),new Vector3(.5f,.11f,.03f),white,0);
            if(taxi)Bit(new Vector3(0,h+.07f,(front+rear)/2),new Vector3(.5f,.13f,.16f),new Color32(120,255,140,255),18);
        }
        static readonly Color32[] trousers={new(38,44,60,255),new(28,28,31,255),new(92,84,72,255),new(60,74,96,255),new(150,140,122,255)},
            hair={new(28,22,18,255),new(70,46,28,255),new(120,112,104,255),new(150,112,66,255)},
            skin={new(206,158,128,255),new(176,124,92,255),new(112,76,54,255),new(222,178,150,255)};
        void Person(Matrix4x4 to,int seed,Color32 coat){
            float R(int k)=>Chance(seed+k*104729);
            float tall=1.58f+R(1)*.25f,stride=(R(2)-.35f)*.5f;
            var leg=trousers[(int)(R(3)*trousers.Length)];var head=skin[(int)(R(4)*skin.Length)];
            Vector3 P(float x,float y,float z)=>to.MultiplyPoint3x4(new Vector3(x,y*tall,z));
            float m=metre;
            foreach(int s in new[]{-1,1}){
                Limb(P(s*.1f,.02f,s*stride*.9f),P(s*.085f,.5f,0),.07f*m,.095f*m,leg,12);
                Limb(P(s*.25f,.47f,-s*stride*.6f),P(s*.19f,.81f,0),.045f*m,.06f*m,coat,12);
                Prism(to*Matrix4x4.Translate(new Vector3(s*.1f,.035f,s*stride*.9f+.05f)),Plan("box",new Vector3(.09f,0,.26f),0,null),.07f,null,null,new Color32(30,28,28,255),0);
            }
            Prism(to*Matrix4x4.Translate(new Vector3(0,tall*.65f,0)),Sized(octagon,.36f,.25f),tall*.36f,new[]{1.18f,1f},null,coat,12);
            Ball(to*Matrix4x4.Translate(new Vector3(0,tall*.925f,.01f)),new Vector3(.19f,.26f,.22f),head,0);
            Ball(to*Matrix4x4.Translate(new Vector3(0,tall*.95f,-.025f)),new Vector3(.215f,.24f,.23f),hair[(int)(R(5)*hair.Length)],0);
            if(R(6)>.6f)Prism(to*Matrix4x4.Translate(new Vector3(.02f,tall*.66f,-.2f)),Plan("box",new Vector3(.3f,0,.16f),0,null),.42f,null,null,coat.r>120?leg:new Color32(150,60,40,255),12);
        }
    }
}
