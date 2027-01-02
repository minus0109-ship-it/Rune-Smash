using System;
using UnityEngine;

namespace RuneSmash.Game {
    // Reads a map and lays the game's values over it. A format 2 map holds form only:
    // rewards and masses come from the reaction file beside it, joint strengths from
    // the kind of joint. Anything a map file says about them itself is thrown away,
    // so a map made elsewhere cannot bring its own rewards.
    // How part entries reach parts with path ids is in Reactions.
    public static class Maps {
        // What this game can build.
        public static readonly Profile Profile=new Profile{
            shapes=new[]{"box","cylinder","taper"},
            materials=new[]{"stone","plaster","wood","tile","glass","metal","brick","render","concrete","rasilla","gravel","ashlar","mosaic"},
            kinds=Tuning.Kinds
        };

        public const string Trial="Trial";
        public static string file;
        // The checks have a small map of their own that is no part of the game.
        static string Kept(string folder,string name){
#if UNITY_EDITOR
            string path=Application.dataPath+"/Game/Tests/"+folder+"/"+name+".json";
            if(System.IO.File.Exists(path))return System.IO.File.ReadAllText(path);
#endif
            return null;
        }
        public static MapDef Load(string name,out string error){
            string json=null;
            // Trying out a map without building the player again: -gameMapFile "<json path>".
            if(name==Trial&&file!=null)json=System.IO.File.ReadAllText(file);
            else{
                var text=Resources.Load<TextAsset>("Maps/"+name);
                json=text?text.text:Kept("Maps",name);
            }
            if(json==null){error="Map not found: "+name;return null;}
            var reward=Resources.Load<TextAsset>("Reactions/"+name);string react=reward?reward.text:Kept("Reactions",name);
            var map=Parse(json,react,out error);
            if(map==null)error="Map "+name+" refused: "+error;
            else{
                foreach(var loose in MapCheck.Unfooted(map))Debug.LogWarning("Map "+name+": "+loose);
                foreach(var doubt in MapCheck.Upturned(map))Debug.LogWarning("Map "+name+": "+doubt);
                if(react!=null&&map.format>=2)
                    foreach(var spare in MapCheck.Unused(JsonUtility.FromJson<ReactionDef>(react),map))Debug.LogWarning("Map "+name+": "+spare);
            }
            return map;
        }

        // Null with a reason when the map cannot be built. Nothing is logged here.
        public static MapDef Parse(string json,string reactions,out string error){
            error=null;
            MapDef map;
            try{map=JsonUtility.FromJson<MapDef>(json);}
            catch(ArgumentException e){error="not valid JSON ("+e.Message+")";return null;}
            var problems=MapCheck.Problems(map,Profile);
            if(problems.Count>0){error=string.Join("; ",problems);return null;}
            if(map.format<2)return map;

            ReactionDef react=null;
            if(!string.IsNullOrEmpty(reactions)){
                try{react=JsonUtility.FromJson<ReactionDef>(reactions);}
                catch(ArgumentException e){error="reactions are not valid JSON ("+e.Message+")";return null;}
                problems=MapCheck.Problems(react,map);
                if(problems.Count>0){error=string.Join("; ",problems);return null;}
            }
            foreach(var s in map.structures){
                var r=react?.structures==null?null:Array.Find(react.structures,x=>x.id==s.id);
                s.value=r?.value??0;
                Lay(s,r);
                if(s.bonds!=null)foreach(var b in s.bonds){
                    var own=r?.bonds==null?null:Array.Find(r.bonds,x=>x.id==b.id);
                    b.strength=own!=null&&own.strength>0?own.strength:Tuning.KindStrength(b.kind);
                }
            }
            return map;
        }

        static void Lay(StructureDef s,StructureReaction r){
            Reactions.Plan(s,r,out var share,out var mass);
            // Zero mass falls back to the default mass when built.
            for(int i=0;i<s.parts.Length;i++){s.parts[i].share=share[i];s.parts[i].mass=mass[i];}
        }
    }
}
