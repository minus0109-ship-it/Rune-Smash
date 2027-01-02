#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace RuneSmash.Game {
    // The shower of small rocks, the missile that opens in the air and the black hole.
    public sealed partial class GameSmoke {
        IEnumerator Sky(GameRoot root){
            var run=root.run;var rocks=root.meteors;var missiles=root.clusters;var holes=root.holes;
            Structure House(string id)=>root.structures.Find(s=>s.def.id==id);
            Vector2 On(Structure s)=>root.cam.WorldToScreenPoint(s.parts.Find(p=>p.anchored).Centre);
            int broken=0;string first=null;
            void Hear(string text,string stack,LogType kind){if(kind==LogType.Exception){broken++;first??=text+" "+stack.Split('\n')[0];}}
            Application.logMessageReceived+=Hear;
            int Trails()=>Object.FindObjectsByType<Trail>().Length;
            // ---- Village: what they cost, and that only one of each is in the air ----
            root.Open("Village");yield return new WaitForSeconds(.3f);
            float mana=run.mana;var tower=House("tower");
            Check(root.ShowerAt(On(tower))&&Mathf.Approximately(run.mana,mana-Tuning.ShowerCost)&&rocks.Coming==Tuning.ShowerCount,"a shower costs mana once and sends all its rocks");
            Check(!root.ShowerAt(On(tower))&&Mathf.Approximately(run.mana,mana-Tuning.ShowerCost),"no second shower while one comes down");
            run.Restart();yield return new WaitForSeconds(.3f);
            Check(rocks.Coming==0&&!rocks.Active&&Trails()==0,"a restart clears the shower");
            tower=House("tower");
            Check(root.ClusterAt(On(tower))&&Mathf.Approximately(run.mana,mana-Tuning.ClusterCost)&&missiles.Active&&root.Busy,"a missile costs mana once and is on its way");
            Check(!root.ClusterAt(On(tower))&&Mathf.Approximately(run.mana,mana-Tuning.ClusterCost),"no second missile while one flies");
            run.Restart();yield return new WaitForSeconds(.3f);
            Check(!missiles.Active&&Trails()==0&&root.bombs.Count==0,"a restart clears the missile");
            tower=House("tower");var cottage=House("house");
            Check(root.HoleAt(On(tower))&&Mathf.Approximately(run.mana,mana-Tuning.HoleCost)&&holes.Active,"a black hole costs mana once and opens");
            Check(!root.HoleAt(On(tower)),"no second black hole while one is open");
            run.RequestSettle();
            float long_=Tuning.HoleGrow+Tuning.HoleHold+Tuning.HoleShut;
            yield return new WaitForSeconds(long_-1.5f);
            Check(run.state!=Run.State.Settled,"the round waits for an open black hole");
            for(float limit=Time.time+Tuning.CloseTimeout+6;Time.time<limit&&run.state!=Run.State.Settled;)yield return null;
            Check(run.state==Run.State.Settled&&!holes.Active&&holes.eaten>3&&run.Gone(tower)>.3f&&Shader.GetGlobalVector("_Hole")==Vector4.zero,$"it swallows what it tears loose, closes, and the round ends ({holes.eaten} swallowed, tower {run.Gone(tower):0.00})");
            run.Restart();yield return new WaitForSeconds(.3f);
            root.HoleAt(On(House("tower")));yield return new WaitForSeconds(1);run.Restart();yield return new WaitForSeconds(.3f);
            Check(!holes.Active&&Shader.GetGlobalVector("_Hole")==Vector4.zero,"a restart closes the black hole");

            // ---- The junction: shower ----
            root.Open("Eixample");yield return new WaitForSeconds(1);
            var middle=new Vector3(0,0,0);Physics.Raycast(middle+Vector3.up*100,Vector3.down,out var street,120,1);
            rocks.Shower(street,root.World,0);
            var ways=new List<Vector3>();var when=new List<float>();var spots=new List<Vector3>();var seen=new HashSet<Meteor>();float began=Time.time;
            while(rocks.Active&&Time.time-began<25){
                foreach(var m in rocks.Small)if(seen.Add(m)){when.Add(Time.time-began);ways.Add(m.velocity.normalized);}
                foreach(var m in rocks.Small)if(m.state!=Meteor.State.Falling&&spots.Count<seen.Count&&!spots.Exists(s=>(s-m.transform.position).sqrMagnitude<.01f))spots.Add(m.transform.position);
                if(Time.time-began>3&&Time.time-began<3.1f)Capture(root.cam,"GameShower");
                yield return null;
            }
            float widest=0,least=9,most=0;
            foreach(var a in ways)foreach(var b in ways)widest=Mathf.Max(widest,Vector3.Angle(a,b));
            when.Sort();for(int i=1;i<when.Count;i++){least=Mathf.Min(least,when[i]-when[i-1]);most=Mathf.Max(most,when[i]-when[i-1]);}
            int hurt=root.structures.FindAll(s=>run.Gone(s)>.005f).Count;
            Check(seen.Count==Tuning.ShowerCount&&widest>15&&most>least*3&&hurt>=3,$"a shower comes down scattered: {seen.Count} rocks, lines up to {widest:0}° apart, {least:0.00} to {most:0.00} s between them, {hurt} houses hit");

            // ---- missile ----
            root.Open("Eixample");yield return new WaitForSeconds(1);
            Physics.Raycast(middle+Vector3.up*100,Vector3.down,out street,120,1);
            int opened=missiles.opened,struck=missiles.struck;
            missiles.Call(street,root.World,root.cam.transform.eulerAngles.y,root.cam);
            for(float limit=Time.time+6;Time.time<limit&&missiles.Count==0;)yield return null;
            int fan=missiles.Count,streaks=Trails();float high=0;foreach(var (at,_) in missiles.Seen())high=Mathf.Max(high,at.y);
            var place=Vector3.zero;foreach(var (at,_) in missiles.Seen())place=at;
            var view=root.cam.WorldToViewportPoint(place);
            Check(missiles.opened==opened+1&&fan==Tuning.ClusterCount&&streaks>=fan&&high>4&&view.y<.95f&&view.y>.2f&&view.x>0&&view.x<1,$"it opens in the air in plain view into {fan} charges with a white streak each ({streaks})");
            yield return new WaitForSeconds(.9f);Capture(root.cam,"GameCluster");
            float soon=0;foreach(var s in root.structures)soon+=run.Gone(s);
            for(float limit=Time.time+12;Time.time<limit&&(missiles.Active||root.bombs.Count>0);)yield return null;
            yield return new WaitForSeconds(2);
            hurt=root.structures.FindAll(s=>run.Gone(s)>.005f).Count;
            Check(missiles.struck==struck+fan&&root.bombs.Count==0&&hurt>=2,$"every charge goes off where it strikes ({missiles.struck-struck}, {hurt} houses hit)");

            // ---- black hole ----
            root.Open("Eixample");yield return new WaitForSeconds(1);
            var near=House("nw0");
            holes.Call(Above(near),root.World,root.cam);
            var centre=holes.centre;float reach=holes.reach;
            // Houses no part of which is within its reach, nor leaning on one that is.
            bool Within(Structure s,float r)=>s.parts.Exists(p=>p&&Vector3.Distance(p.GetComponent<Collider>().ClosestPoint(centre),centre)<r);
            var beyond=root.structures.FindAll(s=>!Within(s,reach+Tuning.PartyGap*Mason.metre+1));
            bool taken=false;
            while(holes.Active){
                if(holes.eaten>150&&!taken){taken=true;Capture(root.cam,"GameHole");}
                yield return null;
            }
            var hit=beyond.FindAll(s=>run.Gone(s)>0);
            Check(holes.eaten>150&&run.Gone(near)>.4f,$"a black hole eats the house under it ({holes.eaten} pieces, {run.Gone(near):0.00} gone)");
            Check(beyond.Count>=10&&hit.Count<=3,$"and leaves alone what is beyond {reach/Mason.metre:0} m ({beyond.Count} houses there, {hit.Count} touched by what fell)");
            yield return new WaitForSeconds(6);
            int shaken=root.structures.FindAll(s=>run.Gone(s)>.5f).Count;
            Check(shaken<=8,$"the board still stands afterwards ({shaken} of {root.structures.Count} houses more than half gone)");
            Capture(root.cam,"GameHoleEnd");
            // ---- ground that gives way ----
            var sinks=root.sinks;
            root.Open("Village");yield return new WaitForSeconds(.3f);
            // The side it tips to follows the view. Seen from here that is away from the barn.
            root.Look(-24,27,58,Vector3.zero);
            mana=run.mana;tower=House("tower");
            Check(root.SinkAt(On(tower))&&Mathf.Approximately(run.mana,mana-Tuning.SinkCost)&&sinks.Active&&root.Busy,"a sinkhole costs mana once and begins");
            Check(!root.SinkAt(On(tower))&&Mathf.Approximately(run.mana,mana-Tuning.SinkCost),"no second one while the ground gives way");
            float stood=tower.parts.Find(p=>p.id.Contains("roof"))?.Centre.y??TimeLock.Box(tower).max.y;
            for(float limit=Time.time+12;Time.time<limit&&sinks.Active;)yield return null;
            yield return new WaitForSeconds(4);
            Check(!sinks.Active&&sinks.undermined>0&&run.Gone(tower)>.4f&&TimeLock.Box(tower).max.y<stood*.75f,$"the tower goes over with its footing ({TimeLock.Box(tower).max.y:0.0} of {stood:0.0} high)");
            Check(run.Gone(House("barn"))<.05f,$"and the barn beyond it stands ({run.Gone(House("barn")):0.00})");
            Check(!sinks.Fits(new Vector3(3,0,3),null,out _,out _,out _)&&sinks.Fits(new Vector3(0,0,24),null,out _,out _,out _),"ground that has gone cannot go again, ground beside it can");
            // Away from the barn twice more, and once towards it: only then may the tower come down on it.
            string spared="";bool stands=true;
            for(int i=0;i<3;i++){
                run.Restart();yield return new WaitForSeconds(.3f);
                var foot=House("tower").parts.Find(p=>p.anchored);
                bool fits=sinks.Fits(foot.Centre,House("tower"),out float wide_,out float top_,out _);
                if(fits)sinks.Call(new Vector3(0,0,0),wide_,top_,root.World,i<2?-24:113);
                for(float limit=Time.time+12;Time.time<limit&&sinks.Active;)yield return null;
                yield return new WaitForSeconds(4);
                if(i<2){stands&=fits&&run.Gone(House("barn"))<.05f;spared+=$"{run.Gone(House("barn")):0.00} ";}
                else Debug.Log($"INFO tower tipped towards the barn: {run.Gone(House("barn")):0.00} of it gone");
            }
            Check(stands,$"nor does the barn fall when it is done again ({spared})");
            run.Restart();yield return new WaitForSeconds(.3f);
            Check(sinks.Count==0&&root.Lawn.activeSelf&&Mathf.Abs(Sinkholes.Floor(Vector3.zero))<.001f&&Physics.Raycast(new Vector3(5,9,5),Vector3.down,out var whole,20,1)&&Mathf.Abs(whole.point.y)<.01f,"a restart gives the ground back");
            root.Open("Barcelona");yield return new WaitForSeconds(.5f);
            Check(!sinks.Fits(new Vector3(-21,0,-60),null,out _,out _,out _),"the sea does not cave in");

            root.Open("Eixample");yield return new WaitForSeconds(1);
            near=House("nw0");var hole=near.Plot().center;var mid=new Vector3(hole.x,0,hole.y);
            sinks.Fits(mid,near,out float wide,out float level,out _);sinks.Call(mid,wide,level,root.World,root.cam.transform.eulerAngles.y);
            var far=root.structures.FindAll(s=>{var p=s.Plot();return new Vector2(Mathf.Max(0,Mathf.Abs(hole.x-p.center.x)-p.width/2),Mathf.Max(0,Mathf.Abs(hole.y-p.center.y)-p.height/2)).magnitude>wide+12*Mason.metre;});
            yield return new WaitForSeconds(Tuning.SinkWarn*.6f);
            Check(run.Gone(near)==0,"the house stands while the ground only trembles");
            yield return new WaitForSeconds(1.6f);Capture(root.cam,"GameSink");
            for(float limit=Time.time+12;Time.time<limit&&sinks.Active;)yield return null;
            yield return new WaitForSeconds(8);Capture(root.cam,"GameSinkEnd");
            int away=far.FindAll(s=>run.Gone(s)>.1f).Count;
            Check(!sinks.Active&&run.Gone(near)>.9f&&Sinkholes.Floor(mid)<-2,$"a sinkhole takes the house over it ({run.Gone(near):0.00} gone, {-Sinkholes.Floor(mid)/Mason.metre:0.0} m deep)");
            Check(far.Count>=10&&away<=2,$"and leaves alone what stands well away ({far.Count} houses, {away} harmed)");
            int below=0,lost=0;foreach(var b in Object.FindObjectsByType<Shard>()){float deep=b.transform.position.y;if(deep<-.6f)below++;if(deep<-9)lost++;}
            Check(below>20&&lost==0,$"rubble lies in the hole and none falls through the board ({below} pieces down there, {lost} lost)");
            // Right beside it, and with a chain on the next house.
            var second=House("se0")??root.structures[^1];root.locks.Chain(second);
            hole=second.Plot().center;mid=new Vector3(hole.x,0,hole.y);
            if(sinks.Fits(mid,second,out wide,out level,out _))sinks.Call(mid,wide,level,root.World,0);
            for(float limit=Time.time+14;Time.time<limit&&(sinks.Active||root.locks.Active);)yield return null;
            yield return new WaitForSeconds(3);
            Check(sinks.Count==2&&!root.locks.Active&&run.Gone(second)>.6f,$"a second hole on the same board sets off a house in chains ({run.Gone(second):0.00})");
            Application.logMessageReceived-=Hear;
            Check(broken==0,$"nothing went wrong on the way ({broken} {first})");
        }
    }
}
#endif
