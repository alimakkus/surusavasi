# Web sitesini (docs/) herkese acik "surusavasi-site" deposuna kopyalar ve yayinlar.
# Oyunun ana deposu GIZLI kalir; GitHub Pages yalnizca bu kucuk site deposundan calisir.
# Ilk kez: GitHub'da bos, herkese acik "surusavasi-site" deposunu olustur, sonra
#   Settings > Pages > Source: "Deploy from a branch", Branch: main / (root)
# Kullanim: powershell -ExecutionPolicy Bypass -File Tools\release\publish_site.ps1
$ErrorActionPreference = "Stop"
$repo = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$site = Join-Path (Split-Path -Parent $repo) "surusavasi-site"
$url = "https://github.com/alimakkus/surusavasi-site.git"

if (-not (Test-Path (Join-Path $site ".git"))) {
    Write-Host "Site deposu indiriliyor: $url"
    git clone $url $site
    if ($LASTEXITCODE -ne 0) { Write-Host "HATA: once GitHub'da 'surusavasi-site' deposunu (Public) olustur."; exit 1 }
}
Push-Location $site
try {
    git pull --quiet 2>$null
    Get-ChildItem -Force | Where-Object { $_.Name -ne ".git" } | Remove-Item -Recurse -Force
    Copy-Item -Recurse -Force (Join-Path $repo "docs\*") $site
    Copy-Item -Force (Join-Path $repo "docs\.nojekyll") $site
    git add -A
    git diff --cached --quiet
    if ($LASTEXITCODE -eq 0) { Write-Host "Site zaten guncel." }
    else {
        git commit -q -m "Siteyi guncelle"
        git branch -M main
        git push -u origin main
        Write-Host "Yayinlandi: https://alimakkus.github.io/surusavasi-site/ (1-2 dakika icinde guncellenir)"
    }
} finally { Pop-Location }
