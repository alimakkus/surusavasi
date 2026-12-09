using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Unity.Services.CloudCode.Apis;
using Unity.Services.CloudCode.Core;
using Unity.Services.CloudSave.Model;

namespace SuruEconomy
{
    /// <summary>Sürü Savaşı elmas sunucusu. Oyun elmas kazanç/harcama/satın almalarını bir defter olarak gönderir;
    /// sunucu makbuzları doğrular, sınırları uygular ve gerçek bakiyeyi Cloud Save "Protected" alanında tutar.
    /// İstemci çağrısı: CloudCodeService.Instance.CallModuleEndpointAsync("SuruEconomy", "Sync", { "request": json })</summary>
    public class EconomyModule
    {
        const string Key = "economy";
        static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        static readonly JsonSerializerOptions Json = new JsonSerializerOptions { PropertyNameCaseInsensitive = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

        readonly IGameApiClient api;
        readonly ILogger<EconomyModule> log;

        public EconomyModule(IGameApiClient api, ILogger<EconomyModule> log) { this.api = api; this.log = log; }

        [CloudCodeFunction("Sync")]
        public async Task<string> Sync(IExecutionContext context, string request)
        {
            var req = JsonSerializer.Deserialize<SyncRequest>(request ?? "{}", Json) ?? new SyncRequest();
            bool production = string.Equals(context.EnvironmentName, "production", StringComparison.OrdinalIgnoreCase);

            // Makbuzlar önce (ağ çağrısı gerekebilir), sonra kurallar uygulanır
            var verdicts = new Dictionary<string, Verdict>();
            foreach (var op in req.Ops.Where(o => o.K == "p").Take(20))
                verdicts[op.Id] = await Verify(op, production);

            for (int attempt = 0; ; attempt++)
            {
                var (state, writeLock) = await Load(context);
                var res = EconomyRules.Apply(state, req, verdicts, DateTime.UtcNow);
                try
                {
                    await Save(context, state, writeLock);
                    if (res.RejBuy > 0 || res.RejSpend > 0 || res.Msg == "seed_capped")
                        log.LogWarning("Şüpheli: oyuncu {Player} rejBuy={RejBuy} rejSpend={RejSpend} flags={Flags} msg={Msg}",
                            context.PlayerId, res.RejBuy, res.RejSpend, state.Flags, res.Msg);
                    return JsonSerializer.Serialize(res, Json);
                }
                catch (Exception e) when (attempt < 2)
                {
                    // Aynı anda başka bir eşitleme yazdıysa (yazma kilidi) baştan okunup yeniden denenir
                    log.LogInformation("Yeniden deneniyor: {Error}", e.Message);
                }
            }
        }

        /// <summary>Sadece bakiyeyi okur (değiştirmez).</summary>
        [CloudCodeFunction("Balance")]
        public async Task<int> Balance(IExecutionContext context) => (await Load(context)).state.Bal;

        // ---------------- Arkadaşını davet et ----------------
        const string RefId = "referrals";   // oyun geneli Cloud Save kaydı: "c_KOD" -> oyuncu kimliği

        public class RefResult
        {
            public bool Ok { get; set; }
            public string Err { get; set; } = "";
            public string Code { get; set; } = "";
            public int Count { get; set; }
            public int Gems { get; set; }
            public int Bal { get; set; }
            public bool Has { get; set; }
            public bool Done { get; set; }
        }

        /// <summary>Davet işlemleri. action: "status" (kodum + kaç arkadaş), "redeem" (kod gir), "complete" (10. bölüm geçildi, ödülleri ver).
        /// İstemci çağrısı: CallModuleEndpointAsync("SuruEconomy", "Referral", { "action": ..., "code": ... })</summary>
        [CloudCodeFunction("Referral")]
        public async Task<string> ReferralCall(IExecutionContext context, string action, string code)
        {
            string me = context.PlayerId!;
            var res = new RefResult();
            EcoState? s = null;
            if (action == "redeem")
            {
                string c = Referral.Normalize(code);
                if (c == "") res.Err = "bad_code";
                else
                {
                    string? owner = await RefOwner(context, c);
                    int unlocked = await PlayerUnlocked(context);
                    await Mutate(context, me, st => { s = st; res.Err = Referral.Redeem(st, me, owner ?? "", unlocked); return res.Err == ""; });
                }
            }
            else if (action == "complete")
            {
                int unlocked = await PlayerUnlocked(context);
                string inviter = "";
                await Mutate(context, me, st => { s = st; res.Err = Referral.Complete(st, unlocked); inviter = st.RefBy; if (res.Err == "") res.Gems = Referral.InviteeGems; return res.Err == ""; });
                if (res.Err == "" && inviter != "")
                {
                    try { await Mutate(context, inviter, st => { Referral.CreditInviter(st); return true; }); }
                    catch (Exception e) { log.LogWarning("Davet eden ödüllendirilemedi {Inviter}: {Error}", inviter, e.Message); }
                }
            }
            // güncel durum; kodu yoksa üretilip kaydedilir
            s = (await Load(context, me)).state;
            if (string.IsNullOrEmpty(s.RefCode))
            {
                string c = await RegisterCode(context, me);
                if (c != "") await Mutate(context, me, st => { s = st; if (!string.IsNullOrEmpty(st.RefCode)) return false; st.RefCode = c; return true; });
            }
            res.Ok = res.Err == "";
            if (s != null) { res.Code = s.RefCode; res.Count = s.RefCount; res.Bal = s.Bal; res.Has = !string.IsNullOrEmpty(s.RefBy); res.Done = s.RefDone; }
            return JsonSerializer.Serialize(res, Json);
        }

        /// <summary>Oyuncunun ekonomi durumunu okur, değiştirir, yazma kilidiyle kaydeder (çakışırsa 3 kez dener).</summary>
        async Task Mutate(IExecutionContext context, string playerId, Func<EcoState, bool> change)
        {
            for (int attempt = 0; ; attempt++)
            {
                var (st, wl) = await Load(context, playerId);
                if (!change(st)) return;
                try { await Save(context, st, wl, playerId); return; }
                catch (Exception e) when (attempt < 2) { log.LogInformation("Davet: yeniden deneniyor: {Error}", e.Message); }
            }
        }

        async Task<string?> RefOwner(IExecutionContext context, string code)
        {
            var r = await api.CloudSaveData.GetCustomItemsAsync(context, context.ServiceToken, context.ProjectId, RefId, new List<string> { Referral.Key(code) });
            string? v = r.Data?.Results?.FirstOrDefault()?.Value?.ToString();
            return string.IsNullOrEmpty(v) ? null : v.Trim('"');
        }

        async Task<string> RegisterCode(IExecutionContext context, string me)
        {
            for (int salt = 0; salt < 6; salt++)
            {
                string c = Referral.Code(me, salt);
                string? owner = await RefOwner(context, c);
                if (owner == me) return c;
                if (owner != null) continue;   // başka oyuncunun, bir sonrakini dene
                await api.CloudSaveData.SetCustomItemAsync(context, context.ServiceToken, context.ProjectId, RefId, new SetItemBody(Referral.Key(c), me));
                return c;
            }
            return "";
        }

        /// <summary>Oyuncunun bulut kaydındaki açık bölüm (istemci değiştiremez sayılmaz ama ödül sınırlı ve tek seferlik).</summary>
        async Task<int> PlayerUnlocked(IExecutionContext context)
        {
            try
            {
                var r = await api.CloudSaveData.GetItemsAsync(context, context.AccessToken, context.ProjectId, context.PlayerId!, new List<string> { "save" });
                return Referral.Unlocked(r.Data?.Results?.FirstOrDefault()?.Value?.ToString());
            }
            catch (Exception e) { log.LogWarning("Kayıt okunamadı: {Error}", e.Message); return 0; }
        }

        Task<(EcoState state, string? writeLock)> Load(IExecutionContext context) => Load(context, context.PlayerId!);

        async Task<(EcoState state, string? writeLock)> Load(IExecutionContext context, string playerId)
        {
            var r = await api.CloudSaveData.GetProtectedItemsAsync(context, context.ServiceToken, context.ProjectId,
                playerId, new List<string> { Key });
            var item = r.Data?.Results?.FirstOrDefault();
            string? json = item?.Value?.ToString();
            var s = string.IsNullOrEmpty(json) ? new EcoState() : JsonSerializer.Deserialize<EcoState>(json, Json) ?? new EcoState();
            return (s, item?.WriteLock);
        }

        async Task Save(IExecutionContext context, EcoState s, string? writeLock, string? playerId = null)
        {
            var body = new SetItemBody(Key, JsonSerializer.Serialize(s, Json), writeLock);
            await api.CloudSaveData.SetProtectedItemAsync(context, context.ServiceToken, context.ProjectId, playerId ?? context.PlayerId!, body);
        }

        async Task<Verdict> Verify(Op op, bool production)
        {
            switch (op.Store)
            {
                case "editor": return Receipts.Editor(op.Id, production);
                case "google": return Receipts.Google(op.Rc, op.Pid, StoreConfig.GooglePlayPublicKey, StoreConfig.AndroidPackage);
                case "apple": return await Apple(op);
                case "samsung":
                case "amazon":
                case "huawei": return Receipts.Unverified(op.Store, op.Rc);
                default: return Verdict.No("unknown_store");
            }
        }

        /// <summary>Apple: makbuz önce canlı sunucuya, "sandbox makbuzu" (21007) derse test sunucusuna gönderilir.</summary>
        async Task<Verdict> Apple(Op op)
        {
            var (_, tx, payload) = Receipts.ParseUnified(op.Rc);
            if (string.IsNullOrEmpty(payload)) return Verdict.No("apple_empty_receipt");
            try
            {
                string body = JsonSerializer.Serialize(new Dictionary<string, object> { { "receipt-data", payload }, { "exclude-old-transactions", true } });
                string resp = await Post("https://buy.itunes.apple.com/verifyReceipt", body);
                if (resp.Contains("\"status\":21007")) resp = await Post("https://sandbox.itunes.apple.com/verifyReceipt", body);
                return Receipts.AppleResponse(resp, op.Pid, tx, StoreConfig.AppleBundleId);
            }
            catch (Exception e) when (e is HttpRequestException || e is TaskCanceledException)
            {
                log.LogWarning("Apple'a ulaşılamadı: {Error}", e.Message);
                return Verdict.No(Verdict.Retry);
            }
        }

        static async Task<string> Post(string url, string json)
        {
            using var content = new StringContent(json, Encoding.UTF8, "application/json");
            using var r = await Http.PostAsync(url, content);
            return await r.Content.ReadAsStringAsync();
        }
    }
}
