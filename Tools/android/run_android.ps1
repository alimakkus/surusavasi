# Android test derlemesi: projenin kopyasindan test APK'si derler, bagli cihaza kurar, AutoShot ile ekran goruntulerini alir.
# Kullanim: powershell -ExecutionPolicy Bypass -File Tools\android\run_android.ps1 [-NoBuild] [-NoShots]
param([switch]$NoBuild, [switch]$NoShots)
$u = "C:\Program Files\Unity\Hub\Editor\2022.3.62f3\Editor\Unity.exe"
$adb = "C:\Program Files\Unity\Hub\Editor\2022.3.62f3\Editor\Data\PlaybackEngines\AndroidPlayer\SDK\platform-tools\adb.exe"
$root = Split-Path (Split-Path $PSScriptRoot)
$w = "$env:TEMP\suru_android"; $proj = "$w\proj"; $apk = "$w\SuruTest.apk"; $out = "$w\shots"; $pkg = "com.surusavasi.test"
New-Item -ItemType Directory -Force $proj, $out | Out-Null
if (-not $NoBuild) {
  foreach ($d in "Assets", "Packages", "ProjectSettings") { robocopy "$root\$d" "$proj\$d" /MIR /NFL /NDL /NJH /NJS /NP | Out-Null }
  $b = Start-Process $u -ArgumentList @('-batchmode', '-projectPath', "`"$proj`"", '-buildTarget', 'Android', '-executeMethod', 'AndroidTestBuild.Build', '-out', "`"$apk`"", '-logFile', "`"$w\build.log`"") -PassThru
  $b.WaitForExit()
  if ($b.ExitCode -ne 0) { "Derleme basarisiz, bkz. $w\build.log"; Select-String -Path "$w\build.log" -Pattern "error CS|Error building|BuildFailedException|CommandInvokationFailure|Exception:" | Select-Object -First 12 | % { $_.Line }; exit 1 }
  "APK: $apk ($([math]::Round((Get-Item $apk).Length / 1MB)) MB)"
}
# Derleme sirasinda Unity kendi adb sunucusunu acip kapatabiliyor; bilgisayarda baska adb (Android Studio) de olabilir: hepsini kapatip tek sunucu ac
Get-Process adb -ErrorAction SilentlyContinue | Stop-Process -Force; Start-Sleep 2; & $adb start-server 2>$null
$t1 = Get-Date; while (-not ((& $adb devices) -match "`tdevice$") -and ((Get-Date) - $t1).TotalSeconds -lt 60) { Start-Sleep 3 }
if (-not ((& $adb devices) -match "`tdevice$")) { "Cihaz bagli degil ya da yetkisiz (kabloyu cikarip takin, tablette Izin ver)"; exit 2 }
& $adb install -r $apk | Select-Object -Last 1
if ($NoShots) { & $adb shell monkey -p $pkg -c android.intent.category.LAUNCHER 1 | Out-Null; "Oyun acildi"; exit 0 }
& $adb shell am force-stop $pkg
& $adb shell pm grant $pkg android.permission.POST_NOTIFICATIONS 2>$null
& $adb shell rm -rf "/sdcard/Android/data/$pkg/files/shots"
& $adb logcat -c
& $adb shell am start -n "$pkg/com.unity3d.player.UnityPlayerActivity" --es autoshot 1 | Out-Null
$t0 = Get-Date
do { Start-Sleep 5; $done = (& $adb logcat -d -s Unity | Select-String "\[AutoShot\] bitti") } while (-not $done -and ((Get-Date) - $t0).TotalSeconds -lt 300)
if (-not $done) { "AutoShot zaman asimi" }
Remove-Item "$out\*" -Recurse -ErrorAction SilentlyContinue
& $adb pull "/sdcard/Android/data/$pkg/files/shots" $w | Out-Null
& $adb logcat -d -s Unity | Select-String "Exception|serialization layout|\[AutoShot\]|\[FPS\]" | Select-Object -Last 60 | % { $_.Line } | Set-Content "$w\device.log"
& $adb shell pm clear $pkg | Out-Null   # oyuncu tableti actiginda sifirdan baslasin (AutoShot ornek kaydi silinir)
& $adb shell pm grant $pkg android.permission.POST_NOTIFICATIONS 2>$null
Get-ChildItem $out -Filter *.png | % { $_.FullName }
