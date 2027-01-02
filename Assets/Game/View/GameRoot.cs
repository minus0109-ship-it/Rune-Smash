using System.Collections.Generic;
using UnityEngine;

namespace RuneSmash.Game {
    // Entry point of the new game. The world is rebuilt from map data for every round,
    // so restoring a map never depends on reloading the scene.
    public sealed class GameRoot : MonoBehaviour {
        public static string map="Eixample";
        public Camera cam;
        public Run run;
        public Bombs bombs;
        public Sling sling;
        public Meteors meteors;
        public TimeLock locks;
        public Clusters clusters;
        public BlackHoles holes;
        public Sinkholes sinks;
        public GameObject Lawn=>lawn;
        public Transform World=>world;
        public readonly List<Structure> structures=new();
        Transform world;
        float yaw=24,pitch=27,distance=58;
        Vector3 focus=new Vector3(0,4,0);
        string opened;
        GameObject lawn;
        public bool wide;  // a board with its own ground, much larger than one village
        public bool real;  // a photographic board: true sizes, real surfaces, seen through a long lens
        public float Board=>board;
        public float Tall=>tall;
        public bool Tower=>real&&tall>30;   // a board with something far taller than houses
        static readonly float steady=1/3f;
        public float FocusY=>focus.y;
        public bool shadeless;   // for timing only
        float board=300, tall=16;   // tall: top of the highest building on a photographic board
        Light sun;
        float reach=120;   // how far the camera can back away on this map
        enum Mode { Idle, Wait, Cut, Aim, Cancelled }
        Mode mode;
        Vector2 press;
        float started;
        LineRenderer stroke;

        public bool Casting=>mode==Mode.Wait||mode==Mode.Cut||mode==Mode.Aim;
        public bool Busy=>Casting||bombs.Count>0||sling.busy||meteors.Active||clusters.Active||holes.Active||sinks.Active||locks.Letting;

