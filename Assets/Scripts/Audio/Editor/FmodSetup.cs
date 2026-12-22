using System.Linq;
using System.Reflection;
using FMODUnity;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

// One-time FMOD for Unity setup, batch: Unity.exe -batchmode -quit -projectPath . -executeMethod FmodSetup.Run -logFile fmod_setup.log
// Points the integration at FMOD/DiceKnight.fspro (multi-platform build in FMOD/Build: Desktop, HTML5 for WebGL), copies banks
// into StreamingAssets and adds the DK_FMOD define for Standalone and WebGL. Re-run after rebuilding banks in Studio.
public static class FmodSetup
{
    public static void Run()
    {
        StagingSystem.Startup();   // fresh install: moves staged native libs into platforms/
        var s = Settings.Instance;
        s.HasSourceProject = true; s.HasPlatforms = true;
        s.SourceProjectPath = "FMOD/DiceKnight.fspro";
        s.SourceBankPath = "FMOD/Build";
        s.ImportType = ImportType.StreamingAssets;
        s.BankLoadType = BankLoadType.All;
        s.HideSetupWizard = true;

        // WebGL reads the HTML5 bank folder; internals are editor-assembly-only, so reflection (shortcut: breaks if FMOD renames these, re-check on upgrade)
        var web = s.Platforms.First(p => p.GetType().Name == "PlatformWebGL");
        typeof(Settings).GetMethod("AddPlatformProperties", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(s, new object[] { web });
        var props = (Platform.PropertyStorage)typeof(Platform).GetField("Properties", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(web);
        props.BuildDirectory.Value = "HTML5"; props.BuildDirectory.HasValue = true;
        EditorUtility.SetDirty(web); EditorUtility.SetDirty(s); AssetDatabase.SaveAssets();

        EventManager.RefreshBanks();
        EventManager.CopyToStreamingAssets(BuildTarget.StandaloneWindows64);

        foreach (var t in new[] { NamedBuildTarget.Standalone, NamedBuildTarget.WebGL })
        {
            var d = PlayerSettings.GetScriptingDefineSymbols(t);
            if (!d.Split(';').Contains("DK_FMOD")) PlayerSettings.SetScriptingDefineSymbols(t, string.IsNullOrEmpty(d) ? "DK_FMOD" : d + ";DK_FMOD");
        }
        AssetDatabase.SaveAssets();
        Debug.Log("[FmodSetup] web build dir=" + web.BuildDirectory + " banks=" + string.Join(",", System.IO.Directory.GetFiles("Assets/StreamingAssets", "*.bank", System.IO.SearchOption.AllDirectories)));
    }
}
