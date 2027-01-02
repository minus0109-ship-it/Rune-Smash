using System;
using System.Collections.Generic;

namespace RuneSmash.Game {
    // What a reader of maps can build. A format 2 map naming anything else is refused.
    public sealed class Profile {
        public string[] shapes, materials, kinds;
    }

    // Checks on map data before anything is built. No engine types.
    public static class MapCheck {
        public const string Units="m", Axes="x-right y-up z-back left-handed";
        public const int ReactionFormat=1;
        public static bool Reads(int format)=>format==1||format==2;

        static bool Triple(float[] v)=>v!=null&&v.Length>=3;
        // Zero means the scale was left out. Scale.Apply would quietly clamp anything else.
        static bool Allowed(float k)=>k==0||(k>=Scale.Min&&k<=Scale.Max);

        // Faults that stop a map from being built. Empty when the map can be read.
        public static List<string> Problems(MapDef map,Profile profile){
            var found=new List<string>();
            if(map==null){found.Add("the map is empty");return found;}
            if(!Reads(map.format)){found.Add("map format "+map.format+" is not supported");return found;}
            bool strict=map.format>=2;
            if(strict){
                if(map.units!=Units)found.Add("units must be \""+Units+"\"");
                if(map.axes!=Axes)found.Add("axes must be \""+Axes+"\"");
                if(!Allowed(map.scale))found.Add("scale "+map.scale+" is outside "+Scale.Min+" to "+Scale.Max);
            }
            if(map.structures==null||map.structures.Length==0){found.Add("the map has no structures");return found;}
            var structures=new HashSet<string>();
            foreach(var s in map.structures){
                string where=string.IsNullOrEmpty(s.id)?"structure":s.id;
                if(string.IsNullOrEmpty(s.id))found.Add("a structure has no id");
                else if(!structures.Add(s.id))found.Add(where+": structure id is used twice");
                if(!Triple(s.at))found.Add(where+": position is missing");
                if(strict&&!Allowed(s.scale))found.Add(where+": scale "+s.scale+" is outside "+Scale.Min+" to "+Scale.Max);
                if(s.parts==null||s.parts.Length==0){found.Add(where+": no parts");continue;}
                var parts=new HashSet<string>();
                foreach(var p in s.parts){
                    string part=where+"/"+p.id;
                    if(string.IsNullOrEmpty(p.id))found.Add(where+": a part has no id");
                    else if(!parts.Add(p.id))found.Add(part+": part id is used twice");
                    if(!Triple(p.at))found.Add(part+": position is missing");
                    if(!Triple(p.size)||p.size[0]<=0||p.size[1]<=0||p.size[2]<=0)found.Add(part+": size must be above zero");
                    if(strict||!string.IsNullOrEmpty(p.shape))
                        if(Array.IndexOf(profile.shapes,p.shape)<0)found.Add(part+": shape \""+p.shape+"\" is not supported");
                    if(p.shape=="taper"&&!s.crafted)found.Add(part+": shape \"taper\" needs a crafted structure");
                    if(strict&&Array.IndexOf(profile.materials,p.material)<0)found.Add(part+": material \""+p.material+"\" is not supported");
                }
                if(!string.IsNullOrEmpty(s.frame)){
                    if(map.metre<=0||!s.crafted)found.Add(where+": a frame needs a crafted structure on a photographic board");
                    if(map.scale!=0&&map.scale!=1||s.scale!=0&&s.scale!=1)found.Add(where+": a house with a frame cannot be built at another scale");
                }
                if(s.bonds==null)continue;
                var bonds=new HashSet<string>();
                foreach(var b in s.bonds){
                    string bond=where+"/"+(string.IsNullOrEmpty(b.id)?b.a+"~"+b.b:b.id);
                    if(!parts.Contains(b.a??"")||!parts.Contains(b.b??""))found.Add(bond+": joins a part that does not exist");
                    else if(b.a==b.b)found.Add(bond+": joins a part to itself");
                    if(!Triple(b.at))found.Add(bond+": point is missing");
                    if(!strict)continue;
                    if(string.IsNullOrEmpty(b.id))found.Add(bond+": joint has no id");
                    else if(!bonds.Add(b.id))found.Add(bond+": joint id is used twice");
                    if(Array.IndexOf(profile.kinds,b.kind)<0)found.Add(bond+": kind \""+b.kind+"\" is not supported");
                }
            }
            return found;
        }

