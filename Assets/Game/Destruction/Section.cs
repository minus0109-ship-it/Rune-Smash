using System.Collections.Generic;
using UnityEngine;

namespace RuneSmash.Game {
    // Clip each convex wall module in world space. Cap winding faces the removed half.
    public static class Section {
        public static Mesh Clip(MeshFilter obj, Plane plane){
            return Clip(obj.sharedMesh,obj.transform.localToWorldMatrix,obj.transform.position,plane);
        }
        public static Mesh Clip(Mesh src,Matrix4x4 toWorld,Vector3 origin,Plane plane,bool trim=false,bool level=false){
            // On a photographic board patterns follow the model: a piece keeps the turn it had (unless
            // level is asked for), and its new face knows where in the building it lies.
            bool real=Mason.metre>0;
            var back=real&&!level?Quaternion.Inverse(toWorld.rotation):Quaternion.identity;
            var points=src.vertices;
            Vector3 first=points[0];
            for(int i=0;i<points.Length;i++)points[i]=toWorld.MultiplyPoint3x4(points[i]);
            var indices=src.triangles;
            // Faces of earlier cuts stay cut faces.
            int split=real&&!trim&&src.subMeshCount>1?(int)src.GetIndexStart(1):indices.Length;
            var skinned=new List<int>();var opened=new List<int>();
            var stock=new List<Vector4>();
            bool crafted=src.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Color) &&
                src.GetVertexAttributeDimension(UnityEngine.Rendering.VertexAttribute.TexCoord0)==4;
            if(crafted)src.GetUVs(0,stock);
            var uv=crafted?new List<Vector4>():null;
            var dye=crafted?new List<Color32>():null;
            var colors=crafted?src.colors32:null;var shade=crafted?colors[0]:default;
            var cuts=crafted?new List<Vector4>(4):null;
            // Windows and railings also carry where on them a point lies.
            bool faced=trim&&crafted&&src.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord1);
            List<Vector4> place=faced?new():null,places=faced?new():null,cutsPlace=faced?new(4):null;
            if(faced)src.GetUVs(1,place);
            var faces=new List<Vector3>();var edge=new List<Vector3>();
            var poly=new List<Vector3>(4);
            for(int i=0;i<indices.Length;i+=3){
                poly.Clear();cuts?.Clear();cutsPlace?.Clear();
                for(int k=0;k<3;k++){
                    var a=points[indices[i+k]];var b=points[indices[i+(k+1)%3]];
                    float da=plane.GetDistanceToPoint(a),db=plane.GetDistanceToPoint(b);
                    if(da>=0){poly.Add(a);if(crafted)cuts.Add(stock[indices[i+k]]);if(faced)cutsPlace.Add(place[indices[i+k]]);}
                    if((da<0)!=(db<0)){
                        var p=Vector3.Lerp(a,b,da/(da-db));
                        poly.Add(p);
                        if(crafted)cuts.Add(Vector4.Lerp(stock[indices[i+k]],stock[indices[i+(k+1)%3]],da/(da-db)));
                        if(faced)cutsPlace.Add(Vector4.Lerp(place[indices[i+k]],place[indices[i+(k+1)%3]],da/(da-db)));
                        if(!trim){
                            bool found=false;
                            for(int j=0;j<edge.Count;j++)if((edge[j]-p).sqrMagnitude<.000001f){found=true;break;}
                            if(!found)edge.Add(p);
                        }
                    }
                }
                for(int k=2;k<poly.Count;k++){
                    var list=i>=split?opened:skinned;
                    for(int j=0;j<3;j++)list.Add(faces.Count+j);
                    faces.Add(poly[0]);faces.Add(poly[k-1]);faces.Add(poly[k]);
                    if(crafted){uv.Add(cuts[0]);uv.Add(cuts[k-1]);uv.Add(cuts[k]);}
                    if(faced){places.Add(cutsPlace[0]);places.Add(cutsPlace[k-1]);places.Add(cutsPlace[k]);}
                    if(trim){
                        var c=colors[indices[i]];
                        dye.Add(c);dye.Add(c);dye.Add(c);
                    }
                }
            }
            // Trim combines many disjoint parts. A single cap would bridge open windows.
            if(trim){
                if(faces.Count<3)return null;
                var skin=new Mesh{name="Clipped fittings"};
                if(faces.Count>=65535)skin.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
                int[] order=new int[faces.Count];
                for(int i=0;i<faces.Count;i++){faces[i]=back*(faces[i]-origin);order[i]=i;}
                skin.SetVertices(faces);skin.SetUVs(0,uv);skin.SetColors(dye);
                if(faced)skin.SetUVs(1,places);
                skin.SetTriangles(order,0);skin.RecalculateNormals();return skin;
            }
            if(edge.Count<3)return null;
            Vector3 center=Vector3.zero;
            foreach(var p in edge)center+=p;
            center/=edge.Count;
            var axis=(edge[0]-center).normalized;
            var perp=Vector3.Cross(-plane.normal,axis);
            float Angle(Vector3 a)=>Mathf.Atan2(Vector3.Dot(a-center,perp),Vector3.Dot(a-center,axis));
            edge.Sort((a,b)=>Angle(a).CompareTo(Angle(b)));
            int rim=faces.Count;
            for(int i=0;i<edge.Count;i++){
                faces.Add(center);faces.Add(edge[i]);faces.Add(edge[(i+1)%edge.Count]);
            }
            for(int i=rim;i<faces.Count;i++)opened.Add(i);
            var result=new Mesh{name="Cut"};
            for(int i=0;i<faces.Count;i++)faces[i]-=origin;
            if(real){
                var turned=new Vector3[faces.Count];
                for(int i=0;i<turned.Length;i++)turned[i]=back*faces[i];
                result.SetVertices(turned);
            }else result.SetVertices(faces);
            result.subMeshCount=2;
            if(crafted){
                var inv=toWorld.inverse;
                Vector3 home=real?(Vector3)stock[0]-first:default;
                for(int i=0;i<faces.Count;i++){
                    dye.Add(shade);
                    if(i<uv.Count)continue;
                    Vector3 q=inv.MultiplyPoint3x4(faces[i]+origin)+home;
                    uv.Add(new Vector4(q.x,q.y,q.z,stock[0].w));
                }
                result.SetUVs(0,uv);result.SetColors(dye);
            }
            result.SetTriangles(skinned,0);result.SetTriangles(opened,1);result.RecalculateNormals();
            return result;
        }
    }
}
