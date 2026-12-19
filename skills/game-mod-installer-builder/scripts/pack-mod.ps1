#requires -Version 7.0
<#
.SYNOPSIS
  校验并打包一个 Installer-First 安装包（manifest schema 2）。
.DESCRIPTION
  源目录需包含 manifest.json 与 payload\...。
  校验：schema/id/kind/target/requires、src/dst 路径安全、游戏白名单（可按 GameProfile 传 -AllowedDirs/-AllowedFiles/
  -OverlayFiles）、payload 文件存在、文件名冲突；通过后生成 zip（manifest.json 在根目录）。
.EXAMPLE
  pwsh scripts/pack-mod.ps1 -SourceDir examples/sample-mod -OutDir out `
    -AllowedDirs 'BepInEx/','dotnet/' `
    -AllowedFiles 'winhttp.dll','doorstop_config.ini','.doorstop_version','changelog.txt'
#>
param(
    [Parameter(Mandatory)] [string]$SourceDir,
    [Parameter(Mandatory)] [string]$OutDir,
    [string[]]$AllowedDirs = @('BepInEx/', 'dotnet/'),
    [string[]]$AllowedFiles = @('winhttp.dll', 'doorstop_config.ini', '.doorstop_version', 'changelog.txt'),
    [string[]]$OverlayFiles = @(),
    [string]$OutName = ''
)
$ErrorActionPreference = 'Stop'
$SourceDir = (Resolve-Path -LiteralPath $SourceDir).Path
$mfPath = Join-Path $SourceDir 'manifest.json'
if (-not (Test-Path -LiteralPath $mfPath)) { throw "缺少 manifest.json：$mfPath" }
$m = Get-Content -LiteralPath $mfPath -Raw -Encoding UTF8 | ConvertFrom-Json

