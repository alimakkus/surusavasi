using System;

namespace SuruSavasi.Core
{
    /// <summary>Oyunun saati. Cihaz saatine değil, internetten alınan saate göre düzeltilir (Game/TimeSync her açılışta ve
    /// oyuna dönüşte eşitler): oyuncu telefonun saatini ileri alarak inşaatı bitiremez, günlük ödülü tekrar alamaz.
    /// İki eşitleme arasında saat geriye gitmez (son görülen zamanın altına inmez). Fark (offset) ve son görülen zaman kayıtla saklanır,
    /// böylece çevrimdışı açılışta da son bilinen düzeltme kullanılır. Hiç eşitlenmediyse cihaz saati kullanılır.</summary>
    public static class GameClock
    {
        static double offsetSec;   // internet saati - cihaz saati
        static long lastMs;        // şimdiye kadar verilen en büyük zaman (UTC ms)
        public static bool Synced { get; private set; }
        public static DateTime LastSyncDevice { get; private set; }

        /// <summary>Cihaz saati (testlerde değiştirilir).</summary>
        public static Func<DateTime> DeviceUtc = () => DateTime.UtcNow;

        public static double Offset => offsetSec;
        public static long LastMs => lastMs;

        public static long UnixMs
        {
            get
            {
                long ms = new DateTimeOffset(DeviceUtc()).ToUnixTimeMilliseconds() + (long)Math.Round(offsetSec * 1000);
                if (ms < lastMs) ms = lastMs; else lastMs = ms;
                return ms;
            }
        }
        public static long UnixSec => UnixMs / 1000;
        public static DateTime UtcNow => DateTimeOffset.FromUnixTimeMilliseconds(UnixMs).UtcDateTime;
        public static DateTime Now => UtcNow.ToLocalTime();

        /// <summary>İnternetten alınan doğru saat (UTC). Cihaz saatiyle farkı bundan sonra her hesaba eklenir.</summary>
        public static void SetTrusted(DateTime trustedUtc)
        {
            offsetSec = (trustedUtc - DeviceUtc()).TotalSeconds;
            if (Math.Abs(offsetSec) < 1) offsetSec = 0;   // küçük sapmaları yok say
            // Doğru saat öğrenilince ileri kaçmış zaman geri çekilir (yanlış saatli dürüst oyuncu donup kalmasın).
            // İleri alınmış saatle başlatılan işler bu yüzden uzar; eşitlemeler arasında ise zaman geriye gitmez.
            long trustedMs = new DateTimeOffset(trustedUtc).ToUnixTimeMilliseconds();
            if (lastMs > trustedMs) lastMs = trustedMs;
            Synced = true; LastSyncDevice = DeviceUtc();
        }

        /// <summary>Kayıttan yükleme: son bilinen fark ve son görülen zaman.</summary>
        public static void Restore(double offset, long last)
        {
            if (!Synced) offsetSec = offset;
            if (last > lastMs) lastMs = last;
        }

        /// <summary>Cihaz saati internet saatinden ne kadar ileride (sn, pozitif = ileri alınmış).</summary>
        public static double DeviceAhead => -offsetSec;

        /// <summary>Testler için sıfırlama.</summary>
        public static void ResetForTests() { offsetSec = 0; lastMs = 0; Synced = false; DeviceUtc = () => DateTime.UtcNow; }
    }
}
