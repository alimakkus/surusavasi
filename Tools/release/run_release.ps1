# Google Play yayin derlemesi (AAB). Projenin kopyasinda (%TEMP%\suru_release) derler; asil projeye ve surum numarasina dokunmaz.
# Kullanim:
#   powershell -ExecutionPolicy Bypass -File Tools\release\run_release.ps1
# Imza anahtari (yoksa hata ayiklama anahtariyla imzalanir, magazaya yuklenemez):
#   $env:SURU_KEYSTORE = "C:\Users\<sen>\surusavasi-anahtar\upload.keystore"; $env:SURU_KEY_ALIAS = "surusavasi"; $env:SURU_KEYSTORE_PASS = Read-Host "Sifre"
# Ilk IL2CPP derlemesi uzun surer (20-40 dk); sonrakiler daha kisa.
# -Config: baska bir ayar dosyasi (varsayilan Tools\release\release.json)
param([string]$Config = "")
$u = "C:\Program Files\Unity\Hub\Editor\2022.3.62f3\Editor\Unity.exe"
$root = Split-Path (Split-Path $PSScriptRoot)
$w = "$env:TEMP\suru_release"; $proj = "$w\proj"; $out = "$w\SuruSavasi.aab"
New-Item -ItemType Directory -Force $proj | Out-Null
foreach ($d in "Assets", "Packages", "ProjectSettings", "Tools\release") { robocopy "$root\$d" "$proj\$d" /MIR /NFL /NDL /NJH /NJS /NP | Out-Null }
Remove-Item $out -ErrorAction SilentlyContinue
$cfg = "$proj\Tools\release\release.json"; if ($Config) { Copy-Item $Config "$w\config.json" -Force; $cfg = "$w\config.json" }
$b = Start-Process $u -ArgumentList @('-batchmode', '-projectPath', "`"$proj`"", '-buildTarget', 'Android', '-executeMethod', 'ReleaseBuild.Build', '-out', "`"$out`"", '-config', "`"$cfg`"", '-logFile', "`"$w\build.log`"") -PassThru
$b.WaitForExit()
if ($b.ExitCode -ne 0 -or -not (Test-Path $out)) { "Derleme basarisiz, bkz. $w\build.log"; Select-String -Path "$w\build.log" -Pattern "error CS|Error building|BuildFailedException|CommandInvokationFailure|\[ReleaseBuild\]|Exception:" | Select-Object -First 15 | % { $_.Line }; exit 1 }
Select-String -Path "$w\build.log" -Pattern "\[ReleaseBuild\]" | % { $_.Line }
"AAB: $out ($([math]::Round((Get-Item $out).Length / 1MB, 1)) MB)"
