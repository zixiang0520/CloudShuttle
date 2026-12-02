# AEClone 构建脚本：不依赖 Visual Studio，直接用 .NET Framework 自带编译器
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$src  = Join-Path $root "src\AEClone.cs"
$dist = Join-Path $root "dist"
if (!(Test-Path $dist)) { New-Item -ItemType Directory -Path $dist | Out-Null }
$out = Join-Path $dist "AEClone.exe"

Write-Host "[1/2] 编译 $src" -ForegroundColor Cyan
Add-Type -Path $src -OutputAssembly $out -OutputType WindowsApplication `
    -ReferencedAssemblies System.Windows.Forms,System.Drawing,System.Core,System.Web.Extensions

if (Test-Path $out) {
    $len = (Get-Item $out).Length
    Write-Host "[2/2] 完成: $out ($len bytes)" -ForegroundColor Green
} else {
    throw "编译失败"
}
