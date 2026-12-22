// Build: Unity.exe -batchmode -quit -projectPath . -executeMethod BuildTools.BuildWin -logFile build.log  → Build/DiceKnight.exe
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class BuildTools
{
    const string ScenePath = "Assets/Scenes/Main.unity";

    [MenuItem("DiceKnight/Make scene")]
    public static void MakeScene()
    {
        Directory.CreateDirectory("Assets/Scenes");
        if (!File.Exists(ScenePath)) { var sc = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); EditorSceneManager.SaveScene(sc, ScenePath); }
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        PlayerSettings.bundleVersion = "1.0." + System.DateTime.Now.ToString("yyMMdd.HHmm");   // 타이틀 오른쪽 아래 빌드 번호
        // 코드로만 만드는 머티리얼이 빌드에서 빠지지 않게
        var gs = AssetDatabase.LoadAssetAtPath<Object>("ProjectSettings/GraphicsSettings.asset");
        var so = new SerializedObject(gs); var arr = so.FindProperty("m_AlwaysIncludedShaders"); arr.ClearArray();
        foreach (var name in new[] { "Sprites/Default", "Standard", "Particles/Standard Unlit", "Legacy Shaders/Particles/Additive", "Unlit/Texture" /* GUI/Text Shader를 넣으면 unity_builtin_extra 쓰기 실패 (hell-platformer 동일) */ })
        {
            var sh = Shader.Find(name); if (!sh) { Debug.LogWarning("missing shader " + name); continue; }
            arr.InsertArrayElementAtIndex(arr.arraySize); arr.GetArrayElementAtIndex(arr.arraySize - 1).objectReferenceValue = sh;
        }
        so.ApplyModifiedProperties(); AssetDatabase.SaveAssets();
    }

    // 밸런스 표(balance/balance.json)가 Balance.g.cs 와 다르면 빌드를 멈춘다 (python tools/bal.py gen 을 안 돌린 경우)
    static bool BalanceFresh()
    {
        var h = RulesTest.BalanceHashOnDisk();
        if (h == DiceKnight.Rules.BalanceHash) return true;
        Debug.LogError("BALANCE STALE: balance/balance.json 이 Balance.g.cs 와 다르다. python tools/bal.py gen 을 돌린 뒤 다시 빌드 (" + h + ")");
        if (Application.isBatchMode) EditorApplication.Exit(1);
        return false;
    }

    [MenuItem("DiceKnight/Build Windows")]
    public static void BuildWin()
    {
        if (!BalanceFresh()) return;
        MakeScene();
        PlayerSettings.productName = "Dice Knight"; PlayerSettings.companyName = "DiceKnight";
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed; PlayerSettings.defaultScreenWidth = 1600; PlayerSettings.defaultScreenHeight = 900;
        PlayerSettings.resizableWindow = true; PlayerSettings.runInBackground = true;
        QualitySettings.antiAliasing = 4;
        var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { ScenePath }, locationPathName = "Build/DiceKnight.exe", target = BuildTarget.StandaloneWindows64 });
        Debug.Log("BUILD RESULT " + r.summary.result + " errors=" + r.summary.totalErrors);
        if (r.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) EditorApplication.Exit(1);
    }

    // 웹 빌드: Build/Web/index.html. 압축 끔 = 정적 호스팅(헤더 설정 없음)에서 그대로 뜬다
    [MenuItem("DiceKnight/Build Web")]
    public static void BuildWeb()
    {
        if (!BalanceFresh()) return;
        MakeScene();
        PlayerSettings.productName = "Dice Knight"; PlayerSettings.companyName = "DiceKnight"; PlayerSettings.runInBackground = true;
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled; PlayerSettings.WebGL.dataCaching = true;
        PlayerSettings.defaultWebScreenWidth = 1280; PlayerSettings.defaultWebScreenHeight = 720;
        var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { ScenePath }, locationPathName = "Build/Web", target = BuildTarget.WebGL });
        Debug.Log("BUILD RESULT " + r.summary.result + " errors=" + r.summary.totalErrors);
        if (r.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) EditorApplication.Exit(1);
    }
    // tools/webbuild.ps1 진입점. -dkFast 면 테스트용 빠른 빌드(코드 최적화 BuildTimes + IL2CPP OptimizeSize), 아니면 BuildWeb 그대로
    public static void BuildWebAuto()
    {
        bool fast = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-dkFast") >= 0;
        // 워크트리 Library 에 남은 이전 설정이 새지 않게 두 경우 모두 명시
        SetWasmCodeOptimization(fast ? "BuildTimes" : "RuntimeSpeed");
        PlayerSettings.SetIl2CppCodeGeneration(UnityEditor.Build.NamedBuildTarget.WebGL, fast ? UnityEditor.Build.Il2CppCodeGeneration.OptimizeSize : UnityEditor.Build.Il2CppCodeGeneration.OptimizeSpeed);
        BuildWeb();
    }

    // UnityEditor.WebGL.UserBuildSettings.codeOptimization (WebGL 모듈이 없어도 컴파일되게 리플렉션)
    static void SetWasmCodeOptimization(string value)
    {
        foreach (var asm in System.AppDomain.CurrentDomain.GetAssemblies())
        {
            var t = asm.GetType("UnityEditor.WebGL.UserBuildSettings"); if (t == null) continue;
            var prop = t.GetProperty("codeOptimization", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static); if (prop == null) continue;
            prop.SetValue(null, System.Enum.Parse(prop.PropertyType, value));
            Debug.Log("WEB CODE OPTIMIZATION " + prop.GetValue(null)); return;
        }
        Debug.LogWarning("WEB CODE OPTIMIZATION: UserBuildSettings not found, left as is");
    }
}
