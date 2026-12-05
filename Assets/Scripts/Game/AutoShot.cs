#if UNITY_STANDALONE || UNITY_EDITOR || UNITY_ANDROID
using System;
using System.Collections;
using System.IO;
using SuruSavasi.Core;
using SuruSavasi.Core.Meta;
using SuruSavasi.Services;
using UnityEngine;

namespace SuruSavasi.Game
{
    /// <summary>Otomatik ekran görüntüsü: yalnızca "-autoshot <klasör>" ile başlatılan Windows sürümünde çalışır
    /// (Tools/autoshot/run_autoshot.ps1). Örnek bir oyuncu durumu kurar, ekranları sırayla açıp PNG kaydeder ve kapanır.
    /// Bilgisayar başında olmadan arayüzü denetlemek için.</summary>
    public class AutoShot : MonoBehaviour
    {
        static string dir;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            var a = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(a, "-autoshot");
            if (i >= 0 && i + 1 < a.Length) dir = a[i + 1];
#if UNITY_ANDROID && !UNITY_EDITOR
            // Android: adb shell am start ... --es autoshot 1  (Tools/android/run_android.ps1)
            try
            {
                using (var up = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var act = up.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var intent = act.Call<AndroidJavaObject>("getIntent"))
                    if (!string.IsNullOrEmpty(intent.Call<string>("getStringExtra", "autoshot"))) dir = Path.Combine(Application.persistentDataPath, "shots");
            }
            catch (Exception e) { Debug.Log("[AutoShot] intent okunamadı: " + e.Message); }
#endif
            if (string.IsNullOrEmpty(dir)) return;
            Directory.CreateDirectory(dir);
            PlayerPrefs.DeleteAll();                       // temiz, ayrı bir oyuncu (bu sürümün kendi kaydı)
            PlayerPrefs.SetInt("surusavasi-consent", 0); PlayerPrefs.Save();
            var go = new GameObject("AutoShot"); DontDestroyOnLoad(go); go.AddComponent<AutoShot>();
        }

        IEnumerator Shot(string name)
        {
            yield return new WaitForSecondsRealtime(1.2f);
            yield return new WaitForEndOfFrame();
            var tex = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            Destroy(tex);
            Debug.Log("[AutoShot] " + name);
        }

