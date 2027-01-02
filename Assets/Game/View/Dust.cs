using System.Collections.Generic;
using UnityEngine;

namespace RuneSmash.Game {
    // Dust, smoke and small bits of a collapse on a photographic board. Each burst is one mesh made
    // once; the shaders carry it through its life from a clock, so nothing is moved here per frame.
    public sealed class Dust : MonoBehaviour {
        const int MostPuffs=480, MostCrumbs=300;   // soft spots alive at once, heaps of bits kept
        static Dust one;
        static Material paint;
        Transform world;
        readonly List<(GameObject g,float until,int puffs)> clouds=new();
        readonly List<GameObject> heaps=new();
        int puffs;
        float nextHit, nextLand, nextTidy;
        public static int Clouds=>one?one.clouds.Count:0;
        public static int Heaps=>one?one.heaps.Count:0;
        static bool On=>one&&one.world&&Mason.metre>0;
        void Awake(){one=this;}
        void OnDestroy(){if(one==this)one=null;}
        public void Begin(Transform to){world=to;clouds.Clear();heaps.Clear();patchCount=0;Lay();puffs=0;nextHit=nextLand=nextTidy=0;Shader.SetGlobalFloat("_Clock",Time.time);}
        void Update(){
            Shader.SetGlobalFloat("_Clock",Time.time);
            if(patchCount>0)Lay();
            for(int i=clouds.Count-1;i>=0;i--){
                if(clouds[i].g&&Time.time<clouds[i].until)continue;
                if(clouds[i].g){Destroy(clouds[i].g.GetComponent<MeshFilter>().sharedMesh);Destroy(clouds[i].g);}
                puffs-=clouds[i].puffs;clouds.RemoveAt(i);
            }
            if(Time.time>nextTidy){nextTidy=Time.time+.25f;Shard.Tidy();}
        }

