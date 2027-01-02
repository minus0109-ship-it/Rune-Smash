using UnityEngine;

namespace RuneSmash.Game {
    // A streak of smoke along a path that is known beforehand. Made once; the shader lays it as the thing
    // that leaves it flies on.
    public sealed class Trail : MonoBehaviour {
        static readonly int endId=Shader.PropertyToID("_End"), toneId=Shader.PropertyToID("_Tone"), formId=Shader.PropertyToID("_Form");
        static Shader look;
        Mesh mesh;
        Material mine;
        float last, life;
        // path: place at so many seconds from now. It is laid over this many seconds.
        public static Trail Lay(Transform world,System.Func<float,Vector3> path,float seconds,int steps,float thin,float wide,float life,Color smoke,float heat){
            var g=new GameObject("Trail"){layer=2};g.transform.SetParent(world,false);
            var t=g.AddComponent<Trail>();
            var points=new Vector3[steps*2+2];var way=new Vector4[points.Length];var at=new Vector3[points.Length];var order=new int[steps*6];
            float seed=Random.value,far=0;var before=path(0);
            for(int i=0;i<=steps;i++){
                float s=seconds*i/steps;
                Vector3 p=path(s),go=(path(s+.01f)-path(s-.01f)).normalized;
                far+=Vector3.Distance(before,p);before=p;
                for(int k=0;k<2;k++){
                    points[i*2+k]=p;way[i*2+k]=new Vector4(go.x,go.y,go.z,Time.time+s);at[i*2+k]=new Vector3(k*2-1,far,seed);
                }
                if(i==steps)break;
                int q=i*2,o=i*6;
                order[o]=q;order[o+1]=q+1;order[o+2]=q+2;order[o+3]=q+2;order[o+4]=q+1;order[o+5]=q+3;
            }
            var m=t.mesh=new Mesh{name="Trail"};
            m.vertices=points;m.SetUVs(0,way);m.SetUVs(1,at);m.triangles=order;m.RecalculateBounds();
            var reach=m.bounds;reach.Expand(wide*6);m.bounds=reach;
            if(!look)look=Resources.Load<Shader>("SmokeTrail");
            t.mine=new Material(look){name="Trail"};
            t.mine.SetTexture("_Grain",Art.Grain());t.mine.SetColor(toneId,smoke);t.mine.SetVector(formId,new Vector4(thin,wide,life,heat));
            g.AddComponent<MeshFilter>().sharedMesh=m;
            var r=g.AddComponent<MeshRenderer>();r.sharedMaterial=t.mine;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;r.receiveShadows=false;
            t.life=life;t.last=Time.time+seconds;
            return t;
        }
        // What left it has come to an end: no more is laid from here on.
        public void Stop(){if(Time.time<last){last=Time.time;mine.SetFloat(endId,last);}}
        void Update(){if(Time.time>last+life)Destroy(gameObject);}
        void OnDestroy(){if(mesh)Destroy(mesh);if(mine)Destroy(mine);}
    }
}
