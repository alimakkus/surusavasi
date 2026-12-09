using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEngine;

/// <summary>Google Play yayın derlemesi (Tools/release/run_release.ps1 kullanır). Projenin bir kopyasında çalışır:
/// asıl projenin ayarlarına ve sürüm numarasına dokunmaz (sürüm adı ve kodu olduğu gibi kalır).
/// IL2CPP, ARM64 + ARMv7, AAB, hedef API 36, SURU_RELEASE (test kodu kapalı), uygulama ikonu.
/// Paket ve şirket adı Tools/release/release.json'dan; imza anahtarı ortam değişkenlerinden
/// (SURU_KEYSTORE, SURU_KEYSTORE_PASS, SURU_KEY_ALIAS, SURU_KEY_PASS). Anahtar yoksa hata ayıklama anahtarıyla imzalar (mağazaya yüklenemez).</summary>
public static class ReleaseBuild
{
    [Serializable] class Config { public string packageName, companyName, productName, playGamesAppId, playGamesWebClientId; }

    public static void Build()
    {
        var args = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(args, "-out");
        string path = i >= 0 ? args[i + 1] : "Builds/Android/SuruSavasi.aab";
        int c = Array.IndexOf(args, "-config");
        string cfgPath = c >= 0 ? args[c + 1] : "Tools/release/release.json";
        var cfg = File.Exists(cfgPath) ? JsonUtility.FromJson<Config>(File.ReadAllText(cfgPath)) : null;
        if (cfg == null || string.IsNullOrEmpty(cfg.packageName)) { Debug.LogError("[ReleaseBuild] release.json bulunamadı ya da paket adı boş: " + cfgPath); EditorApplication.Exit(2); return; }

        var urp = AssetDatabase.FindAssets("t:UniversalRenderPipelineAsset").Concat(AssetDatabase.FindAssets("t:Renderer2DData"))
            .Select(AssetDatabase.GUIDToAssetPath).Distinct().ToArray();
        if (urp.Length > 0) AssetDatabase.ForceReserializeAssets(urp);
        EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);