        // ---- soft spots ----
        struct Puff {
            public Vector3 at,go;              // start and first speed
            public float born,life,small,large,rise,drag,heat,thick;
            public Color tone;
        }
        void Show(List<Puff> all){
            if(all.Count==0)return;
            // When the air is full already, only every second or third spot is added.
            int step=puffs>MostPuffs?4:puffs>MostPuffs/2?2:1;
            var eye=Camera.main?Camera.main.transform.forward:GetComponent<GameRoot>().cam.transform.forward;
            all.Sort((a,b)=>Vector3.Dot(b.at,eye).CompareTo(Vector3.Dot(a.at,eye)));
            var points=new List<Vector3>();var centre=new List<Vector4>();var go=new List<Vector4>();var grow=new List<Vector4>();var look=new List<Vector4>();
            var tones=new List<Color>();var order=new List<int>();
            float until=0;int count=0;
            var bounds=new Bounds(all[0].at,Vector3.zero);
            for(int i=0;i<all.Count;i+=step){
                var p=all[i];count++;
                int at=points.Count;float seed=Random.value;
                for(int k=0;k<4;k++){
                    points.Add(new Vector3(k==1||k==2?1:-1,k>1?1:-1,0));
                    centre.Add(new Vector4(p.at.x,p.at.y,p.at.z,Time.time+p.born));go.Add(new Vector4(p.go.x,p.go.y,p.go.z,p.life));
                    grow.Add(new Vector4(p.small,p.large,p.rise,p.drag));look.Add(new Vector4(seed,p.heat,p.thick*(step>1?1.3f:1),Random.Range(-.25f,.25f)));
                    tones.Add(p.tone);
                }
                order.Add(at);order.Add(at+2);order.Add(at+1);order.Add(at);order.Add(at+3);order.Add(at+2);
                until=Mathf.Max(until,Time.time+p.born+p.life);
                bounds.Encapsulate(new Bounds(p.at+p.go/p.drag*.5f+Vector3.up*p.rise*p.life*.5f,
                    new Vector3(Mathf.Abs(p.go.x),Mathf.Abs(p.go.y),Mathf.Abs(p.go.z))/p.drag+Vector3.up*p.rise*p.life+Vector3.one*p.large*2.4f));
            }
            var mesh=new Mesh{name="Dust"};
            mesh.SetVertices(points);mesh.SetUVs(0,centre);mesh.SetUVs(1,go);mesh.SetUVs(2,grow);mesh.SetUVs(3,look);mesh.SetColors(tones);
            mesh.SetTriangles(order,0);mesh.bounds=bounds;
            var g=new GameObject("Dust"){layer=2};
            g.transform.SetParent(world,false);
            g.AddComponent<MeshFilter>().sharedMesh=mesh;
            var r=g.AddComponent<MeshRenderer>();
            if(!paint){paint=new Material(Resources.Load<Shader>("PhotoDust")){name="Dust"};paint.SetTexture("_Grain",Art.Grain());}
            r.sharedMaterial=paint;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            clouds.Add((g,until,count));puffs+=count;
        }
        // ---- what stays ----
        // Dust that has come down lies on everything that faces up: up to twelve patches the city shader lays.
        const int MostPatches=12;
        static readonly int patchId=Shader.PropertyToID("_Fallen"), patchesId=Shader.PropertyToID("_FallenCount");
        readonly Vector4[] patches=new Vector4[MostPatches];
        readonly float[] patchGoal=new float[MostPatches];
        int patchCount;
        void Settle(Vector3 at,float reach,float much){
            int best=-1;float near=reach*.45f;
            for(int i=0;i<patchCount;i++){
                float d=Vector2.Distance(new Vector2(patches[i].x,patches[i].y),new Vector2(at.x,at.z));
                if(d<near){near=d;best=i;}
            }
            if(best<0&&patchCount<MostPatches){best=patchCount++;patches[best]=new Vector4(at.x,at.z,reach,0);patchGoal[best]=0;}
            if(best<0){
                // All taken: a faint one makes way for a collapse, otherwise the nearest stretches over the new place.
                int faint=0;near=float.MaxValue;
                for(int i=0;i<patchCount;i++){
                    if(patchGoal[i]<patchGoal[faint])faint=i;
                    float d=Vector2.Distance(new Vector2(patches[i].x,patches[i].y),new Vector2(at.x,at.z));
                    if(d<near){near=d;best=i;}
                }
                if(patchGoal[faint]<.4f&&much>patchGoal[faint]){best=faint;patches[best]=new Vector4(at.x,at.z,reach,0);patchGoal[best]=0;}
                else if(much<.3f)return;
                else{
                    float whole=Mathf.Max(patches[best].z,(near+reach+patches[best].z)/2);
                    var old=new Vector2(patches[best].x,patches[best].y);
                    var moved=Vector2.MoveTowards(old,new Vector2(at.x,at.z),whole-patches[best].z);
                    patches[best].x=moved.x;patches[best].y=moved.y;patches[best].z=whole;
                }
            }
            patches[best].z=Mathf.Max(patches[best].z,reach);
            patchGoal[best]=Mathf.Min(1,patchGoal[best]+much);
        }
        void Lay(){
            for(int i=0;i<patchCount;i++)patches[i].w=Mathf.MoveTowards(patches[i].w,patchGoal[i],Time.deltaTime*.22f);
            Shader.SetGlobalVectorArray(patchId,patches);Shader.SetGlobalFloat(patchesId,patchCount);
        }
        static Color Tone(Color c){
            // Dust is the wall ground fine: its colour, paler and greyer.
            float l=c.grayscale;
            return Color.Lerp(Color.Lerp(new Color(l,l,l),c,.45f),new Color(.72f,.67f,.59f),.62f);
        }
        static Vector3 Flat(float a)=>new(Mathf.Cos(a),0,Mathf.Sin(a));

