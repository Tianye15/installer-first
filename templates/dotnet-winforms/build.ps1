#requires -Version 7.0
<#
.SYNOPSIS
  构建一个基于通用模板的专属 Mod 安装器（单文件 Windows exe + game.profile.json + 空 Mod库）。
.DESCRIPTION
  流程：先跑 31 项核心沙盒测试 → dotnet publish 单文件 exe → 复制 game.profile.json 与 Mod库 到输出目录 → 校验产物。
.EXAMPLE
  pwsh build.ps1 -Profile game.profile.json -OutDir dist
  pwsh build.ps1 -Profile game.profile.json -OutDir dist -InstallerName '某游戏Mod安装器' -Version 1.0.0 -SelfContained
#>
param(
    [string]$Profile = 'game.profile.json',
    [string]$OutDir = 'dist',
    [string]$InstallerName = '',
    [string]$Version = '1.0.0',
    [switch]$SelfContained,
    [switch]$SkipTests
)
$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$dotnet = (Get-Command dotnet -ErrorAction SilentlyContinue | Select-Object -First 1).Source
if (-not $dotnet) {
    $cand = Join-Path $env:ProgramFiles 'dotnet\dotnet.exe'
    if (Test-Path -LiteralPath $cand) { $dotnet = $cand } else { throw '找不到 dotnet，请先安装 .NET 10 SDK' }
}
$profilePath = if ([IO.Path]::IsPathRooted($Profile)) { $Profile } else { Join-Path $here $Profile }
if (-not (Test-Path -LiteralPath $profilePath)) { throw "找不到适配档案：$profilePath" }
$p = Get-Content -LiteralPath $profilePath -Raw -Encoding UTF8 | ConvertFrom-Json
if ([string]::IsNullOrWhiteSpace($InstallerName)) {
    $InstallerName = if ($p.installerName) { [string]$p.installerName } else { 'Mod 安装器' }
}
$safeExe = ($InstallerName -replace '[\\/:*?"<>|]', '_') + '.exe'

$coreProj = Join-Path $here 'src\InstallerTemplate.Core\InstallerTemplate.Core.csproj'
$appProj = Join-Path $here 'src\InstallerTemplate.App\InstallerTemplate.App.csproj'
$testProj = Join-Path $here 'tests\InstallerTemplate.Tests\InstallerTemplate.Tests.csproj'

if (-not $SkipTests) {
    Write-Host '▶ 运行核心沙盒测试...' -ForegroundColor Cyan
    & $dotnet run --project $testProj -c Release --nologo
    if ($LASTEXITCODE -ne 0) { throw "沙盒测试失败（exit=$LASTEXITCODE），已停止构建" }
}

$publishDir = Join-Path $here '_publish_tmp'
if (Test-Path -LiteralPath $publishDir) { Remove-Item -LiteralPath $publishDir -Recurse -Force }
$args = @(
    'publish', $appProj, '-c', 'Release', '-r', 'win-x64', '--nologo',
    '-p:PublishSingleFile=true', '-p:IncludeNativeLibrariesForSelfExtract=true',
    "-p:Version=$Version", "-p:InstallerTitle=$InstallerName", "-p:InstallerAssemblyName=$([IO.Path]::GetFileNameWithoutExtension($safeExe))",
    '--self-contained', $(if ($SelfContained) { 'true' } else { 'false' }),
    '-o', $publishDir
)
Write-Host "▶ 发布单文件安装器：$safeExe" -ForegroundColor Cyan
& $dotnet @args
if ($LASTEXITCODE -ne 0) { throw "dotnet publish 失败（exit=$LASTEXITCODE）" }

$builtExe = Join-Path $publishDir $safeExe
if (-not (Test-Path -LiteralPath $builtExe)) {
    $anyExe = Get-ChildItem -LiteralPath $publishDir -Filter *.exe | Select-Object -First 1
    if ($null -eq $anyExe) { throw "发布目录里没有找到 exe" }
    $builtExe = $anyExe.FullName
    $safeExe = $anyExe.Name
}

$outAbs = if ([IO.Path]::IsPathRooted($OutDir)) { $OutDir } else { Join-Path $here $OutDir }
New-Item -ItemType Directory -Force -Path $outAbs, (Join-Path $outAbs 'Mod库') | Out-Null
Copy-Item -LiteralPath $builtExe -Destination (Join-Path $outAbs $safeExe) -Force
Copy-Item -LiteralPath $profilePath -Destination (Join-Path $outAbs 'game.profile.json') -Force

$hash = (Get-FileHash -LiteralPath (Join-Path $outAbs $safeExe) -Algorithm SHA256).Hash
$size = (Get-Item -LiteralPath (Join-Path $outAbs $safeExe)).Length
Write-Host "✔ 构建完成：$(Join-Path $outAbs $safeExe)" -ForegroundColor Green
Write-Host "  大小=$size bytes  SHA256=$hash"
Write-Host "  同目录已放：game.profile.json、Mod库\\（把用 pack-mod.ps1 打好的 zip 放进 Mod库）"
Write-Host "  直接双击 $safeExe 即可运行；需要 .NET 10 桌面运行时（加 -SelfContained 可打自带运行时版本）。"
