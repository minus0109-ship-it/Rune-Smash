using System.Collections.Generic;
using UnityEngine;

namespace RuneSmash.Game {
    // One round: mana, the ledger of what was destroyed, and the settlement at the end.
    public sealed class Run : MonoBehaviour {
        public enum State { Playing, Closing, Settled }
        public State state;
        public int round, mana, maxMana, spare;
        public int score, combo, peak, lastGain;
        public float lastBreak=-10;
        public bool banked;
        public bool free;   // a board that pays nothing: magic costs nothing and no round ends
        public string notice="";
        public float noticeUntil;
        readonly HashSet<(Structure,string)> paid=new();
        readonly Dictionary<Structure,float> settled=new();   // share already paid per building
        // Buildings that one letting go brings down.
        public int felled, linked;   // how many so far, and what they have paid this round
        readonly Dictionary<Structure,float> lost=new();   // mass that stands no more
        readonly HashSet<Structure> down=new(), touched=new(), bound=new();
        float watch=-1, nextCount;bool shut;int opened=-1;
        GameRoot root;
        float closingSince, quietSince;

        void Awake(){
            root=GetComponent<GameRoot>();
            Structure.PartLost+=Credit;Structure.PartLost+=Note;
        }
        void OnDestroy(){Structure.PartLost-=Credit;Structure.PartLost-=Note;}

        public void Begin(){
            Progress.Load();
            state=State.Playing;
            round=Progress.Round;
            maxMana=Tuning.Mana+Tuning.ManaStep*Progress.Rank(Progress.ManaRank);
            mana=maxMana;
            spare=Progress.Rank(Progress.StockRank);
            score=combo=peak=lastGain=0;
            lastBreak=-10;banked=false;
            paid.Clear();settled.Clear();
            lost.Clear();down.Clear();touched.Clear();bound.Clear();felled=linked=0;watch=-1;
            free=root.wide;
            foreach(var s in root.structures)if(s.def.value>0)free=false;
            notice="";
        }
        public void Tell(string message,float seconds=1.6f){notice=message;noticeUntil=Time.time+seconds;}
        public bool Pay(int cost){
            if(state!=State.Playing)return false;
            if(free){Struck();return true;}
            if(mana<cost){Tell("마나가 부족합니다");return false;}
            mana-=cost;Struck();
            return true;
        }
        public int PaidFor(Structure s){
            int n=0;
            foreach(var entry in paid)if(entry.Item1==s)n++;
            return n;
        }

        // Each original member pays its share of the building's value once, however many
        // pieces it has been cut into. Members without a share never pay or extend a chain.
        void Credit(Structure s,Part p){
            if(state==State.Settled||p.share<=0||s.shareTotal<=0||s.def.value<=0)return;
            if(!paid.Add((s,p.id)))return;
            // Rounded against the running total, so the members of one building add up to
            // exactly its value however finely it is divided.
            settled.TryGetValue(s,out float before);
            float after=settled[s]=before+p.share;
            int points=Mathf.RoundToInt(s.def.value*after/s.shareTotal)-Mathf.RoundToInt(s.def.value*before/s.shareTotal);
            combo=Time.time-lastBreak<Tuning.ComboWindow?combo+1:1;
            if(combo==1)lastGain=0;
            peak=Mathf.Max(peak,combo);
            lastBreak=Time.time;
            if(combo%Tuning.ComboEvery==0)points+=Tuning.ComboBonus;
            lastGain+=points;
            score+=points;
        }

