# Google Play yukleme anahtari (upload keystore) olusturur. BUNU SEN CALISTIR: sifreyi sen belirlersin, kimseyle paylasma.
# Kullanim: powershell -ExecutionPolicy Bypass -File Tools\release\make_keystore.ps1
# Anahtar depoya KONMAZ: %USERPROFILE%\surusavasi-anahtar\upload.keystore. Kaybedersen guncelleme yukleyemezsin
# (Play App Signing aciksa Google'dan sifirlama istenebilir): dosyayi ve sifreyi ayrica guvenli bir yere yedekle.
$kt = "C:\Program Files\Unity\Hub\Editor\2022.3.62f3\Editor\Data\PlaybackEngines\AndroidPlayer\OpenJDK\bin\keytool.exe"
$dir = Join-Path $env:USERPROFILE "surusavasi-anahtar"; New-Item -ItemType Directory -Force $dir | Out-Null
$ks = Join-Path $dir "upload.keystore"
if (Test-Path $ks) { "Zaten var: $ks (uzerine yazilmadi)"; exit 0 }
"Anahtar olusturuluyor. keytool sifre ve ad/sehir gibi bilgileri soracak."
& $kt -genkeypair -v -keystore $ks -alias surusavasi -keyalg RSA -keysize 2048 -validity 10000
if (Test-Path $ks) {
  ""
  "Tamam: $ks"
  "Yayin derlemesinden once ayni pencerede sunlari yaz (sifreyi kendin gir):"
  '  $env:SURU_KEYSTORE = "' + $ks + '"'
  '  $env:SURU_KEY_ALIAS = "surusavasi"'
  '  $env:SURU_KEYSTORE_PASS = Read-Host "Anahtar sifresi"'
  "  powershell -ExecutionPolicy Bypass -File Tools\release\run_release.ps1"
}
