using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

/// <summary>Google Play Games ayarı (yalnızca derleme sırasında, projenin kopyasında). Kimlikler doluysa:
/// Play Games v2 bağımlılığı (EDM) + manifest'e APP_ID + oyunun okuduğu web istemci kimliği ve başarım kimlikleri (strings.xml).
/// Boşsa hepsi kaldırılır ve oyunda Play Games hiç görünmez.
/// Başarım kimlikleri: Play Console > Play Games Services > Başarımlar > "Kaynakları al" (Android) çıktısı
/// Tools/release/play_games/games-ids.xml olarak kaydedilir; İngilizce adlarla achievements_map.txt üzerinden eşlenir.</summary>
public static class PlayServicesSetup
{
    const string Lib = "Assets/Plugins/Android/SuruPlayGames.androidlib";
    const string Deps = "Assets/Editor/SuruPlayGamesDependencies.xml";
    const string IdsXml = "Tools/release/play_games/games-ids.xml";
    const string Map = "Tools/release/play_games/achievements_map.txt";
    const string LbMap = "Tools/release/play_games/leaderboards_map.txt";

    public static void Apply(string appId, string webClientId)
    {
        var res = ReadIds();
        if (string.IsNullOrEmpty(appId) && res.TryGetValue("app_id", out var fromXml)) appId = fromXml;
        bool on = !string.IsNullOrEmpty(appId) && !string.IsNullOrEmpty(webClientId);
        if (!on)
        {
            if (Directory.Exists(Lib)) { FileUtil.DeleteFileOrDirectory(Lib); FileUtil.DeleteFileOrDirectory(Lib + ".meta"); }
            if (File.Exists(Deps)) { FileUtil.DeleteFileOrDirectory(Deps); FileUtil.DeleteFileOrDirectory(Deps + ".meta"); }
            AssetDatabase.Refresh();
            Debug.Log("[PlayGames] kimlik yok: Play Games kapalı");
            return;
        }
        var sb = new StringBuilder();
        sb.Append("<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<resources>\n");
        sb.Append($"  <string name=\"suru_pgs_app_id\" translatable=\"false\">{Esc(appId)}</string>\n");
        sb.Append($"  <string name=\"suru_pgs_web_client_id\" translatable=\"false\">{Esc(webClientId)}</string>\n");
        int found = 0, total = 0;
        foreach (var (key, nameEn) in ReadMap(Map))
        {
            total++;
            string want = Norm(nameEn);
            foreach (var kv in res)
                if (kv.Key.StartsWith("achievement_") && Norm(kv.Key.Substring(12)) == want)
                { sb.Append($"  <string name=\"suru_ach_{key}\" translatable=\"false\">{Esc(kv.Value)}</string>\n"); found++; break; }
        }
        int lbFound = 0, lbTotal = 0;
        foreach (var (key, nameEn) in ReadMap(LbMap))
        {
            lbTotal++;
            string want = Norm(nameEn);
            foreach (var kv in res)
                if (kv.Key.StartsWith("leaderboard_") && Norm(kv.Key.Substring(12)) == want)
                { sb.Append($"  <string name=\"suru_lb_{key}\" translatable=\"false\">{Esc(kv.Value)}</string>\n"); lbFound++; break; }
        }
        sb.Append("</resources>\n");

        Directory.CreateDirectory(Lib + "/res/values");
        File.WriteAllText(Lib + "/project.properties", "android.library=true\n");
        File.WriteAllText(Lib + "/AndroidManifest.xml",
            "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n" +
            "<manifest xmlns:android=\"http://schemas.android.com/apk/res/android\" package=\"com.surusavasi.playgames\">\n" +
            "  <application>\n" +
            "    <meta-data android:name=\"com.google.android.gms.games.APP_ID\" android:value=\"@string/suru_pgs_app_id\" />\n" +
            "  </application>\n" +
            "</manifest>\n");
        File.WriteAllText(Lib + "/res/values/suru_pgs.xml", sb.ToString());
        File.WriteAllText(Deps,
            "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<dependencies>\n  <androidPackages>\n" +
            "    <androidPackage spec=\"com.google.android.gms:play-services-games-v2:20.1.2\" />\n" +
            "  </androidPackages>\n</dependencies>\n");
        AssetDatabase.Refresh();
        Debug.Log($"[PlayGames] açık: APP_ID {appId}, başarım kimliği {found}/{total}, skor tablosu {lbFound}/{lbTotal}" + (found < total && res.Count > 0 ? " (eşleşmeyen var: adlar achievements_map.txt ile aynı mı?)" : ""));
    }

    /// <summary>"Lucky Dice - Bronze" ve "achievement_lucky_dice__bronze" aynı sonuca iner: luckydicebronze</summary>
    static string Norm(string s) => Regex.Replace(s.ToLowerInvariant(), "[^a-z0-9]", "");

    static Dictionary<string, string> ReadIds()
    {
        var d = new Dictionary<string, string>();
        if (!File.Exists(IdsXml)) return d;
        foreach (Match m in Regex.Matches(File.ReadAllText(IdsXml), "<string\\s+name=\"([^\"]+)\"[^>]*>([^<]*)</string>"))
            d[m.Groups[1].Value] = m.Groups[2].Value.Trim();
        return d;
    }

    static IEnumerable<(string, string)> ReadMap(string path)
    {
        if (!File.Exists(path)) yield break;
        foreach (var line in File.ReadAllLines(path))
        {
            if (line.Length == 0 || line[0] == '#') continue;
            int t = line.IndexOf('\t'); if (t > 0) yield return (line.Substring(0, t), line.Substring(t + 1));
        }
    }

    static string Esc(string s) => s.Trim().Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
}