        // ---- events ----
        // A part has gone to pieces: a thick burst round it, then a roll of dust along the street.
        public static void Break(Bounds b,Color wall,Vector3 point,float force){
            if(!On)return;
            float u=Mason.metre/.4f,size=b.size.magnitude;
            var tone=Tone(wall);var all=new List<Puff>();
            int n=Mathf.Clamp(Mathf.RoundToInt(10+size*3.2f/u),12,46);
            for(int i=0;i<n;i++){
                float a=Random.value*Mathf.PI*2;
                var rim=new Vector3(Mathf.Cos(a)*b.extents.x,Random.Range(-.9f,.9f)*b.extents.y,Mathf.Sin(a)*b.extents.z)*Random.Range(.85f,1.15f);
                var away=(rim.normalized+(b.center+rim-point).normalized*.6f);away.y*=.4f;
                float large=Random.Range(1.3f,3.1f)*u;
                all.Add(new Puff{at=b.center+rim,go=away*Random.Range(1.2f,4.2f)*u*Mathf.Clamp(force/3,.6f,1.5f),born=Random.value*Random.value*.5f,life=Random.Range(4f,9f),
                    small=large*.28f,large=large,rise=Random.Range(.02f,.22f)*u,drag=Random.Range(1.3f,2.4f),thick=Random.Range(.55f,.92f),tone=tone*Random.Range(.88f,1.08f)});
            }
            // The fall pushes air out at the foot of the house.
            float fall=Mathf.Sqrt(Mathf.Max(.1f,b.min.y)*2/9.81f);
            for(int i=0;i<n*2/3;i++){
                var way=Flat((i+Random.value)*Mathf.PI*3/n);
                var at=new Vector3(b.center.x,0,b.center.z)+Vector3.Scale(way,new Vector3(b.extents.x,0,b.extents.z))*1.05f+Vector3.up*Random.Range(.15f,.6f)*u;
                float large=Random.Range(1.5f,3.3f)*u;
                all.Add(new Puff{at=at,go=way*Random.Range(2.2f,5.5f)*u,born=fall*Random.Range(.7f,1.4f),life=Random.Range(4.5f,10f),small=large*.2f,large=large,
                    rise=Random.Range(.02f,.12f)*u,drag=Random.Range(1.1f,1.9f),thick=Random.Range(.5f,.85f),tone=tone*Random.Range(.9f,1.06f)});
            }
            one.Show(all);
            one.Settle(b.center,Mathf.Max(b.extents.x,b.extents.z)*1.15f+3.2f*u,.55f);
            one.Crumbs(b,wall,point,force,Mathf.Clamp(Mathf.RoundToInt(size*62/u),90,480));
        }
        // One wall or floor going to pieces among many: a puff of its own, and bits.
        static float nextPuff;
        public static void Crumble(Bounds b,Color wall,Vector3 point,float force){
            if(!On)return;
            float u=Mason.metre/.4f;
            one.Settle(new Vector3(b.center.x,0,b.center.z),2.6f*u+b.extents.magnitude,.07f);
            one.Crumbs(b,wall,point,force,one.heaps.Count>MostCrumbs/2?14:34);
            bool full=one.puffs>MostPuffs*.8f;
            if(Time.time<nextPuff&&Time.time>nextPuff-1)return;
            nextPuff=Time.time+(full?.12f:.03f);
            var tone=Color.Lerp(Tone(wall),new Color(.74f,.69f,.6f),.5f);var all=new List<Puff>();
            int n=full?4:9;
            for(int i=0;i<n;i++){
                var way=Flat(Random.value*Mathf.PI*2);float large=Random.Range(1.2f,2.9f)*u;
                all.Add(new Puff{at=b.center+Vector3.Scale(Random.insideUnitSphere,b.extents),go=(way*Random.Range(.7f,3.2f)+Vector3.up*Random.Range(-.2f,.6f))*u,born=Random.value*.25f,life=Random.Range(3.5f,8.5f),
                    small=large*.25f,large=large,rise=Random.Range(.02f,.2f)*u,drag=Random.Range(1.2f,2.2f),thick=Random.Range(.5f,.85f),tone=tone*Random.Range(.88f,1.08f)});
            }
            one.Show(all);
        }
        // A cut throws a thin sheet of dust out of the seam.
        public static void Seam(Bounds b,Plane plane,Color wall){
            if(!On)return;
            float u=Mason.metre/.4f;var tone=Tone(wall);var all=new List<Puff>();
            var x=Vector3.Cross(plane.normal,Mathf.Abs(plane.normal.y)>.9f?Vector3.right:Vector3.up).normalized;var z=Vector3.Cross(plane.normal,x);
            float wide=Mathf.Max(b.extents.x,b.extents.z);
            var mid=plane.ClosestPointOnPlane(b.center);
            for(int i=0;i<22;i++){
                float a=(i+Random.value)*Mathf.PI*2/22;
                var way=x*Mathf.Cos(a)+z*Mathf.Sin(a);
                var at=b.ClosestPoint(mid+way*wide*1.5f);at=plane.ClosestPointOnPlane(at);
                float large=Random.Range(.6f,1.5f)*u;
                all.Add(new Puff{at=at,go=way*Random.Range(.8f,2.6f)*u,born=Random.value*.25f,life=Random.Range(1.6f,3.6f),small=large*.2f,large=large,
                    rise=Random.Range(0,.1f)*u,drag=2.2f,thick=Random.Range(.3f,.6f),tone=tone});
            }
            one.Show(all);
            var seam=new Bounds(mid,new Vector3(b.size.x,.3f*u,b.size.z));
            one.Settle(mid,wide+1.4f*u,.16f);
            one.Crumbs(seam,wall,mid,1.2f,70);
        }
        // A whole piece of a house came down: a skirt of dust rolls out from under it.
        public static void Land(Vector3 at,Bounds b,float speed){
            if(!On||Time.time<one.nextLand)return;
            one.nextLand=Time.time+.16f;
            float u=Mason.metre/.4f,k=Mathf.Clamp(speed/5,.55f,1.4f);
            var all=new List<Puff>();
            int n=Mathf.Clamp(Mathf.RoundToInt((b.extents.x+b.extents.z)*3.2f/u),6,26);
            float reach=Mathf.Max(b.extents.x,b.extents.z);
            for(int i=0;i<n;i++){
                var way=Flat((i+Random.value)*Mathf.PI*2/n);
                var from=new Vector3(b.center.x+way.x*b.extents.x,at.y+Random.Range(.05f,.5f)*u,b.center.z+way.z*b.extents.z);
                // Most of it where it touched.
                from=Vector3.Lerp(from,at+way*reach*.25f,Random.Range(0,.75f));
                float large=Random.Range(1.3f,3f)*u*Mathf.Sqrt(k);
                all.Add(new Puff{at=from,go=(way*Random.Range(1.5f,4.6f)+Vector3.up*Random.Range(.1f,1))*u*k,born=Random.value*.3f,life=Random.Range(3.5f,8f),small=large*.22f,large=large,
                    rise=Random.Range(.03f,.16f)*u,drag=Random.Range(1.1f,2f),thick=Random.Range(.5f,.85f),tone=new Color(.71f,.66f,.58f)*Random.Range(.88f,1.07f)});
            }
            one.Show(all);
        }
        // Something heavy landed.
        public static void Hit(Vector3 at,float speed,float weight){
            if(!On||Time.time<one.nextHit)return;
            one.nextHit=Time.time+.05f;
            float u=Mason.metre/.4f,k=Mathf.Clamp(Mathf.Sqrt(weight)*.5f,.35f,1.4f)*Mathf.Clamp(speed/6,.5f,1.5f);
            var all=new List<Puff>();int n=Mathf.RoundToInt(3+7*k);
            for(int i=0;i<n;i++){
                float large=Random.Range(.7f,1.9f)*k*u;
                var way=Flat(Random.value*Mathf.PI*2);
                all.Add(new Puff{at=at+Vector3.up*.1f*u,go=(way*Random.Range(.8f,3.4f)+Vector3.up*Random.Range(.1f,.7f))*k*u,born=Random.value*.12f,life=Random.Range(1.8f,4.5f),
                    small=large*.25f,large=large,rise=Random.Range(.01f,.1f)*u,drag=Random.Range(1.4f,2.4f),thick=Random.Range(.3f,.65f),tone=new Color(.68f,.64f,.57f)*Random.Range(.9f,1.08f)});
            }
            one.Show(all);
        }
        // A charge: a ball of fire that turns to dark smoke and climbs.
        public static bool Blast(Vector3 p,float radius,Vector3 open){
            if(!On)return false;
            var all=new List<Puff>();
            for(int i=0;i<20;i++){
                var way=(Random.onUnitSphere+Vector3.up*.35f).normalized;
                float large=radius*Random.Range(.4f,.8f);
                all.Add(new Puff{at=p+(way*.1f+open*.5f)*radius,go=way*radius*Random.Range(1.4f,3.6f),born=Random.value*.06f,life=Random.Range(1.4f,3.4f),small=large*.3f,large=large,
                    rise=Random.Range(.15f,.5f)*radius*.4f,drag=3.4f,heat=Random.Range(.7f,1.3f),thick=.95f,tone=new Color(.27f,.25f,.24f)*Random.Range(.8f,1.25f)});
            }
            for(int i=0;i<18;i++){
                // The column that goes on rising from the hole.
                float large=radius*Random.Range(.5f,1f);
                all.Add(new Puff{at=p+(Random.insideUnitSphere*.3f+open*1.1f)*radius,go=(Random.insideUnitSphere*1.1f+open*.5f)*radius,born=.25f+i*.13f,life=Random.Range(3f,5.5f),small=large*.25f,large=large*Random.Range(.9f,1.5f),
                    rise=Random.Range(.5f,.95f)*Mason.metre/.4f,drag=1.5f,heat=i<6?.35f:0,thick=Random.Range(.28f,.55f),tone=new Color(.43f,.405f,.375f)*Random.Range(.85f,1.2f)});
            }
            one.Show(all);
            return true;
        }

