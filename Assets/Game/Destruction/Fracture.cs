using System.Collections.Generic;
using UnityEngine;

namespace RuneSmash.Game {
    public static class Fracture {
        // Recursively divide the longest span of the solid. Each cut gets a sealed inner face.
        // The returned meshes are in world space.
        public static List<Mesh> Crack(Mesh src,Matrix4x4 toWorld,Vector3 impact,int count){
            var result=new List<Mesh>(count);
            void Divide(Mesh mesh,Matrix4x4 matrix,int n,bool original){
                var v=mesh.vertices;
                var bounds=new Bounds(matrix.MultiplyPoint3x4(v[0]),Vector3.zero);
                for(int i=1;i<v.Length;i++)bounds.Encapsulate(matrix.MultiplyPoint3x4(v[i]));
                Vector3 size=bounds.size;
                Vector3 axis=size.y>size.x && size.y>size.z?Vector3.up:size.x>size.z?Vector3.right:Vector3.forward;
                var normal=(axis+Random.insideUnitSphere*.45f).normalized;
                var plane=new Plane(normal,Vector3.Lerp(bounds.center,bounds.ClosestPoint(impact),original?.26f:.11f));
                var front=Section.Clip(mesh,matrix,Vector3.zero,plane,false,true);
                var back=Section.Clip(mesh,matrix,Vector3.zero,plane.flipped,false,true);
                if(!front||!back){
                    if(front)Object.Destroy(front);
                    if(back)Object.Destroy(back);
                    if(!original)result.Add(mesh);
                    return;
                }
                if(!original)Object.Destroy(mesh);
                void Keep(Mesh part,int amount){
                    if(amount<=1 || part.bounds.size.sqrMagnitude<.38f)result.Add(part);
                    else Divide(part,Matrix4x4.identity,amount,false);
                }
                Keep(front,n/2);Keep(back,n-n/2);
            }
            Divide(src,toWorld,count,true);
            return result;
        }
    }
}
