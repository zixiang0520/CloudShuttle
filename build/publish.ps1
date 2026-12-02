# 一键发布：下载 rclone + 编译 + 打 zip
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$ver  = "v1.71.1"
$url  = "https://gh-proxy.com/https://github.com/rclone/rclone/releases/download/$ver/rclone-$ver-windows-amd64.zip"

& (Join-Path $PSScriptRoot "build.ps1")

$dist = Join-Path $root "dist"
$rclone = Join-Path $dist "rclone.exe"
if (!(Test-Path $rclone)) {
    Write-Host "下载 rclone $ver ..." -ForegroundColor Cyan
    $zip = Join-Path $env:TEMP "rclone.zip"
    Invoke-WebRequest $url -OutFile $zip -UseBasicParsing
    Expand-Archive $zip -DestinationPath (Join-Path $env:TEMP "rclone_x") -Force
    $exe = Get-ChildItem (Join-Path $env:TEMP "rclone_x") -Recurse -Filter rclone.exe | Select-Object -First 1
    Copy-Item $exe.FullName $rclone -Force
}

$stage = Join-Path $root "stage"
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
New-Item -ItemType Directory -Path $stage | Out-Null
Copy-Item (Join-Path $dist "AEClone.exe") $stage
Copy-Item $rclone $stage
Copy-Item (Join-Path $root "README.md") $stage

$zipOut = Join-Path $dist "AEClone-$ver-win64.zip"
if (Test-Path $zipOut) { Remove-Item $zipOut -Force }
Compress-Archive -Path (Join-Path $stage "*") -DestinationPath $zipOut
Write-Host "发布包: $zipOut" -ForegroundColor Green