        void Note(Structure s,Part p){
            lost.TryGetValue(s,out float gone);lost[s]=gone+p.mass;
            if(Time.time<watch&&!shut)touched.Add(s);
        }
        // Less than half of it still stands.
        bool Fallen(Structure s)=>Gone(s)>.5f;
        public float Gone(Structure s){
            if(!s||!lost.TryGetValue(s,out float gone)||gone<=0)return 0;
            float stands=0;foreach(var p in s.parts)if(p&&!p.lost)stands+=p.mass;
            return gone/(gone+stands);
        }
        // Time goes on for something: what comes down from now on is counted together.
        // Those that were bound belong to it from the start, whatever else is cast before their turn.
        public void Watch(List<Structure> own=null){
            foreach(var s in lost.Keys)if(Fallen(s))down.Add(s);
            touched.Clear();bound.Clear();if(own!=null)bound.UnionWith(own);touched.UnionWith(bound);
            felled=0;shut=false;opened=Time.frameCount;nextCount=0;StillWatch();
        }
        public void StillWatch()=>watch=Time.time+Tuning.LockWatch;
        // New magic: only what is bound, or already on its way down, still counts.
        public void Struck(){
            if(shut||Time.time>=watch||Time.frameCount==opened)return;   // the blow that set it off is no new magic
            shut=true;touched.RemoveWhere(s=>!bound.Contains(s)&&Gone(s)<.25f);
        }
        void Count(){
            if(Time.time>=watch||Time.time<nextCount||state==State.Settled)return;
            nextCount=Time.time+.1f;
            int all=0;bool more=false;
            foreach(var s in touched){
                if(down.Contains(s)||!Fallen(s))continue;
                down.Add(s);felled++;
                if(felled<2)continue;
                int points=free?0:Tuning.LockBonus*(felled-1);
                score+=points;linked+=points;all+=points;more=true;
            }
            if(more)Tell($"{felled}채 연속 붕괴"+(all>0?$"  +{all:N0}":""),2.2f);
        }

        public void RequestSettle(){
            if(state!=State.Playing)return;
            if(free){Tell("구경하는 도시라 정산하지 않습니다");return;}
            state=State.Closing;closingSince=Time.time;quietSince=-1;
        }
        // Everything that pays has come down, so more magic would gain nothing.
        bool Razed(){
            if(paid.Count==0)return false;
            foreach(var s in root.structures){
                if(s.def.value<=0)continue;
                foreach(var p in s.def.parts)if(p.share>0&&!paid.Contains((s,p.id)))return false;
            }
            return true;
        }
        bool Quiet(){
            if(root.Busy)return false;
            foreach(var s in root.structures)foreach(var c in s.chunks)
                if(c&&c.body&&!c.body.IsSleeping()&&c.body.linearVelocity.sqrMagnitude>.04f)return false;
            return true;
        }
        void Update(){
            Count();
            // Nothing left to cast: wait for the collapse to finish, then settle.
            if(state==State.Playing&&!free&&!root.Casting&&(mana<Tuning.CutCost&&spare==0||Razed()))RequestSettle();
            if(state!=State.Closing)return;
            // What is still in the air or held in time will strike yet, and is paid for.
            if(root.meteors.Active||root.clusters.Active||root.holes.Active||root.sinks.Active||root.locks.Letting||root.bombs.Count>0||root.sling.busy){closingSince=Time.time;quietSince=-1;return;}
            if(root.locks.Active)root.locks.Clear();   // nothing is left that could strike them
            if(Time.time-closingSince<Tuning.CloseTimeout){
                if(!Quiet()){quietSince=-1;return;}
                if(quietSince<0)quietSince=Time.time;
                if(Time.time-quietSince<Tuning.QuietTime)return;
            }
            state=State.Settled;
            banked=Progress.Settle(round,score);
            Sound.Coin();
        }
        // After settlement: buy one upgrade (or none) and start the next round.
        public bool Choose(int upgrade){
            if(state!=State.Settled)return false;
            if(upgrade>=0&&!Progress.Buy(upgrade))return false;
            root.Reload();
            return true;
        }
        // Throw the save away and begin again from round 1.
        public void StartOver(){Progress.Wipe();root.Reload();}
        // Giving up a round pays nothing.
        public void Restart(){root.Reload();}
    }
}
