#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace RuneSmash.Game {
    // Scale: the same porch built at scale 1 and scale 2.
    public static class ScaleCheck {
        static StructureDef Porch(float x,float scale){
            var map=JsonUtility.FromJson<MapDef>(Resources.Load<TextAsset>("Maps/TestHouse").text);
            var def=map.structures[0];
            def.at=new float[]{x,0,-40};
            def.scale=scale;
            Scale.Apply(map);
            Scale.Apply(map);   // a second pass must change nothing
            return def;
        }
        static float Mass(Structure s){float m=0;foreach(var p in s.parts)m+=p.mass;return m;}
        public static IEnumerator Run(GameRoot root,Action<bool,string> check){
            var run=root.run;
            var small=root.Spawn(Porch(-30,1));
            var large=root.Spawn(Porch(30,2));
            yield return new WaitForSeconds(.5f);
            float h1=small.Find("pillarL").GetComponent<Renderer>().bounds.size.y,h2=large.Find("pillarL").GetComponent<Renderer>().bounds.size.y;
            float m1=Mass(small),m2=Mass(large);
            float j1=small.FindBond("pillarL","beam").strength,j2=large.FindBond("pillarL","beam").strength;
            Debug.Log($"INFO scale 2 porch: height {h1:F2}->{h2:F2} mass {m1:F1}->{m2:F1} joint {j1:F0}->{j2:F0} value {small.def.value}->{large.def.value}");
            check(Mathf.Abs(h2/h1-2)<.01f&&Mathf.Abs(m2/m1-8)<.01f&&Mathf.Abs(j2/j1-4)<.01f&&large.def.value==small.def.value*4,
                "scale 2 doubles size, weighs 8 times, holds and is worth 4 times");
            check(large.chunks.Count==0&&large.brokenBonds==0&&large.parts.Count==small.parts.Count,"the larger model stands at rest");
            int mark=run.score;
            foreach(var p in new List<Part>(small.parts))small.Shatter(p,p.Centre,Vector3.zero,2);
            yield return new WaitForSeconds(1.8f);
            int plain=run.score-mark;mark=run.score;
            foreach(var p in new List<Part>(large.parts))large.Shatter(p,p.Centre,Vector3.zero,2);
            yield return new WaitForSeconds(1.8f);
            int big=run.score-mark;
            // Chain bonuses are paid on top of member rewards, so compare what the members paid.
            Debug.Log($"INFO scale reward: 1x={plain} 2x={big}");
            check(plain==small.def.value&&big==large.def.value,"razing the larger model pays its larger value once");
        }
    }
}
#endif
