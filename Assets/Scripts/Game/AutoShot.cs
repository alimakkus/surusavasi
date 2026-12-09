// Yayın derlemesinde (SURU_RELEASE) tamamen dışarıda kalır: kaydı silen test aracı oyuncuya ulaşmamalı.
#if (UNITY_STANDALONE || UNITY_EDITOR || UNITY_ANDROID) && !SURU_RELEASE
using System;
using System.Collections;
using System.IO;
using SuruSavasi.Core;
using SuruSavasi.Core.Battle;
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

        /// <summary>Kare hızı ölçümü: secs boyunca ortalama ve en kötü kare süresi; logcat/oyun günlüğüne "[FPS]" satırı yazar.</summary>
        IEnumerator Fps(string tag, float secs = 4f)
        {
            yield return new WaitForSecondsRealtime(.5f);
            int n = 0; float worst = 0, t0 = Time.realtimeSinceStartup, last = t0;
            while (Time.realtimeSinceStartup - t0 < secs)
            {
                yield return null; float now = Time.realtimeSinceStartup; worst = Mathf.Max(worst, now - last); last = now; n++;
            }
            float el = Time.realtimeSinceStartup - t0;
            Debug.Log($"[FPS] {tag}: ort {n / el:0.0} · en kötü kare {worst * 1000:0} ms · bellek {UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / 1048576} MB · hedef {Application.targetFrameRate}");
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
            yield return Fps("us");
            // Binaların kademe görselleri: geçici olarak farklı seviyeler (sonra geri alınır)
            var oldB = (int[])d.buildings.Clone();
            int[] demo = { 9, 13, 6, 17, 5, 20, 10, 14, 18, 7 };
            for (int bi = 0; bi < d.buildings.Length && bi < demo.Length; bi++) d.buildings[bi] = demo[bi];
            d.buildings[(int)BuildingKind.Headquarters] = 8;
            f.Show(GameScreen.Base); yield return Shot("01b_us_binalar");
            {
                var bm = FindObjectOfType<BaseMapView>();
                if (bm != null) { bm.ShotPopup(1); yield return Shot("01c_ayarlar"); bm.ShotPopup(2); yield return Shot("01d_destek"); bm.ShotPopup(3); yield return Shot("01e_sen_yokken"); bm.ShotPopup(4); yield return Shot("01f_erisilebilirlik"); bm.ShotPopup(5); yield return Shot("01g_duyurular"); bm.ShotPopup(6); yield return Shot("01i_davet"); bm.ShotPopup(0); yield return Shot("01h_us_duyuru_dugmesi"); bm.ShotPopup(0); }
            }
            d.buildings = oldB; f.Show(GameScreen.Base);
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
            d.weeklyWeek = WeeklyChallenge.Week(GameClock.UtcNow); d.weeklyBest = 1350; d.weeklyClaimed = 3;
            f.PlayMode(new ChallengeMode()); yield return new WaitForSecondsRealtime(5f); yield return Shot("08b_haftalik_savas");
            { var wbv = FindObjectOfType<BattleView>(); if (wbv != null) wbv.GoMenu(); yield return new WaitForSecondsRealtime(1f); }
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
            // İttifak bölgesi (2. aşama)
            Alliance.SetRule(d, 0); WorldMap.Ensure(d); WorldMapScreen.Invalidate();
            WorldMapScreen.Open(f); yield return Shot("19_harita");
            yield return Fps("harita");
            Expedition.Node n0 = null; float bd = 1e9f;
            foreach (var n in Expedition.NodesIn(d, 0, 0, WorldMap.Size - 1, WorldMap.Size - 1)) { float dd = (n.x - d.mapX) * (n.x - d.mapX) + (n.y - d.mapY) * (n.y - d.mapY); if (dd < bd) { bd = dd; n0 = n; } }
            if (n0 != null)
            {
                WorldMapScreen.Open(f, n0.x, n0.y); yield return Shot("20_harita_maden_bekci");
                Expedition.ClearGuard(d, n0); WorldMapScreen.Invalidate(); WorldMapScreen.Open(f, n0.x, n0.y); yield return Shot("24_harita_maden_acik");
                Expedition.Send(d, n0); WorldMapScreen.Invalidate(); WorldMapScreen.Open(f, n0.x, n0.y); yield return Shot("25_harita_sefer");
            }
            long mAt = new DateTimeOffset(WorldMap.LocalNow.Date.AddHours(19).AddMinutes(30)).ToUnixTimeMilliseconds(); WorldMap.Clock = () => mAt;
            WorldMapScreen.Invalidate(); var mon = WorldMap.CurrentMonster(d);
            if (mon != null)
            {
                WorldMapScreen.Open(f, mon.x, mon.y); yield return Shot("21_harita_canavar");
                WorldMap.StartHit(d, mon); WorldMap.Hit(d, mon, .6f, WorldMap.HitCap(d, mon)); WorldMapScreen.Invalidate();
                WorldMapScreen.Open(f, mon.x, mon.y); yield return Shot("22_harita_canavar_vurdum");
                WorldMapScreen.ShowTable(); yield return Shot("22b_harita_hasar_tablosu");
            }
            WorldMapScreen.Open(f, WorldMap.Mid, WorldMap.Mid); yield return Shot("23_harita_karargah");
            WorldMap.Clock = () => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            long evAt = new DateTimeOffset(Invasion.NextStart.AddHours(12)).ToUnixTimeMilliseconds(); WorldMap.Clock = () => evAt;
            WorldMapScreen.Invalidate(); WorldMapScreen.Open(f); yield return Shot("28_istila_harita");
            Invasion.Add(d, 450); WorldMapScreen.Open(f); WorldMapScreen.ShowEvent(); yield return Shot("29_istila_penceresi");
            WorldMap.Clock = () => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(); WorldMapScreen.Invalidate();
            // Köy yağması
            d.buildings[(int)BuildingKind.Barracks] = Mathf.Max(d.buildings[(int)BuildingKind.Barracks], 3); d.troops = Troops.Capacity(d);
            RaidScreen.Open(f); yield return Shot("34_yagma_rakipler");
            Raid.Finish(d, Raid.Opponents(d)[2], 1f, 3); d.raidDefAt = Raid.Clock() - 20 * 3600000L; d.gold += 30000; d.food += 20000;
            Raid.Tick(d); RaidScreen.Open(f, 1); yield return Shot("35_yagma_savunma");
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
            yield return Fps("savas", 3f);
            var bv = FindObjectOfType<BattleView>(); if (bv != null) bv.GoMenu();
            yield return new WaitForSecondsRealtime(1f);
            var gz = Expedition.NodesIn(d, 0, 0, WorldMap.Size - 1, WorldMap.Size - 1).Find(n => !Expedition.Cleared(d, n));
            if (gz != null) { f.PlayMode(new MapZombieMode(gz)); yield return new WaitForSecondsRealtime(4f); yield return Shot("32_savas_maden_bekci"); bv = FindObjectOfType<BattleView>(); if (bv != null) bv.GoMenu(); yield return new WaitForSecondsRealtime(1f); }
            WorldMap.Clock = () => mAt; var mon2 = WorldMap.CurrentMonster(d);
            if (mon2 != null) { f.PlayMode(new MapMonsterMode(mon2, 1000)); yield return new WaitForSecondsRealtime(4f); yield return Shot("33_savas_canavar"); bv = FindObjectOfType<BattleView>(); if (bv != null) bv.GoMenu(); }
            WorldMap.Clock = () => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            yield return new WaitForSecondsRealtime(1f); d.troops = Troops.Capacity(d);
            f.PlayMode(new RaidMode(Raid.Opponents(d)[0])); yield return new WaitForSecondsRealtime(6f); yield return Shot("36_savas_yagma");
            bv = FindObjectOfType<BattleView>(); if (bv != null) bv.GoMenu();
            // Patron rozetleri ve ganimet
            BossRelics.OnBossWin(d, 0); BossRelics.OnBossWin(d, 1); d.bossBadges |= 4;
            GearScreen.tab = 1; f.Show(GameScreen.Gear); yield return Shot("37_rozetler");
            GearScreen.tab = 0; f.Show(GameScreen.Gear); yield return Shot("38_ekipman_ganimet");
            Bestiary.Ensure(d); d.bestSeen |= 0x3F; d.bestKills[0] = 170; d.bestKills[3] = 40; d.bestKills[1] = 12;
            GearScreen.tab = 2; f.Show(GameScreen.Gear); yield return Shot("39_bestiyer");
            GearScreen.tab = 0;
            f.PlayMode(new NightmareMode(0)); yield return new WaitForSecondsRealtime(6f); yield return Shot("39b_kabus");
            bv = FindObjectOfType<BattleView>(); if (bv != null) bv.GoMenu();
            yield return new WaitForSecondsRealtime(.5f);
            // Yetenek galerisi: kahraman yetenekleri ve patron özel saldırıları
            yield return new WaitForSecondsRealtime(1f);
            Tutorial.SkipAll();
            int unl = d.unlocked; d.unlocked = Balance.MaxLevel;
            string[] heroes = { "kaya", "mira", "deniz", "cem", "ayaz" };
            int[] lvls = { 66, 47, 88, 58, 72 };
            for (int h = 0; h < heroes.Length; h++)
            {
                d.hero = heroes[h]; f.Play(lvls[h]); DialogBox.Stop(); yield return new WaitForSecondsRealtime(5f);
                bv = FindObjectOfType<BattleView>();
                if (bv != null && bv.Sim != null) { bv.Sim.cd = 0; bv.Sim.UseSkill(); }
                yield return new WaitForSecondsRealtime(.35f); yield return Shot($"40_yetenek_{heroes[h]}");
                if (bv != null) bv.GoMenu();
                yield return new WaitForSecondsRealtime(.5f);
            }
            d.hero = "ayaz";
            for (int b = 0; b < 10; b++)
            {
                f.Play((b + 1) * 10); DialogBox.Stop(); yield return new WaitForSecondsRealtime(.5f);
                bv = FindObjectOfType<BattleView>();
                if (bv == null || bv.Sim == null) continue;
                bv.Sim.SkipToFinal(bv.Sim.n * 3);
                yield return new WaitForSecondsRealtime(4.6f);
                DialogBox.Stop();
                if (bv.Sim.boss != null) bv.Sim.boss.specT = .05f;
                yield return new WaitForSecondsRealtime(.5f); yield return Shot($"41_patron_{b}_hazirlik");
                yield return new WaitForSecondsRealtime(1f); yield return Shot($"42_patron_{b}_saldiri");
                bv.GoMenu(); yield return new WaitForSecondsRealtime(.5f);
            }
            d.unlocked = unl;
            Debug.Log("[AutoShot] bitti");
            Application.Quit();
        }
    }
}
#endif
