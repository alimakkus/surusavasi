# Dil desteği (Türkçe / İngilizce)

Oyundaki metinler Türkçe yazılır ve `Dil.T("…")` ya da `Dil.F("… {0}", x)` ile gösterilir.
İngilizce karşılıkları `Assets/Resources/Lang/en.txt` dosyasında: her satır `Türkçe<TAB>English`, satır sonu `\n`.
Tabloda olmayan metin Türkçe görünür (oyun bozulmaz).

## Yeni metin eklendiğinde
1. `python Tools/l10n/wrap.py` — sarılmamış Türkçe metinleri `Dil.T` / `Dil.F` ile sarar (tekrar çalıştırmak güvenli).
   Bir satırın sarılmaması gerekiyorsa (kayıtla karşılaştırma, HTTP başlığı vb.) satıra `// l10n:skip` yaz.
2. `python Tools/l10n/extract.py` — eksik çevirileri `Tools/l10n/missing.txt`'e yazar.
3. Çevirileri aynı sırayla bir dosyaya yaz (satır başına bir İngilizce metin) ve
   `python Tools/l10n/merge.py dosya.txt` ile tabloya ekle. `{0}` yer tutucuları ve `<color>/<b>/<size>` etiketleri denetlenir.

## Notlar
- Dil açılışta seçilir: telefon Türkçe ise Türkçe, değilse İngilizce. Ayarlar > Dil ile değişir.
- Test: `Tools/autoshot/run_autoshot.ps1 -Lang en` İngilizce ekran görüntüsü alır.
- Kayda yazılmış metinler (ittifak akışı mesajları) yazıldıkları dilde kalır.
- Sunucuyla ortak `GemLedger.cs` ve ayrı derlenen `Cloud/` klasörü sarılmaz; Cloud mesajları gösterildiği yerde `Dil.T(...)` ile çevrilir.