        IEnumerator Start()
        {
            while (!GameServices.Ready || GameServices.Save?.Data == null) yield return null;
            var d = GameServices.Save.Data;
            d.unlocked = 14; for (int i = 0; i < 13; i++) d.stars[i] = i % 3 + 1;
            d.diamonds = 420; d.founderBought = true; d.gold = 5200; d.iron = 2600; d.food = 3100;
            Daily.Ensure(d).last = Daily.Today;
            Tutorial.SkipAll();
            Season.Ensure(d);
            d.seasonPts = 7 * Season.TierPts + 130; d.seasonDayPts = 140;
            for (int t = 1; t <= 3; t++) d.seasonFree |= 1 << (t - 1);
            d.seasonWeekProg[0] = 999; d.seasonWeekProg[1] = 3;
            GameServices.Save.Save();

            while (GameFlow.I == null || GameFlow.I.screen == GameScreen.Splash) yield return null;
            var f = GameFlow.I;
            f.Show(GameScreen.Base); yield return Shot("01_us");
            f.Show(GameScreen.Season); yield return Shot("02_sezon");
            SeasonScreen.ShowTasks(true); yield return Shot("03_sezon_gorevler");
            SeasonScreen.ShowTasks(false); Season.UnlockPremium(d); f.Show(GameScreen.Season); yield return Shot("04_sezon_bilet");
            d.seasonPts = Season.Tiers * Season.TierPts + 650; f.Show(GameScreen.Season); yield return Shot("05_sezon_son");
            f.Show(GameScreen.Account); yield return Shot("06_hesap");
            Season.ClaimPrem(d, Season.Tiers, (k, n) => { }, new System.Random(1)); d.unlocked = 14;
            SkinScreen.Open(f, 0); yield return Shot("07_gorunum_buz");
            var sat = DateTime.Today; while (sat.DayOfWeek != DayOfWeek.Saturday) sat = sat.AddDays(1);
            SnowEvent.Clock = () => sat.AddHours(14);
            f.Show(GameScreen.Modes); yield return Shot("08_modlar_firtina");
            d.allySeed = 4242;
            AllianceScreen.Open(f, 0); yield return Shot("10_ittifak_sec");
            Alliance.Join(d, Alliance.Suggestions(d)[0].id); d.allyXp = 2600; d.allyCoins = 140;
            Alliance.Donated(d, Alliance.Res.Gold); Alliance.Say(d, "Sen", "Merhaba herkese!");
            AllianceScreen.Open(f, 0); yield return Shot("11_ittifak_akis");
            AllianceScreen.Open(f, 1); yield return Shot("12_ittifak_bagis");
            Alliance.BossHit(d, .7f); AllianceScreen.Open(f, 2); yield return Shot("13_ittifak_patron");
            AllianceScreen.Open(f, 3); yield return Shot("14_ittifak_uyeler");
            AllianceScreen.Open(f, 4); yield return Shot("15_ittifak_magaza");
            Daily.Add(d, "upgrade", 2); Daily.Add(d, "clear", 6); Daily.Add(d, "train", 4); Daily.Add(d, "ally_boss", 2);
            AllianceScreen.Open(f, 5); yield return Shot("15a_ittifak_duello");
            Alliance.Leave(d); AllianceScreen.OpenCreate(f, "Anadolu Kartalları", "AK"); yield return Shot("15b_ittifak_kur");
            Alliance.Create(d, "Anadolu Kartalları", "AK", Alliance.ColorChoices[3], 1); d.allyId = 100000 + d.allySeed;
            AllianceScreen.Open(f, 3); yield return Shot("15c_kendi_ittifak_uyeler");
            AllianceScreen.Open(f, 5); yield return Shot("15d_kendi_ittifak_duello");
            AllianceScreen.Open(f, 6); yield return Shot("15e_ittifak_arge");
            // Dünya haritası
            Alliance.SetRule(d, 0); WorldMap.Ensure(d);
            WorldMapScreen.Open(f); yield return Shot("19_harita");
            var near = WorldMap.ZombiesIn(d, d.mapX - 6, d.mapY - 7, d.mapX + 6, d.mapY + 7).FindAll(z => z.lvl <= WorldMap.MaxAttack(d));
            if (near.Count >= 3)
            {
                WorldMapScreen.Open(f, near[0].x, near[0].y); yield return Shot("20_harita_zombi");
                WorldMap.Ent mb = null; for (int i = 0; i < 3; i++) { WorldMap.KillZombie(d, near[i], out var nb); if (nb != null) mb = nb; }
                if (mb != null)
                {
                    WorldMapScreen.Invalidate(); WorldMapScreen.Open(f, mb.x, mb.y); yield return Shot("21_harita_patron");
                    WorldMap.StartRally(d, mb.key); d.rallyAt -= 200 * 1000L; WorldMapScreen.Invalidate();
                    WorldMapScreen.Open(f, mb.x, mb.y); yield return Shot("22_harita_toplu_saldiri");
                }
            }
            WorldMapScreen.Open(f, d.mapX + 3, d.mapY + 2); yield return Shot("23_harita_bos_kare");
            var nn = Expedition.NodesIn(d, d.mapX - 6, d.mapY - 7, d.mapX + 6, d.mapY + 7);
            if (nn.Count > 0)
            {
                WorldMapScreen.Open(f, nn[0].x, nn[0].y); yield return Shot("24_harita_maden");
                Expedition.Send(d, nn[0]); WorldMapScreen.Open(f, nn[0].x, nn[0].y); yield return Shot("25_harita_sefer");
            }
            WorldMapScreen.Open(f); WorldMapScreen.ShowFinder(); yield return Shot("27_patron_bulucu");
            long evAt = new DateTimeOffset(Invasion.NextStart.AddHours(12)).ToUnixTimeMilliseconds(); WorldMap.Clock = () => evAt;
            WorldMapScreen.Invalidate(); WorldMapScreen.Open(f); yield return Shot("28_istila_harita");
            Invasion.Add(d, 450); WorldMapScreen.Open(f); WorldMapScreen.ShowEvent(); yield return Shot("29_istila_penceresi");
            WorldMap.Clock = () => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            f.Show(GameScreen.Base); yield return Shot("16_us_ittifak");
            // Bildirime dokunarak açılış: doğru ekrana gitmeli
            long ts = DateTimeOffset.UtcNow.AddHours(-3).ToUnixTimeSeconds();
            f.Show(GameScreen.Base); EditorNotifications.Pending = $"season_tasks|12|{ts}|1"; f.CheckOpened();
            yield return Shot("17_bildirim_sezon_gorev");
            f.Show(GameScreen.Base); EditorNotifications.Pending = $"alliance:2|31|{ts}|2"; f.CheckOpened();
            yield return Shot("18_bildirim_ittifak_patron");
            Debug.Log("[AutoShot] bildirim sayaçları: " + NotifStats.TallyText() + " · ekran: " + f.screen);
            // Not: Windows test sürümünde URP dünya çizimi çalışmıyor (serileştirme uyumsuzluğu), savaş görüntüsü alınmaz.
            // Gerçek savaş ekranları (çizim denetimi)
            f.Show(GameScreen.Base); f.Play(5); yield return new WaitForSecondsRealtime(4f); yield return Shot("30_savas_bolum5");
            yield return new WaitForSecondsRealtime(6f); yield return Shot("31_savas_bolum5_ileri");
            var bv = FindObjectOfType<BattleView>(); if (bv != null) bv.GoMenu();
            yield return new WaitForSecondsRealtime(1f);
            var mz = WorldMap.ZombiesIn(d, d.mapX - 10, d.mapY - 10, d.mapX + 10, d.mapY + 10).Find(z => z.lvl <= WorldMap.MaxAttack(d));
            if (mz != null) { f.PlayMode(new MapZombieMode(mz)); yield return new WaitForSecondsRealtime(4f); yield return Shot("32_savas_harita_zombi"); bv = FindObjectOfType<BattleView>(); if (bv != null) bv.GoMenu(); }
            Debug.Log("[AutoShot] bitti");
            Application.Quit();
        }
    }
}
#endif
