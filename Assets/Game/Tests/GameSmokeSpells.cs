#if UNITY_EDITOR
using System.Collections;
using UnityEngine;

namespace RuneSmash.Game {
    // The falling rock and the time lock.
    public sealed partial class GameSmoke {
        static int Standing(Structure s){int n=0;foreach(var p in s.parts)if(p&&p.gameObject.activeSelf&&!p.chunk)n++;return n;}
        static RaycastHit Above(Structure s){
            var b=s.GetComponentInChildren<Part>().GetComponent<Renderer>().bounds;
            foreach(var p in s.parts)if(p)b.Encapsulate(p.GetComponent<Renderer>().bounds);
            RaycastHit best=default;
            foreach(var h in Physics.RaycastAll(b.center+Vector3.up*(b.extents.y+5),Vector3.down,200,1))
                if(h.collider.GetComponentInParent<Structure>()==s&&(!best.collider||h.distance<best.distance))best=h;
            return best;
        }
        IEnumerator Spells(GameRoot root){
            var run=root.run;var rocks=root.meteors;var locks=root.locks;
            Structure House(string id)=>root.structures.Find(s=>s.def.id==id);
            var bombs=root.bombs;
            // ---- Village: both cost mana ----
            float mana=run.mana;
            var tower=House("tower");var cottage=House("house");var barn=House("barn");
            Check(root.LockAt(root.cam.WorldToScreenPoint(tower.parts.Find(p=>p.anchored).Centre))&&Mathf.Approximately(run.mana,mana-Tuning.LockCost)&&tower.Held&&!cottage.Held&&locks.Count==3,"one time lock costs mana once, holds the tower and runs on to its neighbours");
            yield return new WaitForSeconds(Tuning.LockCast*2+.2f);
            Check(tower.Held&&cottage.Held&&barn.Held&&!root.Busy,"a moment later all three are chained");
            int before=Standing(tower),small=Standing(cottage),third=Standing(barn);
            yield return new WaitForSeconds(1);
            Check(Standing(tower)==before&&Standing(cottage)==small&&tower.chunks.Count==0,"and nothing happens to them until one is struck");
            mana=run.mana;
            Check(locks.Use(Above(cottage),run.Pay)&&!locks.Active&&!tower.Held&&!barn.Held&&run.mana==mana,"the key on a chained one takes the chains off");
            locks.Chain(tower);
            run.Restart();
            yield return new WaitForSeconds(.3f);
            Check(!locks.Active&&locks.Count==0&&root.structures.TrueForAll(s=>!s.Held)&&!GameObject.Find("Time chain"),"a restart lifts the locks and the chains");
            // One bomb on the cottage, at the end of the row.
            tower=House("tower");cottage=House("house");barn=House("barn");
            locks.Chain(tower);yield return new WaitForSeconds(Tuning.LockCast*2+.2f);
            int had=run.score;
            bombs.Explode(Above(cottage).point,1);
            Check(!cottage.Held&&tower.Held&&barn.Held&&locks.Letting&&root.Busy,"the one that is struck is free at once and the others wait their turn");
            mana=run.mana;
            Check(!locks.Use(Above(barn),run.Pay)&&run.mana==mana&&barn.Held,"nothing is chained or paid while they go down");
            yield return new WaitForSeconds(Tuning.LockStep*1.5f);
            Check(!tower.Held&&barn.Held,"the next along the chain follows");
            yield return new WaitForSeconds(Tuning.LockStep+.1f);
            Check(!barn.Held&&!locks.Active&&!locks.Letting,"and then the last");
            for(float limit=Time.time+Tuning.LockWatch;Time.time<limit&&run.felled<3;)yield return null;
            Debug.Log($"INFO collapse: tower {run.Gone(tower):0.00} cottage {run.Gone(cottage):0.00} barn {run.Gone(barn):0.00} lost");
            Check(run.felled==3&&run.linked==Tuning.LockBonus*3&&run.score>=had+run.linked,$"one small bomb brings down {run.felled} chained buildings and pays {run.linked} more");
            // What other magic brings down is not counted.
            run.Restart();yield return new WaitForSeconds(.3f);
            barn=House("barn");bool stood=barn.parts.Exists(p=>p&&!p.lost);
            run.Watch();yield return null;
            var chip=barn.parts.Find(p=>p.id=="roofA");barn.Shatter(chip,chip.Centre,Vector3.zero,1);run.Struck();
            foreach(var p in barn.parts.ToArray())if(p)barn.Shatter(p,p.Centre,Vector3.zero,1);
            yield return new WaitForSeconds(.4f);
            Check(stood&&run.felled==0&&run.linked==0,"a building that was only chipped and that other magic brings down does not count");
            // A cut sets it off as well, and its own price does not spoil the reward.
            run.Restart();yield return new WaitForSeconds(.3f);
            tower=House("tower");cottage=House("house");barn=House("barn");
            locks.Chain(barn);yield return new WaitForSeconds(Tuning.LockCast*2+.2f);
            Vector2 eye=root.cam.WorldToScreenPoint(barn.parts[0].Centre);
            int sliced=Cut.Stroke(root.cam,eye+Vector2.left*200,eye+Vector2.right*200,run.Struck);run.Pay(Tuning.CutCost);
            Check(sliced>0&&locks.Letting&&barn.cuts>0,"a cut through a chained building cuts it and sets the chain off");
            for(float limit=Time.time+Tuning.LockWatch+2;Time.time<limit&&run.felled<3;)yield return null;
            Check(run.felled==3&&run.linked==Tuning.LockBonus*3,$"and the whole row still counts ({run.felled})");
            // Chains that nobody strikes do not hold up the end of a round.
            run.Restart();yield return new WaitForSeconds(.3f);
            locks.Chain(House("tower"));run.RequestSettle();
            for(float limit=Time.time+Tuning.CloseTimeout+4;Time.time<limit&&run.state!=Run.State.Settled;)yield return null;
            Check(run.state==Run.State.Settled&&!locks.Active&&run.score==0,"a round ends though chains still hang");
            run.Restart();yield return new WaitForSeconds(.3f);
            bool steady=Meteors.Steady;if(steady)Meteors.Toggle();
            rocks.Quake(1);yield return null;bool shaken=rocks.Shake!=default;
            Meteors.Toggle();bool quiet=Meteors.Steady&&rocks.Shake==default;
            if(!steady)Meteors.Toggle();
            Check(shaken&&quiet&&Meteors.Steady==steady,"the shaking of the picture can be turned off");
            tower=House("tower");before=Standing(tower);
            Check(rocks.Call(Above(tower),root.World,0),"a meteor is called onto the tower");
            var one=rocks.Last;mana=run.mana;root.MeteorAt(new Vector2(Screen.width/2f,Screen.height/2f));
            Check(rocks.Last==one&&run.mana==mana,"one meteor at a time");
            float high=rocks.Last.transform.position.y;
            yield return new WaitForSeconds(1);
            Check(rocks.Last.state==Meteor.State.Falling&&rocks.Last.transform.position.y<high&&Standing(tower)==before,"it comes down slowly and hurts nothing on the way");
            for(float limit=Time.time+25;Time.time<limit&&rocks.Last&&rocks.Last.state!=Meteor.State.Lying;)yield return null;
            Check(rocks.Last&&rocks.Last.state==Meteor.State.Lying&&rocks.Last.transform.position.y>0&&Standing(tower)<before,$"it ploughs through the tower and comes to rest ({Standing(tower)} of {before} stand)");
            run.Restart();yield return new WaitForSeconds(.3f);
            Check(!rocks.Active&&!rocks.Last,"a restart clears the meteor");
            // ---- The junction: framed houses, wall to wall ----
            root.Open("Eixample");
            yield return new WaitForSeconds(1);
            float Gone(string id)=>run.Gone(House(id));
            string Row(params string[] ids)=>string.Join(", ",System.Array.ConvertAll(ids,i=>$"{i} {Gone(i):0.00}"));
            // A house that comes down tears at the one it leans on, and that one at the next, ever less.
            // How much of nw5 goes varies: of 40 falls 3 left it below .15. It has to go in two of up to five tries;
            // the rest has to hold every time.
            int torn=0,fell=0;bool holds=true;string told="";
            while(torn<2&&fell<5){
                if(fell>0){root.Open("Eixample");yield return new WaitForSeconds(1);}
                var a=House("nw0");a.Open();
                foreach(var p in a.parts.ToArray())if(p&&p.anchored)a.Defer(p,p.Centre,Vector3.zero,1);
                yield return new WaitForSeconds(14);
                fell++;if(Gone("nw5")>.15f)torn++;
                holds&=Gone("nw0")>.8f&&Gone("nw1")>.15f&&Gone("nw3")<.9f&&Gone("nw4")<.5f&&Gone("nw8")<.5f&&Gone("ne0")==0;
                told+=$"[{Row("nw0","nw1","nw2","nw3","nw4","nw5","nw6","nw7","nw8")}] ";
            }
            Check(holds&&torn>=2,$"a house that falls takes part of its neighbours along, and the row holds farther off ({told}both sides torn in {torn} of {fell})");
            Capture(root.cam,"GameParty");
            // The rock goes through the first house and on into others.
            root.Open("Eixample");yield return new WaitForSeconds(1);
            rocks.Call(Above(House("ne0")),root.World,20);
            for(float limit=Time.time+30;Time.time<limit&&rocks.Last&&rocks.Last.state!=Meteor.State.Lying;)yield return null;
            int hurt=root.structures.FindAll(s=>run.Gone(s)>.1f).Count;
            Check(rocks.Last&&rocks.Last.state==Meteor.State.Lying&&rocks.Last.path>15&&hurt>=2&&rocks.Last.Crust>=15,$"a meteor bores on through more than one house and stays whole ({rocks.Last.path/Mason.metre:0} m, {hurt} houses, {rocks.Last.Crust} pieces of crust)");
            Capture(root.cam,"GameMeteorPath");
            // Chained together, five houses come down from one blow.
            root.Open("Eixample");yield return new WaitForSeconds(1);
            locks.Chain(House("sw1"));yield return new WaitForSeconds(Tuning.LockCast*4+1.5f);
            var row=root.structures.FindAll(s=>s.Held);
            Capture(root.cam,"GameTimeLock");
            locks.Trigger(House("sw1"),House("sw1").parts[0].Centre,3,Vector3.forward);
            for(float limit=Time.time+25;Time.time<limit&&row.Exists(s=>run.Gone(s)<.5f);)yield return null;
            Check(row.Count==Tuning.LockEach&&row.TrueForAll(s=>run.Gone(s)>.5f),$"struck once, all {row.Count} chained houses come down ({string.Join(", ",row.ConvertAll(s=>s.def.id+" "+run.Gone(s).ToString("0.00")))})");
            Capture(root.cam,"GameTimeLockEnd");
            yield return Sky(root);
            root.Open("Village");yield return new WaitForSeconds(.3f);
        }
    }
}
#endif
