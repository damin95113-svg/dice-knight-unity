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

    // Batch check on a private Studio system: each bank folder the game can ship loads and resolves every SFX cue path.
    public static void Verify()
    {
        foreach (var dir in new[] { "Assets/StreamingAssets", "FMOD/Build/Desktop", "FMOD/Build/HTML5" })
        {
            FMOD.Studio.System sys; FMOD.Studio.System.create(out sys);
            sys.initialize(64, FMOD.Studio.INITFLAGS.NORMAL, FMOD.INITFLAGS.NORMAL, System.IntPtr.Zero);
            FMOD.Studio.Bank b, sb;
            var r1 = sys.loadBankFile(dir + "/Master.bank", FMOD.Studio.LOAD_BANK_FLAGS.NORMAL, out b);
            var r2 = sys.loadBankFile(dir + "/Master.strings.bank", FMOD.Studio.LOAD_BANK_FLAGS.NORMAL, out sb);
            int n = 0, ok = 0; b.getEventCount(out n);
            FMOD.Studio.EventDescription[] evs; b.getEventList(out evs);
            foreach (var e in evs ?? new FMOD.Studio.EventDescription[0]) { string p; e.getPath(out p); if (p != null && p.StartsWith("event:/SFX/")) ok++; }
            Debug.Log("[FmodSetup] verify " + dir + " load=" + r1 + "/" + r2 + " events=" + n + " sfxPaths=" + ok);
            sys.release();
        }
    }

    // FMOD copies banks for the *active* target at build start; this makes sure a WebGL build gets the HTML5 banks even when built from a Windows-active editor.
    class CopyBanksForTarget : IPreprocessBuildWithReport
    {
        public int callbackOrder { get { return 1; } }
        public void OnPreprocessBuild(UnityEditor.Build.Reporting.BuildReport report) { EventManager.CopyToStreamingAssets(report.summary.platform); }
    }
}
