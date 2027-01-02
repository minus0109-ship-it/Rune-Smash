using System.Collections.Generic;
using UnityEngine;

namespace RuneSmash.Game {
    // A stroke on screen becomes one plane through the eye. Only the nearest part under
    // each sample of the stroke is cut, so a hidden post behind a wall is left alone.
    public static class Cut {
        public static int Stroke(Camera cam,Vector2 from,Vector2 to,System.Action before=null){
            float length=Vector2.Distance(from,to);
            if(length<Tuning.Tolerance)return 0;
            var touched=new Dictionary<Structure,HashSet<Part>>();
            int samples=Mathf.CeilToInt(length/3);
            // A house that was whole until now is swapped for its walls and floors, and looked at again.
            bool again=true;
            while(again){
            again=false;touched.Clear();
            for(int i=0;i<=samples;i++){
                if(!Physics.Raycast(cam.ScreenPointToRay(Vector2.Lerp(from,to,(float)i/samples)),out var hit,cam.farClipPlane))continue;
                var p=hit.collider.GetComponent<Part>();
                if(!p||!p.structure)continue;
                if(p.structure.Open())again=true;
                if(again)continue;
                if(!touched.TryGetValue(p.structure,out var set))touched[p.structure]=set=new HashSet<Part>();
                set.Add(p);
            }
            }
            Ray a=cam.ScreenPointToRay(from),z=cam.ScreenPointToRay(to);
            var plane=new Plane(Vector3.Cross(a.direction,z.direction).normalized,cam.transform.position);
            if(touched.Count>0)before?.Invoke();
            int count=0;
            var locks=Object.FindAnyObjectByType<TimeLock>();
            foreach(var pair in touched){
                if(pair.Key.Held&&locks)foreach(var p in pair.Value){locks.Trigger(pair.Key,p.Centre,1,Vector3.ProjectOnPlane(plane.normal,Vector3.up));break;}
                pair.Key.Hit();count+=pair.Key.Cut(plane,pair.Value);
            }
            return count;
        }
    }
}
