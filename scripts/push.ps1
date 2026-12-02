# 用法: .\push.ps1 -Token <GitHub PAT> -User <用户名> [-Repo AEClone]
param(
    [Parameter(Mandatory=$true)][string]$Token,
    [Parameter(Mandatory=$true)][string]$User,
    [string]$Repo = "AEClone"
)
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root

$api = "https://api.github.com/user/repos"
$body = @{ name = $Repo; description = "Air Explorer 风格的双栏云盘管理器 (WinForms + rclone)"; private = $false } | ConvertTo-Json
$headers = @{ Authorization = "token $Token"; "User-Agent" = "AEClone" }

try {
    Invoke-RestMethod -Uri $api -Method Post -Headers $headers -Body $body -ContentType "application/json" | Out-Null
    Write-Host "仓库已创建: https://github.com/$User/$Repo" -ForegroundColor Green
} catch {
    Write-Host "仓库创建跳过（可能已存在）: $($_.Exception.Message)" -ForegroundColor Yellow
}

git remote remove origin 2>$null
git remote add origin "https://$Token@github.com/$User/$Repo.git"
git branch -M main
git push -u origin main --force
Write-Host "推送完成: https://github.com/$User/$Repo" -ForegroundColor Green
