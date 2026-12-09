# Uygulama içi duyurular (news.json)

Oyun, sitedeki `news.json` dosyasını açılışta ve 3 saatte bir okur. Duyuru eklemek için güncelleme gerekmez:
site deposunda (surusavasi-site) `news.json` dosyasını GitHub'da kalem simgesiyle düzenleyip kaydet (ya da bu depodaki
`docs/news.json`'u düzenleyip `Tools/release/publish_site.ps1` çalıştır). Birkaç dakika içinde oyunculara görünür.

## Bir duyurunun alanları
| Alan | Açıklama |
| --- | --- |
| id | Her duyuruya farklı, değişmeyen bir ad (ör. `2026-12-kar-firtinasi`). Okundu bilgisi buna göre tutulur. |
| date | Görünmeye başlayacağı gün, `YYYY-AA-GG`. Duyurular bu tarihe göre yeniden eskiye sıralanır. |
| until | Boş bırakılabilir; doluysa bu günden sonra gizlenir. |
| action | Boş ya da "Git" düğmesinin hedefi: `modes`, `shop`, `season`, `levels`, `heroes`, `daily`, `alliance`, `map` ya da bir `https://` adresi. |
| tr / en | Türkçe ve İngilizce başlık (`title`) ve metin (`body`). Biri boşsa diğeri gösterilir. |

Metinde `<b>kalın</b>` ve `<color=#ffd23f>renkli</color>` kullanılabilir. Tırnak işareti (") kullanacaksan `\"` yaz.

## Örnek
```json
{
  "items": [
    {
      "id": "2026-12-kar-firtinasi",
      "date": "2026-12-19",
      "until": "2026-12-21",
      "action": "modes",
      "tr": { "title": "Kar Fırtınası başlıyor!", "body": "Bu hafta sonu fırtınaya gir, her zaferde sezon puanı ve elmas kazan." },
      "en": { "title": "The Snowstorm is coming!", "body": "Enter the storm this weekend and earn season points and diamonds with every victory." }
    }
  ]
}
```
Dosya bozulursa (eksik virgül vb.) oyun son çalışan kopyayı göstermeye devam eder. Kontrol için: https://jsonlint.com
