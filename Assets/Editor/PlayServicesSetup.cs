using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>Google Play Games ayarı (yalnızca derleme sırasında, projenin kopyasında). Kimlikler doluysa:
/// Play Games v2 bağımlılığı (EDM) + manifest'e APP_ID + oyunun okuduğu web istemci kimliği (strings.xml).
/// Boşsa hepsi kaldırılır ve oyunda Play Games hiç görünmez.</summary>
public static class PlayServicesSetup
{
    const string Lib = "Assets/Plugins/Android/SuruPlayGames.androidlib";
    const string Deps = "Assets/Editor/SuruPlayGamesDependencies.xml";

    public static void Apply(string appId, string webClientId)
    {
        bool on = !string.IsNullOrEmpty(appId) && !string.IsNullOrEmpty(webClientId);
        if (!on)
        {
            if (Directory.Exists(Lib)) { FileUtil.DeleteFileOrDirectory(Lib); FileUtil.DeleteFileOrDirectory(Lib + ".meta"); }
            if (File.Exists(Deps)) { FileUtil.DeleteFileOrDirectory(Deps); FileUtil.DeleteFileOrDirectory(Deps + ".meta"); }
            AssetDatabase.Refresh();
            Debug.Log("[PlayGames] kimlik yok: Play Games kapalı");
            return;
        }
        Directory.CreateDirectory(Lib + "/res/values");
        File.WriteAllText(Lib + "/project.properties", "android.library=true\n");
        File.WriteAllText(Lib + "/AndroidManifest.xml",
            "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n" +
            "<manifest xmlns:android=\"http://schemas.android.com/apk/res/android\" package=\"com.surusavasi.playgames\">\n" +
            "  <application>\n" +
            "    <meta-data android:name=\"com.google.android.gms.games.APP_ID\" android:value=\"@string/suru_pgs_app_id\" />\n" +
            "  </application>\n" +
            "</manifest>\n");
        File.WriteAllText(Lib + "/res/values/suru_pgs.xml",
            "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<resources>\n" +
            $"  <string name=\"suru_pgs_app_id\" translatable=\"false\">{Esc(appId)}</string>\n" +
            $"  <string name=\"suru_pgs_web_client_id\" translatable=\"false\">{Esc(webClientId)}</string>\n" +
            "</resources>\n");
        File.WriteAllText(Deps,
            "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<dependencies>\n  <androidPackages>\n" +
            "    <androidPackage spec=\"com.google.android.gms:play-services-games-v2:20.1.2\" />\n" +
            "  </androidPackages>\n</dependencies>\n");
        AssetDatabase.Refresh();
        Debug.Log("[PlayGames] açık: APP_ID " + appId);
    }

    static string Esc(string s) => s.Trim().Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
}
