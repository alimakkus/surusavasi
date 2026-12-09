# Google Play Games: giriş ve başarımlar

Oyunda hazır olanlar: Play Games ile giriş (Hesap ekranı), yeni telefonda kaydın kendiliğinden gelmesi, 3 skor tablosu (Kule, Hayatta Kalma, toplam yıldız) ve
39 başarımın (13 başarım × Bronz/Gümüş/Altın) Play Games'e iletilmesi. Kimlikler girilmeden Play Games oyunda hiç görünmez.

## Senin yapacakların (Play Console)
1. **Play Games Services projesi:** Play Console > Oyun > Play Games Services > Kurulum ve yönetim > Yapılandırma.
   - Yeni proje oluştur. **Varsayılan dili İngilizce (en-US)** seç, **Türkçe (tr-TR)** çeviri ekle.
   - Kimlik bilgileri: "Android" (paket adı com.surusavasi.game + yükleme anahtarının SHA-1'i) ve
     "Oyun sunucusu" (web istemci kimliği) oluştur.
2. **Başarımları içe aktar:** Başarımlar > Başarımları içe aktar > `achievements_import.zip` dosyasını yükle > Taslak olarak kaydet.
   (39 başarım, simgeleriyle, İngilizce + Türkçe; toplam 650 puan.)
3. **Skor tabloları (4 tane, elle):** Skor tabloları > Skor tablosu oluştur. Adlar tam olarak şöyle olsun
   (eşleşme bu İngilizce adlarla yapılır), Türkçe çevirisini de gir:
   | İngilizce ad | Türkçe ad | Biçim | Sıralama | Simge |
   | --- | --- | --- | --- | --- |
   | Tower Climb | Kule Tırmanışı | Sayı | Büyük daha iyi | leaderboard_icons/leaderboard_tower.png |
   | Survival | Hayatta Kalma | Sayı | Büyük daha iyi | leaderboard_icons/leaderboard_surv.png |
   | Total Stars | Toplam Yıldız | Sayı | Büyük daha iyi | leaderboard_icons/leaderboard_stars.png |
   | Weekly Challenge | Haftalık Meydan Okuma | Sayı | Büyük daha iyi | leaderboard_icons/leaderboard_weekly.png |

   Haftalık meydan okuma her pazartesi değişir; oyun bu tabloyu Play Games'in **haftalık** görünümüyle açar.
4. **Kimlikleri indir:** Başarımlar sayfasında "Kaynakları al" > Android (XML) çıktısını kopyala ve bu klasöre
   `games-ids.xml` adıyla kaydet. (İçinde app_id, achievement_… ve leaderboard_… satırları olur.)
5. **Web istemci kimliğini** `Tools/release/release.json` içindeki `playGamesWebClientId` alanına yaz
   (`playGamesAppId` boş kalabilir: games-ids.xml'den okunur).
6. **Unity Cloud:** Authentication > Identity providers > Google Play Games: web istemci kimliği ve gizli anahtarı gir.
7. Test kullanıcılarını Play Games Services > Test kullanıcıları'na ekle, sonra yayınla.

Derleme günlüğünde `[PlayGames] açık: APP_ID …, başarım kimliği 39/39, skor tablosu 4/4` görünmeli.

## Başarımlar değişirse
`python Tools/release/play_games/make_achievements.py` zip'i, simgeleri (preview.png) ve achievements_map.txt'i yeniden üretir.
Yayınlanmış başarımların adı değiştirilirse eşleme için Play Console'daki İngilizce adla achievements_map.txt aynı kalmalı.
