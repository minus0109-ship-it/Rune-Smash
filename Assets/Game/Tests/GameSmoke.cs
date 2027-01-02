#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace RuneSmash.Game {
    // Play-mode checks for the new game. Started by GameStudio.Smoke, one CHECK line each.
    public sealed partial class GameSmoke : MonoBehaviour {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot(){
            if(!SessionState.GetBool("GameSmoke",false))return;
            SessionState.SetBool("GameSmoke",false);
            new GameObject("Game smoke").AddComponent<GameSmoke>();
        }
        bool failed;
        float begun;
        // An exception inside the coroutine would otherwise leave the editor running for ever.
        void OnEnable(){begun=Time.realtimeSinceStartup;Application.logMessageReceived+=Watch;}
        void OnDisable(){Application.logMessageReceived-=Watch;}
        void Watch(string message,string trace,LogType type){
            if(type!=LogType.Exception||!trace.Contains("RuneSmash.Game"))return;
            Debug.Log("CHECK no exception in game code False");
            EditorApplication.Exit(5);
        }
        void Update(){
            if(Time.realtimeSinceStartup-begun<400)return;
            Debug.Log("CHECK finished in time False");
            EditorApplication.Exit(4);
        }
        void Check(bool ok,string what){
            Debug.Log("CHECK "+what+" "+ok);
            if(!ok)failed=true;
        }
        void Capture(Camera camera,string file){
            if(SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Null)return;
            var rt=RenderTexture.GetTemporary(1280,800,24);
            camera.targetTexture=rt;camera.Render();
            RenderTexture.active=rt;
            var tex=new Texture2D(1280,800,TextureFormat.RGB24,false);
            tex.ReadPixels(new Rect(0,0,1280,800),0,0);tex.Apply();
            File.WriteAllBytes("../"+file+".png",tex.EncodeToPNG());
            camera.targetTexture=null;RenderTexture.active=null;RenderTexture.ReleaseTemporary(rt);Destroy(tex);
        }
        static StructureDef Row(){
            // Five joined blocks with no footing, dropped from 0.4 m.
            var parts=new PartDef[5];
            var bonds=new BondDef[4];
            for(int i=0;i<5;i++)parts[i]=new PartDef{id="b"+i,at=new float[]{i,.9f,0},size=new float[]{1,1,1},color="F2C387",mass=2};
            for(int i=0;i<4;i++)bonds[i]=new BondDef{a="b"+i,b="b"+(i+1),at=new float[]{i+.5f,.9f,0},strength=30};
            return new StructureDef{id="row",name="Trial row",at=new float[]{20,0,0},parts=parts,bonds=bonds};
        }
        static void Ball(Vector3 above){
            var g=GameObject.CreatePrimitive(PrimitiveType.Sphere);
            g.name="Test ball";g.transform.position=above;g.transform.localScale=Vector3.one*.8f;
            var body=g.AddComponent<Rigidbody>();body.mass=4;
            body.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
            body.linearVelocity=Vector3.down*14;
            Destroy(g,4);
        }
        static StructureDef Porch(float x,int bars){
            // The trial porch again, optionally with extra window bars that carry no value.
            var def=Maps.Load("TestHouse",out _).structures[0];
            def.at=new float[]{x,0,40};
            var parts=new System.Collections.Generic.List<PartDef>(def.parts);
            var bonds=new System.Collections.Generic.List<BondDef>(def.bonds);
            for(int i=0;i<bars;i++){
                float bx=-1.25f+i*.5f;
                parts.Add(new PartDef{id="bar"+i,at=new float[]{bx,1.7f,0},size=new float[]{.08f,1f,.08f},color="8F532E",role="trim",mass=.2f});
                bonds.Add(new BondDef{a="bar"+i,b="wall",at=new float[]{bx,1.2f,0},strength=10});
            }
            def.parts=parts.ToArray();def.bonds=bonds.ToArray();
            return def;
        }
        static void Raze(Structure s){
            foreach(var p in new System.Collections.Generic.List<Part>(s.parts))s.Shatter(p,p.Centre,Vector3.zero,2);
        }
        IEnumerator Start(){
            yield return null;
            var root=FindAnyObjectByType<GameRoot>();
            if(!root){Check(false,"game root present");EditorApplication.Exit(3);yield break;}
            Progress.Wipe();
            Check(GameRoot.map=="Eixample"&&root.real&&root.run.free&&root.structures.Count>30&&!Resources.Load<TextAsset>("Maps/Village"),"the game opens on the junction, and the village is no part of it");
            string tour=GameRoot.map;for(int i=0;i<3;i++){GameRoot.map=GameRoot.Next;tour+=" "+GameRoot.map;}
            Check(tour=="Eixample Sagrada Barcelona Eixample",$"B goes round the three boards ({tour})");
            root.Open("Village");

            // -gameSpells: only the rock and the time lock, for a quick look.
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-gameSpells")>=0){
                root.Open("Village");yield return new WaitForSeconds(.3f);yield return Spells(root);
                Progress.Wipe();EditorApplication.Exit(failed?3:0);yield break;
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-gameSky")>=0){
                yield return Sky(root);Progress.Wipe();EditorApplication.Exit(failed?3:0);yield break;
            }
            // ---- Stage 0: reading maps ----
            string Hut(string head,string part,string bond)=>("{"+head+",'id':'hut','revision':4,'units':'m','axes':'"+MapCheck.Axes+"','source':'user','structures':[{'id':'hut','at':[0,0,0],"+
                "'parts':[{'id':'wall','shape':'box','at':[0,1,0],'size':[2,2,0.3],'material':'plaster','role':'wall','anchored':true"+part+"},"+
                "{'id':'lid','shape':'box','at':[0,2.1,0],'size':[2,0.2,1],'material':'tile','role':'roof'}],"+
                "'bonds':[{'id':'wall~lid','a':'wall','b':"+bond+",'at':[0,2,0],'kind':'rest'}]}]}").Replace('\'','"');
            string Pay(int revision,string part)=>("{'format':1,'map':'hut','revision':"+revision+",'structures':[{'id':'hut','value':700,"+
                "'parts':[{'id':'"+part+"','share':1,'mass':6}],'bonds':[{'id':'wall~lid','strength':45}]}]}").Replace('\'','"');
            string plainHut=Hut("'format':2","","'lid'");
            Check(Maps.Parse(Hut("'format':3","","'lid'"),null,out string why)==null&&why.Contains("format 3"),"an unknown map format is refused");
            Check(Maps.Parse(Hut("'format':2","","'door'"),null,out why)==null&&why.Contains("does not exist")&&
                Maps.Parse(plainHut.Replace("plaster","jelly"),null,out why)==null&&why.Contains("jelly"),
                "a dangling joint or an unknown material is refused before building");
            var hut=Maps.Parse(Hut("'format':2",",'share':1,'mass':50","'lid'").Replace("\"kind\"","\"strength\":999,\"kind\"").Replace("\"at\":[0,0,0],","\"value\":9999,\"at\":[0,0,0],"),null,out why)?.structures[0];
            Check(hut!=null&&hut.value==0&&hut.parts[0].share==0&&hut.parts[0].mass==0&&hut.bonds[0].strength==Tuning.KindStrength("rest"),
                "a format 2 map cannot carry its own rewards");
            hut=Maps.Parse(plainHut,Pay(4,"wall"),out why)?.structures[0];
            Check(hut!=null&&hut.value==700&&hut.parts[0].share==1&&hut.parts[0].mass==6&&hut.parts[1].share==0&&hut.bonds[0].strength==45,
                "the reaction file supplies reward, mass and joint strength");
            Check(Maps.Parse(plainHut,Pay(3,"wall"),out why)==null&&why.Contains("revision 3")&&
                Maps.Parse(plainHut,Pay(4,"wall").Replace("wall~lid","wall~door"),out why)==null&&why.Contains("does not exist"),
                "reactions for another revision or a missing joint are refused");
            hut=Maps.Parse(plainHut,Pay(4,"door"),out why)?.structures[0];
            Check(hut!=null&&hut.parts[0].share==0&&hut.parts[0].mass==0&&
                MapCheck.Unused(JsonUtility.FromJson<ReactionDef>(Pay(4,"door")),Maps.Parse(plainHut,null,out _)).Count==1,
                "a reaction entry for a part the map lacks is passed over and reported");
            var doubled=Maps.Parse(Hut("'format':2,'scale':2","","'lid'"),Pay(4,"wall"),out why);
            if(doubled!=null)Scale.Apply(doubled);
            Check(doubled!=null&&doubled.structures[0].value==2800&&doubled.structures[0].parts[0].mass==48&&doubled.structures[0].bonds[0].strength==180&&
                Maps.Parse(Hut("'format':2,'scale':50","","'lid'"),null,out why)==null&&why.Contains("scale 50")&&
                Maps.Parse(Hut("'format':2,'scale':-1","","'lid'"),null,out why)==null,
                "a scale also scales what the reaction file gave, and one out of range is refused");
            var village=Maps.Load("Village",out why);
            var keep=village?.structures[0];
            Check(village!=null&&village.format==2&&village.structures.Length==3&&keep.value==3000&&keep.parts[0].material=="stone"&&keep.parts[0].mass==18&&
                Mathf.Approximately(keep.parts[0].share,.16f)&&keep.bonds[0].kind=="mortar"&&keep.bonds[0].strength==90&&keep.bonds[4].strength==50&&
                village.structures[2].bonds[7].strength==15&&MapCheck.Unfooted(village).Count==0,
                "the village reads as format 2 with its rewards and joints");
            Check(MapCheck.Unfooted(new MapDef{structures=new[]{Row()}}).Count==1,"an unfooted group is reported");

            // ---- Stage 1: one building ----
            GameRoot.map="TestHouse";root.Reload();
            var house=root.structures[0];
            yield return new WaitForSeconds(.5f);
            Check(house.parts.Count==6&&house.chunks.Count==0&&house.brokenBonds==0,"house stands at rest");

            var slope=new Vector3(.64f,.77f,0).normalized;
            house.Cut(new Plane(slope,new Vector3(-2,2,0)),new[]{house.Find("pillarL")});
            yield return new WaitForSeconds(1.2f);
            Check(house.parts.Count==7&&house.chunks.Count==0&&house.brokenBonds==0&&!house.Find("roofA").chunk,
                "one pillar cut, the other still carries the roof");

            house.Cut(new Plane(slope,new Vector3(2,2,0)),new[]{house.Find("pillarR")});
            var top=house.Find("beam").chunk;
            Check(top&&top.parts.Count==5&&house.chunks.Count==1,"second cut frees the top as one body");
            yield return new WaitForSeconds(.25f);
            Check(house.brokenBonds==0&&house.chunks.Count==1,"no separation in the air");
            yield return new WaitForSeconds(3);
            Debug.Log($"INFO house after landing: broken bonds={house.brokenBonds} bodies={house.chunks.Count} score={root.run.score}");

            var row=root.Spawn(Row());
            Check(row.chunks.Count==1&&row.chunks[0].parts.Count==5,"unfooted row starts as one body");
            yield return new WaitForSeconds(1.5f);
            Check(row.brokenBonds==0&&row.chunks.Count==1,"gentle landing keeps the body whole");

            Ball(row.Find("b0").Centre+Vector3.up*3);
            yield return new WaitForSeconds(1);
            Part R(int i)=>row.Find("b"+i);
            Debug.Log($"INFO row after first hit: broken bonds={row.brokenBonds} bodies={row.chunks.Count} shattered={row.shattered} peak load={row.peakImpulse:F0}");
            Check(row.shattered==0&&row.FindBond("b0","b1").broken&&!row.FindBond("b3","b4").broken&&R(3).chunk==R(4).chunk&&R(0).chunk!=R(4).chunk,
                "one-sided hit breaks the near joint and leaves the far side joined");

            int before=row.brokenBonds;
            Ball(R(4).Centre+Vector3.up*3);
            yield return new WaitForSeconds(1);
            Debug.Log($"INFO row after second hit: broken bonds={row.brokenBonds} bodies={row.chunks.Count}");
            Check(row.brokenBonds>before&&R(3).chunk!=R(4).chunk,"hitting the remainder separates more");

            // ---- Scale ----
            Progress.Wipe();
            GameRoot.map="TestHouse";root.Reload();
            yield return ScaleCheck.Run(root,Check);
            yield return BearingCheck.Run(root,Check);

            // ---- Stage 2: one round ----
            Progress.Wipe();
            GameRoot.map="Village";root.Reload();
            var run=root.run;
            yield return new WaitForSeconds(.6f);
            Structure tower=root.structures[0],cottage=root.structures[1],barn=root.structures[2];
            int standing=tower.parts.Count+cottage.parts.Count+barn.parts.Count;
            Check(root.structures.Count==3&&tower.chunks.Count+cottage.chunks.Count+barn.chunks.Count==0&&run.round==1&&run.mana==100&&run.score==0,
                "village stands, round 1 starts with 100 mana");
            Capture(root.cam,"GameVillage");

            // The same building with more window bars pays the same.
            var plain=root.Spawn(Porch(-45,0));
            int mark=run.score;Raze(plain);
            yield return new WaitForSeconds(2);
            int plainGain=run.score-mark;
            var barred=root.Spawn(Porch(45,6));
            mark=run.score;Raze(barred);
            yield return new WaitForSeconds(2);
            int barredGain=run.score-mark;
            Debug.Log($"INFO porch reward plain={plainGain} with bars={barredGain}");
            Check(plainGain==1000&&barredGain==plainGain,"extra window bars do not change the reward");

            // Fell the tower towards +X onto the cottage.
            int peakBefore=run.peak;
            var lean=new Vector3(.375f,.927f,0).normalized;
            tower.Cut(new Plane(lean,new Vector3(0,1.5f,0)),new[]{tower.Find("course0")});
            yield return new WaitForSeconds(1.1f);
            Capture(root.cam,"GameTowerFalling");
            float until=Time.time+8;
            while(run.PaidFor(cottage)==0&&Time.time<until)yield return null;
            yield return new WaitForSeconds(1.5f);
            Capture(root.cam,"GameTowerLanded");
            Debug.Log($"INFO tower fall: cottage members lost={run.PaidFor(cottage)} tower members lost={run.PaidFor(tower)} peak chain={run.peak} score={run.score} tower broken bonds={tower.brokenBonds} cottage broken bonds={cottage.brokenBonds} cottage shattered={cottage.shattered} peak load tower={tower.peakImpulse:F0} cottage={cottage.peakImpulse:F0}");
            Check(run.PaidFor(cottage)>0&&run.PaidFor(tower)>=5&&run.peak>=2&&run.peak>=peakBefore,
                "tower felled to +X breaks the cottage and chains the reward");

            // Bomb and spear on the warehouse.
            int lostBarn=run.PaidFor(barn);
            var wall=barn.Find("front");
            root.bombs.Explode(wall.Centre+Vector3.back*.2f,1);
            yield return new WaitForSeconds(.5f);
            Check(barn.shattered>0&&run.PaidFor(barn)>lostBarn,"bomb shatters the wall it is on");
            int shards=barn.shattered;
            root.sling.Place(new Vector3(-12,0,22));
            root.sling.Aim(Vector3.forward,.8f);
            bool aimed=root.sling.predicted&&root.sling.predicted.GetComponent<Part>();
            root.sling.Fire();
            yield return new WaitForSeconds(2.5f);
            Debug.Log($"INFO spear aimed at part={aimed} hit={(root.sling.actual?root.sling.actual.name:"nothing")} barn shattered={barn.shattered}");
            Check(aimed&&barn.shattered>shards,"spear shatters the part it was aimed at");
            Check(run.Pay(Tuning.CutCost)&&run.mana==85&&!run.Pay(1000)&&run.mana==85,"mana is spent only when it is enough");

            // Settlement.
            run.RequestSettle();
            until=Time.time+20;
            while(run.state!=Run.State.Settled&&Time.time<until)yield return null;
            int earned=run.score,wallet=Progress.Wallet;
            Capture(root.cam,"GameSettled");
            Check(run.state==Run.State.Settled&&run.banked&&wallet==earned&&earned>=1800,"round settles into the wallet once the collapse ends");
            Check(!Progress.Settle(run.round,earned)&&Progress.Wallet==wallet,"the same settlement is never paid twice");

            // Next round with one upgrade.
            Check(run.Choose(Progress.ManaRank),"an upgrade can be bought after settlement");
            yield return new WaitForSeconds(.6f);
            tower=root.structures[0];cottage=root.structures[1];barn=root.structures[2];
            Check(run.round==2&&run.maxMana==125&&run.mana==125&&run.score==0&&Progress.Wallet==wallet-1800,
                "round 2 starts with the upgrade applied");
            Check(root.structures.Count==3&&tower.parts.Count+cottage.parts.Count+barn.parts.Count==standing&&
                tower.chunks.Count+cottage.chunks.Count+barn.chunks.Count==0,"the map is fully restored");

            // Giving up pays nothing.
            cottage.Shatter(cottage.Find("tie"),cottage.Find("tie").Centre,Vector3.zero,2);
            yield return new WaitForSeconds(.3f);
            bool scored=run.score>0;
            run.Restart();
            yield return new WaitForSeconds(.3f);
            Check(scored&&run.round==2&&run.score==0&&Progress.Wallet==wallet-1800,"restarting a round pays nothing");

            // Nothing of value left: the round closes by itself with mana to spare.
            bool open=run.state==Run.State.Playing;
            foreach(var s in root.structures)Raze(s);
            until=Time.time+20;
            while(run.state!=Run.State.Settled&&Time.time<until)yield return null;
            Check(open&&run.state==Run.State.Settled&&run.mana==run.maxMana,"a razed map settles by itself");
            run.StartOver();
            yield return new WaitForSeconds(.3f);
            Check(run.round==1&&run.maxMana==100&&Progress.Wallet==0&&run.state==Run.State.Playing,"starting over clears the save and opens round 1");
            Progress.Wipe();

            // ---- The city of Barcelona: modelled only, it pays nothing ----
            var city=Maps.Load("Barcelona",out why);
            Check(city!=null&&MapCheck.Unfooted(city).Count==0,"the city reads as a map and every building has a footing");
            root.Open("Barcelona");
            yield return new WaitForSeconds(2);
            int loose=0,pieces=0;
            foreach(var s in root.structures){loose+=s.chunks.Count;pieces+=s.parts.Count;}
            Debug.Log($"INFO city buildings={root.structures.Count} parts={pieces} loose={loose}");
            Check(root.structures.Count==city.structures.Length&&loose==0&&root.wide&&run.free,"the city stands still");
            var church=root.structures.Find(s=>s.name.Contains("Sagrada")||s.def.id=="sagrada");
            var drum=church.Find("tower/1/1");
            church.Cut(new Plane(new Vector3(.2f,.97f,0).normalized,drum.Centre),new[]{drum});
            int dressed=0;
            foreach(var p in church.parts)if(p.id=="tower/1/1"&&p.transform.Find("Fittings"))dressed++;
            yield return new WaitForSeconds(.4f);
            Check(church.chunks.Count>0&&dressed==2,"a spire is cut through and both halves keep their windows");
            Capture(root.cam,"GameCity");
            var apse=church.Find("apse");
            church.Shatter(apse,apse.Centre,Vector3.zero,2);
            yield return new WaitForSeconds(1);
            bool left=false;
            foreach(Transform t in church.transform)if(t.name=="Fittings")left=true;
            Check(!left&&run.Pay(1000)&&run.state==Run.State.Playing,"shattered walls leave no windows behind, and magic is free there");

            // ---- The junction: real outlines, photographic surfaces ----
            var urp=(UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset)UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
            int shadow=urp.mainLightShadowmapResolution;
            var corner=Maps.Load("Eixample",out why);
            Check(corner!=null&&MapCheck.Unfooted(corner).Count==0,"the junction reads as a map and every building has a footing");
            root.Open("Eixample");
            yield return new WaitForSeconds(2);
            loose=0;foreach(var s in root.structures)loose+=s.chunks.Count;
            Check(root.structures.Count==corner.structures.Length&&loose==0&&root.real&&run.free,"the junction stands still");
            Capture(root.cam,"GamePhoto");
            // Every house has a frame, and every frame can carry itself.
            var packs=new List<(string id,System.Threading.Tasks.Task<(FrameDef frame,Statics rest,string fault)> read)>();
            foreach(var s in corner.structures){
                var text=Resources.Load<TextAsset>("Frames/"+s.frame);var raw=text?text.bytes:null;
                packs.Add((s.id,System.Threading.Tasks.Task.Run(()=>Structure.Read(raw,corner.metre))));
            }
            int stray;string weak="";double most=0;int total=0;
            foreach(var (id,read) in packs){
                while(!read.IsCompleted)yield return null;
                var (frame,rest,fault)=read.Result;
                if(frame==null){weak+=" "+id+": "+fault;continue;}
                total+=frame.parts.Length;double high=0;foreach(double u in rest.use)high=System.Math.Max(high,u);
                most=System.Math.Max(most,high);if(!(high<1)||rest.miss>1)weak+=$" {id}: {high:0.00}";
            }
            Check(weak==""&&packs.Count==36,$"all {packs.Count} houses carry their own weight ({total} pieces, highest load {most:0.00}){weak}");
            Check(MapCheck.Problems(new FrameDef{parts=new[]{new PartDef{id="a",shape="box",material="brick",at=new float[3],size=new[]{1f,1,1}}},bonds=new BondDef[0]},Maps.Profile).Count==1&&
                Structure.Read(new byte[]{1,2,3},.4f).fault!=null&&Structure.Read(null,.4f).fault!=null,"a frame without weights, a broken one and a missing one are refused");
            PartDef Cube(string id,float x)=>new PartDef{id=id,shape="box",material="brick",weight=1,at=new[]{x,0,0},size=new[]{1f,1,1}};
            BondDef Joint(float x)=>new BondDef{id="j",a="a",b="b",kind="mortar",solid=1,at=new[]{x,0,0},wide=new[]{0,1f,0},deep=new[]{0,0,1f}};
            List<string> Faults(float x)=>MapCheck.Problems(new FrameDef{parts=new[]{Cube("a",0),Cube("b",1)},bonds=new[]{Joint(x)}},Maps.Profile);
            Check(Faults(.5f).Count==0&&Faults(3).Count==1,"a joint that lies away from its parts is refused");
            // What falls depends on what is taken away.
            Structure brick=null;
            int Up(string wall){int n=0;foreach(var p in brick.parts)if(p&&!p.chunk&&p.id.Contains("/"+wall))n++;return n;}
            int At(string level){int n=0;foreach(var p in brick.parts)if(p&&!p.chunk&&p.id.StartsWith(level))n++;return n;}
            void Knock(System.Predicate<string> which){brick.Open();foreach(var p in brick.parts.ToArray())if(p&&which(p.id))brick.Shatter(p,p.Centre,Vector3.zero,1.6f);}
            brick=root.structures.Find(s=>s.def.id=="nw0");
            Check(brick.Closed&&brick.parts.Count==brick.def.parts.Length,"a house that was never hit is a few whole storeys");
            // A charge put on the whole house stays on its wall when the pieces take over.
            var low=brick.Find("0");
            Physics.Raycast(new Vector3(-1,.6f,1),(low.Centre-new Vector3(-1,.6f,1)).normalized,out var wallHit,60,1);
            var charge=wallHit.collider?root.bombs.Place(wallHit):null;
            Check(charge!=null&&wallHit.collider.GetComponent<Part>()?.structure==brick,"a charge sits on the whole house");
            Vector3 chargeAt=charge.t.position;
            brick.Open();
            int walls=Up("w1/"),back=Up("w3/"),middle=Up("x0/"),stands=brick.parts.Count;
            Check(charge.t&&charge.t.GetComponentInParent<Part>()?.structure==brick&&Vector3.Distance(charge.t.position,chargeAt)<.01f,"the charge keeps its place when the house shows its walls and floors");
            root.bombs.Clear();
            yield return new WaitForSeconds(1);
            Check(!brick.Closed&&stands>300&&brick.parts.Count==stands&&brick.chunks.Count==0&&brick.bones.Quiet&&brick.bones.rounds>0&&brick.bones.worst<1,"opened but not hurt it stands still");
            Knock(id=>id=="0/w1/2");
            yield return new WaitForSeconds(3);
            Check(brick.bones.Quiet&&Up("w1/")>=walls-2&&brick.parts.Count>=stands-3,"with one pier gone the wall round it takes the weight");
            Knock(id=>id.StartsWith("0/w1/"));
            yield return new WaitForSeconds(1);
            for(float limit=Time.time+40;Time.time<limit&&!(brick.bones.Quiet&&brick.chunks.Count==0);)yield return null;
            Check(brick.bones.Quiet&&brick.chunks.Count==0,"a collapse comes to an end and nothing is left half fallen");
            // How far the back follows depends on how fast the sums run beside the game: about one time in five it
            // comes down as well. It has to stay in two of up to five tries.
            int fore=Up("w1/"),tries=1,stayed=Up("w3/")>back*.6f&&Up("x0/")>middle/2?1:0;string outcome=Up("w3/")+"/"+Up("x0/");
            for(;tries<5&&stayed<2;){
                root.Open("Eixample");yield return new WaitForSeconds(1);
                brick=root.structures.Find(s=>s.def.id=="nw0");
                // In the same steps as the first time: all at once out of the blue is a harder blow.
                brick.Open();yield return new WaitForSeconds(1);
                Knock(id=>id=="0/w1/2");yield return new WaitForSeconds(3);
                Knock(id=>id.StartsWith("0/w1/"));tries++;
                yield return new WaitForSeconds(1);
                for(float limit=Time.time+40;Time.time<limit&&!(brick.bones.Quiet&&brick.chunks.Count==0);)yield return null;
                fore=Mathf.Max(fore,Up("w1/"));outcome+=" "+Up("w3/")+"/"+Up("x0/");
                if(Up("w3/")>back*.6f&&Up("x0/")>middle/2)stayed++;
            }
            Check(fore<walls/4&&stayed>=2,$"with its foot gone the front comes down and the walls behind it stay (front {fore}/{walls}, back of {back} and inside of {middle}: {outcome}, kept {stayed} of {tries})");
            Capture(root.cam,"GamePhotoFront");
            root.Open("Eixample");
            yield return new WaitForSeconds(1);
            brick=root.structures.Find(s=>s.def.id=="nw0");
            Check(brick.Closed&&brick.parts.Count==brick.def.parts.Length,"starting again puts the brick house back");
            brick.Open();
            int inner=Up("f11/")+Up("f12/");
            Knock(id=>id.StartsWith("0/x0/")||id.StartsWith("0/x1/")||id.StartsWith("0/z1/"));
            for(float limit=Time.time+14;Time.time<limit&&Up("f11/")+Up("f12/")>inner/2;)yield return null;
            Check(Up("f11/")+Up("f12/")<=inner/2&&Up("w1/")>walls*2/3,"with the walls inside gone the floors fall in behind a standing front");
            foreach(var p in brick.parts)if(!(p.transform.position.y>-1))failed=true;
            // A slit down a pier takes away no footing, and the sums still go by true places.
            root.Open("Eixample");
            yield return new WaitForSeconds(1);
            brick=root.structures.Find(s=>s.def.id=="nw0");brick.Open();stands=brick.parts.Count;
            var pier=brick.Find("0/w1/2");var wide=pier.GetComponent<Renderer>().bounds.size;
            brick.Cut(new Plane(wide.x>wide.z?Vector3.right:Vector3.forward,pier.Centre),new[]{pier});
            var slit=brick.parts.FindAll(p=>p.id=="0/w1/2");
            yield return new WaitForSeconds(3);
            Check(slit.Count==2&&slit.TrueForAll(p=>p&&p.anchored&&!p.chunk)&&brick.parts.Count==stands+1,"both halves of a pier cut down the middle still stand on the ground");
            // The top of an infill panel does not hang from the slab over it.
            brick=root.structures.Find(s=>s.def.id=="ne1");brick.Open();
            var panel=brick.parts.Find(p=>p.id.StartsWith("3/w")&&p.bonds.Count==2);
            string panelId=panel.id;var size=panel.GetComponent<Renderer>().bounds;
            brick.Cut(new Plane(Vector3.up,new Vector3(0,size.max.y-size.size.y*.25f,0)),new[]{panel});
            yield return new WaitForSeconds(.5f);
            Check(brick.parts.FindAll(p=>p&&p.id==panelId&&!p.chunk).Count==1,"the cut-off top of a panel does not hang from the slab above");
            // A concrete frame shrugs off one column and goes down when all of a storey's are gone.
            root.Open("Eixample");
            yield return new WaitForSeconds(1);
            brick=root.structures.Find(s=>s.def.id=="ne1");
            brick.Open();stands=brick.parts.Count;
            Knock(id=>id=="0/c0/0");
            yield return new WaitForSeconds(3);
            Check(At("")>stands*.9f,$"a concrete house stands on with one column gone ({At("")} of {stands})");
            Knock(id=>id.StartsWith("0/c")||id.StartsWith("0/k"));
            for(float limit=Time.time+30;Time.time<limit&&At("")>stands*.4f;)yield return null;
            Check(At("")<=stands*.4f,$"with every column of the ground floor gone it comes down ({At("")} of {stands})");
            Capture(root.cam,"GamePhotoFrame");
            // ---- The Sagrada Família: stone towers on leaning columns ----
            var temple=Maps.Load("Sagrada",out why);
            Check(temple!=null&&MapCheck.Unfooted(temple).Count==0,"the church reads as a map and every part of it has a footing");
            root.Open("Sagrada");
            yield return new WaitForSeconds(2);
            loose=0;foreach(var s in root.structures)loose+=s.chunks.Count;
            Check(root.structures.Count==8&&loose==0&&root.real&&root.Tower&&Mathf.Abs(root.Tall/temple.metre-172.5f)<.2f&&run.free,$"the church stands still, {root.Tall/temple.metre:0.0} m tall");
            Capture(root.cam,"GameSagrada");
            packs.Clear();weak="";most=0;total=0;
            foreach(var s in temple.structures){
                var text=Resources.Load<TextAsset>("Frames/"+s.frame);var raw=text?text.bytes:null;
                packs.Add((s.id,System.Threading.Tasks.Task.Run(()=>Structure.Read(raw,temple.metre))));
            }
            foreach(var (id,read) in packs){
                while(!read.IsCompleted)yield return null;
                var (frame,rest,fault)=read.Result;
                if(frame==null){weak+=" "+id+": "+fault;continue;}
                total+=frame.parts.Length;double high=0;foreach(double u in rest.use)high=System.Math.Max(high,u);
                most=System.Math.Max(most,high);if(!(high<1)||rest.rounds>=1500)weak+=$" {id}: {high:0.00}";
            }
            Check(weak==""&&packs.Count==8,$"all {packs.Count} parts of the church carry their own weight ({total} pieces, highest load {most:0.00}){weak}");
            brick=root.structures.Find(s=>s.def.id=="nativity");brick.Open();
            int fallen=At("maties/"),near=At("judes/"),far=At("bernabe/")+At("simo/");
            yield return new WaitForSeconds(1);
            Check(brick.bones.Quiet&&brick.chunks.Count==0&&At("maties/")==fallen,"opened but not hurt the façade stands still");
            Knock(id=>id is "maties/0/0" or "maties/0/1" or "maties/0/5");
            yield return new WaitForSeconds(1);
            for(float limit=Time.time+40;Time.time<limit&&!(brick.bones.Quiet&&brick.chunks.Count==0);)yield return null;
            Check(At("maties/")<fallen/4&&At("judes/")>near*.8f&&At("bernabe/")+At("simo/")>far*.9f,$"a bell tower undercut on its outer side falls and the other three stand ({At("maties/")}/{fallen}, {At("judes/")}/{near}, {At("bernabe/")+At("simo/")}/{far})");
            // On a fresh board: the tower that just fell lies on this one's shoulders.
            root.Open("Sagrada");yield return new WaitForSeconds(1);
            brick=root.structures.Find(s=>s.def.id=="crossing");brick.Open();
            int spire=At("jesus/");
            Knock(id=>id=="k7_7/0");
            yield return new WaitForSeconds(3);
            for(float limit=Time.time+10;Time.time<limit&&!brick.bones.Quiet;)yield return null;
            Check(brick.bones.Quiet&&brick.bones.worst<1&&!brick.Find("k7_7/0")&&At("jesus/")==spire,$"the middle tower stands on with one of its columns gone ({At("jesus/")} of {spire}, load {brick.bones.worst:0.00}, quiet {brick.bones.Quiet})");
            Knock(id=>id is "k7_7/1" or "k7_-7/0" or "k-7_7/0" or "k-7_-7/0");
            for(float limit=Time.time+30;Time.time<limit&&At("jesus/")>spire/10;)yield return null;
            Check(At("jesus/")<=spire/10,$"with all four inner columns gone the middle tower comes down ({At("jesus/")} of {spire})");
            yield return new WaitForSeconds(3);
            stray=0;int lying=0;
            foreach(var s in root.structures){
                foreach(Transform t in s.transform)if(t.name=="Debris"){lying++;if(t.position.y<-.5f)stray++;}
                foreach(var c in s.chunks)foreach(var p in c.parts)if(p&&p.Centre.y<-.5f)stray++;
            }
            Check(stray==0&&lying>200,$"no stone falls through the square ({lying} pieces)");
            Capture(root.cam,"GameSagradaFall");
            // Without frames houses come down by whole storeys.
            Structure.framed=false;
            root.Open("Eixample");
            yield return new WaitForSeconds(1);
            var block=root.structures.Find(s=>s.def.id=="sw0");
            var floor=block.Find("1");
            int whole=block.parts.Count;
            var floor0=System.Array.Find(block.def.parts,p=>p.id=="1");
            block.Cut(new Plane(new Vector3(-.3f,.95f,.3f).normalized,floor.Centre),new[]{floor});
            int halves=0,framed=0,railed=0;
            foreach(var p in block.parts)if(p.id=="1"){halves++;if(p.transform.Find("Fittings"))framed++;if(p.transform.Find("Railings"))railed++;}
            yield return new WaitForSeconds(.35f);
            Check(Dust.Clouds>0&&Dust.Heaps>0,"a cut raises dust and bits");
            Check(halves==2&&framed==2&&railed==2&&block.parts.Count>=whole&&block.chunks.Count>0,"a house is cut through and both halves keep windows and railings");
            Capture(root.cam,"GamePhotoCut");
            // Cutting a fallen piece again keeps its first cut face, and every cut face knows its place in the house.
            var half=block.parts.Find(p=>p.id=="1"&&p.chunk);
            int faceBefore=half?(int)half.GetComponent<MeshFilter>().sharedMesh.GetIndexCount(1):0;
            if(half)block.Cut(new Plane(new Vector3(.9f,.2f,.4f).normalized,half.Centre),new[]{half});
            int kept=0;bool placed=true;
            float foot=floor0.at[1]-floor0.size[1]/2-.05f,head=foot+floor0.size[1]+.1f;
            foreach(var p in block.parts)if(p.id=="1"){
                var mesh=p.GetComponent<MeshFilter>().sharedMesh;var where=new System.Collections.Generic.List<Vector4>();mesh.GetUVs(0,where);
                foreach(int i in mesh.GetIndices(1))placed&=where[i].y>foot&&where[i].y<head;
                if(p.chunk)kept+=(int)mesh.GetIndexCount(1);
            }
            Check(half&&kept>faceBefore+18&&placed,"a second cut keeps the first cut face, and cut faces know their height in the house");
            var other=root.structures.Find(s=>s.def.id=="ne0");
            var shop=other.Find("1");
            other.Shatter(shop,shop.Centre,Vector3.zero,2);
            yield return new WaitForSeconds(1.5f);
            left=false;
            foreach(Transform t in other.transform)if(t.name=="Fittings"||t.name=="Railings")left=true;
            Check(!left&&(other.chunks.Count>0||other.shattered>1),"a shattered floor drops the house above it and leaves no railings behind");
            int wreck=0;float biggest=0;
            foreach(Transform t in other.transform)if(t.name=="Debris"){wreck++;biggest=Mathf.Max(biggest,t.GetComponent<MeshFilter>().sharedMesh.bounds.size.magnitude);}
            Check(wreck>40&&biggest<8&&Dust.Clouds>0&&Dust.Heaps>0,$"a shattered floor becomes walls, slabs and beams under a cloud of dust ({wreck} pieces up to {biggest:0.0}, {Dust.Clouds} clouds, {Dust.Heaps} heaps)");
            Capture(root.cam,"GamePhotoFall");
            for(float clearBy=Time.time+28;Dust.Clouds>0&&Time.time<clearBy;)yield return null;
            Check(Dust.Clouds==0,"the dust clears");
            stray=0;
            foreach(Transform t in other.transform)if(t.name=="Debris"&&t.position.y<-.5f)stray++;
            Check(stray==0,"no rubble falls through the street");
            Capture(root.cam,"GamePhotoRubble");
            Structure.framed=true;
            root.Open("Village");
            yield return new WaitForSeconds(.3f);
            Check(!root.real&&Mason.metre==0&&urp.mainLightShadowmapResolution==shadow&&root.cam.nearClipPlane<.2f,"the painted boards get their light, shadow and camera back");
            Check(Shard.count==0&&Dust.Heaps==0&&Shader.GetGlobalFloat("_FallenCount")==0,"rubble and dust are gone with the board");
            Check(root.structures.Count==3&&!root.wide&&!run.free,"the village opens again after the city");
            yield return Spells(root);
            Progress.Wipe();

            if(failed){EditorApplication.Exit(3);yield break;}
            Debug.Log("GAME_SMOKE_OK");
            EditorApplication.Exit(0);
        }
    }
}
#endif
