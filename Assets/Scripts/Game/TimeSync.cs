using System;
using System.Collections;
using System.Globalization;
using SuruSavasi.Core;
using SuruSavasi.Services;
using UnityEngine;
using UnityEngine.Networking;

namespace SuruSavasi.Game
{
    /// <summary>Oyun saatini internetten eşitler (GameClock). Açılışta, oyuna her dönüşte ve 15 dakikada bir:
    /// güvenilir sunucuların HTTP "Date" başlığı okunur. İnternet yoksa son bilinen düzeltme kullanılır.</summary>
    public class TimeSync : MonoBehaviour
    {
        static readonly string[] Urls = { "https://www.google.com/generate_204", "https://www.cloudflare.com/cdn-cgi/trace", "https://www.apple.com/library/test/success.html" };
        static TimeSync inst;
        float next;
        bool busy;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (inst != null) return;
            var go = new GameObject("TimeSync"); DontDestroyOnLoad(go); inst = go.AddComponent<TimeSync>();
        }

        void Update()
        {
            if (busy || Time.unscaledTime < next) return;
            next = Time.unscaledTime + 900;
            StartCoroutine(Sync());
        }

        void OnApplicationPause(bool paused) { if (!paused) next = 0; }

        IEnumerator Sync()
        {
            busy = true;
            foreach (var url in Urls)
            {
                using (var req = UnityWebRequest.Head(url))
                {
                    req.timeout = 8;
                    float t0 = Time.realtimeSinceStartup;
                    yield return req.SendWebRequest();
                    string date = req.GetResponseHeader("Date"); // l10n:skip
                    if (req.result == UnityWebRequest.Result.ConnectionError || string.IsNullOrEmpty(date)) continue;
                    if (DateTime.TryParseExact(date, "r", CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var utc))
                    {
                        float rtt = Time.realtimeSinceStartup - t0;
                        GameClock.SetTrusted(utc.AddSeconds(rtt / 2));
                        if (Math.Abs(GameClock.DeviceAhead) > 120) Debug.Log($"[Saat] Cihaz saati internetten {GameClock.DeviceAhead:0} sn farklı; oyun internet saatini kullanıyor");
                        else Debug.Log("[Saat] eşitlendi");
                        GameServices.Save?.Save();
                        break;
                    }
                }
            }
            busy = false;
        }
    }
}
