using System.Collections;
using UnityEngine;

namespace RuneSmash.Game {
    // Build self-check: started with -gameShot "<png path>", the player saves one frame and quits.
    // -gameMap <name> or -gameMapFile "<json>" opens another map first, and
    // -gameViews "yaw,pitch,distance,x,y,z[,wait];..." saves one numbered picture per view.
    // Without the argument nothing is created.
    public sealed class Shot : MonoBehaviour {
        internal static bool timing;
        string path;
        int shots;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Arm(){
            var args=System.Environment.GetCommandLineArgs();
            int at=System.Array.IndexOf(args,"-gameShot");
            if(at<0||at+1>=args.Length)return;
            new GameObject("Shot").AddComponent<Shot>().path=args[at+1];
        }
        static IEnumerator Follow(GameRoot root){
            var m=root.meteors.Last;if(!m)yield break;
            var took=new System.Collections.Generic.List<float>();float began=Time.time,last=-1;
            while(m&&Time.time-began<22){
                yield return null;took.Add(Time.unscaledDeltaTime*1000);
                if(Time.time-last<.5f)continue;
                last=Time.time;
                Debug.Log($"TIME meteor t={Time.time-began:0.0} {m.state} at={m.Eye} v={m.velocity.magnitude:0.0} crust={m.Crust} broken={m.broken} pushed={m.pushed} path={m.path:0.0} shards={Shard.count} heat={m.heat:0.00}");
            }
            took.Sort();float sum=0;foreach(var f in took)sum+=f;
            Debug.Log($"TIME meteor mean={sum/took.Count:0.0} p95={took[took.Count*95/100]:0.0} worst={took[^1]:0.0}");
            foreach(var s in root.structures)if(s.bones){int n=0;foreach(var p in s.parts)if(p&&!p.chunk)n++;Debug.Log($"TIME meteor left {s.def.id} {n} standing, shattered {s.shattered}");}
        }
        IEnumerator Start(){
            string Arg(string key){
                var args=System.Environment.GetCommandLineArgs();
                int at=System.Array.IndexOf(args,key);
                return at>=0&&at+1<args.Length?args[at+1]:null;
            }
            yield return null;
            var root=FindAnyObjectByType<GameRoot>();
            Maps.file=Arg("-gameMapFile");
            string map=Maps.file!=null?Maps.Trial:Arg("-gameMap");
            if(map!=null){
                float began=Time.realtimeSinceStartup;
                root.Open(map);
                int parts=0,loose=0;
                foreach(var s in root.structures)parts+=s.parts.Count;
                yield return new WaitForSeconds(2);
                foreach(var s in root.structures){loose+=s.chunks.Count;if(s.chunks.Count>0)Debug.Log("LOOSE "+s.name);}
                int frames=Time.frameCount;float clock=Time.realtimeSinceStartup;
                yield return new WaitForSeconds(3);
                Debug.Log($"MAP {map} structures={root.structures.Count} parts={parts} loose={loose} ms={(Time.realtimeSinceStartup-clock)*1000/(Time.frameCount-frames):F1} opened in {clock-began-2:F1}s");
            }
            // Where a frame's time goes: one setting lowered at a time, then put back.
            if(Arg("-gameTimes")!=null){
                var urp=(UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset)UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
                int samples=urp.msaaSampleCount,map2=urp.mainLightShadowmapResolution;float scale=urp.renderScale,reach=urp.shadowDistance;
                foreach(var what in new[]{"all","no lens","msaa 1","half pixels","no shadow","shadow 2048","all again"}){
                    Lens.bypass=what=="no lens";
                    urp.msaaSampleCount=what=="msaa 1"?1:samples;
                    urp.renderScale=what=="half pixels"?scale*.7f:scale;
                    urp.mainLightShadowmapResolution=what=="shadow 2048"?2048:map2;
                    root.shadeless=what=="no shadow";root.Look(14,50,86,new Vector3(.4f,1.2f,1.2f));
                    yield return new WaitForSeconds(.6f);
                    int from=Time.frameCount;float clock=Time.realtimeSinceStartup;
                    yield return new WaitForSeconds(2.5f);
                    Debug.Log($"TIME {what} ms={(Time.realtimeSinceStartup-clock)*1000/(Time.frameCount-from):F1}");
                }
            }
            // Pictures for comparing with photographs leave the panels out.
            if(Arg("-gamePlain")!=null)FindAnyObjectByType<Hud>().enabled=false;
            // Cut one house and blow up another, then take the pictures a moment later.
            // Bring down this many houses one after another, to see what a lot of rubble costs.
            string raze=Arg("-gameRaze");
            if(raze!=null){
                int left=int.Parse(raze);
                foreach(var s in root.structures){
                    if(left--<=0)break;
                    if(s.Open()){foreach(var p in s.parts.ToArray())if(p&&p.anchored)s.Defer(p,p.Centre,Vector3.zero,1.6f);}
                    else if(s.Find("1") is {} low&&low)s.Shatter(low,low.Centre,Vector3.zero,3);
                    yield return new WaitForSeconds(.8f);
                }
                yield return new WaitForSeconds(8);
                int first=Time.frameCount;float from=Time.realtimeSinceStartup;
                yield return new WaitForSeconds(2);
                int moving=0;foreach(var b in FindObjectsByType<Rigidbody>())if(!b.IsSleeping())moving++;
                Debug.Log($"TIME razed {raze}: ms={(Time.realtimeSinceStartup-from)*1000/(Time.frameCount-first):0.0} shards={Shard.count} awake={moving} heaps={Dust.Heaps}");
            }
            // Take named walls and floors out of the house that carries itself, and follow what the weight does.
            string knock=Arg("-gameKnock");
            if(knock!=null){
                timing=true;
                // "nw3:" in front names the house, nw0 otherwise.
                int colon=knock.IndexOf(':');
                var house=root.structures.Find(s=>s.def.id==(colon>0?knock.Substring(0,colon):"nw0"));
                knock=knock.Substring(colon+1);house.Open();
                foreach(var word in knock.Split(',')){
                    // "!" sets off a charge on the outside of a part, "-" cuts level through the parts.
                    string id=word.TrimStart('!','-');
                    var hit=house.parts.FindAll(p=>p&&(p.id==id||id.EndsWith("*")&&p.id.StartsWith(id.TrimEnd('*'))));
                    if(word[0]=='!')foreach(var p in hit)FindAnyObjectByType<Bombs>().Explode(p.Centre+p.face*.4f,3);
                    else if(word[0]=='-')house.Cut(new Plane(Vector3.up,hit[0].Centre),hit);
                    else foreach(var p in hit)house.Shatter(p,p.Centre,Vector3.zero,1.6f);
                }
                float began=Time.time,last=0,hold=float.Parse(Arg("-gameHold")??"0",System.Globalization.CultureInfo.InvariantCulture);
                var took=new System.Collections.Generic.List<float>();
                while(Time.time-began<hold){
                    yield return null;took.Add(Time.unscaledDeltaTime*1000);
                    if(Time.time-last<1)continue;
                    last=Time.time;int up=0;foreach(var p in house.parts)if(p&&!p.chunk)up++;
                    Debug.Log($"TIME bones t={Time.time-began:0.0} standing={up} falling={house.parts.Count-up} bodies={house.chunks.Count} shards={Shard.count} rounds={house.bones.rounds} gave={house.bones.gave} worst={house.bones.worst:0.00} solve={house.bones.solving:0}ms quiet={house.bones.Quiet}");
                }
                if(took.Count>0){took.Sort();float sum=0;foreach(var f in took)sum+=f;Debug.Log($"TIME knock mean={sum/took.Count:0.0} p95={took[took.Count*95/100]:0.0} worst={took[^1]:0.0}");}
                foreach(var s in root.structures)if(s.bones){int n=0;foreach(var p in s.parts)if(p&&!p.chunk)n++;Debug.Log($"TIME knock left {s.def.id} {n} of {s.parts.Count} shattered {s.shattered}");}
                timing=false;
            }
            // "yaw,pitch,distance,x,y,z[,across,up]": look there and call the rock down on that point of the screen.
            string rock=Arg("-gameMeteor");
            if(rock!=null){
                timing=true;
                var v=System.Array.ConvertAll(rock.Split(','),x=>float.Parse(x,System.Globalization.CultureInfo.InvariantCulture));
                root.Look(v[0],v[1],v[2],new Vector3(v[3],v[4],v[5]));yield return null;
                Debug.Log("TIME meteor called "+root.MeteorAt(new Vector2(Screen.width*(v.Length>6?v[6]:.5f),Screen.height*(v.Length>7?v[7]:.5f))));
                StartCoroutine(Follow(root));
            }
            // Steps: "t|house" chains it and its neighbours, "r|view,x,y" a meteor ("g|" a shower, "c|" a missile, "h|" a black hole), "k|house|x|z|height|tier" a charge on that side, "w|seconds", "s|view" a picture.
            string bound=Arg("-gameLock");
            if(bound!=null){
                timing=true;
                float slowest=0,mean=0;
                foreach(var step in bound.Split(';')){
                    var w=step.Split('|');var s=w.Length>1?root.structures.Find(x=>x.def.id==w[1]):null;
                    if(w[0]=="t")root.locks.Chain(s);
                    else if(w[0]=="k"){var b=TimeLock.Box(s);var way=new Vector3(F(w[2]),0,F(w[3]));
                        FindAnyObjectByType<Bombs>().Explode(s.Nearest(b.center+Vector3.Scale(way,b.extents)*1.02f+Vector3.up*b.extents.y*F(w[4])).GetComponent<Collider>().ClosestPoint(b.center+way*40+Vector3.up*b.extents.y*F(w[4]))+way*.2f,(int)F(w[5]));}
                    else if(w[0]=="r"){var v=System.Array.ConvertAll(w[1].Split(','),F);root.Look(v[0],v[1],v[2],new Vector3(v[3],v[4],v[5]));yield return null;root.MeteorAt(new Vector2(Screen.width*v[6],Screen.height*v[7]));StartCoroutine(Follow(root));}
                    else if(w[0] is "g" or "c" or "h" or "z"){var v=System.Array.ConvertAll(w[1].Split(','),F);root.Look(v[0],v[1],v[2],new Vector3(v[3],v[4],v[5]));yield return null;var at=new Vector2(Screen.width*v[6],Screen.height*v[7]);if(w[0]=="g")root.ShowerAt(at);else if(w[0]=="c")root.ClusterAt(at);else if(w[0]=="z")root.SinkAt(at);else root.HoleAt(at);}
                    else if(w[0]=="w"){slowest=0;int n=0;float t0=Time.unscaledTime;for(float end=Time.time+F(w[1]);Time.time<end;n++){yield return null;slowest=Mathf.Max(slowest,Time.unscaledDeltaTime*1000);}mean=(Time.unscaledTime-t0)*1000/Mathf.Max(1,n);}
                    else if(w[0]=="s"){var v=System.Array.ConvertAll(w[1].Split(','),F);root.Look(v[0],v[1],v[2],new Vector3(v[3],v[4],v[5]));yield return null;yield return null;ScreenCapture.CaptureScreenshot(path.Replace(".png","_"+shots+++".png"));yield return null;}
                    Debug.Log($"TIME lock {step} count={root.locks.Count} eaten={root.holes.eaten} torn={root.holes.torn} struck={root.clusters.struck} shards={Shard.count} gone={string.Join(" ",root.structures.FindAll(x=>root.run.Gone(x)>.02f).ConvertAll(x=>x.def.id+":"+root.run.Gone(x).ToString("0.00")))} mean={mean:0} worst={slowest:0} ms");
                }
            }
            float F(string x)=>float.Parse(x,System.Globalization.CultureInfo.InvariantCulture);
            string wait=Arg("-gameBreak");timing=wait!=null||rock!=null;timing=wait!=null;
            if(wait!=null){
                var house=root.structures.Find(s=>s.def.id=="sw0");var floor=house.Find("2").Centre;
                house.Open();
                house.Cut(new Plane(new Vector3(.35f,.8f,-.5f).normalized,floor),house.parts.ToArray());
                var other=root.structures.Find(s=>s.def.id=="ne0");
                var at=other.Find("1").GetComponent<Collider>().ClosestPoint(new Vector3(0,2.5f,0));
                FindAnyObjectByType<Bombs>().Explode(at,3);
                // Frame times while it comes down.
                float until=Time.time+float.Parse(wait,System.Globalization.CultureInfo.InvariantCulture),sum=0;int most=0;
                var taken=new System.Collections.Generic.List<float>();
                yield return null;
                while(Time.time<until){yield return null;taken.Add(Time.unscaledDeltaTime*1000);sum+=taken[^1];most=Mathf.Max(most,Shard.count);}
                taken.Sort();
                if(taken.Count>0)Debug.Log($"TIME break mean={sum/taken.Count:0.0} p95={taken[taken.Count*95/100]:0.0} worst={taken[^1]:0.0} shards={most} clouds={Dust.Clouds} heaps={Dust.Heaps}");
            }
            string views=Arg("-gameViews");
            if(views!=null){
                int count=shots;
                foreach(var view in views.Split(';')){
                    var v=System.Array.ConvertAll(view.Split(','),x=>float.Parse(x,System.Globalization.CultureInfo.InvariantCulture));
                    root.Look(v[0],v[1],v[2],new Vector3(v[3],v[4],v[5]));
                    if(v.Length>6)yield return new WaitForSeconds(v[6]);
                    yield return new WaitForSeconds(.3f);
                    ScreenCapture.CaptureScreenshot(path.Replace(".png","_"+count+++".png"));
                    yield return new WaitForSeconds(.3f);
                }
            }else{
                yield return new WaitForSeconds(2);
                ScreenCapture.CaptureScreenshot(path);
                yield return new WaitForSeconds(1);
            }
            Debug.Log("GAME_SHOT "+(FindAnyObjectByType<GameRoot>()?FindAnyObjectByType<GameRoot>().structures.Count:-1));
            Application.Quit();
        }
    }
}