        if (!string.IsNullOrEmpty(cfg.companyName)) PlayerSettings.companyName = cfg.companyName;
        if (!string.IsNullOrEmpty(cfg.productName)) PlayerSettings.productName = cfg.productName;
        PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, cfg.packageName);
        PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.SetManagedStrippingLevel(BuildTargetGroup.Android, ManagedStrippingLevel.Low);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64 | AndroidArchitecture.ARMv7;
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel23;
        PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)36;
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
        PlayerSettings.Android.resizableWindow = false;
        EditorUserBuildSettings.buildAppBundle = true;
        EditorUserBuildSettings.development = false;
        PlayerSettings.SetStackTraceLogType(LogType.Log, StackTraceLogType.None);

        // Yayın tanımı: AutoShot ve test kancaları derlenmez; mağaza Google Play
        var defs = PlayerSettings.GetScriptingDefineSymbolsForGroup(BuildTargetGroup.Android).Split(';').Where(s => s.Length > 0).ToList();
        foreach (var d in new[] { "SURU_RELEASE", "STORE_GOOGLE" }) if (!defs.Contains(d)) defs.Add(d);
        PlayerSettings.SetScriptingDefineSymbolsForGroup(BuildTargetGroup.Android, string.Join(";", defs));

        var ps = new SerializedObject(Unsupported.GetSerializedAssetInterfaceSingleton("PlayerSettings"));
        var cb = ps.FindProperty("useCustomBaseGradleTemplate"); if (cb != null) { cb.boolValue = true; ps.ApplyModifiedPropertiesWithoutUndo(); }

        // İmza
        string ks = Environment.GetEnvironmentVariable("SURU_KEYSTORE");
        if (!string.IsNullOrEmpty(ks) && File.Exists(ks))
        {
            PlayerSettings.Android.useCustomKeystore = true;
            PlayerSettings.Android.keystoreName = ks;
            PlayerSettings.Android.keystorePass = Environment.GetEnvironmentVariable("SURU_KEYSTORE_PASS");
            PlayerSettings.Android.keyaliasName = Environment.GetEnvironmentVariable("SURU_KEY_ALIAS") ?? "surusavasi";
            PlayerSettings.Android.keyaliasPass = Environment.GetEnvironmentVariable("SURU_KEY_PASS") ?? PlayerSettings.Android.keystorePass;
            Debug.Log("[ReleaseBuild] yükleme anahtarıyla imzalanıyor: " + ks);
        }
        else
        {
            PlayerSettings.Android.useCustomKeystore = false;
            Debug.LogWarning("[ReleaseBuild] SURU_KEYSTORE yok: hata ayıklama anahtarıyla imzalanıyor. Bu AAB mağazaya YÜKLENEMEZ.");
        }

        AppIcons.Apply();
        PlayServicesSetup.Apply(cfg.playGamesAppId, cfg.playGamesWebClientId);

        // Boyut: dokular ASTC ile sıkıştırılır (Android 5+ tüm cihazlar destekler; ETC2'ye göre daha küçük, daha net)
        EditorUserBuildSettings.androidBuildSubtarget = MobileTextureSubtarget.ASTC;
        // Çökme raporları: Unity Cloud Diagnostics (proje Unity Cloud'a bağlıysa panelde görünür)
        try
        {
            var crt = typeof(Editor).Assembly.GetType("UnityEditor.CrashReporting.CrashReportingSettings");
            crt?.GetProperty("enabled")?.SetValue(null, true);
            crt?.GetProperty("captureEditorExceptions")?.SetValue(null, false);
            Debug.Log("[ReleaseBuild] çökme raporu: " + (crt != null ? crt.GetProperty("enabled")?.GetValue(null) : "yok"));
        }
        catch (Exception e) { Debug.LogWarning("[ReleaseBuild] çökme raporu açılamadı: " + e.Message); }

        var resolver = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("GooglePlayServices.PlayServicesResolver")).FirstOrDefault(t => t != null);
        var rs = resolver?.GetMethods().FirstOrDefault(m => m.Name == "ResolveSync" && m.GetParameters().Length == 1);
        if (rs != null) Debug.Log("[ReleaseBuild] bağımlılık çözümü: " + rs.Invoke(null, new object[] { true }));

        var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        var r = BuildPipeline.BuildPlayer(scenes, path, BuildTarget.Android, BuildOptions.None);
        Debug.Log($"[ReleaseBuild] {r.summary.result} {path} {r.summary.totalSize / 1048576} MB  paket {cfg.packageName}  sürüm {PlayerSettings.bundleVersion} ({PlayerSettings.Android.bundleVersionCode})");
        EditorApplication.Exit(r.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1);
    }
}

/// <summary>Uygulama ikonu: Assets/Art/Icon (Tools/artgen/gen_icon.py üretir). Android uyarlanabilir (ön + arka katman),
/// yuvarlak ve eski tip ikonlar ile varsayılan ikon.</summary>
public static class AppIcons
{
    const string Dir = "Assets/Art/Icon/";

    [MenuItem("Sürü Savaşı/Uygulama ikonunu uygula")]
    public static void Apply()
    {
        var full = AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "icon_full.png");
        var fg = AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "icon_fg.png");
        var bg = AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "icon_bg.png");
        var round = AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "icon_round.png");
        if (full == null || fg == null || bg == null) { Debug.LogWarning("[AppIcons] ikon dosyaları yok: " + Dir); return; }
        PlayerSettings.SetIconsForTargetGroup(BuildTargetGroup.Unknown, new[] { full });
        var t = NamedBuildTarget.Android;
        var ad = PlayerSettings.GetPlatformIcons(t, AndroidPlatformIconKind.Adaptive);
        foreach (var ic in ad) ic.SetTextures(bg, fg);
        PlayerSettings.SetPlatformIcons(t, AndroidPlatformIconKind.Adaptive, ad);
        var rd = PlayerSettings.GetPlatformIcons(t, AndroidPlatformIconKind.Round);
        foreach (var ic in rd) ic.SetTexture(round ?? full);
        PlayerSettings.SetPlatformIcons(t, AndroidPlatformIconKind.Round, rd);
        var lg = PlayerSettings.GetPlatformIcons(t, AndroidPlatformIconKind.Legacy);
        foreach (var ic in lg) ic.SetTexture(full);
        PlayerSettings.SetPlatformIcons(t, AndroidPlatformIconKind.Legacy, lg);
        Debug.Log("[AppIcons] ikonlar uygulandı");
    }
}