        // Faults in the walls and floors of one house. Empty when it can stand on them.
        public static List<string> Problems(FrameDef frame,Profile profile){
            var found=new List<string>();
            if(frame?.parts==null||frame.parts.Length==0||frame.bonds==null){found.Add("the frame is empty");return found;}
            var parts=new Dictionary<string,PartDef>();
            foreach(var p in frame.parts){
                if(string.IsNullOrEmpty(p.id)||!parts.TryAdd(p.id,p))found.Add(p.id+": part id is missing or used twice");
                if(!Triple(p.at)||!Triple(p.size)||p.size[0]<=0||p.size[1]<=0||p.size[2]<=0)found.Add(p.id+": place or size is missing");
                if(Array.IndexOf(profile.shapes,p.shape)<0||Array.IndexOf(profile.materials,p.material)<0)found.Add(p.id+": shape or material is not supported");
                if(!(p.weight>0))found.Add(p.id+": weight must be above zero");
            }
            foreach(var b in frame.bonds){
                bool faced=Triple(b.at)&&Triple(b.wide)&&Triple(b.deep)&&b.solid>0;
                if(!faced)found.Add(b.id+": a joint of a frame needs a place and a face");
                if(!parts.TryGetValue(b.a??"",out var one)||!parts.TryGetValue(b.b??"",out var two)||one==two)found.Add(b.id+": does not join two parts");
                else if(faced&&!(Meets(one,b.at)&&Meets(two,b.at)))found.Add(b.id+": lies away from the parts it joins");
                if(Array.IndexOf(profile.kinds,b.kind)<0)found.Add(b.id+": kind \""+b.kind+"\" is not supported");
            }
            return found;
        }

        // A joint is where its parts meet, give or take half a real metre on a board of .4 units to one.
        static bool Meets(PartDef p,float[] at){
            if(!Triple(p.at)||!Triple(p.size))return false;
            const float near=.2f;float far=0,half=0;
            for(int i=0;i<3;i++){float d=Math.Abs(at[i]-p.at[i])-(p.shift!=null&&p.shift.Length>=2&&i!=1?Math.Abs(p.shift[i/2]):0);if(d>p.size[i]/2+near)far=1;half+=p.size[i]*p.size[i]/4;}
            if(far==0)return true;
            if(!Triple(p.turn)||p.turn[0]==0&&p.turn[1]==0&&p.turn[2]==0)return false;
            float sum=0;for(int i=0;i<3;i++)sum+=(at[i]-p.at[i])*(at[i]-p.at[i]);
            return Math.Sqrt(sum)<=Math.Sqrt(half)+near;   // a flight of stairs leans
        }
        // Groups of parts with no joined path to an anchored part. They fall the moment
        // the map is built, which is wanted for a test piece and a mistake anywhere else.
        public static List<string> Unfooted(MapDef map){
            var found=new List<string>();
            if(map?.structures==null)return found;
            foreach(var s in map.structures){
                if(s.parts==null)continue;
                var held=new HashSet<string>();
                foreach(var p in s.parts)if(p.anchored)held.Add(p.id);
                bool grew=s.bonds!=null;
                while(grew){
                    grew=false;
                    foreach(var b in s.bonds)
                        if(held.Contains(b.a)!=held.Contains(b.b)){held.Add(b.a);held.Add(b.b);grew=true;}
                }
                var loose=new List<string>();
                foreach(var p in s.parts)if(!held.Contains(p.id))loose.Add(p.id);
                if(loose.Count>0)found.Add(s.id+": not joined to the ground: "+string.Join(", ",loose));
            }
            return found;
        }