        // ---- also on a painted board ----
        static bool Ready=>one&&one.world;
        // A small charge: a spit of fire and a ball of pale smoke.
        public static void Burst(Vector3 p,float radius){
            if(!Ready)return;
            var all=new List<Puff>();
            for(int i=0;i<11;i++){
                var way=(Random.onUnitSphere+Vector3.up*.5f).normalized;bool fire=i<5;float large=radius*Random.Range(.35f,.7f);
                all.Add(new Puff{at=p+way*radius*.12f,go=way*radius*Random.Range(1.6f,4f),born=fire?0:Random.value*.1f,life=fire?Random.Range(.7f,1.5f):Random.Range(1.6f,3.4f),small=large*.3f,large=large*(fire?.9f:1.25f),
                    rise=radius*.12f,drag=3.6f,heat=fire?Random.Range(.7f,1.15f):0,thick=.85f,tone=(fire?new Color(.34f,.31f,.29f):new Color(.66f,.63f,.58f))*Random.Range(.88f,1.12f)});
            }
            one.Show(all);
        }
        // White smoke thrown out evenly in the air.
        public static void Pop(Vector3 p,float r){
            if(!Ready)return;
            var all=new List<Puff>();
            for(int i=0;i<16;i++){
                var way=Random.onUnitSphere;float large=r*Random.Range(.5f,1);
                all.Add(new Puff{at=p+way*r*.2f,go=way*r*Random.Range(1.5f,5),life=Random.Range(.9f,2.2f),small=large*.3f,large=large,rise=0,drag=3.4f,heat=i<5?.8f:0,thick=.8f,tone=new Color(.93f,.93f,.92f)});
            }
            one.Show(all);
        }
        // Dust that is drawn in from all round towards one place and is gone when it gets there.
        public static void Draw(Vector3 to,float far,Vector3 axis,float core,int count){
            if(!Ready)return;
            var all=new List<Puff>();
            for(int i=0;i<count;i++){
                var from=Random.onUnitSphere;from-=axis*Vector3.Dot(from,axis)*.5f;from=from.normalized*far*Random.Range(.45f,.95f);
                if(to.y+from.y<.2f)from.y=.2f-to.y;
                float life=Random.Range(.9f,1.5f),drag=.9f,large=far*Random.Range(.1f,.2f);
                // It gets as far as the rim in its time.
                var way=-from*(1-core*2.4f/from.magnitude)+Vector3.Cross(axis,from)*.25f;
                all.Add(new Puff{at=to+from,go=way*drag/(1-Mathf.Exp(-drag*life)),born=Random.value*.14f,life=life,small=large,large=large*.25f,rise=0,drag=drag,thick=Random.Range(.3f,.55f),tone=new Color(.74f,.71f,.67f)*Random.Range(.85f,1.1f)});
            }
            one.Show(all);
        }

