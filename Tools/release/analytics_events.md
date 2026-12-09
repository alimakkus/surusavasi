# Analiz olayları (Unity Analytics)

Oyun bu olayları yalnızca oyuncu ilk açılıştaki onay penceresinde **Kabul** dediyse gönderir.
Unity Cloud > Analytics > Event Manager'da her olay **aynı adla** ve alanları **aynı adla ve türle** tanımlanmalı;
tanımlanmayan olaylar Unity tarafından reddedilir (oyunu bozmaz, sadece veri görünmez).

| Olay | Alanlar (tür) | Ne zaman | Ne işe yarar |
| --- | --- | --- | --- |
| level_start | level (int), mode (string) | Savaş başlarken | Hangi bölümde kaç kişi var |
| level_end | level (int), mode (string), win (bool), stars (int), revived (bool) | Savaş bitince | Zorluk duvarları: oyuncular nerede takılıyor/bırakıyor |
| building_upgrade | building (string), to (int) | Bina yükseltmesi başlayınca | İlerleme hızı |
| diamond_spend | amount (int), reason (string) | Elmas harcanınca | Elmas nereye gidiyor |
| builder_buy | builders (int) | 2. inşaatçı alınca | |
| defense_start / defense_end | tier (int) / tier (int), win (bool), wave (int) | Gece savunması | Savunma zorluğu |
| gear_chest | rarity (int) | Ekipman sandığı açılınca | Şans oranı kontrolü |
| offer_shown | offer (string), first (bool) | Kurucu paketi gösterilince | Teklif dönüşümü |
| story_quest | index (int) | Hikâye görevi bitince | Yeni oyuncu yolculuğu |
| theme_buy | theme (string), price (int), from (string) | Tema alınca | |
| purchase | product (string), price (string), store (string) | Gerçek para ile satın alma | Gelir (mağaza raporuyla karşılaştır) |
| ad | placement (string), completed (bool) | Ödüllü reklam bitince | Reklam yerleşimleri |
| notif_open / notif_return | id (string), cat (string), target (string), minutes_since_planned (int) / id (string), minutes_after (int) | Bildirimden dönüş | Hangi bildirim işe yarıyor |
| consent | personalized (bool) | Onay penceresi | |
| account_deleted | — | Hesap silinince | |
| welcome_back | hours (int), gift (bool) | "Sen yokken" penceresi açılınca | Geri dönen oyuncular, hediyenin etkisi |
| review_ask | level (int) | Puan penceresi istenince | Puan isteği sayısı |
| support_open | — | "Sorun bildir" e-postası açılınca | Destek talebi sıklığı |
| client_error | message (string), where (string) | Oyunda beklenmedik hata (oturum başına en çok 5) | Hata takibi (çökmeyen hatalar) |
| weekly_end | twist (string), score (int), win (bool) | Haftalık meydan okuma koşusu bitti | Haftanın kuralı zor mu kolay mı |
| referral | step (string: share / redeem / complete) | Davet kodu paylaşıldı, girildi, ödül alındı | Davet sistemi işe yarıyor mu |

Gönderilmeyen (yalnızca geliştirmede günlüğe yazılan) olaylar: currency_add, notif_planned.

**Çökmeler** ayrıca Unity Cloud Diagnostics > Crashes and Exceptions'ta görünür (yayın derlemesinde açık).
İkisi de projenin Unity Cloud'a bağlı olmasını gerektirir (Edit > Project Settings > Services).
