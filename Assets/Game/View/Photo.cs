using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace RuneSmash.Game {
    // Light and shadow of a photographic board: a clear afternoon, a sky whose share every place
    // sees is measured from the models themselves, and shadows drawn finely where the camera looks.
    public sealed class Photo : MonoBehaviour {
        // Linear light. On a clear day the sun gives about six times what the blue sky does.
        static readonly Color SunLight=new(3.3f,3.06f,2.72f), SkyLight=new(.70f,.80f,.94f), Haze=new(.60f,.66f,.72f);
        const float Exposure=.52f, HazeStart=150, HazeRate=.0042f;
        public static readonly Vector3 SunTurn=new(50,58,0);
        const int Wide=96;
        GameRoot root;
        Texture3D sky;
        int seen;
        float due, settled;
        int shadowSize=-1;
        float bias,slope;
        static UniversalRenderPipelineAsset Pipe=>GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        void Awake(){root=GetComponent<GameRoot>();}
        // far: how far off the board is first looked at from.
        public void Begin(float metre,float far=0){
            Shader.SetGlobalFloat("_Metre",metre>0?metre:1);
            Shader.SetGlobalVector("_SunLight",new Vector4(SunLight.r,SunLight.g,SunLight.b,HazeRate));
            Shader.SetGlobalVector("_SkyLight",SkyLight);
            Shader.SetGlobalVector("_Haze",new Vector4(Haze.r,Haze.g,Haze.b,Mathf.Max(HazeStart,far*1.12f)));
            Shader.SetGlobalFloat("_Exposure",Exposure);
            var urp=Pipe;
            if(urp){
                if(metre>0&&shadowSize<0){
                    shadowSize=urp.mainLightShadowmapResolution;bias=urp.shadowDepthBias;slope=urp.shadowNormalBias;
                    urp.mainLightShadowmapResolution=3072;urp.shadowDepthBias=.6f;urp.shadowNormalBias=.35f;
                }else if(metre<=0)GiveBack();
            }
            enabled=metre>0;
            settled=0;
            if(metre>0)Measure();
        }
        void GiveBack(){
            if(shadowSize<0)return;
            var urp=Pipe;
            if(urp){urp.mainLightShadowmapResolution=shadowSize;urp.shadowDepthBias=bias;urp.shadowNormalBias=slope;}
            shadowSize=-1;
        }
        void OnDestroy(){GiveBack();if(sky)Destroy(sky);}
        int Standing(){int n=0;foreach(var s in root.structures)if(s)n+=s.parts.Count*3+s.chunks.Count;return n;}
        void Update(){
            // After a collapse the street gets its light: measure again once things have moved.
            int now=Standing();
            if(now!=seen){seen=now;due=Time.time+1.2f;settled=Time.time+5;}
            if(due>0&&Time.time>due)Measure();
            // Once more when what was in the air has come down.
            if(settled>0&&Time.time>settled){settled=0;Measure();}
        }
        // Heights on a grid, then the open share of the sky in a block of air above it.
        void Measure(){
            due=0;seen=Standing();
            // A church is measured up to its towers, a street up to its roofs.
            bool high=root.Tower;int Tall=high?36:20;
            float half=root.Board*.5f,top=high?root.Tall:12*Mathf.Max(.1f,Mason.metre)/.4f,cell=half*2/Wide,drop=Mathf.Max(60,root.Tall+2);
            Physics.SyncTransforms();
            var ask=new Unity.Collections.NativeArray<RaycastCommand>(Wide*Wide,Unity.Collections.Allocator.TempJob);
            var got=new Unity.Collections.NativeArray<RaycastHit>(Wide*Wide,Unity.Collections.Allocator.TempJob);
            var rule=new QueryParameters(1);
            for(int z=0;z<Wide;z++)for(int x=0;x<Wide;x++)
                ask[z*Wide+x]=new RaycastCommand(new Vector3((x+.5f)*cell-half,drop,(z+.5f)*cell-half),Vector3.down,rule,drop+1);
            RaycastCommand.ScheduleBatch(ask,got,64).Complete();
            var h=new float[Wide*Wide];
            for(int i=0;i<h.Length;i++)h[i]=got[i].distance>0?Mathf.Max(0,drop-got[i].distance):0;
            ask.Dispose();got.Dispose();
            const int ways=12;
            var step=new Vector2[ways];
            for(int w=0;w<ways;w++)step[w]=new Vector2(Mathf.Cos((w+.5f)*Mathf.PI*2/ways),Mathf.Sin((w+.5f)*Mathf.PI*2/ways));
            float[] reach={1f,2.1f,3.6f,6f,10f};
            var air=new byte[Wide*Wide*Tall];
            System.Threading.Tasks.Parallel.For(0,Tall,y=>{
                float at=y*top/(Tall-1);
                for(int z=0;z<Wide;z++)for(int x=0;x<Wide;x++){
                    float sum=0;
                    for(int w=0;w<ways;w++){
                        float steep=0;
                        foreach(float r in reach){
                            int a=Mathf.RoundToInt(x+step[w].x*r),b=Mathf.RoundToInt(z+step[w].y*r);
                            if(a<0||b<0||a>=Wide||b>=Wide)break;
                            steep=Mathf.Max(steep,(h[b*Wide+a]-at)/(r*cell));
                        }
                        // Share of light from above this horizon, for a surface facing up or a wall.
                        sum+=1-steep/Mathf.Sqrt(1+steep*steep);
                    }
                    air[(y*Wide+z)*Wide+x]=(byte)(255*Mathf.Clamp01(sum/ways));
                }
            });
            if(sky&&sky.depth!=Tall)Destroy(sky);
            if(!sky||sky.depth!=Tall)sky=new Texture3D(Wide,Wide,Tall,TextureFormat.R8,false){name="Open sky",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
            sky.SetPixelData(air,0);sky.Apply(false);
            Shader.SetGlobalTexture("_Sky",sky);
            Shader.SetGlobalVector("_SkyFoot",new Vector4(-half,0,-half,0));
            Shader.SetGlobalVector("_SkySpan",new Vector4(1/(half*2),1/top,1/(half*2),0));
        }
    }
}