        // The mouth of a hole that opens: dust off the cracks first, then breathed up out of it and over the rim.
        public static void Well(Vector3 at,float r,float down,int count,bool fall){
            if(!Ready)return;
            var all=new List<Puff>();
            for(int i=0;i<count;i++){
                var way=Flat(Random.value*Mathf.PI*2);float far=fall?Mathf.Sqrt(Random.value)*.98f:Random.Range(.55f,1.02f),large=r*(fall?Random.Range(.16f,.4f):Random.Range(.06f,.13f));
                all.Add(new Puff{at=at+way*r*far+Vector3.up*(fall?-down*Random.Range(.1f,.6f)*(1-far*.6f):r*.01f),
                    go=(way*Random.Range(.05f,.5f)*far+Vector3.up*(fall?Random.Range(.12f,.55f):Random.Range(.05f,.2f)))*r,born=Random.value*.1f,life=fall?Random.Range(2.2f,5f):Random.Range(.9f,1.8f),small=large*.3f,large=large,
                    rise=r*.02f,drag=Random.Range(1.3f,2.3f),thick=fall?Random.Range(.25f,.55f):Random.Range(.35f,.6f),tone=new Color(.66f,.58f,.48f)*Random.Range(.85f,1.1f)});
            }
            one.Show(all);
        }

