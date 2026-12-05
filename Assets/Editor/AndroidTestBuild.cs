using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>Bağlı Android cihazda denemek için test APK'sı derler (Tools/android/run_android.ps1 kullanır).
/// Projenin bir kopyasında çalışır; asıl projenin ayarlarına ve sürüm numarasına dokunmaz. Paket adı: com.surusavasi.test</summary>
public static class AndroidTestBuild
{
    public static void Build()
    {
        var args = System.Environment.GetCommandLineArgs();
        int i = System.Array.IndexOf(args, "-out");
        string path = i >= 0 ? args[i + 1] : "Builds/Android/SuruTest.apk";
        var urp = AssetDatabase.FindAssets("t:UniversalRenderPipelineAsset").Concat(AssetDatabase.FindAssets("t:Renderer2DData"))
            .Select(AssetDatabase.GUIDToAssetPath).Distinct().ToArray();
        if (urp.Length > 0) AssetDatabase.ForceReserializeAssets(urp);
        EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
        PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, "com.surusavasi.test");
        PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.Mono2x);   // hızlı derleme (test)
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARMv7;
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
        EditorUserBuildSettings.buildAppBundle = false;
        // Assets/Plugins/Android/baseProjectTemplate.gradle (yeni R8) kullanılsın
        var ps = new SerializedObject(Unsupported.GetSerializedAssetInterfaceSingleton("PlayerSettings"));
        var cb = ps.FindProperty("useCustomBaseGradleTemplate"); if (cb != null) { cb.boolValue = true; ps.ApplyModifiedPropertiesWithoutUndo(); }
        var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        var r = BuildPipeline.BuildPlayer(scenes, path, BuildTarget.Android, BuildOptions.None);
        Debug.Log("[AndroidTestBuild] " + r.summary.result + " " + path + " " + r.summary.totalSize / 1048576 + " MB");
        EditorApplication.Exit(r.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1);
    }
}
