using System.Collections.Generic;
using SuruSavasi.Cloud;
using UnityEngine;

namespace SuruSavasi.Services
{
    /// <summary>Gerçek analiz (Unity Analytics). Yalnızca onay veren oyuncudan, yalnızca listedeki olayları gönderir
    /// (kota ve gizlilik için gürültülü olaylar elenir). Ayrıca oyundaki beklenmedik hataları "client_error" olarak
    /// bildirir (oturum başına en çok 5). Geliştirme sırasında olaylar günlüğe de yazılır.</summary>
    public class UgsAnalytics : IAnalytics
    {
        static readonly HashSet<string> Allowed = new HashSet<string>
        {
            "level_start", "level_end", "building_upgrade", "diamond_spend", "consent", "account_deleted", "builder_buy",
            "defense_start", "defense_end", "gear_chest", "offer_shown", "story_quest", "theme_buy", "purchase", "ad",
            "notif_open", "notif_return", "client_error", "welcome_back", "review_ask", "support_open", "weekly_end", "referral",
        };
        int errors;
        bool hooked;

        public void Initialize(bool consentGiven)
        {
            CloudAnalytics.SetConsent(consentGiven);
            if (!hooked) { hooked = true; Application.logMessageReceived += OnLog; }
        }

        public void LogEvent(string name, Dictionary<string, object> data = null)
        {
            if (Debug.isDebugBuild)
            {
                var s = name; if (data != null) foreach (var kv in data) s += $" {kv.Key}={kv.Value}";
                Debug.Log("[Analytics] " + s);
            }
            if (!Allowed.Contains(name)) return;
            if ((name == "level_start" || name == "level_end") && (data == null || !data.ContainsKey("mode")))
            { data = data != null ? new Dictionary<string, object>(data) : new Dictionary<string, object>(); data["mode"] = "campaign"; }
            CloudAnalytics.Record(name, data);
        }

        public void LogPurchase(string productId, string localizedPrice, string store) =>
            LogEvent("purchase", new Dictionary<string, object> { { "product", productId }, { "price", localizedPrice ?? "" }, { "store", store ?? "" } });

        public void LogAd(string placement, bool completed) =>
            LogEvent("ad", new Dictionary<string, object> { { "placement", placement }, { "completed", completed } });

        void OnLog(string msg, string stack, LogType type)
        {
            if (type != LogType.Exception || errors >= 5 || !CloudAnalytics.Started) return;
            errors++;
            string where = string.IsNullOrEmpty(stack) ? "" : stack.Split('\n')[0];
            CloudAnalytics.Record("client_error", new Dictionary<string, object>
            {
                { "message", msg.Length > 120 ? msg.Substring(0, 120) : msg },
                { "where", where.Length > 120 ? where.Substring(0, 120) : where },
            });
        }
    }
}