        // ---- a falling rock ----
        // Fire torn off its flanks that turns to smoke and hangs where it was.
        public static void Trail(Vector3 at,float r,Vector3 v,float heat,int count,bool smoulder){
            if(!Ready)return;
            var all=new List<Puff>();var way=v.normalized;
            for(int i=0;i<count;i++){
                var side=Vector3.ProjectOnPlane(Random.onUnitSphere,way).normalized;
                float large=r*Random.Range(.55f,1.05f);
                if(smoulder){
                    all.Add(new Puff{at=at+Random.insideUnitSphere*r,go=v*Random.Range(.6f,1.3f),life=Random.Range(3f,5f),small=large*.3f,large=large*1.5f,
                        rise=r*.35f,drag=1.2f,heat=heat,thick=Random.Range(.2f,.4f),tone=new Color(.33f,.31f,.3f)*Random.Range(.8f,1.2f)});
                    continue;
                }
                all.Add(new Puff{at=at-way*r*Random.Range(.1f,.9f)+side*r*Random.Range(.3f,.8f),go=v*Random.Range(.25f,.6f)+side*r*Random.Range(.1f,.7f),life=Random.Range(.7f,1.3f),
                    small=large*.55f,large=large*.9f,rise=r*.1f,drag=2.4f,heat=heat*Random.Range(.75f,1.15f),thick=.9f,tone=new Color(.22f,.2f,.19f)});
                if(i==0)all.Add(new Puff{at=at-way*r*1.1f+side*r*.3f,go=v*.16f+side*r*.25f,born=.12f,life=Random.Range(2.8f,5f),small=large*.6f,large=large*1.6f,
                    rise=r*.08f,drag=1.6f,heat=.35f,thick=Random.Range(.35f,.6f),tone=new Color(.36f,.34f,.325f)*Random.Range(.85f,1.15f)});
            }
            one.Show(all);
        }
        // Chains burst: a flash of gold dust off every side.
        public static void Spark(Bounds b,float much){
            if(!Ready)return;
            var all=new List<Puff>();float r=Mathf.Clamp(b.size.magnitude*.16f,.6f,6);
            for(int i=0;i<26;i++){
                var way=Random.onUnitSphere;var at=b.ClosestPoint(b.center+Vector3.Scale(way,b.size));float large=r*Random.Range(.35f,.8f);
                all.Add(new Puff{at=at,go=way*r*Random.Range(1.2f,3.4f),life=Random.Range(.5f,1.1f),small=large*.25f,large=large,rise=0,drag=3,heat=.75f+.5f*much,thick=.5f,tone=new Color(.95f,.78f,.35f)});
            }
            one.Show(all);
        }
        // Where it strikes. ground: a wall of dust rolls out along the street as well.
        public static void Impact(Vector3 at,Vector3 back,float r,bool ground,bool few=false){
            if(!Ready)return;
            var all=new List<Puff>();
            for(int i=0;i<16;i+=few?3:1){
                var way=(Random.onUnitSphere+back*.9f).normalized;float large=r*Random.Range(.5f,1.1f);
                all.Add(new Puff{at=at+way*r*.4f,go=way*r*Random.Range(1.2f,3.2f),born=Random.value*.08f,life=Random.Range(1.6f,3.6f),small=large*.3f,large=large,
                    rise=r*.12f,drag=3,heat=i<9?Random.Range(.6f,1.2f):0,thick=.85f,tone=new Color(.42f,.38f,.34f)*Random.Range(.8f,1.2f)});
            }
            if(ground){
                for(int i=0;i<40;i+=few?4:1){
                    var way=Flat((i+Random.value)*Mathf.PI/20);float large=r*Random.Range(.6f,1.25f);
                    all.Add(new Puff{at=at+way*r*.9f+Vector3.up*r*.12f,go=way*r*Random.Range(1.6f,4.4f)+Vector3.up*r*Random.Range(.05f,.7f),born=Random.value*.25f,life=Random.Range(4f,9f),small=large*.25f,large=large,
                        rise=r*.05f,drag=Random.Range(1.2f,2f),thick=Random.Range(.5f,.85f),tone=new Color(.68f,.62f,.53f)*Random.Range(.88f,1.07f)});
                }
                if(On){
                    one.Settle(at,r*3.2f,few?.12f:.5f);
                    one.Crumbs(new Bounds(at+Vector3.up*r*.3f,new Vector3(r*1.7f,r*.4f,r*1.7f)),new Color(.42f,.37f,.31f),at-Vector3.up*r,3.4f,few?36:220);
                }
            }
            one.Show(all);
        }

