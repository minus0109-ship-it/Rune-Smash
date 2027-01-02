using System;
using System.Collections.Generic;

namespace RuneSmash.Game {
    // How a reaction file's part entries reach the parts of one structure. No engine types.
    //
    // Part ids may be paths such as "walls/front/pier-0". A part with no entry of its own
    // takes the entry of its nearest ancestor, and the parts under one entry divide its
    // mass and share by volume. An entry stands for everything below it: where a finer
    // entry below it is in use, that entry's amounts come out of the coarser one. One file
    // then fits every level of detail a model is expanded to, and the totals stay the same.
    public static class Reactions {
        static string Up(string id){
            int cut=id.LastIndexOf('/');
            return cut<0?null:id.Substring(0,cut);
        }
        // The entry for this id, or for its nearest ancestor along the path.
        public static PartReaction Entry(Dictionary<string,PartReaction> entries,string id){
            for(string at=id;!string.IsNullOrEmpty(at);at=Up(at))
                if(entries.TryGetValue(at,out var found))return found;
            return null;
        }
        static float Volume(PartDef p){
            float v=p.size[0]*p.size[1]*p.size[2];
            if(p.shape=="taper"&&p.top!=null&&p.top.Length>=2){float a=1-p.top[0],b=1-p.top[1];v*=1-(a+b)/2+a*b/3;}
            return p.shape=="cylinder"?v*(float)Math.PI/4:v;
        }

        // Works out share and mass for each part, in the order of s.parts. Zero means the
        // part has none. Entries whose amounts reach no part are listed in spare.
        public static void Plan(StructureDef s,StructureReaction r,out float[] share,out float[] mass,List<string> spare=null){
            int n=s.parts.Length;
            share=new float[n];mass=new float[n];
            var entries=new Dictionary<string,PartReaction>();
            if(r?.parts!=null)foreach(var e in r.parts)if(!string.IsNullOrEmpty(e.id))entries[e.id]=e;
            if(entries.Count==0)return;
            var took=new PartReaction[n];
            var volume=new Dictionary<PartReaction,float>();
            for(int i=0;i<n;i++){
                var e=took[i]=Entry(entries,s.parts[i].id);
                if(e==null)continue;
                volume.TryGetValue(e,out float sum);
                volume[e]=sum+Volume(s.parts[i]);
            }
            // An entry is live when parts take it, or when a live entry lies below it.
            var above=new Dictionary<PartReaction,PartReaction>();
            foreach(var e in entries.Values){
                string up=Up(e.id);
                var parent=up==null?null:Entry(entries,up);
                if(parent!=null)above[e]=parent;
            }
            var live=new HashSet<PartReaction>(volume.Keys);
            foreach(var e in volume.Keys)
                for(var at=e;above.TryGetValue(at,out var parent)&&live.Add(parent);at=parent){}
            // What is left of an entry once the live entries directly below it are taken out.
            var leftShare=new Dictionary<PartReaction,float>();
            var leftMass=new Dictionary<PartReaction,float>();
            foreach(var e in live){leftShare[e]=e.share;leftMass[e]=e.mass;}
            foreach(var e in live)if(above.TryGetValue(e,out var parent)){leftShare[parent]-=e.share;leftMass[parent]-=e.mass;}
            for(int i=0;i<n;i++){
                var e=took[i];
                if(e==null)continue;
                float part=volume[e]>0?Volume(s.parts[i])/volume[e]:0;
                share[i]=Math.Max(0,leftShare[e])*part;
                mass[i]=Math.Max(0,leftMass[e])*part;
            }
            if(spare==null)return;
            foreach(var e in entries.Values){
                if(!live.Contains(e)){
                    // Finer than this map goes: still counted inside the coarser entry, nothing
                    // is lost. But where the map does go below that entry, this one ought to
                    // have found something, and is more likely misspelt.
                    bool lost=!above.TryGetValue(e,out var parent);
                    if(!lost){
                        string below=parent.id+"/";
                        lost=Array.FindIndex(s.parts,x=>x.id!=null&&x.id.StartsWith(below,StringComparison.Ordinal))>=0;
                    }
                    if(lost)spare.Add("reactions name a part this map does not have: "+s.id+"/"+e.id);
                }else if(leftShare[e]<-1e-4f||leftMass[e]<-1e-4f)
                    spare.Add("reactions give "+s.id+"/"+e.id+" less than the entries below it add up to");
                else if(!volume.ContainsKey(e)&&(leftShare[e]>1e-4f||leftMass[e]>1e-4f))
                    spare.Add("reactions leave part of "+s.id+"/"+e.id+" with no part to take it");
            }
        }
    }
}
