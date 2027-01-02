using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RuneSmash.Game {
    // Batch entry points for the new game. They write only Assets/Game/Game.unity and
    // leave the legacy scene and the build settings alone.
    public static class GameStudio {
        const string Scene="Assets/Game/Game.unity";
        [MenuItem("Rune Smash/새 게임 씬 만들기")]
        public static void Setup(){
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            // Keep the linear fog shader variant when Unity strips unused player variants.
            RenderSettings.fog=true;RenderSettings.fogMode=FogMode.Linear;
            new GameObject("Game").AddComponent<GameRoot>();
            EditorSceneManager.SaveScene(scene,Scene);
            Debug.Log("GAME_SETUP_OK");
        }
        // Windows player of the new game only. Pass -gameBuildOut "<absolute exe path>" to choose
        // where it goes. The legacy build in Build/RuneSmash.exe is not touched.
        public static void Build(){
            Setup();
            string target="Build/Game/RuneSmashGame.exe";
            var args=System.Environment.GetCommandLineArgs();
            int at=System.Array.IndexOf(args,"-gameBuildOut");
            if(at>=0&&at+1<args.Length)target=args[at+1];
            var report=BuildPipeline.BuildPlayer(new[]{Scene},target,BuildTarget.StandaloneWindows64,BuildOptions.None);
            if(report.summary.result!=UnityEditor.Build.Reporting.BuildResult.Succeeded)
                throw new System.Exception(report.summary.result.ToString());
            Debug.Log("GAME_BUILD_OK "+target);
        }
        public static void Smoke(){
            Setup();
            SessionState.SetBool("GameSmoke",true);
            EditorApplication.EnterPlaymode();
        }
    }
}