        // ---- bits ----
        void Crumbs(Bounds b,Color wall,Vector3 point,float force,int count){
            float u=Mason.metre;
            // A street already full of bits needs fewer new ones.
            count=Mathf.RoundToInt(count/(1+heaps.Count/50f));
            var piles=new Dictionary<Part,(Mason m,Bounds reach)>();Mason open=null;Bounds wide=default;
            Color32 skin=Color.Lerp(wall,new Color(.7f,.65f,.58f),.25f),brick=new Color32(164,102,74,255),stone=new Color32(178,168,150,255),grey=new Color32(150,145,136,255);
            float g=-Physics.gravity.y;
            int placed=0;
            for(int i=0;i<count;i++){
                var from=b.center+new Vector3(Random.Range(-1f,1f)*b.extents.x,Random.Range(-1f,1f)*b.extents.y,Random.Range(-1f,1f)*b.extents.z);
                var away=from-b.center;away.y=0;
                var go=(away.normalized*Random.Range(.2f,2.2f)+(from-point).normalized*Random.Range(0,1.4f))*force*.75f+Vector3.up*Random.Range(-.3f,2.2f)+Random.insideUnitSphere*.6f;
                // Follow the throw in short straight steps to where it comes down.
                float time=0;Vector3 at=from;bool down=false;Part on=null;Vector3 end=from;
                for(int k=0;k<14&&!down;k++){
                    const float dt=.14f;
                    var next=from+go*(time+dt)+.5f*(time+dt)*(time+dt)*Physics.gravity;
                    float floor=Sinkholes.Floor(next);
                    if(next.y<=floor){float f=Mathf.Clamp01((at.y-floor)/Mathf.Max(1e-4f,at.y-next.y));end=Vector3.Lerp(at,next,f);time+=dt*f;down=true;break;}
                    if(Solid(at,next-at,Vector3.Distance(at,next),out var hit)){
                        end=hit.point;time+=dt*hit.distance/Mathf.Max(1e-4f,Vector3.Distance(at,next));
                        if(hit.normal.y<.5f){
                            // Against a wall: it drops to the foot of it.
                            if(!Solid(hit.point+hit.normal*.12f,Vector3.down,60,out hit))break;
                            end=hit.point;
                            time=(go.y+Mathf.Sqrt(Mathf.Max(0,go.y*go.y+2*g*(from.y-end.y))))/g;
                        }
                        on=hit.collider.GetComponent<Part>();down=true;break;
                    }
                    at=next;time+=dt;
                }
                if(!down||time<.02f)continue;
                placed++;
                float size=Mathf.Lerp(.08f,.85f,Mathf.Pow(Random.value,3f))*u;
                end.y+=size*.22f;
                // The speed that really ends there.
                go=(end-from-.5f*time*time*Physics.gravity)/time;
                float pick=Random.value;
                var dye=pick<.3f?skin:pick<.62f?brick:pick<.84f?stone:grey;int kind=pick<.84f?28:25;
                Mason m;Bounds reach;
                if(on&&!on.chunk){if(piles.TryGetValue(on,out var pile)){m=pile.m;reach=pile.reach;}else{m=new Mason();reach=new Bounds(from,Vector3.zero);}}
                else{m=open??=new Mason();reach=wide.size==default?new Bounds(from,Vector3.zero):wide;}
                // A pile on a part lives in the space of that part.
                var spot=from;
                if(on&&!on.chunk){var t=on.transform;spot=t.InverseTransformPoint(from);go=t.InverseTransformVector(go);}
                m.Crumb(spot,Time.time+Random.value*.1f,go,time,size,dye,kind);
                reach.Encapsulate(from);reach.Encapsulate(end);reach.Encapsulate(from+Vector3.up*Mathf.Max(0,go.y*go.y/(2*g)));
                if(on&&!on.chunk)piles[on]=(m,reach);else wide=reach;
            }
            if(Shot.timing)Debug.Log($"TIME bits {placed}/{count} piles {piles.Count}");
            if(open!=null&&!open.Empty)Keep(open.Scatter(world,wide));
            foreach(var pile in piles){
                var local=pile.Value.reach;local.center=pile.Key.transform.InverseTransformPoint(local.center);
                float most=local.size.magnitude;local.size=Vector3.one*most;
                Keep(pile.Value.m.Scatter(pile.Key.transform,local));
            }
        }
        static readonly RaycastHit[] struck=new RaycastHit[24];
        // The first thing on the way that does not move.
        static bool Solid(Vector3 from,Vector3 way,float far,out RaycastHit hit){
            hit=default;bool any=false;
            int n=Physics.RaycastNonAlloc(from,way,struck,far,1);
            for(int i=0;i<n;i++)if(!struck[i].rigidbody&&(!any||struck[i].distance<hit.distance)){hit=struck[i];any=true;}
            return any;
        }
        void Keep(GameObject g){
            heaps.RemoveAll(x=>!x);
            heaps.Add(g);
            while(heaps.Count>MostCrumbs){Drop(heaps[0]);heaps.RemoveAt(0);}
        }
        static void Drop(GameObject g){if(!g)return;Destroy(g.GetComponent<MeshFilter>().sharedMesh);g.transform.SetParent(null);Destroy(g);}
        // Bits lying on a part go when it does.
        public static void Sweep(Transform part){
            for(int i=part.childCount-1;i>=0;i--)if(part.GetChild(i).name=="Crumbs")Drop(part.GetChild(i).gameObject);
        }
    }
    // A loose piece of a storey. Raises dust where it first comes down.
    public sealed class Shard : MonoBehaviour {
        public const int Moving=320, Most=1000;   // bodies left to the physics, and pieces lying about in all
        static readonly List<Shard> all=new();
        public static int count=>all.Count;
        int hits;
        float born;
        void OnEnable(){all.Add(this);born=Time.time;}
        internal void Stir()=>born=Time.time;   // it is on its way again
        void OnDisable(){all.Remove(this);}
        // Rubble that has come to rest on the street stops being simulated once there is a lot of it,
        // and past the limit the oldest small pieces go.
        public static void Tidy(){
            int moving=0;
            foreach(var s in all)if(s.GetComponent<Rigidbody>())moving++;
            for(int i=0;i<all.Count&&moving>Moving;i++){
                var body=all[i].GetComponent<Rigidbody>();
                if(!body||body.isKinematic||Time.time-all[i].born<5||!body.IsSleeping()&&body.linearVelocity.sqrMagnitude>.01f||all[i].transform.position.y>2.5f*Mason.metre)continue;
                Destroy(body);moving--;
            }
            int over=all.Count-Most;
            if(over<=0)return;
            var old=all.GetRange(0,all.Count*2/3);
            old.Sort((a,b)=>Size(a).CompareTo(Size(b)));
            for(int i=0;i<over&&i<old.Count;i++){
                Destroy(old[i].GetComponent<MeshFilter>().sharedMesh);
                old[i].gameObject.SetActive(false);Destroy(old[i].gameObject);
            }
        }
        static float Size(Shard s)=>s.GetComponent<Renderer>().bounds.size.sqrMagnitude;
        void OnCollisionEnter(Collision c){
            float speed=c.relativeVelocity.magnitude;
            if(hits>1||speed<2.6f||c.contactCount==0)return;
            hits++;
            if(Random.value<.5f)Dust.Hit(c.GetContact(0).point,speed*.8f,.6f);
        }
    }
}
