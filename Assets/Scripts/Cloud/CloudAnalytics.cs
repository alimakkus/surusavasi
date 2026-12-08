using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
#if SURU_ANALYTICS
using Unity.Services.Core;
using Unity.Services.Analytics;
#endif

namespace SuruSavasi.Cloud
{
    /// <summary>Unity Analytics (UGS): yalnızca oyuncu onay verdiyse veri toplar. Paket kurulu değilse (SURU_ANALYTICS tanımsız)
    /// her çağrı sessizce boşa düşer. Olaylar ve alanları Tools/release/analytics_events.md'de; Unity panelinde aynı adlarla tanımlanmalı.</summary>
    public static class CloudAnalytics
    {
        public static bool Supported =>
#if SURU_ANALYTICS
            true;
#else
            false;
#endif
        public static bool Started { get; private set; }
        static bool busy;

        /// <summary>Onaya göre veri toplamayı başlatır ya da durdurur (tekrar çağrılabilir).</summary>
        public static async void SetConsent(bool allowed)
        {
#if SURU_ANALYTICS
            if (busy) return;
            busy = true;
            try
            {
                if (UnityServices.State == ServicesInitializationState.Uninitialized) await UnityServices.InitializeAsync();
                for (int i = 0; i < 300 && UnityServices.State == ServicesInitializationState.Initializing; i++) await Task.Delay(100);
                if (UnityServices.State != ServicesInitializationState.Initialized) return;
                if (allowed && !Started) { AnalyticsService.Instance.StartDataCollection(); Started = true; Debug.Log("[Analiz] veri toplama açık"); }
                else if (!allowed && Started) { AnalyticsService.Instance.StopDataCollection(); Started = false; Debug.Log("[Analiz] veri toplama kapalı"); }
            }
            catch (Exception e) { Debug.LogWarning("[Analiz] " + e.Message); }
            finally { busy = false; }
#else
            await Task.CompletedTask;
#endif
        }

        public static void Record(string name, Dictionary<string, object> data)
        {
#if SURU_ANALYTICS
            if (!Started) return;
            try
            {
                var ev = new CustomEvent(name);
                if (data != null)
                    foreach (var kv in data)
                    {
                        object v = kv.Value;
                        if (v == null) continue;
                        if (v is bool || v is int || v is long || v is float || v is double || v is string) ev[kv.Key] = v;
                        else if (v is Enum) ev[kv.Key] = v.ToString();
                        else ev[kv.Key] = v.ToString();
                    }
                AnalyticsService.Instance.RecordEvent(ev);
            }
            catch (Exception e) { Debug.LogWarning("[Analiz] olay gönderilemedi: " + name + " " + e.Message); }
#endif
        }

        /// <summary>Hesap silinirken: Unity'deki analiz verilerinin silinmesini ister.</summary>
        public static void RequestDeletion()
        {
#if SURU_ANALYTICS
            try { if (UnityServices.State == ServicesInitializationState.Initialized) AnalyticsService.Instance.RequestDataDeletion(); }
            catch (Exception e) { Debug.LogWarning("[Analiz] silme isteği: " + e.Message); }
#endif
        }
    }
}
