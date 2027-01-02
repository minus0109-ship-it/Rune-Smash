using System;

namespace RuneSmash.Game {
    // Scale (축척): how large a model is built against the sizes its parts are written in.
    // It is not extent (규모), which is how much ground and how many things a diorama holds.
    // A map, or a single structure in it, can be built larger or smaller. The player's reach
    // never changes, so a larger scale is felt as a bigger model under the same hands.
    // Size carries weight and reward with it.
    public static class Scale {
        public const float Min=.1f, Max=10f;
        // Weight follows volume. Joints follow the area they hold. Reward follows the same
        // power as the joints, so it grows with the work of breaking the model.
        public const float MassPower=3f, StrengthPower=2f, RewardPower=2f;

        static float Clamp(float k)=>k<=0?1:Math.Min(Max,Math.Max(Min,k));
        static void Times(float[] v,float k){if(v!=null)for(int i=0;i<v.Length;i++)v[i]*=k;}

        // Rewrites the map in place and marks it as done, so applying twice changes nothing.
        public static void Apply(MapDef map){
            if(map==null||map.structures==null)return;
            float board=Clamp(map.scale);
            foreach(var s in map.structures){
                if(s==null)continue;
                float k=board*Clamp(s.scale);
                // Where a structure stands spreads with the board; its own scale only resizes it.
                Times(s.at,board);
                if(k!=1)Resize(s,k);
                s.scale=1;
            }
            if(map.scenery!=null)foreach(var g in map.scenery)Details(g.items,board);
            map.scale=1;
        }
        static void Details(DetailDef[] items,float k){
            if(items==null||k==1)return;
            foreach(var d in items){Times(d.at,k);Times(d.size,k);Times(d.plan,k);Times(d.shift,k);Times(d.du,k);Times(d.dv,k);Times(d.heights,k);}
        }
        public static void Resize(StructureDef s,float k){
            float heavier=(float)Math.Pow(k,MassPower),stronger=(float)Math.Pow(k,StrengthPower);
            s.value=(int)Math.Round(s.value*Math.Pow(k,RewardPower));
            if(s.parts!=null)foreach(var p in s.parts){
                Times(p.at,k);Times(p.size,k);Times(p.plan,k);Times(p.shift,k);Details(p.fittings,k);
                p.mass=(p.mass>0?p.mass:1)*heavier;
            }
            if(s.bonds!=null)foreach(var b in s.bonds){
                Times(b.at,k);
                b.strength=(b.strength>0?b.strength:Tuning.DefaultStrength)*stronger;
            }
        }
    }
}
