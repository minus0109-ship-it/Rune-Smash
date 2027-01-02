#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace RuneSmash.Game {
    // Reaction values handed down a path of ids, bearing on resting joints, and trim that
    // sits inside its host.
    public static class BearingCheck {
        static string Json(string text)=>text.Replace('\'','"');
        static string Map(string id,string head,string at,string parts,string bonds)=>Json("{'format':2,'id':'"+id+"','revision':1,'units':'m','axes':'"+MapCheck.Axes+
            "','source':'user'"+head+",'structures':[{'id':'s','at':["+at+"],'parts':["+parts+"],'bonds':["+bonds+"]}]}");
        static string Box(string id,string at,string size,string material,bool anchored=false)=>
            "{'id':'"+id+"','shape':'box','at':["+at+"],'size':["+size+"],'material':'"+material+"'"+(anchored?",'anchored':true":"")+"}";
        static string Joint(string a,string b,string at,string kind)=>"{'id':'"+a+"~"+b+"','a':'"+a+"','b':'"+b+"','at':["+at+"],'kind':'"+kind+"'}";

        // The same shed at two levels of detail, and one reaction file for both.
        static readonly string Coarse=Map("shed","","0,0,0",
            Box("walls","0,1,0","4,2,3","plaster",true)+","+Box("roof","0,2.1,0","4,0.2,3","tile"),
            Joint("walls","roof","0,2,0","rest"));
        static readonly string Fine=Map("shed","","0,0,0",
            Box("walls/front/pier-0","-1.5,1,-1.4","1,2,0.2","plaster",true)+","+Box("walls/front/pier-1","0.5,1,-1.4","3,2,0.2","plaster",true)+","+
            Box("walls/back","0,1,1.4","4,2,0.2","plaster",true)+","+
            Box("roof/a","-1,2.1,0","2,0.2,3","tile")+","+Box("roof/b","1,2.1,0","2,0.2,3","tile")+","+
            Box("chimney/stack","1,2.5,0","0.4,0.6,0.4","stone"),
            Joint("walls/front/pier-0","walls/front/pier-1","-1,1,-1.4","mortar")+","+Joint("walls/front/pier-1","roof/b","1,2,-1.4","rest")+","+
            Joint("walls/back","roof/b","1,2,1.4","rest")+","+Joint("walls/front/pier-0","roof/a","-1,2,-1.4","rest")+","+
            Joint("walls/back","roof/a","-1,2,1.4","rest")+","+Joint("roof/a","roof/b","0,2.1,0","fastened")+","+
            Joint("roof/b","chimney/stack","1,2.2,0","attached"));
        // "walls" stands for all the walls, the front one included.
        static readonly string Pay=Json("{'format':1,'map':'shed','revision':1,'structures':[{'id':'s','value':1000,'parts':["+
            "{'id':'walls','share':0.6,'mass':48},{'id':'walls/front','share':0.1,'mass':8},"+
            "{'id':'roof','share':0.3,'mass':12},{'id':'chimney','share':0.1,'mass':4}]}]}");

        // Two piers. A near and a far beam, each of three lengths fastened end to end, rest
        // on both piers. A slab rests on the end lengths of both beams. A cap rests squarely
        // on the west pier, and a lamp is let a quarter metre into the east pier's side.
        static string Span(string head,string at){
            string Beam(string name,string z)=>
                Box(name+"/1","-3.5,2.2,"+z,"4,0.4,0.6","wood")+","+Box(name+"/2","0,2.2,"+z,"3,0.4,0.6","wood")+","+Box(name+"/3","3.5,2.2,"+z,"4,0.4,0.6","wood");
            string Seats(string name,string z)=>
                Joint("pier/west",name+"/1","-5,2,"+z,"rest")+","+Joint("pier/east",name+"/3","5,2,"+z,"rest")+","+
                Joint(name+"/1",name+"/2","-1.5,2.2,"+z,"fastened")+","+Joint(name+"/2",name+"/3","1.5,2.2,"+z,"fastened")+","+
                Joint(name+"/1","slab","-3.5,2.4,"+z,"rest")+","+Joint(name+"/3","slab","3.5,2.4,"+z,"rest");
            return Map("span",head,at,
                Box("pier/west","-5,1,0","1,2,3","stone",true)+","+Box("pier/east","5,1,0","1,2,3","stone",true)+","+
                Beam("near","1")+","+Beam("far","-1")+","+Box("slab","0,2.5,0","9,0.2,2.6","wood")+","+
                Box("cap","-5,2.15,0","0.6,0.3,0.6","stone")+","+Box("lamp","5.5,1.2,0","0.5,0.5,0.5","wood"),
                Seats("near","1")+","+Seats("far","-1")+","+
                Joint("pier/west","cap","-5,2,0","rest")+","+Joint("pier/east","lamp","5.4,1.2,0","attached"));
        }

        static float Mass(StructureDef s){float m=0;foreach(var p in s.parts)m+=p.mass;return m;}
        static float Share(StructureDef s){float m=0;foreach(var p in s.parts)m+=p.share;return m;}
        static PartDef Part(StructureDef s,string id)=>Array.Find(s.parts,p=>p.id==id);
        static string Standing(Structure s){
            var names=new List<string>();
            foreach(var p in s.parts)if(p&&!p.chunk)names.Add(p.id);
            names.Sort(StringComparer.Ordinal);
            return string.Join(" ",names);
        }
        const string Left="cap far/1 far/2 far/3 lamp pier/east pier/west";

        public static IEnumerator Run(GameRoot root,Action<bool,string> check){
            // ---- reaction values down the path ----
            var coarse=Maps.Parse(Coarse,Pay,out string whyCoarse)?.structures[0];
            var fine=Maps.Parse(Fine,Pay,out string whyFine)?.structures[0];
            check(coarse!=null&&fine!=null,"one reaction file is accepted at two levels of detail"+(whyCoarse+whyFine==""?"":" ("+whyCoarse+" "+whyFine+")"));
            if(coarse==null||fine==null)yield break;
            float p0=Part(fine,"walls/front/pier-0").mass,p1=Part(fine,"walls/front/pier-1").mass;
            Debug.Log($"INFO shed: coarse mass {Mass(coarse):F2} share {Share(coarse):F3}; fine mass {Mass(fine):F2} share {Share(fine):F3}; "+
                $"front piers {p0:F2}+{p1:F2}, back {Part(fine,"walls/back").mass:F2}, roof {Part(fine,"roof/a").mass:F2}+{Part(fine,"roof/b").mass:F2}");
            check(Mathf.Abs(p0-2)<.001f&&Mathf.Abs(p1-6)<.001f&&Mathf.Abs(Part(fine,"walls/back").mass-40)<.001f&&
                Mathf.Abs(Part(fine,"roof/a").share-.15f)<.0001f&&Mathf.Abs(Part(fine,"chimney/stack").mass-4)<.001f,
                "a part takes its nearest ancestor's entry, less the finer entries in use, divided by volume");
            // The walls weigh 48 at either level. The coarse shed only lacks the chimney.
            var file=JsonUtility.FromJson<ReactionDef>(Pay);
            check(Mathf.Abs(Mass(fine)-64)<.001f&&Mathf.Abs(Share(fine)-1)<.0001f&&Mathf.Abs(Mass(coarse)-60)<.001f&&Mathf.Abs(Part(coarse,"walls").mass-48)<.001f&&
                MapCheck.Unused(file,Maps.Parse(Fine,null,out _)).Count==0&&MapCheck.Unused(file,Maps.Parse(Coarse,null,out _)).Count==1,
                "the totals are the same at both levels, apart from the group the coarse one lacks, which is reported");
            var upturned=Maps.Parse(Coarse.Replace("\"a\":\"walls\",\"b\":\"roof\"","\"a\":\"roof\",\"b\":\"walls\""),null,out _);
            check(MapCheck.Upturned(Maps.Parse(Coarse,null,out _)).Count==0&&upturned!=null&&MapCheck.Upturned(upturned).Count==1,
                "a resting joint written upside down is reported");

            // ---- bearing ----
            var map=Maps.Parse(Span("","0,0,-70"),null,out string why);
            check(map!=null,"a fastened joint is read"+(why==null?"":" ("+why+")"));
            if(map==null)yield break;
            Scale.Apply(map);
            var s=root.Spawn(map.structures[0]);
            var big=Maps.Parse(Span(",'scale':2","30,0,-45"),null,out _);
            Scale.Apply(big);
            var s2=root.Spawn(big.structures[0]);
            Part lamp=s.Find("lamp"),east=s.Find("pier/east");
            Collider lampHull=lamp.GetComponent<Collider>(),eastHull=east.GetComponent<Collider>();
            bool quiet=Physics.GetIgnoreCollision(lampHull,eastHull);
            yield return new WaitForSeconds(1f);
            check(s.chunks.Count==0&&s.brokenBonds==0&&s.parts.Count==11&&s2.chunks.Count==0&&s2.brokenBonds==0&&
                s.FindBond("near/1","near/2").strength==60&&s2.FindBond("near/1","near/2").strength==240,
                "beams and a slab resting on two piers stand, at scale 1 and 2");
            // The near beam loses its middle. Each end is left hanging off its pier, and the
            // slab that lay on them must not hold them up. With them gone the slab lies on
            // the far beam alone and goes too.
            s.Shatter(s.Find("near/2"),s.Find("near/2").Centre,Vector3.zero,1);
            s2.Shatter(s2.Find("near/2"),s2.Find("near/2").Centre,Vector3.zero,1);
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            string at1=Standing(s),at2=Standing(s2);
            yield return new WaitForSeconds(2.5f);
            Debug.Log($"INFO span after the near beam lost its middle: standing at once [{at1}], after 2.5 s [{Standing(s)}], bodies {s.chunks.Count}, joints broken {s.brokenBonds}; scale 2 [{at2}]");
            check(at1==Left&&at2==Left,"beam ends left hanging fall although a slab lies on them, and the slab follows");
            check(Standing(s)==Left&&Standing(s2)==Left,"what is still borne stays: the far beam, the cap and the piers");

            // ---- trim inside its host ----
            float before=lamp.Centre.x;
            s.FindBond("pier/east","lamp").broken=true;
            s.Regroup();
            bool clear=!Physics.ComputePenetration(lampHull,lampHull.transform.position,lampHull.transform.rotation,eastHull,eastHull.transform.position,eastHull.transform.rotation,out _,out _);
            float moved=lamp.Centre.x-before;
            bool solid=!Physics.GetIgnoreCollision(lampHull,eastHull);
            float up=0,side=0;
            float until=Time.time+.3f;
            while(Time.time<until){
                yield return new WaitForFixedUpdate();
                if(!lamp||!lamp.chunk)continue;
                var v=lamp.chunk.body.linearVelocity;
                up=Mathf.Max(up,v.y);v.y=0;side=Mathf.Max(side,v.magnitude);
            }
            Debug.Log($"INFO lamp let go from inside the pier: moved {moved:F2} m clear, fastest upward {up:F2} m/s, sideways {side:F2} m/s");
            check(quiet&&lamp&&lamp.chunk&&clear&&solid&&moved>.2f&&moved<.3f&&up<.5f&&side<.5f,
                "trim let into its host is set clear of it without being thrown, and then collides with it");
            // A cut through the host leaves the trim quiet against both halves.
            Part lamp2=s2.Find("lamp");
            s2.Cut(new Plane(Vector3.up,new Vector3(0,3.2f,0)),new[]{s2.Find("pier/east")});
            int halves=0;bool hushed=true;
            foreach(var p in s2.parts){
                if(!p||p.id!="pier/east")continue;
                halves++;
                hushed&=Physics.GetIgnoreCollision(lamp2.GetComponent<Collider>(),p.GetComponent<Collider>());
            }
            float light=0,heavy=0;
            foreach(var p in s2.parts)if(p&&p.id=="pier/east"){light=light==0?p.mass:Mathf.Min(light,p.mass);heavy=Mathf.Max(heavy,p.mass);}
            Debug.Log($"INFO pier cut at four fifths of its height: pieces weigh {light:F2} and {heavy:F2} of 8");
            check(halves==2&&hushed&&Mathf.Abs(light-1.6f)<.02f&&Mathf.Abs(heavy-6.4f)<.02f,
                "a cut host leaves its trim quiet against both halves, and the pieces share its weight by volume");

            // ---- supports that only touch, at every turn ----
            // A floor let in between two walls shares no ground plan with them, only edges.
            var nook=Maps.Parse(Map("nook","","0,0,0",
                Box("wall/a","-1.65,1.5,0","0.3,3,2","plaster",true)+","+Box("wall/b","1.65,1.5,0","0.3,3,2","plaster",true)+","+
                Box("floor","0,2.9,0","3,0.2,2","wood")+","+Box("crate","0.9,3.3,0.7","0.6,0.6,0.6","wood"),
                Joint("wall/a","floor","-1.5,2.9,0","rest")+","+Joint("wall/b","floor","1.5,2.9,0","rest")+","+Joint("floor","crate","0.9,3,0.7","fastened")),null,out _);
            var village=Maps.Load("Village",out _);
            Scale.Apply(village);
            var bench=new GameObject("Turn bench").transform;
            bench.position=new Vector3(0,0,400);
            int Falls(StructureDef def,float step,List<float> worst){
                int bad=0;
                var keep=def.turn;
                for(float turn=0;turn<360;turn+=step){
                    def.turn=new float[]{0,turn,0};
                    var built=Structure.Build(def,bench);
                    if(built.brokenBonds>0||built.chunks.Count>0){bad++;if(worst.Count<4)worst.Add(turn);}
                    UnityEngine.Object.DestroyImmediate(built.gameObject);
                }
                def.turn=keep;
                return bad;
            }
            var odd=new List<float>();
            int nookFalls=Falls(nook.structures[0],.2f,odd);
            int houseFalls=Falls(Array.Find(village.structures,x=>x.id=="house"),.2f,odd);
            int otherFalls=Falls(Array.Find(village.structures,x=>x.id=="barn"),1.3f,odd)+Falls(Array.Find(village.structures,x=>x.id=="tower"),1.3f,odd);
            UnityEngine.Object.Destroy(bench.gameObject);
            Debug.Log($"INFO built at every turn: floor between walls fell {nookFalls} of 1800, village house {houseFalls} of 1800, barn and tower {otherFalls}; first at [{string.Join(", ",odd)}]");
            check(nookFalls==0&&houseFalls==0&&otherFalls==0,"a part that only touches its supports stands however the building is turned");
            yield return null;

            // ---- cuts through carriers and trim ----
            StructureDef Copy(string id,float x){
                var def=Array.Find(Maps.Load("Village",out _).structures,d=>d.id==id);
                def.at=new float[]{x,0,60};
                return def;
            }
            List<Part> Pieces(Structure of,string id){
                var found=new List<Part>();
                foreach(var p in of.parts)if(p&&p.id==id)found.Add(p);
                return found;
            }
            // The chimney alone, cut above its joint. The top has left the roof and must not
            // pass through it.
            var house=root.Spawn(Copy("house",-60));
            var roofB=house.Find("roofB").GetComponent<Collider>();
            house.Cut(new Plane(Vector3.up,new Vector3(0,4.8f,0)),new[]{house.Find("chimney")});
            var stack=Pieces(house,"chimney");
            int loose=0,fixedOn=0;
            foreach(var p in stack){
                bool passes=Physics.GetIgnoreCollision(p.GetComponent<Collider>(),roofB);
                if(p.chunk&&!passes)loose++;
                if(!p.chunk&&passes)fixedOn++;
            }
            check(stack.Count==2&&loose==1&&fixedOn==1,"the cut-off top of a chimney is loose and collides with the roof");
            // The front wall cut upright, then the piece that took the roof's joint destroyed.
            // The other piece still stands under the roof and goes on carrying it.
            var house2=root.Spawn(Copy("house",-40));
            house2.Cut(new Plane(Vector3.right,new Vector3(-40+.5f,0,0)),new[]{house2.Find("front")});
            var fronts=Pieces(house2,"front");
            if(fronts.Count==2){
                var wide=fronts[0].mass>fronts[1].mass?fronts[0]:fronts[1];
                house2.Shatter(wide,wide.Centre,Vector3.zero,1);
            }
            yield return new WaitForSeconds(1f);
            Part ra=house2.Find("roofA"),rb=house2.Find("roofB");
            check(fronts.Count==2&&ra&&rb&&!ra.chunk&&!rb.chunk,"a roof stays on the piece of a cut wall that still stands under it");
            // Wall and door cut in one stroke, in either order: each door piece stays fixed
            // to the wall piece it sits in.
            bool doors=true;
            for(int order=0;order<2;order++){
                var barn=root.Spawn(Copy("barn",-20+order*20));
                Part wall=barn.Find("front"),door=barn.Find("door");
                barn.Cut(new Plane(Vector3.up,new Vector3(0,1.5f,0)),order==0?new[]{wall,door}:new[]{door,wall});
                var leaves=Pieces(barn,"door");
                doors&=leaves.Count==2;
                foreach(var leaf in leaves){
                    bool held=false;
                    foreach(var b in leaf.bonds)
                        if(!b.broken&&b.kind=="attached"&&b.b==leaf&&b.a&&b.a.id=="front"&&
                            Physics.GetIgnoreCollision(leaf.GetComponent<Collider>(),b.a.GetComponent<Collider>()))held=true;
                    doors&=held;
                }
            }
            check(doors,"a wall and its door cut in one stroke leave each door piece fixed to the wall piece it sits in");
            // ---- joints a cut makes ----
            // The tower's top course cut on a slope, a third of its top left under one side
            // of the cornice. The cornice cannot stay on that ledge.
            var tower=root.Spawn(Copy("tower",20));
            var course=tower.Find("course4");var cb=course.GetComponent<Renderer>().bounds;
            tower.Cut(new Plane(new Vector3(3,4,0).normalized,new Vector3(cb.center.x-cb.size.x/6,cb.max.y,cb.center.z)),new[]{course});
            // Wall and roof slab cut in one upright stroke, then the wall piece under the
            // larger roof piece destroyed. The order of the stroke must not matter.
            var counts=new int[2];var broke=new int[2];var both=new Structure[2];
            for(int order=0;order<2;order++){
                var h=both[order]=root.Spawn(Copy("house",50+order*20));
                Part wall=h.Find("front"),slab=h.Find("roofA");
                float cx=wall.GetComponent<Renderer>().bounds.center.x+1;
                h.Cut(new Plane(Vector3.right,new Vector3(cx,0,0)),order==0?new[]{wall,slab}:new[]{slab,wall});
                foreach(var p in Pieces(h,"front"))if(p.Centre.x<cx){h.Shatter(p,p.Centre,Vector3.zero,1);break;}
            }
            // The chimney cut upright, then both halves cut level above the roof. Both tops
            // are clear of the roof and must come loose.
            var house3=root.Spawn(Copy("house",100));
            var hb=house3.Find("chimney").GetComponent<Renderer>().bounds;
            house3.Cut(new Plane(Vector3.right,new Vector3(hb.center.x,0,0)),new[]{house3.Find("chimney")});
            float level=hb.min.y+hb.size.y*.3125f;
            house3.Cut(new Plane(Vector3.up,new Vector3(0,level,0)),Pieces(house3,"chimney"));
            var caps=new List<Part>();
            foreach(var p in Pieces(house3,"chimney"))if(p.GetComponent<Renderer>().bounds.center.y>level)caps.Add(p);
            yield return new WaitForSeconds(2f);
            Part cornice=tower.Find("cornice");
            check(cornice&&cornice.chunk,"a cornice comes down when only a ledge of the course under it is left");
            for(int order=0;order<2;order++){
                foreach(var p in both[order].parts)if(p&&p.id.StartsWith("roof")&&!p.chunk)counts[order]++;
                broke[order]=both[order].brokenBonds;
            }
            Debug.Log($"INFO wall and roof cut in one stroke: roof pieces standing {counts[0]} (wall first) and {counts[1]} (roof first), joints broken {broke[0]} and {broke[1]}");
            check(counts[0]==counts[1]&&broke[0]==broke[1],"one stroke gives the same result whichever part it cuts first");
            int tops=caps.Count,freed=0,feet=0;
            foreach(var p in caps)if(p&&p.chunk)freed++;
            foreach(var p in Pieces(house3,"chimney"))if(!caps.Contains(p)&&!p.chunk)feet++;
            Debug.Log($"INFO chimney cut upright then level: tops {tops}, loose {freed}, feet still fixed {feet}");
            check(tops==2&&freed==2&&feet==2,"both tops of a chimney cut twice come loose above the roof");
            // A misspelt finer entry under a coarser one that is in use.
            var typo=JsonUtility.FromJson<ReactionDef>(Pay.Replace("walls/front","walls/frnt"));
            check(MapCheck.Unused(typo,Maps.Parse(Fine,null,out _)).Count==1,"a misspelt entry below one that is in use is reported");
        }
    }
}
#endif