        void Awake(){
            Time.timeScale=1;
            cam=new GameObject("Orbit").AddComponent<Camera>();cam.tag="MainCamera";
            cam.gameObject.AddComponent<AudioListener>();gameObject.AddComponent<Sound>();gameObject.AddComponent<Photo>();gameObject.AddComponent<Dust>();
            cam.fieldOfView=39;cam.nearClipPlane=.12f;cam.farClipPlane=900;
            cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.72f,.83f,.945f);
            sun=new GameObject("Afternoon").AddComponent<Light>();
            sun.type=LightType.Directional;sun.transform.rotation=Quaternion.Euler(49,-36,0);
            sun.intensity=1.05f;sun.color=new Color(1,.94f,.87f);sun.shadows=LightShadows.Soft;
            RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight=new Color(.42f,.46f,.52f);
            // The hand-painted shader always blends towards linear fog.
            RenderSettings.fog=true;RenderSettings.fogMode=FogMode.Linear;
            RenderSettings.fogColor=cam.backgroundColor;
            var ground=GameObject.CreatePrimitive(PrimitiveType.Cube);
            lawn=ground;ground.name="Ground";ground.transform.SetParent(transform);
            ground.transform.position=Vector3.down*.5f;ground.transform.localScale=new Vector3(300,1,300);
            ground.GetComponent<Renderer>().sharedMaterial=Art.Paint("8DB44F");
            stroke=gameObject.AddComponent<LineRenderer>();stroke.sharedMaterial=Art.Paint("FFC54A");
            stroke.startWidth=stroke.endWidth=.025f;stroke.positionCount=2;stroke.enabled=false;
            sling=gameObject.AddComponent<Sling>();sling.Setup(cam);sling.onImpact=SpearHit;
            bombs=gameObject.AddComponent<Bombs>();
            meteors=gameObject.AddComponent<Meteors>();
            locks=gameObject.AddComponent<TimeLock>();
            clusters=gameObject.AddComponent<Clusters>();
            holes=gameObject.AddComponent<BlackHoles>();
            sinks=gameObject.AddComponent<Sinkholes>();
            run=gameObject.AddComponent<Run>();
            gameObject.AddComponent<Hud>();
            Reload();
        }
        // Meshes made for the old world outlive its objects; free them once those are gone.
        static System.Collections.IEnumerator Sweep(){yield return null;yield return Resources.UnloadUnusedAssets();}
        // Start a round: throw the old world away and read the original map again.
        public void Reload(){
            if(world){world.gameObject.SetActive(false);Destroy(world.gameObject);StartCoroutine(Sweep());}
            structures.Clear();
            bombs.Clear();sling.Cancel();locks.Clear();meteors.Clear();clusters.Clear();holes.Clear();sinks.Clear();
            mode=Mode.Idle;stroke.enabled=false;
            world=new GameObject("World").transform;
            world.SetParent(transform);
            GetComponent<Dust>().Begin(world);
            var def=Maps.Load(map,out var error);
            if(def==null)Debug.LogError(error);
            else{
                Scale.Apply(def);
                Mason.metre=def.metre;real=def.metre>0;
                sun.transform.rotation=Quaternion.Euler(real?def.camera?.sun!=null&&def.camera.sun.Length>=2?new Vector3(def.camera.sun[0],def.camera.sun[1],0):Photo.SunTurn:new Vector3(49,-36,0));
                wide=def.scenery!=null&&def.scenery.Length>0;lawn.SetActive(!wide);
                Mason.Scenery(def.scenery,world);
                // The street is a thin sheet; solid ground under it stops rubble pressed hard from slipping through.
                if(real){
                    var bed=new GameObject("Bed").AddComponent<BoxCollider>();
                    bed.transform.SetParent(world,false);bed.size=new Vector3(400,8,400);bed.center=new Vector3(0,-4.01f,0);
                }
                tall=16;
                foreach(var s in def.structures){
                    structures.Add(Structure.Build(s,world));
                    foreach(var p in s.parts)tall=Mathf.Max(tall,(s.at!=null&&s.at.Length>1?s.at[1]:0)+p.at[1]+p.size[1]/2);
                }
                // A map sets the view when it is first opened. Later rounds keep the player's view.
                var view=def.camera;
                if(opened!=map&&view!=null&&view.distance>0){
                    yaw=view.yaw;pitch=Mathf.Clamp(view.pitch,5,75);reach=Mathf.Max(120,view.distance*1.3f);distance=Mathf.Clamp(view.distance,10,reach);
                    if(view.focus!=null&&view.focus.Length>=3)focus=new Vector3(view.focus[0],view.focus[1],view.focus[2]);
                    cam.fieldOfView=view.fov>0?view.fov:39;
                }
                opened=map;
                board=real?100:300;
                // When a big collapse is too much for the machine it runs a little slower instead of in jerks.
                Time.maximumDeltaTime=real?.06f:steady;
                GetComponent<Photo>().Begin(def.metre,view!=null?view.distance:0);
            }
            run.Begin();
            bombs.radiusScale=1+.2f*Progress.Rank(Progress.PowerRank);
            bombs.forceScale=1+.25f*Progress.Rank(Progress.PowerRank);
            Frame();
        }
        // The boards in the order the B key and the button go through them.
        static readonly string[] boards={"Eixample","Sagrada","Barcelona"};
        public static string Next=>boards[(System.Array.IndexOf(boards,map)+1)%boards.Length];
        public static string Title(string name)=>name switch{"Barcelona"=>"바르셀로나 보기","Sagrada"=>"사그라다 파밀리아 보기",_=>"실사 교차로 보기"};
        public void Open(string name){map=name;Reload();}
        public void Look(float turn,float tilt,float back,Vector3 at){yaw=turn;pitch=tilt;distance=back;focus=at;Frame();}
        // Slide over the map with WASD, the arrow keys or the middle button.
        void Pan(){
            float x=(Held(KeyCode.D,KeyCode.RightArrow)?1:0)-(Held(KeyCode.A,KeyCode.LeftArrow)?1:0);
            float z=(Held(KeyCode.W,KeyCode.UpArrow)?1:0)-(Held(KeyCode.S,KeyCode.DownArrow)?1:0);
            x*=Time.unscaledDeltaTime*.7f;z*=Time.unscaledDeltaTime*.7f;
            if(Input.GetMouseButton(2)){x-=Input.GetAxisRaw("Mouse X")*.03f;z-=Input.GetAxisRaw("Mouse Y")*.03f;}
            // A church is too tall to look at from one height.
            float y=!Tower?0:(Input.GetKey(KeyCode.E)?1:0)-(Input.GetKey(KeyCode.Q)?1:0);
            if(y!=0)focus.y=Mathf.Clamp(focus.y+y*Time.unscaledDeltaTime*.35f*distance,1,tall);
            if(x==0&&z==0)return;
            focus+=Quaternion.Euler(0,yaw,0)*new Vector3(x,0,z)*distance;
            float limit=real?32:reach*.5f;
            focus.x=Mathf.Clamp(focus.x,-limit,limit);focus.z=Mathf.Clamp(focus.z,-limit,limit);
        }
        // Get the walls and floors of a house ready before it is hit: the one under the pointer, then
        // those standing next to one that is coming down.
        float nextLook;Structure pointed;
        void Warm(){
            if(!real)return;
            if(Time.unscaledTime>=nextLook){
                nextLook=Time.unscaledTime+.1f;
                pointed=Physics.Raycast(cam.ScreenPointToRay(Input.mousePosition),out var hit,cam.farClipPlane,1)&&hit.collider.GetComponent<Part>() is {} p&&p.structure?p.structure:null;
                if(!pointed||!pointed.Closed){
                    pointed=null;
                    foreach(var s in structures){
                        if(!s.bones||s.bones.Quiet)continue;
                        foreach(var o in structures)if(o.Closed&&o.Beside(s)&&!o.Warm(0)){pointed=o;break;}
                        if(pointed)break;
                    }
                }
            }
            if(pointed&&pointed.Closed)pointed.Warm(Casting?6:3);
        }
        static bool Held(KeyCode a,KeyCode b)=>Input.GetKey(a)||Input.GetKey(b);
        public Structure Spawn(StructureDef def){
            var s=Structure.Build(def,world);
            structures.Add(s);
            return s;
        }
        float shade=-1;
        void OnDestroy(){
            if(shade>=0&&UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline is UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset urp)urp.shadowDistance=shade;
        }
        void Frame(){
            var rot=Quaternion.Euler(pitch,yaw,0);
            var shake=meteors?meteors.Shake*distance*Mathf.Tan(cam.fieldOfView*.5f*Mathf.Deg2Rad)*2.6f:default;
            cam.transform.SetPositionAndRotation(focus-rot*Vector3.forward*distance+rot*shake,rot);
            // A long lens stands far off. Starting its view just short of the houses keeps the whole
            // shadow map on what can be seen.
            float near=.12f;
            if(real){
                near=distance-46;
                for(int i=0;i<8;i++)near=Mathf.Min(near,Vector3.Dot(new Vector3((i&1)>0?38:-38,(i&2)>0?tall:0,(i&4)>0?38:-38)-cam.transform.position,cam.transform.forward)-1);
                if(Tower){
                    // Looking at the doors from low down: the street and the roofs in front (18 units) stay in the picture.
                    float half=Mathf.Tan(cam.fieldOfView*.5f*Mathf.Deg2Rad),dip=-cam.transform.forward.y+half*cam.transform.up.y;
                    if(dip>0)near=Mathf.Min(near,(cam.transform.position.y-18)/dip-1);
                }
                // What is in the air may pass in front of all that.
                void Room(Vector3 at,float r)=>near=Mathf.Min(near,Vector3.Dot(at-cam.transform.position,cam.transform.forward)-r);
                if(holes){
                    if(meteors.Active)foreach(var (at,r) in meteors.Seen())Room(at,r);
                    foreach(var (at,r) in clusters.Seen())Room(at,r);
                    if(holes.Active)Room(holes.centre,holes.Width);
                }
                near=Mathf.Max(.3f,near);
            }
            cam.nearClipPlane=near;
            // Shadows reach as far as the board does, however far the camera backs away.
            if(UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline is UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset urp){
                if(shade<0)shade=urp.shadowDistance;
                urp.shadowDistance=shadeless?0:real?distance+46+tall:Mathf.Max(shade,distance+reach*.4f);
            }
            RenderSettings.fogStartDistance=distance+40;
            RenderSettings.fogEndDistance=distance+170;
        }
        void SpearHit(RaycastHit hit,Vector3 impulse){
            var p=hit.collider.GetComponent<Part>();
            if(p&&p.structure){
                var struck=p.structure;
                if(struck.Held)locks.Trigger(struck,hit.point,1,impulse);
                if(struck.Open())p=struck.Nearest(hit.point);
                p.structure.Hit();p.structure.Strike(p,hit.point,impulse.magnitude*Tuning.SpearShock);
                p.structure.Shatter(p,hit.point,impulse*.12f,3.2f);
            }else if(hit.rigidbody)hit.rigidbody.AddForceAtPosition(impulse*.2f,hit.point,ForceMode.Impulse);
        }
        void CancelCast(){
            if(mode==Mode.Idle||mode==Mode.Cancelled)return;
            sling.Cancel();stroke.enabled=false;mode=Mode.Cancelled;
            run.Tell("시전 취소",.6f);
        }
        void OnApplicationFocus(bool active){if(!active&&sling)CancelCast();}
        bool PlaceSling(Vector2 screen){
            if(!Physics.Raycast(cam.ScreenPointToRay(screen),out var hit,cam.farClipPlane,1)||hit.normal.y<.55f)return false;
            sling.Place(hit.point);
            return true;
        }
        void BombAt(Vector2 screen){
            if(!Physics.Raycast(cam.ScreenPointToRay(screen),out var hit,cam.farClipPlane,1))return;
            if(!hit.collider.GetComponent<Part>()){run.Tell("건물에 설치하세요");return;}
            var near=bombs.Near(hit.point);
            if(near!=null){
                if(near.level>=3)run.Tell("최대 단계입니다");
                else if(run.Pay(Tuning.UpgradeCost))bombs.Upgrade(near);
                return;
            }
            if(run.spare>0){run.spare--;run.Struck();}
            else if(!run.Pay(Tuning.BombCost))return;
            bombs.Place(hit);
        }
        // Time stops for what lies under this point of the screen.
        public bool LockAt(Vector2 screen)=>Physics.Raycast(cam.ScreenPointToRay(screen),out var hit,cam.farClipPlane,1)&&locks.Use(hit,run.Pay);
        // The rock aims at what lies under this point of the screen.
        public bool MeteorAt(Vector2 screen){
            if(meteors.Active){run.Tell("메테오가 떨어지고 있습니다");return false;}
            if(!Physics.Raycast(cam.ScreenPointToRay(screen),out var hit,cam.farClipPlane,1))return false;
            if(!run.Pay(Tuning.MeteorCost))return false;
            meteors.Call(hit,world,yaw);
            return true;
        }
        // The other great spells, each called onto what lies under this point of the screen.
        public bool ShowerAt(Vector2 screen){
            if(meteors.Active){run.Tell("메테오가 떨어지고 있습니다");return false;}
            if(!Aimed(screen,Tuning.ShowerCost,out var hit))return false;
            meteors.Shower(hit,world,yaw);return true;
        }
        public bool ClusterAt(Vector2 screen){
            if(clusters.Active){run.Tell("미사일이 날아가고 있습니다");return false;}
            if(!Aimed(screen,Tuning.ClusterCost,out var hit))return false;
            clusters.Call(hit,world,yaw,cam);return true;
        }
        public bool HoleAt(Vector2 screen){
            if(holes.Active){run.Tell("블랙홀이 열려 있습니다");return false;}
            if(!Aimed(screen,Tuning.HoleCost,out var hit))return false;
            holes.Call(hit,world,cam);return true;
        }
        // Aimed at a building it opens under the middle of it.
        public bool SinkAt(Vector2 screen){
            if(sinks.Active){run.Tell("땅이 꺼지고 있습니다");return false;}
            if(!Physics.Raycast(cam.ScreenPointToRay(screen),out var hit,cam.farClipPlane,1))return false;
            var at=hit.point;Structure aim=null;
            if(hit.collider.GetComponent<Part>() is {} p&&p.structure&&!p.chunk){aim=p.structure;var plot=aim.Plot().center;at=new Vector3(plot.x,0,plot.y);}
            if(!sinks.Fits(at,aim,out float radius,out float top,out string why)){run.Tell(why);return false;}
            if(!run.Pay(Tuning.SinkCost))return false;
            sinks.Call(at,radius,top,world,yaw);return true;
        }
        bool Aimed(Vector2 screen,int cost,out RaycastHit hit)=>Physics.Raycast(cam.ScreenPointToRay(screen),out hit,cam.farClipPlane,1)&&run.Pay(cost);
        void Update(){
            Warm();
            if(Input.GetKeyDown(KeyCode.B)){Open(Next);return;}
            if(Input.GetKeyDown(KeyCode.M))Sound.Toggle();
            if(Input.GetKeyDown(KeyCode.V))Meteors.Toggle();
            if(Input.GetKeyDown(KeyCode.R)){run.Restart();return;}
            if(Input.GetKeyDown(KeyCode.Return)||Input.GetKeyDown(KeyCode.KeypadEnter)){
                if(run.state==Run.State.Settled)run.Choose(-1);else run.RequestSettle();
                return;
            }
            Vector2 now=Input.mousePosition;
            bool left=Input.GetMouseButton(0),right=Input.GetMouseButton(1);
            float wheel=Input.mouseScrollDelta.y;
            if(mode==Mode.Cancelled){
                // Both buttons must be released before the next cast.
                if(!left&&!right)mode=Mode.Idle;
                return;
            }
            if(mode!=Mode.Idle&&(right||Input.GetKeyDown(KeyCode.Escape))){CancelCast();return;}
            if(mode==Mode.Idle){
                if(right){
                    yaw+=Input.GetAxisRaw("Mouse X")*4;
                    pitch=Mathf.Clamp(pitch-Input.GetAxisRaw("Mouse Y")*2.5f,5,75);
                }
                distance=Mathf.Clamp(distance-wheel*Mathf.Max(2,distance*.07f),10,reach);
                Pan();
                Frame();
                if(Input.GetKeyDown(KeyCode.F)&&!right&&!sling.busy&&run.state==Run.State.Playing&&!Hud.Over(now)){MeteorAt(now);return;}
                if(Input.GetKeyDown(KeyCode.T)&&!right&&!sling.busy&&run.state==Run.State.Playing&&!Hud.Over(now)){LockAt(now);return;}
                if(!right&&!sling.busy&&run.state==Run.State.Playing&&!Hud.Over(now)){
                    if(Input.GetKeyDown(KeyCode.G)){ShowerAt(now);return;}
                    if(Input.GetKeyDown(KeyCode.C)){ClusterAt(now);return;}
                    if(Input.GetKeyDown(KeyCode.X)){HoleAt(now);return;}
                    if(Input.GetKeyDown(KeyCode.Z)){SinkAt(now);return;}
                }
                if(Input.GetMouseButtonDown(0)&&!right&&!sling.busy&&run.state==Run.State.Playing&&!Hud.Over(now)){
                    press=now;started=Time.unscaledTime;mode=Mode.Wait;
                }
                return;
            }
            Vector2 d=now-press;
            if(mode==Mode.Wait){
                if(Time.unscaledTime-started>=Tuning.Hold){
                    if(run.mana<Tuning.SpearCost){run.Tell("마나가 부족합니다");mode=Mode.Idle;return;}
                    if(!PlaceSling(press)){run.Tell("평평한 곳을 길게 누르세요");mode=Mode.Idle;return;}
                    mode=Mode.Aim;
                }else if(d.magnitude>Tuning.Tolerance)mode=Mode.Cut;
            }
            if(mode==Mode.Aim){
                float tilt=(Input.GetKey(KeyCode.UpArrow)||Input.GetKey(KeyCode.W)?1:0)-(Input.GetKey(KeyCode.DownArrow)||Input.GetKey(KeyCode.S)?1:0);
                sling.AdjustPitch(wheel*Tuning.WheelDegrees+tilt*32*Time.deltaTime);
                Vector3 pull=cam.transform.right*d.x+Vector3.ProjectOnPlane(cam.transform.forward,Vector3.up).normalized*d.y;
                sling.Aim(pull,Mathf.Max(0,d.magnitude-Tuning.Tolerance)/(Screen.height*Tuning.Pull));
            }
            if(mode==Mode.Cut){
                stroke.enabled=true;
                float ahead=real?cam.nearClipPlane*1.02f:4;
                stroke.startWidth=stroke.endWidth=.00625f*ahead*(real?.5f:1);
                stroke.SetPosition(0,cam.ScreenToWorldPoint(new Vector3(press.x,press.y,ahead)));
                stroke.SetPosition(1,cam.ScreenToWorldPoint(new Vector3(now.x,now.y,ahead)));
            }
            if(left)return;
            if(mode==Mode.Aim){
                // Letting go without pulling costs nothing.
                if(sling.power>.01f&&run.Pay(Tuning.SpearCost)){sling.Fire();Sound.Cut();}else sling.Cancel();
            }else if(mode==Mode.Cut&&d.magnitude>Tuning.Tolerance){
                if(run.mana<Tuning.CutCost)run.Tell("마나가 부족합니다");
                else if(Cut.Stroke(cam,press,now,run.Struck)>0){run.Pay(Tuning.CutCost);Sound.Cut();}
            }else if(mode==Mode.Wait)BombAt(now);
            mode=Mode.Idle;stroke.enabled=false;
        }
    }
}