$errs = New-Object System.Collections.Generic.List[string]
function Fail([string]$msg) { $script:errs.Add($msg) }
function Test-Rel([string]$p, [string]$label) {
    if ([string]::IsNullOrWhiteSpace($p)) { Fail "$label 为空"; return $false }
    $q = $p.Replace('\', '/')
    if ($q.StartsWith('/') -or $q.Contains(':')) { Fail "$label 不能是绝对路径或含冒号：$p"; return $false }
    foreach ($seg in $q.Split('/')) {
        if ($seg -eq '' -or $seg -eq '.' -or $seg -eq '..') { Fail "$label 路径段非法：$p"; return $false }
        if ($seg.IndexOfAny([IO.Path]::GetInvalidFileNameChars()) -ge 0) { Fail "$label 含非法字符（通配符只允许出现在 preloader_*.log 清理项）：$p"; return $false }
    }
    return $true
}
function Test-Allowed([string]$dst, [string]$kind, [string]$target) {
    $q = $dst.Replace('\', '/')
    if ($kind -eq 'tool' -or $target -eq 'tool') { return $true }
    if ($OverlayFiles -contains $q) { return $true }
    foreach ($f in $AllowedFiles) { if ($q -ieq $f) { return $true } }
    foreach ($d in $AllowedDirs) {
        $dd = $d.Replace('\', '/').TrimEnd('/') + '/'
        if ($q.StartsWith($dd, [StringComparison]::OrdinalIgnoreCase)) { return $true }
    }
    return $false
}

if ($m.schema -ne 2) { Fail "schema 必须为 2（实际 $($m.schema)）" }
if ($m.id -notmatch '^[a-z0-9][a-z0-9._-]{1,63}$') { Fail "id 不合法：$($m.id)" }
if ([string]::IsNullOrWhiteSpace($m.name)) { Fail 'name 不能为空' }
if ([string]::IsNullOrWhiteSpace($m.version)) { Fail 'version 不能为空' }
if ($m.kind -notin @('runtime', 'mod', 'tool')) { Fail "kind 必须是 runtime/mod/tool：$($m.kind)" }
if ($m.kind -eq 'tool') { if ($m.target -ne 'tool') { Fail 'kind=tool 时 target 必须为 tool' } }
else { if ($m.target -ne 'game') { Fail "kind=$($m.kind) 时 target 必须为 game" } }
if (-not $m.files -or @($m.files).Count -eq 0) { Fail 'files 不能为空' }

$seenDst = @{}
foreach ($f in @($m.files)) {
    if (-not (Test-Rel $f.src 'files.src')) { continue }
    if (-not (Test-Rel $f.dst 'files.dst')) { continue }
    if (-not (Test-Allowed $f.dst $m.kind $m.target)) { Fail "dst 不在目标白名单：$($f.dst)" }
    $srcAbs = Join-Path $SourceDir ($f.src.Replace('/', '\'))
    if (-not (Test-Path -LiteralPath $srcAbs -PathType Leaf)) { Fail "payload 缺少文件：$($f.src)" }
    $k = $f.dst.Replace('\', '/').ToLowerInvariant()
    if ($seenDst.ContainsKey($k)) { Fail "files.dst 重复：$($f.dst)" } else { $seenDst[$k] = $true }
}
foreach ($d in @($m.directories)) {
    if ($null -eq $d) { continue }
    if (Test-Rel $d 'directories') { if (-not (Test-Allowed ($d.Replace('\', '/').TrimEnd('/') + '/x') $m.kind $m.target)) { Fail "directories 超出白名单：$d" } }
}
foreach ($c in @($m.uninstallCleanup)) {
    if ($null -eq $c) { continue }
    $n = $c.Replace('\', '/')
    if ($n -ieq 'preloader_*.log') { continue }
    if (Test-Rel $c 'uninstallCleanup') {
        if (-not $n.StartsWith('BepInEx/', [StringComparison]::OrdinalIgnoreCase)) { Fail "uninstallCleanup 只允许 BepInEx/ 前缀或 preloader_*.log：$c" }
    }
}
foreach ($r in @($m.requires)) {
    if ($null -eq $r) { continue }
    if ($r -notmatch '^[a-z0-9][a-z0-9._-]{1,63}$') { Fail "requires id 不合法：$r" }
}

if ($errs.Count -gt 0) {
    Write-Host "✘ 校验失败（$($errs.Count) 项）：" -ForegroundColor Red
    $errs | ForEach-Object { Write-Host "  - $_" -ForegroundColor Red }
    exit 1
}

if (-not (Test-Path -LiteralPath $OutDir)) { New-Item -ItemType Directory -Path $OutDir -Force | Out-Null }
if ([string]::IsNullOrWhiteSpace($OutName)) {
    $safe = $m.name -replace '[\\/:*?"<>|]', '_'
    $OutName = "$safe" + "_v$($m.version).zip"
}
if (-not $OutName.EndsWith('.zip', [StringComparison]::OrdinalIgnoreCase)) { $OutName += '.zip' }
$outZip = Join-Path $OutDir $OutName

Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
if (Test-Path -LiteralPath $outZip) { Remove-Item -LiteralPath $outZip -Force }
$fs = [IO.File]::Open($outZip, 'Create')
$za = [IO.Compression.ZipArchive]::new($fs, [IO.Compression.ZipArchiveMode]::Create, $false, [Text.Encoding]::UTF8)
try {
    $add = {
        param([string]$entry, [byte[]]$bytes)
        $e = $za.CreateEntry($entry, [IO.Compression.CompressionLevel]::Optimal)
        $s = $e.Open(); try { $s.Write($bytes, 0, $bytes.Length) } finally { $s.Close() }
    }
    & $add 'manifest.json' ([IO.File]::ReadAllBytes($mfPath))
    $listed = @{}
    foreach ($f in @($m.files)) {
        $rel = $f.src.Replace('\', '/')
        $key = $rel.ToLowerInvariant()
        if ($listed.ContainsKey($key)) { continue }
        $listed[$key] = $true
        & $add $rel ([IO.File]::ReadAllBytes((Join-Path $SourceDir $rel.Replace('/', '\'))))
    }
    $note = Join-Path $SourceDir '说明.txt'
    if (Test-Path -LiteralPath $note) { & $add '说明.txt' ([IO.File]::ReadAllBytes($note)) }
} finally { $za.Dispose() }

$hash = (Get-FileHash -LiteralPath $outZip -Algorithm SHA256).Hash
Write-Host "✔ 已打包：$outZip" -ForegroundColor Green
Write-Host "  包 id=$($m.id) name=$($m.name) version=$($m.version) kind=$($m.kind) target=$($m.target) 文件数=$(@($m.files).Count)"
Write-Host "  大小=$((Get-Item -LiteralPath $outZip).Length) bytes  SHA256=$hash"