        // Faults that stop a reaction file from being laid over a map. The map must have
        // passed Problems. A file made for another revision is refused rather than half applied.
        public static List<string> Problems(ReactionDef react,MapDef map){
            var found=new List<string>();
            if(react==null){found.Add("the reaction file is empty");return found;}
            if(react.format!=ReactionFormat){found.Add("reaction format "+react.format+" is not supported");return found;}
            if(react.map!=map.id||react.revision!=map.revision){
                found.Add("reactions are for "+react.map+" revision "+react.revision+", the map is "+map.id+" revision "+map.revision);
                return found;
            }
            if(react.structures==null)return found;
            foreach(var r in react.structures){
                var s=Array.Find(map.structures,x=>x.id==r.id);
                if(s==null){found.Add("reactions name a structure that does not exist: "+r.id);continue;}
                // Points go by the map's parts, and those of a framed house are replaced once it is hit.
                if(!string.IsNullOrEmpty(s.frame))found.Add("reactions cannot pay for a house with a frame yet: "+r.id);
                // An entry may name a part or any ancestor on its path. One that names nothing
                // in this map is left to Unused: the same file serves coarser versions of the
                // model, which lack some of the finer one's groups.
                var entries=new HashSet<string>();
                if(r.parts!=null)foreach(var p in r.parts){
                    if(string.IsNullOrEmpty(p.id))found.Add("reactions have a part entry with no id in "+r.id);
                    else if(!entries.Add(p.id))found.Add("reactions name a part twice: "+r.id+"/"+p.id);
                }
                if(r.bonds!=null)foreach(var b in r.bonds)
                    if(s.bonds==null||Array.FindIndex(s.bonds,x=>x.id==b.id)<0)found.Add("reactions name a joint that does not exist: "+r.id+"/"+b.id);
            }
            return found;
        }

        // Part entries of a reaction file whose amounts reach no part of the map. Not a
        // fault, since one file serves coarser versions of a model that lack some groups,
        // but often a misspelt id.
        public static List<string> Unused(ReactionDef react,MapDef map){
            var found=new List<string>();
            if(react?.structures==null||map?.structures==null)return found;
            foreach(var r in react.structures){
                var s=Array.Find(map.structures,x=>x.id==r.id);
                if(s!=null)Reactions.Plan(s,r,out _,out _,found);
            }
            return found;
        }

        // How far a part reaches above and below its centre once its own turn is applied.
        static float Rise(PartDef p){
            double rx=0,rz=0;
            if(Triple(p.turn)){rx=p.turn[0]*Math.PI/180;rz=p.turn[2]*Math.PI/180;}
            double cx=Math.Abs(Math.Cos(rx));
            return (float)(cx*Math.Abs(Math.Sin(rz))*p.size[0]+cx*Math.Abs(Math.Cos(rz))*p.size[1]+Math.Abs(Math.Sin(rx))*p.size[2])/2;
        }
        // Resting joints written upside down: the part said to rest lies wholly under the
        // part said to carry it. A resting joint holds b up on a, and the game
        // lets a body fall once nothing under it bears it, so the order matters.
        public static List<string> Upturned(MapDef map){
            var found=new List<string>();
            if(map?.structures==null)return found;
            foreach(var s in map.structures){
                if(s.parts==null||s.bonds==null)continue;
                foreach(var b in s.bonds){
                    if(b.kind!="rest")continue;
                    var a=Array.Find(s.parts,x=>x.id==b.a);
                    var z=Array.Find(s.parts,x=>x.id==b.b);
                    if(a!=null&&z!=null&&Triple(a.at)&&Triple(z.at)&&Triple(a.size)&&Triple(z.size)&&z.at[1]+Rise(z)<=a.at[1]-Rise(a)+.01f)
                        found.Add(s.id+"/"+(string.IsNullOrEmpty(b.id)?b.a+"~"+b.b:b.id)+": the part that rests ("+b.b+") lies under the part that carries it ("+b.a+")");
                }
            }
            return found;
        }
    }
}
