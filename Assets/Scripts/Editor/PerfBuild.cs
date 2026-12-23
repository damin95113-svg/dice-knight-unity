// 성능 측정용 개발 빌드 (프로파일러 카운터·GPU 프레임 시간이 살아 있다): Build_dev/DiceKnight.exe. 배포 빌드와 무관.
// Unity.exe -batchmode -quit -projectPath . -executeMethod PerfBuild.BuildWinDev -logFile build_dev.log
// 실행: Build_dev/DiceKnight.exe -autoshot <dir> -perf <out.tsv> -qaonly <단계들> -screen-fullscreen 0 -screen-width 1920 -screen-height 1080
using UnityEditor;
using UnityEngine;

public static class PerfBuild
{
    public static void BuildWinDev()
    {
        BuildTools.MakeScene(); PlayerSettings.runInBackground = true; QualitySettings.antiAliasing = 4;
        var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { "Assets/Scenes/Main.unity" }, locationPathName = "Build_dev/DiceKnight.exe", target = BuildTarget.StandaloneWindows64, options = BuildOptions.Development });
        Debug.Log("BUILD RESULT " + r.summary.result + " errors=" + r.summary.totalErrors);
        if (r.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) EditorApplication.Exit(1);
    }
}
