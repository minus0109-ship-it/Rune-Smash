using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace RuneSmash.Game {
    // Tilt-shift focus for the new game. The project's renderer carries one full-screen
    // "Miniature lens" pass; while the game camera renders, that pass draws with this game's own
    // lens material, and gets its original material back right after.
    public sealed class Lens : MonoBehaviour {
        // Orbit height, and the blur depth as a share of the camera distance.
        const float FocusHeight=4f, FocusDepth=.2f;
        // Blur radius as a share of screen height, blur at the frame's top and bottom, saturation, corner falloff.
        static readonly Vector4 Look=new Vector4(.021f,.85f,1.32f,.07f);
        // A whole city would vanish in that blur: a wide board keeps a light one and truer colours.
        static readonly Vector4 Wide=new Vector4(.0055f,.5f,1.06f,.05f);
        // A photographic board. Blur radius, seam strength, saturation, corner falloff.
        static readonly Vector4 Real=new Vector4(.0105f,2.2f,1.02f,.05f);
        const float RealBand=9.5f, RealFade=34f;   // real metres kept sharp each way, and from there to full blur
        public static bool bypass;
        GameRoot root;
        FullScreenPassRendererFeature pass;
        Material mine, photo, theirs;
        bool swapped;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Attach(){
            var root=FindAnyObjectByType<GameRoot>();
            if(root&&!root.GetComponent<Lens>())root.gameObject.AddComponent<Lens>();
        }
        void Awake(){
            root=GetComponent<GameRoot>();
            var shader=Resources.Load<Shader>("GameLens");
            if(shader)mine=new Material(shader){name="Game lens",hideFlags=HideFlags.HideAndDontSave};
            var own=Resources.Load<Shader>("PhotoLens");
            if(own)photo=new Material(own){name="Photo lens",hideFlags=HideFlags.HideAndDontSave};
            var pipeline=GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if(pipeline)foreach(var data in pipeline.rendererDataList){
                if(!data)continue;
                foreach(var feature in data.rendererFeatures)
                    if(feature is FullScreenPassRendererFeature full&&full.name=="Miniature lens")pass=full;
            }
        }
        void OnEnable(){
            RenderPipelineManager.beginCameraRendering+=Focus;
            RenderPipelineManager.endCameraRendering+=Release;
        }
        void OnDisable(){
            RenderPipelineManager.beginCameraRendering-=Focus;
            RenderPipelineManager.endCameraRendering-=Release;
            Restore();
            Shader.SetGlobalFloat("_LensEnabled",0);
        }
        void OnDestroy(){if(mine)DestroyImmediate(mine);if(photo)DestroyImmediate(photo);}
        void Release(ScriptableRenderContext context,Camera camera){Restore();}
        void Restore(){
            if(swapped&&pass)pass.passMaterial=theirs;
            swapped=false;
        }
        void Focus(ScriptableRenderContext context,Camera camera){
            Restore();
            Shader.SetGlobalVector("_ExhibitLens",Vector4.zero);
            Shader.SetGlobalFloat("_LensEnabled",0);
            if(!root||camera!=root.cam||bypass||!pass||!mine)return;
            theirs=pass.passMaterial;pass.passMaterial=root.real&&photo?photo:mine;swapped=true;
            var t=camera.transform;
            // The subject is where the view axis meets the height the camera orbits around.
            float reach=t.forward.y<-.02f?(t.position.y-(root.real?root.FocusY:FocusHeight))/-t.forward.y:60;
            Vector3 subject=t.position+t.forward*Mathf.Clamp(reach,5,500);
            float distance=Vector3.Distance(t.position,subject);
            var across=Vector3.ProjectOnPlane(t.forward,Vector3.up).normalized;
            Shader.SetGlobalVector("_GameLens",root.wide?Wide:Look);
            // Sharp along a band through the subject; fully soft this far in front of and behind it.
            Shader.SetGlobalVector("_LensPlane",new Vector4(across.x,across.z,Vector3.Dot(subject,across),
                root.wide?Mathf.Max(30,distance*.75f):Mathf.Clamp(distance*FocusDepth,6,30)));
            Shader.SetGlobalVector("_LensTarget",new Vector4(subject.x,subject.y,subject.z,root.wide?distance*.16f:2.8f));
            if(root.real){
                // A church is deeper than a street is wide.
                float u=Mason.metre*Mathf.Clamp(distance/80,.45f,3f)*(root.Tower?2:1);
                Shader.SetGlobalVector("_GameLens",Real);
                Shader.SetGlobalVector("_LensPlane",new Vector4(across.x,across.z,Vector3.Dot(subject,across),RealFade*u));
                Shader.SetGlobalVector("_LensTarget",new Vector4(subject.x,subject.y,subject.z,RealBand*u));
            }
            // Keep the spear's path readable while aiming and in flight.
            var sling=root.sling;
            bool aiming=sling&&sling.busy;
            Vector3 a=aiming?sling.start:subject,b=aiming?sling.forecast:subject;
            Shader.SetGlobalVector("_LensLineA",new Vector4(a.x,a.y,a.z,aiming?4+Mathf.Abs(a.x-b.x)*.052f:0));
            Shader.SetGlobalVector("_LensLineB",new Vector4(b.x,b.y,b.z,0));
        }
    }
}
